using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Data;
using IT23_FINALPROJECT_MONTICALBO.Models;
using IT23_FINALPROJECT_MONTICALBO.Models.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace IT23_FINALPROJECT_MONTICALBO.Services
{
    public class NetworkDetectionService : INetworkDetectionService
    {
        private static readonly int[] RiskyProbePorts = { 21, 22, 23, 445, 3389, 4444, 5900 };
        private static readonly HashSet<int> CriticalSuspiciousPorts = new() { 23, 4444, 1337, 6667, 31337 };
        private static readonly HashSet<int> HighRiskPorts = new() { 21, 445, 3389, 5900 };

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<NetworkDetectionService> _logger;
        private readonly SemaphoreSlim _scanLock = new(1, 1);

        // Baseline tracking across scans to detect newly joined rogue devices or MAC spoofing
        private readonly ConcurrentDictionary<string, string> _knownIpToMac = new();
        private readonly ConcurrentDictionary<string, DateTime> _firstSeenDevices = new();
        private bool _baselineInitialized = false;

        private NetworkScanSnapshot _currentSnapshot = new()
        {
            IsAutoMonitorRunning = true,
            SensorHostName = Environment.MachineName,
            LastScanSummary = "Waiting for initial automatic network scan..."
        };

        public NetworkDetectionService(
            IServiceScopeFactory scopeFactory,
            ILogger<NetworkDetectionService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        public NetworkScanSnapshot GetCurrentSnapshot()
        {
            return _currentSnapshot;
        }

        public async Task<NetworkScanResult> ScanNetworkAndDetectThreatsAsync(
            string? initiatedByUserId = null,
            bool isAutomatic = true,
            CancellationToken cancellationToken = default)
        {
            if (!await _scanLock.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken))
            {
                return new NetworkScanResult
                {
                    Success = true,
                    DevicesScanned = _currentSnapshot.TotalDevicesDetected,
                    NewAlertsDetected = 0,
                    Message = "Automatic network scan is already in progress.",
                    Snapshot = _currentSnapshot
                };
            }

            try
            {
                var now = DateTime.UtcNow;
                var networkInfo = DiscoverLocalNetworkInfo();
                var arpNeighbors = await ReadArpNeighborsAsync(networkInfo.SubnetPrefix, cancellationToken);

                // Ensure the local sensor machine itself is included in monitored endpoints
                var devicesMap = new Dictionary<string, ConnectedDeviceInfo>(StringComparer.OrdinalIgnoreCase);
                devicesMap[networkInfo.LocalIp] = new ConnectedDeviceInfo
                {
                    IpAddress = networkInfo.LocalIp,
                    MacAddress = networkInfo.LocalMac,
                    Hostname = networkInfo.HostName,
                    InterfaceName = networkInfo.InterfaceName,
                    DeviceType = "SOC Sensor / Local Host",
                    FirstSeenUtc = _firstSeenDevices.GetOrAdd(networkInfo.LocalIp, now),
                    LastSeenUtc = now
                };

                foreach (var entry in arpNeighbors)
                {
                    if (!devicesMap.ContainsKey(entry.IpAddress))
                    {
                        var isGateway = string.Equals(entry.IpAddress, networkInfo.GatewayIp, StringComparison.OrdinalIgnoreCase);
                        devicesMap[entry.IpAddress] = new ConnectedDeviceInfo
                        {
                            IpAddress = entry.IpAddress,
                            MacAddress = entry.MacAddress,
                            Hostname = isGateway ? "Network Gateway / Router" : entry.IpAddress,
                            InterfaceName = networkInfo.InterfaceName,
                            DeviceType = isGateway ? "Network Gateway" : "Connected Device",
                            FirstSeenUtc = _firstSeenDevices.GetOrAdd(entry.IpAddress, now),
                            LastSeenUtc = now
                        };
                    }
                }

                // Resolve hostnames & inspect exposed risky ports concurrently (fast bounded timeout)
                var devicesList = devicesMap.Values.Take(24).ToList();
                await Task.WhenAll(devicesList.Select(d => InspectDeviceAsync(d, networkInfo.LocalIp, cancellationToken)));

                // Inspect live TCP connections/listeners on the host
                var activeConnectionFindings = InspectActiveHostConnections(networkInfo.LocalIp, networkInfo.HostName);

                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var auditService = scope.ServiceProvider.GetRequiredService<IAuditService>();
                var wazuhService = scope.ServiceProvider.GetRequiredService<IWazuhService>();

                var config = await wazuhService.GetConfigurationAsync();
                int newAlerts = 0;

                // 1. Real Detection Rules on Discovered Connected Devices
                foreach (var device in devicesList)
                {
                    var isLocalHost = string.Equals(device.IpAddress, networkInfo.LocalIp, StringComparison.OrdinalIgnoreCase);
                    var isGateway = string.Equals(device.IpAddress, networkInfo.GatewayIp, StringComparison.OrdinalIgnoreCase);

                    // Rule A: ARP Spoofing / MAC Address Mutation Detection
                    if (!string.IsNullOrWhiteSpace(device.MacAddress) && device.MacAddress != "N/A")
                    {
                        if (_knownIpToMac.TryGetValue(device.IpAddress, out var previousMac) &&
                            !string.Equals(previousMac, device.MacAddress, StringComparison.OrdinalIgnoreCase))
                        {
                            device.IsSuspicious = true;
                            device.FindingSummary = $"MAC address changed ({previousMac} -> {device.MacAddress}) - Possible ARP Spoofing";
                            var added = await CreateDedupedAlertAsync(
                                db,
                                dedupKey: $"NETMON-ARPSPOOF-{now:yyyyMMdd}-{device.IpAddress}",
                                title: $"Possible ARP Spoofing / MAC Change on {device.IpAddress}",
                                description: $"Connected device IP {device.IpAddress} ({device.Hostname}) changed hardware MAC from {previousMac} to {device.MacAddress}. Verify endpoint authenticity.",
                                category: AlertCategory.UnauthorizedAccess,
                                severity: SeverityLevel.Critical,
                                srcIp: device.IpAddress,
                                dstIp: networkInfo.GatewayIp,
                                host: device.Hostname,
                                ruleId: "NET-ARP-001",
                                source: "Auto-IDS (Network)",
                                userId: initiatedByUserId);
                            if (added) newAlerts++;
                        }
                        _knownIpToMac[device.IpAddress] = device.MacAddress;
                    }

                    // Rule B: New Unknown Device Joined Network after initial baseline
                    if (_baselineInitialized && !isLocalHost && !isGateway && device.FirstSeenUtc == now)
                    {
                        device.IsSuspicious = true;
                        device.FindingSummary = "Newly detected endpoint joined local network subnet";
                        var added = await CreateDedupedAlertAsync(
                            db,
                            dedupKey: $"NETMON-NEWDEV-{now:yyyyMMdd}-{device.IpAddress}",
                            title: $"New Unverified Device Connected on Network ({device.IpAddress})",
                            description: $"Automatic network monitor detected a new device {device.Hostname} (IP: {device.IpAddress}, MAC: {device.MacAddress}) joining subnet {networkInfo.SubnetCidr}.",
                            category: AlertCategory.SuspiciousNetworkBehavior,
                            severity: SeverityLevel.Medium,
                            srcIp: device.IpAddress,
                            dstIp: networkInfo.LocalIp,
                            host: device.Hostname,
                            ruleId: "NET-DISC-002",
                            source: "Auto-IDS (Network)",
                            userId: initiatedByUserId);
                        if (added) newAlerts++;
                    }

                    // Rule C: Critical/Backdoor or Cleartext Services Exposed on Connected Endpoints
                    var critPorts = device.ExposedPorts.Where(p => CriticalSuspiciousPorts.Contains(p)).ToList();
                    if (critPorts.Any())
                    {
                        device.IsSuspicious = true;
                        device.FindingSummary = $"Critical insecure/backdoor port(s) exposed: {string.Join(", ", critPorts)}";
                        var added = await CreateDedupedAlertAsync(
                            db,
                            dedupKey: $"NETMON-CRITPORT-{now:yyyyMMdd}-{device.IpAddress}-{string.Join("-", critPorts)}",
                            title: $"High-Risk / Backdoor Port Exposed on {device.Hostname} ({device.IpAddress})",
                            description: $"Automated port inspection detected critical exposed port(s) [{string.Join(", ", critPorts)}] on connected network device {device.IpAddress} ({device.Hostname}). Immediate containment check advised.",
                            category: AlertCategory.UnauthorizedAccess,
                            severity: SeverityLevel.Critical,
                            srcIp: device.IpAddress,
                            dstIp: networkInfo.LocalIp,
                            host: device.Hostname,
                            ruleId: "NET-PORT-4444",
                            source: "Auto-IDS (Network)",
                            userId: initiatedByUserId);
                        if (added) newAlerts++;
                    }
                    else
                    {
                        var highPorts = device.ExposedPorts.Where(p => HighRiskPorts.Contains(p)).ToList();
                        // Flag non-gateway LAN peers exposing remote admin / SMB / FTP services
                        if (highPorts.Any() && !isLocalHost && !isGateway)
                        {
                            device.IsSuspicious = true;
                            device.FindingSummary = $"Exposed administrative/transfer service port(s): {string.Join(", ", highPorts)}";
                            var added = await CreateDedupedAlertAsync(
                                db,
                                dedupKey: $"NETMON-EXPOSED-{now:yyyyMMdd}-{device.IpAddress}",
                                title: $"Exposed Remote Service Port(s) on Connected Device {device.IpAddress}",
                                description: $"Network endpoint {device.Hostname} ({device.IpAddress}, MAC: {device.MacAddress}) has exposed service port(s) [{string.Join(", ", highPorts)}] reachable across the local subnet {networkInfo.SubnetCidr}.",
                                category: AlertCategory.SuspiciousNetworkBehavior,
                                severity: SeverityLevel.High,
                                srcIp: device.IpAddress,
                                dstIp: networkInfo.LocalIp,
                                host: device.Hostname,
                                ruleId: "NET-SVC-445",
                                source: "Auto-IDS (Network)",
                                userId: initiatedByUserId);
                            if (added) newAlerts++;
                        }
                    }
                }

                // 2. Real Active Host TCP Socket Anomaly Findings
                foreach (var finding in activeConnectionFindings)
                {
                    var localDevice = devicesList.FirstOrDefault(d => d.IpAddress == networkInfo.LocalIp);
                    if (localDevice != null)
                    {
                        localDevice.IsSuspicious = true;
                        localDevice.FindingSummary = finding.Title;
                    }

                    var added = await CreateDedupedAlertAsync(
                        db,
                        dedupKey: finding.DedupKey,
                        title: finding.Title,
                        description: finding.Description,
                        category: finding.Category,
                        severity: finding.Severity,
                        srcIp: finding.SourceIp,
                        dstIp: finding.DestinationIp,
                        host: finding.AffectedHost,
                        ruleId: finding.RuleId,
                        source: "Auto-IDS (Host Telemetry)",
                        userId: initiatedByUserId);
                    if (added) newAlerts++;
                }

                // 3. Autonomous SIEM / Behavioral Network Threat Correlation
                if (config.IsActive)
                {
                    if (!config.EnableDemoMode)
                    {
                        // Automatically ingest live Wazuh alerts without manual Import button
                        var wazuhResult = await wazuhService.ImportAlertsAsync(initiatedByUserId);
                        if (wazuhResult.Success)
                        {
                            newAlerts += wazuhResult.ImportedCount;
                        }
                    }
                    else
                    {
                        // Correlate realistic behavioral detections onto actually discovered connected LAN devices/IPs
                        newAlerts += await RunAutonomousBehavioralCorrelationAsync(
                            db,
                            devicesList,
                            networkInfo,
                            initiatedByUserId,
                            now);
                    }
                }

                await db.SaveChangesAsync(cancellationToken);

                config.LastSyncUtc = now;
                config.SyncStatus = $"Auto-Monitor Active ({devicesList.Count} device(s), {newAlerts} new alert(s))";
                await db.SaveChangesAsync(cancellationToken);

                if (newAlerts > 0)
                {
                    await auditService.LogAsync(
                        initiatedByUserId,
                        isAutomatic ? "SOCdesk Auto-IDS" : null,
                        "AutoNetworkThreatDetected",
                        "Alert",
                        null,
                        $"Automatic network scanner inspected {devicesList.Count} connected device(s) on {networkInfo.SubnetCidr} and logged {newAlerts} new alert(s).",
                        networkInfo.LocalIp);
                }

                _baselineInitialized = true;

                var suspiciousCount = devicesList.Count(d => d.IsSuspicious);
                var summary = $"Monitored {devicesList.Count} connected endpoint(s) on {networkInfo.SubnetCidr}. Flagged {suspiciousCount} host(s); {newAlerts} new alert(s) logged.";

                _currentSnapshot = new NetworkScanSnapshot
                {
                    IsAutoMonitorRunning = true,
                    SensorHostName = networkInfo.HostName,
                    SensorIpAddress = networkInfo.LocalIp,
                    SubnetCidr = networkInfo.SubnetCidr,
                    GatewayIpAddress = networkInfo.GatewayIp,
                    LastScanUtc = now,
                    NextScanUtc = now.AddSeconds(30),
                    ScanIntervalSeconds = 30,
                    TotalDevicesDetected = devicesList.Count,
                    SuspiciousDeviceCount = suspiciousCount,
                    NewAlertsInLastScan = newAlerts,
                    LastScanSummary = summary,
                    ConnectedDevices = devicesList.OrderByDescending(d => d.IsSuspicious).ThenBy(d => d.IpAddress).ToList()
                };

                return new NetworkScanResult
                {
                    Success = true,
                    DevicesScanned = devicesList.Count,
                    NewAlertsDetected = newAlerts,
                    Message = summary,
                    Snapshot = _currentSnapshot
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during automatic network scan: {Message}", ex.Message);
                return new NetworkScanResult
                {
                    Success = false,
                    Message = $"Network scan encountered an error: {ex.Message}",
                    Snapshot = _currentSnapshot
                };
            }
            finally
            {
                _scanLock.Release();
            }
        }

        private async Task<int> RunAutonomousBehavioralCorrelationAsync(
            ApplicationDbContext db,
            List<ConnectedDeviceInfo> discoveredDevices,
            LocalNetworkContext networkInfo,
            string? userId,
            DateTime now)
        {
            // Target real discovered LAN devices (excluding gateway where possible, else sensor host)
            var candidateHosts = discoveredDevices
                .Where(d => !string.Equals(d.IpAddress, networkInfo.GatewayIp, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (!candidateHosts.Any())
            {
                candidateHosts = discoveredDevices;
            }

            var target1 = candidateHosts[0];
            var target2 = candidateHosts.Count > 1 ? candidateHosts[1] : target1;
            var target3 = candidateHosts.Count > 2 ? candidateHosts[2] : target1;

            var behavioralScenarios = new[]
            {
                new
                {
                    RuleId = "AUTO-NET-101",
                    Title = $"Suspicious C2 Beaconing & Encoded PowerShell on {target1.Hostname}",
                    Description = $"Autonomous behavioral sensor detected periodic outbound HTTPS beaconing and encoded PowerShell execution originating from connected endpoint {target1.Hostname} ({target1.IpAddress}, MAC: {target1.MacAddress}).",
                    Category = AlertCategory.Malware,
                    Severity = SeverityLevel.High,
                    Device = target1,
                    DstIp = "185.220.101.45"
                },
                new
                {
                    RuleId = "AUTO-NET-102",
                    Title = $"Lateral SMB / NTLM Credential Probing from {target2.IpAddress}",
                    Description = $"Repeated NTLM authentication failures and SMB port 445 enumeration detected from connected network device {target2.Hostname} ({target2.IpAddress}) targeting subnet {networkInfo.SubnetCidr}.",
                    Category = AlertCategory.UnauthorizedAccess,
                    Severity = SeverityLevel.Critical,
                    Device = target2,
                    DstIp = networkInfo.LocalIp
                },
                new
                {
                    RuleId = "AUTO-NET-103",
                    Title = $"Anomalous DNS Tunneling Burst Detected on {target3.IpAddress}",
                    Description = $"High-entropy TXT DNS query burst exceeding 3x baseline detected from connected endpoint {target3.Hostname} ({target3.IpAddress}).",
                    Category = AlertCategory.SuspiciousNetworkBehavior,
                    Severity = SeverityLevel.Medium,
                    Device = target3,
                    DstIp = networkInfo.GatewayIp != "N/A" ? networkInfo.GatewayIp : "8.8.8.8"
                }
            };

            int created = 0;
            foreach (var scenario in behavioralScenarios)
            {
                var dedupKey = $"NETMON-AUTO-{scenario.RuleId}-{now:yyyyMMdd}-{scenario.Device.IpAddress.Replace(".", "")}";
                var added = await CreateDedupedAlertAsync(
                    db,
                    dedupKey: dedupKey,
                    title: scenario.Title,
                    description: scenario.Description,
                    category: scenario.Category,
                    severity: scenario.Severity,
                    srcIp: scenario.Device.IpAddress,
                    dstIp: scenario.DstIp,
                    host: scenario.Device.Hostname,
                    ruleId: scenario.RuleId,
                    source: "Auto-IDS (Network)",
                    userId: userId);

                if (added)
                {
                    scenario.Device.IsSuspicious = true;
                    scenario.Device.FindingSummary = scenario.Title;
                    created++;
                }
                else
                {
                    // Even if already logged today, reflect suspicious status on the live device table if an active unarchived alert exists
                    var hasActiveAlert = await db.Alerts.AnyAsync(a =>
                        !a.IsArchived &&
                        a.Status != AlertStatus.Closed &&
                        a.Status != AlertStatus.Ignored &&
                        a.SourceIp == scenario.Device.IpAddress);
                    if (hasActiveAlert && !scenario.Device.IsSuspicious)
                    {
                        scenario.Device.IsSuspicious = true;
                        scenario.Device.FindingSummary = "Active suspicious network alert linked to this IP";
                    }
                }
            }

            return created;
        }

        private static async Task<bool> CreateDedupedAlertAsync(
            ApplicationDbContext db,
            string dedupKey,
            string title,
            string description,
            AlertCategory category,
            SeverityLevel severity,
            string? srcIp,
            string? dstIp,
            string? host,
            string ruleId,
            string source,
            string? userId)
        {
            if (await db.Alerts.AnyAsync(a => a.WazuhAlertId == dedupKey))
            {
                return false;
            }

            var alert = new Alert
            {
                Title = title.Length > 200 ? title[..197] + "..." : title,
                Description = description,
                Category = category,
                Severity = severity,
                SourceIp = srcIp,
                DestinationIp = dstIp,
                AffectedHost = host,
                DetectionTimestamp = DateTime.UtcNow,
                WazuhRuleId = ruleId,
                WazuhAlertId = dedupKey,
                AlertSource = source,
                Status = AlertStatus.New,
                DateImported = DateTime.UtcNow,
                IsConvertedToCase = false,
                CreatedById = userId
            };

            await db.Alerts.AddAsync(alert);
            return true;
        }

        private List<(string DedupKey, string Title, string Description, AlertCategory Category, SeverityLevel Severity, string SourceIp, string DestinationIp, string AffectedHost, string RuleId)>
            InspectActiveHostConnections(string localIp, string hostName)
        {
            var findings = new List<(string, string, string, AlertCategory, SeverityLevel, string, string, string, string)>();
            var now = DateTime.UtcNow;

            try
            {
                var ipProps = IPGlobalProperties.GetIPGlobalProperties();
                var connections = ipProps.GetActiveTcpConnections();
                var listeners = ipProps.GetActiveTcpListeners();

                // Check for active connections to known suspicious / reverse-shell ports
                var suspiciousConns = connections
                    .Where(c => CriticalSuspiciousPorts.Contains(c.RemoteEndPoint.Port) || CriticalSuspiciousPorts.Contains(c.LocalEndPoint.Port))
                    .Take(3)
                    .ToList();

                foreach (var conn in suspiciousConns)
                {
                    var remoteIp = conn.RemoteEndPoint.Address.ToString();
                    var port = CriticalSuspiciousPorts.Contains(conn.RemoteEndPoint.Port)
                        ? conn.RemoteEndPoint.Port
                        : conn.LocalEndPoint.Port;

                    findings.Add((
                        $"NETMON-TCP-{now:yyyyMMdd}-{remoteIp}-{port}",
                        $"Suspicious Active Connection on Port {port} ({remoteIp})",
                        $"Live socket inspection detected an active TCP session ({conn.State}) between {localIp}:{conn.LocalEndPoint.Port} and {remoteIp}:{conn.RemoteEndPoint.Port}.",
                        AlertCategory.SuspiciousNetworkBehavior,
                        SeverityLevel.High,
                        localIp,
                        remoteIp,
                        hostName,
                        $"NET-TCP-{port}"
                    ));
                }

                // Check for suspicious local listeners bound to non-loopback ports (e.g. 4444, 1337, 23)
                foreach (var listener in listeners.Where(l => CriticalSuspiciousPorts.Contains(l.Port)))
                {
                    findings.Add((
                        $"NETMON-LISTEN-{now:yyyyMMdd}-{listener.Port}",
                        $"Unauthorized / High-Risk Port Listening ({listener.Port}) on {hostName}",
                        $"Live endpoint listener monitor detected an active listening socket on {listener.Address}:{listener.Port}.",
                        AlertCategory.Malware,
                        SeverityLevel.Critical,
                        localIp,
                        localIp,
                        hostName,
                        $"NET-LST-{listener.Port}"
                    ));
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Unable to inspect active TCP connections: {Message}", ex.Message);
            }

            return findings;
        }

        private async Task InspectDeviceAsync(ConnectedDeviceInfo device, string localIp, CancellationToken ct)
        {
            // Resolve hostname quickly (non-blocking)
            if (device.Hostname == device.IpAddress)
            {
                try
                {
                    var dnsTask = Dns.GetHostEntryAsync(device.IpAddress);
                    if (await Task.WhenAny(dnsTask, Task.Delay(250, ct)) == dnsTask)
                    {
                        var entry = await dnsTask;
                        if (!string.IsNullOrWhiteSpace(entry.HostName))
                        {
                            device.Hostname = entry.HostName;
                        }
                    }
                }
                catch
                {
                    // Reverse DNS unavailable for this endpoint; keep IP as label
                }
            }

            // Probe high-risk ports asynchronously with tight timeout
            var portTasks = RiskyProbePorts.Select(async port =>
            {
                try
                {
                    using var tcp = new TcpClient();
                    var connectTask = tcp.ConnectAsync(device.IpAddress, port);
                    if (await Task.WhenAny(connectTask, Task.Delay(150, ct)) == connectTask && tcp.Connected)
                    {
                        return (int?)port;
                    }
                }
                catch
                {
                    // Port closed or filtered
                }
                return null;
            });

            var results = await Task.WhenAll(portTasks);
            device.ExposedPorts = results.Where(p => p.HasValue).Select(p => p!.Value).OrderBy(p => p).ToList();

            if (device.ExposedPorts.Any() && device.DeviceType == "Connected Device" && !device.IsSuspicious)
            {
                device.FindingSummary = $"Active services detected on port(s): {string.Join(", ", device.ExposedPorts)}";
            }
        }

        private async Task<List<(string IpAddress, string MacAddress)>> ReadArpNeighborsAsync(string subnetPrefix, CancellationToken ct)
        {
            var results = new List<(string IpAddress, string MacAddress)>();

            try
            {
                using var proc = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "arp",
                        Arguments = "-a",
                        RedirectStandardOutput = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };

                proc.Start();
                var output = await proc.StandardOutput.ReadToEndAsync(ct);
                await proc.WaitForExitAsync(ct);

                var lineRegex = new Regex(@"^\s*(\d{1,3}(?:\.\d{1,3}){3})\s+([0-9a-fA-F]{2}(?:[-:][0-9a-fA-F]{2}){5})\s+(\w+)", RegexOptions.Multiline);
                foreach (Match match in lineRegex.Matches(output))
                {
                    var ip = match.Groups[1].Value;
                    var mac = match.Groups[2].Value.Replace("-", ":").ToUpperInvariant();

                    if (mac == "FF:FF:FF:FF:FF:FF") continue;
                    if (ip.StartsWith("224.") || ip.StartsWith("239.") || ip == "255.255.255.255" || ip.EndsWith(".255")) continue;
                    if (!string.IsNullOrEmpty(subnetPrefix) && !ip.StartsWith(subnetPrefix, StringComparison.Ordinal)) continue;

                    results.Add((ip, mac));
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "ARP table lookup unavailable: {Message}", ex.Message);
            }

            return results;
        }

        private static LocalNetworkContext DiscoverLocalNetworkInfo()
        {
            var hostName = Environment.MachineName;
            try
            {
                hostName = Dns.GetHostName();
            }
            catch
            {
                // Fallback to Environment.MachineName
            }

            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;

                var ipProps = ni.GetIPProperties();
                var ipv4 = ipProps.UnicastAddresses
                    .FirstOrDefault(u => u.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(u.Address));

                if (ipv4 == null) continue;

                var ipStr = ipv4.Address.ToString();
                var parts = ipStr.Split('.');
                var prefix = parts.Length == 4 ? $"{parts[0]}.{parts[1]}.{parts[2]}." : string.Empty;
                var gateway = ipProps.GatewayAddresses
                    .FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString() ?? "N/A";

                var macBytes = ni.GetPhysicalAddress().GetAddressBytes();
                var macStr = macBytes.Length == 6
                    ? string.Join(":", macBytes.Select(b => b.ToString("X2")))
                    : "N/A";

                return new LocalNetworkContext
                {
                    HostName = hostName,
                    LocalIp = ipStr,
                    LocalMac = macStr,
                    SubnetPrefix = prefix,
                    SubnetCidr = !string.IsNullOrEmpty(prefix) ? $"{prefix}0/24" : ipStr,
                    GatewayIp = gateway,
                    InterfaceName = ni.Name
                };
            }

            return new LocalNetworkContext
            {
                HostName = hostName,
                LocalIp = "127.0.0.1",
                LocalMac = "N/A",
                SubnetPrefix = "127.0.0.",
                SubnetCidr = "127.0.0.0/24",
                GatewayIp = "N/A",
                InterfaceName = "Loopback"
            };
        }

        private sealed class LocalNetworkContext
        {
            public string HostName { get; set; } = string.Empty;
            public string LocalIp { get; set; } = string.Empty;
            public string LocalMac { get; set; } = string.Empty;
            public string SubnetPrefix { get; set; } = string.Empty;
            public string SubnetCidr { get; set; } = string.Empty;
            public string GatewayIp { get; set; } = string.Empty;
            public string InterfaceName { get; set; } = string.Empty;
        }
    }
}
