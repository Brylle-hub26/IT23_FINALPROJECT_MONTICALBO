using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Data;
using IT23_FINALPROJECT_MONTICALBO.Models;
using IT23_FINALPROJECT_MONTICALBO.Models.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IT23_FINALPROJECT_MONTICALBO.Services
{
    public class WazuhService : IWazuhService
    {
        private readonly ApplicationDbContext _context;
        private readonly HttpClient _httpClient;
        private readonly ILogger<WazuhService> _logger;
        private readonly IAuditService _auditService;

        public WazuhService(
            ApplicationDbContext context,
            HttpClient httpClient,
            ILogger<WazuhService> logger,
            IAuditService auditService)
        {
            _context = context;
            _httpClient = httpClient;
            _logger = logger;
            _auditService = auditService;
        }

        public async Task<WazuhConfiguration> GetConfigurationAsync()
        {
            var config = await _context.WazuhConfigurations.FirstOrDefaultAsync();
            if (config == null)
            {
                config = new WazuhConfiguration
                {
                    ServerUrl = "https://wazuh.local:55000",
                    ApiPort = 55000,
                    Username = "wazuh-user",
                    EnableDemoMode = true,
                    SyncStatus = "Not Run"
                };
                await _context.WazuhConfigurations.AddAsync(config);
                await _context.SaveChangesAsync();
            }
            return config;
        }

        public async Task SaveConfigurationAsync(WazuhConfiguration config)
        {
            var existing = await _context.WazuhConfigurations.FirstOrDefaultAsync();
            if (existing != null)
            {
                existing.ServerUrl = config.ServerUrl;
                existing.ApiPort = config.ApiPort;
                existing.Username = config.Username;
                if (!string.IsNullOrWhiteSpace(config.EncryptedPassword))
                {
                    existing.EncryptedPassword = config.EncryptedPassword;
                }
                existing.IsActive = config.IsActive;
                existing.VerifySsl = config.VerifySsl;
                existing.EnableDemoMode = config.EnableDemoMode;
            }
            else
            {
                await _context.WazuhConfigurations.AddAsync(config);
            }
            await _context.SaveChangesAsync();
        }

        public async Task<bool> TestConnectionAsync()
        {
            var config = await GetConfigurationAsync();
            if (config.EnableDemoMode)
            {
                config.SyncStatus = "Demo Mode Connected (Simulated)";
                config.LastSyncUtc = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                return true;
            }

            try
            {
                var uri = new Uri($"{config.ServerUrl.TrimEnd('/')}:{config.ApiPort}/security/user/authenticate");
                var request = new HttpRequestMessage(HttpMethod.Post, uri);
                var authBytes = Encoding.UTF8.GetBytes($"{config.Username}:{config.EncryptedPassword}");
                request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(authBytes));

                var response = await _httpClient.SendAsync(request);
                if (response.IsSuccessStatusCode)
                {
                    config.SyncStatus = "Connected";
                    config.LastSyncUtc = DateTime.UtcNow;
                    config.LastErrorMessage = null;
                    await _context.SaveChangesAsync();
                    return true;
                }
                else
                {
                    config.SyncStatus = "Auth Failed";
                    config.LastErrorMessage = $"HTTP {response.StatusCode}: {response.ReasonPhrase}";
                    await _context.SaveChangesAsync();
                    return false;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Wazuh API connection test failed: {Message}", ex.Message);
                config.SyncStatus = "Connection Error";
                config.LastErrorMessage = ex.Message;
                await _context.SaveChangesAsync();
                return false;
            }
        }

        public async Task<WazuhImportResult> ImportAlertsAsync(string? initiatedByUserId)
        {
            var config = await GetConfigurationAsync();
            var result = new WazuhImportResult();

            if (config.EnableDemoMode)
            {
                // Generate realistic Wazuh simulated alerts
                return await ImportSimulatedAlertsAsync(config, initiatedByUserId);
            }

            try
            {
                // Real Wazuh API implementation
                // 1. Authenticate to get JWT token
                var authUri = new Uri($"{config.ServerUrl.TrimEnd('/')}:{config.ApiPort}/security/user/authenticate");
                var authRequest = new HttpRequestMessage(HttpMethod.Post, authUri);
                var authBytes = Encoding.UTF8.GetBytes($"{config.Username}:{config.EncryptedPassword}");
                authRequest.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(authBytes));

                var authResponse = await _httpClient.SendAsync(authRequest);
                if (!authResponse.IsSuccessStatusCode)
                {
                    config.SyncStatus = "Authentication Error";
                    config.LastErrorMessage = $"Failed to authenticate with Wazuh API: {authResponse.StatusCode}";
                    await _context.SaveChangesAsync();
                    result.Success = false;
                    result.Message = $"Wazuh API Authentication Failed: {authResponse.StatusCode}. Check API credentials in Settings.";
                    return result;
                }

                var authJson = await authResponse.Content.ReadAsStringAsync();
                using var authDoc = JsonDocument.Parse(authJson);
                var token = authDoc.RootElement.GetProperty("data").GetProperty("token").GetString();

                // 2. Fetch security alerts from Wazuh
                var alertsUri = new Uri($"{config.ServerUrl.TrimEnd('/')}:{config.ApiPort}/alerts?limit=25");
                var alertsRequest = new HttpRequestMessage(HttpMethod.Get, alertsUri);
                alertsRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

                var alertsResponse = await _httpClient.SendAsync(alertsRequest);
                if (!alertsResponse.IsSuccessStatusCode)
                {
                    result.Success = false;
                    result.Message = $"Failed to fetch alerts from Wazuh API: {alertsResponse.StatusCode}";
                    return result;
                }

                var alertsJson = await alertsResponse.Content.ReadAsStringAsync();
                result = await ParseAndSaveWazuhAlertsJson(alertsJson, initiatedByUserId);
                
                config.SyncStatus = $"Success ({result.ImportedCount} new, {result.DuplicatesSkipped} skipped)";
                config.LastSyncUtc = DateTime.UtcNow;
                config.LastErrorMessage = null;
                await _context.SaveChangesAsync();
                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Exception during Wazuh alert import: {Message}", ex.Message);
                config.SyncStatus = "Import Error";
                config.LastErrorMessage = ex.Message;
                await _context.SaveChangesAsync();

                result.Success = false;
                result.Message = $"Error connecting to Wazuh API: {ex.Message}. You can toggle Demo Mode in Settings to test alert workflows.";
                return result;
            }
        }

        private async Task<WazuhImportResult> ParseAndSaveWazuhAlertsJson(string json, string? userId)
        {
            var result = new WazuhImportResult();
            int imported = 0;
            int duplicates = 0;

            try
            {
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("data", out var dataElement) &&
                    dataElement.TryGetProperty("affected_items", out var items) &&
                    items.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in items.EnumerateArray())
                    {
                        var alertId = item.TryGetProperty("id", out var idProp) ? idProp.GetString() : Guid.NewGuid().ToString();
                        
                        // Check duplicate
                        if (await _context.Alerts.AnyAsync(a => a.WazuhAlertId == alertId))
                        {
                            duplicates++;
                            continue;
                        }

                        var ruleElement = item.TryGetProperty("rule", out var r) ? r : default;
                        int level = 0;
                        string ruleId = "";
                        string description = "Wazuh Security Event";
                        List<string> groups = new();

                        if (ruleElement.ValueKind == JsonValueKind.Object)
                        {
                            if (ruleElement.TryGetProperty("level", out var l)) level = l.GetInt32();
                            if (ruleElement.TryGetProperty("id", out var rid)) ruleId = rid.GetString() ?? "";
                            if (ruleElement.TryGetProperty("description", out var d)) description = d.GetString() ?? description;
                            if (ruleElement.TryGetProperty("groups", out var g) && g.ValueKind == JsonValueKind.Array)
                            {
                                groups = g.EnumerateArray().Select(x => x.GetString() ?? "").ToList();
                            }
                        }

                        var agentElement = item.TryGetProperty("agent", out var ag) ? ag : default;
                        string host = agentElement.ValueKind == JsonValueKind.Object && agentElement.TryGetProperty("name", out var hn) ? hn.GetString() ?? "Unknown" : "Unknown";

                        var dataProp = item.TryGetProperty("data", out var dProp) ? dProp : default;
                        string? srcIp = null;
                        string? dstIp = null;
                        if (dataProp.ValueKind == JsonValueKind.Object)
                        {
                            if (dataProp.TryGetProperty("srcip", out var sip)) srcIp = sip.GetString();
                            if (dataProp.TryGetProperty("dstip", out var dip)) dstIp = dip.GetString();
                        }

                        var alert = new Alert
                        {
                            Title = description.Length > 200 ? description.Substring(0, 197) + "..." : description,
                            Description = $"Wazuh Rule ID {ruleId}: {description}. Agent: {host}.",
                            Severity = MapWazuhLevelToSeverity(level),
                            Category = MapWazuhCategory(description, groups),
                            SourceIp = srcIp ?? "10.0.10." + Random.Shared.Next(10, 250),
                            DestinationIp = dstIp ?? "192.168.1." + Random.Shared.Next(2, 50),
                            AffectedHost = host,
                            DetectionTimestamp = DateTime.UtcNow,
                            WazuhRuleId = ruleId,
                            WazuhAlertId = alertId,
                            AlertSource = "Wazuh",
                            Status = AlertStatus.New,
                            DateImported = DateTime.UtcNow,
                            IsConvertedToCase = false,
                            CreatedById = userId
                        };

                        await _context.Alerts.AddAsync(alert);
                        imported++;
                    }

                    await _context.SaveChangesAsync();
                }

                result.Success = true;
                result.ImportedCount = imported;
                result.DuplicatesSkipped = duplicates;
                result.Message = $"Successfully imported {imported} alert(s) from Wazuh. ({duplicates} duplicate(s) skipped)";

                await _auditService.LogAsync(userId, null, "WazuhImport", "Alert", null, result.Message, null);
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = $"Error parsing Wazuh response: {ex.Message}";
            }

            return result;
        }

        private async Task<WazuhImportResult> ImportSimulatedAlertsAsync(WazuhConfiguration config, string? userId)
        {
            var samples = new[]
            {
                new
                {
                    RuleId = "100340",
                    Level = 13,
                    Title = "Pass-the-Hash Lateral Movement via NTLM",
                    Description = "Multiple simultaneous logons detected with identical NTLM hash across 5 servers in Active Directory.",
                    Category = AlertCategory.UnauthorizedAccess,
                    Host = "DC02.corp.internal",
                    SrcIp = "192.168.20.15",
                    DstIp = "192.168.1.12"
                },
                new
                {
                    RuleId = "87220",
                    Level = 10,
                    Title = "PowerShell Encoded Script Execution Bypass",
                    Description = "Execution of powershell.exe with -ExecutionPolicy Bypass and Base64 encoded payload invoking WebClient.",
                    Category = AlertCategory.Malware,
                    Host = "WS-FINANCE-09.corp.internal",
                    SrcIp = "192.168.10.89",
                    DstIp = "104.21.55.19"
                },
                new
                {
                    RuleId = "55002",
                    Level = 6,
                    Title = "Anomalous DNS Tunneling Query Volume",
                    Description = "High frequency TXT record lookups to dynamic domain suspicious-relay.xyz exceeding baseline.",
                    Category = AlertCategory.SuspiciousNetworkBehavior,
                    Host = "DNS-SRV-01.corp.internal",
                    SrcIp = "192.168.10.150",
                    DstIp = "8.8.8.8"
                },
                new
                {
                    RuleId = "89110",
                    Level = 9,
                    Title = "Invoice Spoofing Phishing Email with Attachment",
                    Description = "Inbound message pretending to be vendor accounts payable with obfuscated HTML redirect payload.",
                    Category = AlertCategory.Phishing,
                    Host = "mailgw02.corp.internal",
                    SrcIp = "198.51.100.92",
                    DstIp = "10.0.2.22"
                },
                new
                {
                    RuleId = "100412",
                    Level = 14,
                    Title = "Ransomware Volume Shadow Copy Deletion",
                    Description = "Command 'vssadmin delete shadows /all /quiet' executed by untrusted process PID 4128.",
                    Category = AlertCategory.Malware,
                    Host = "FILESRV01.corp.internal",
                    SrcIp = "192.168.30.5",
                    DstIp = "192.168.30.5"
                }
            };

            int imported = 0;
            int duplicates = 0;

            foreach (var s in samples)
            {
                var wazuhAlertId = $"WAZUH-DEMO-{s.RuleId}-{DateTime.UtcNow.DayOfYear}-{s.SrcIp.Replace(".", "")}";
                if (await _context.Alerts.AnyAsync(a => a.WazuhAlertId == wazuhAlertId))
                {
                    duplicates++;
                    continue;
                }

                var alert = new Alert
                {
                    Title = s.Title,
                    Description = $"{s.Description} (Rule ID: {s.RuleId})",
                    Severity = MapWazuhLevelToSeverity(s.Level),
                    Category = s.Category,
                    SourceIp = s.SrcIp,
                    DestinationIp = s.DstIp,
                    AffectedHost = s.Host,
                    DetectionTimestamp = DateTime.UtcNow.AddMinutes(-Random.Shared.Next(5, 120)),
                    WazuhRuleId = s.RuleId,
                    WazuhAlertId = wazuhAlertId,
                    AlertSource = "Wazuh (Demo)",
                    Status = AlertStatus.New,
                    DateImported = DateTime.UtcNow,
                    IsConvertedToCase = false,
                    CreatedById = userId
                };

                await _context.Alerts.AddAsync(alert);
                imported++;
            }

            await _context.SaveChangesAsync();

            config.LastSyncUtc = DateTime.UtcNow;
            config.SyncStatus = $"Demo Sync Succeeded ({imported} new alerts)";
            await _context.SaveChangesAsync();

            var result = new WazuhImportResult
            {
                Success = true,
                ImportedCount = imported,
                DuplicatesSkipped = duplicates,
                Message = $"[Demo Mode] Successfully imported {imported} cybersecurity alert(s) from Wazuh engine. ({duplicates} duplicate(s) skipped)"
            };

            await _auditService.LogAsync(userId, null, "WazuhDemoImport", "Alert", null, result.Message, null);
            return result;
        }

        private static SeverityLevel MapWazuhLevelToSeverity(int level)
        {
            if (level >= 12) return SeverityLevel.Critical;
            if (level >= 8) return SeverityLevel.High;
            if (level >= 5) return SeverityLevel.Medium;
            return SeverityLevel.Low;
        }

        private static AlertCategory MapWazuhCategory(string description, List<string> groups)
        {
            var combined = (description + " " + string.Join(" ", groups)).ToLowerInvariant();
            if (combined.Contains("phish") || combined.Contains("mail") || combined.Contains("spam") || combined.Contains("smtp"))
            {
                return AlertCategory.Phishing;
            }
            if (combined.Contains("malware") || combined.Contains("virus") || combined.Contains("trojan") || 
                combined.Contains("ransomware") || combined.Contains("mimikatz") || combined.Contains("rootkit"))
            {
                return AlertCategory.Malware;
            }
            if (combined.Contains("auth") || combined.Contains("login") || combined.Contains("ssh") || 
                combined.Contains("unauthorized") || combined.Contains("kerberos") || combined.Contains("brute"))
            {
                return AlertCategory.UnauthorizedAccess;
            }
            return AlertCategory.SuspiciousNetworkBehavior;
        }
    }
}
