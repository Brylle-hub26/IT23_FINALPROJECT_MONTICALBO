using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Models;
using IT23_FINALPROJECT_MONTICALBO.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace IT23_FINALPROJECT_MONTICALBO.Data
{
    public static class DbInitializer
    {
        public static async Task SeedAsync(IServiceProvider serviceProvider)
        {
            using var scope = serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<ApplicationDbContext>>();

            try
            {
                // Ensure Database and all 14 tables created with all relationships
                await context.Database.EnsureCreatedAsync();

                // 1. Seed Roles
                string[] roleNames = { "System Administrator", "Administrator", "SOC Analyst", "IT Security Officer" };
                foreach (var roleName in roleNames)
                {
                    if (!await roleManager.RoleExistsAsync(roleName))
                    {
                        await roleManager.CreateAsync(new IdentityRole(roleName));
                    }
                }

                // 2. Seed Users
                var usersToSeed = new[]
                {
                    new
                    {
                        Email = "admin@socdesk.local",
                        FullName = "System Administrator",
                        RoleTitle = "Senior Systems Administrator",
                        Department = "IT Infrastructure",
                        Role = "System Administrator"
                    },
                    new
                    {
                        Email = "soclead@socdesk.local",
                        FullName = "Marcus Vance",
                        RoleTitle = "Lead Security Operations Specialist",
                        Department = "SOC Operations",
                        Role = "Administrator"
                    },
                    new
                    {
                        Email = "analyst@socdesk.local",
                        FullName = "Elena Rostova",
                        RoleTitle = "Tier 2 SOC Incident Analyst",
                        Department = "SOC Operations",
                        Role = "SOC Analyst"
                    },
                    new
                    {
                        Email = "analyst2@socdesk.local",
                        FullName = "David Chen",
                        RoleTitle = "Tier 1 SOC Security Analyst",
                        Department = "SOC Operations",
                        Role = "SOC Analyst"
                    },
                    new
                    {
                        Email = "officer@socdesk.local",
                        FullName = "Sarah Sterling",
                        RoleTitle = "IT Security Officer",
                        Department = "Information Security & Compliance",
                        Role = "IT Security Officer"
                    }
                };

                const string defaultPassword = "Password123!";

                foreach (var item in usersToSeed)
                {
                    var existingUser = await userManager.FindByEmailAsync(item.Email);
                    if (existingUser == null)
                    {
                        var user = new ApplicationUser
                        {
                            UserName = item.Email,
                            Email = item.Email,
                            EmailConfirmed = true,
                            FullName = item.FullName,
                            RoleTitle = item.RoleTitle,
                            Department = item.Department,
                            IsActive = true,
                            CreatedAtUtc = DateTime.UtcNow.AddDays(-30),
                            LastLoginAtUtc = DateTime.UtcNow.AddHours(-2)
                        };

                        var result = await userManager.CreateAsync(user, defaultPassword);
                        if (result.Succeeded)
                        {
                            await userManager.AddToRoleAsync(user, item.Role);
                        }
                    }
                }

                // 3. Seed SLA Settings
                if (!await context.SlaSettings.AnyAsync())
                {
                    var adminUser = await userManager.FindByEmailAsync("admin@socdesk.local");
                    var adminId = adminUser?.Id;

                    var slaConfigs = new List<SlaSetting>
                    {
                        new() { Severity = SeverityLevel.Critical, ResponseTimeHours = 1.0, Description = "Critical severity incident response limit: 1 hour", IsActive = true, UpdatedAtUtc = DateTime.UtcNow, UpdatedById = adminId },
                        new() { Severity = SeverityLevel.High, ResponseTimeHours = 4.0, Description = "High severity incident response limit: 4 hours", IsActive = true, UpdatedAtUtc = DateTime.UtcNow, UpdatedById = adminId },
                        new() { Severity = SeverityLevel.Medium, ResponseTimeHours = 8.0, Description = "Medium severity incident response limit: 8 hours", IsActive = true, UpdatedAtUtc = DateTime.UtcNow, UpdatedById = adminId },
                        new() { Severity = SeverityLevel.Low, ResponseTimeHours = 24.0, Description = "Low severity incident response limit: 24 hours", IsActive = true, UpdatedAtUtc = DateTime.UtcNow, UpdatedById = adminId }
                    };

                    await context.SlaSettings.AddRangeAsync(slaConfigs);
                    await context.SaveChangesAsync();
                }

                // 4. Seed Wazuh Configuration
                if (!await context.WazuhConfigurations.AnyAsync())
                {
                    var wazuhConfig = new WazuhConfiguration
                    {
                        ServerUrl = "https://wazuh.socdesk.internal:55000",
                        ApiPort = 55000,
                        Username = "socdesk_api_svc",
                        EncryptedPassword = "ProtectedKeyDemoModeActive",
                        IsActive = true,
                        EnableDemoMode = true,
                        SyncStatus = "Online (Demo Mode Active)",
                        LastSyncUtc = DateTime.UtcNow.AddMinutes(-15)
                    };
                    await context.WazuhConfigurations.AddAsync(wazuhConfig);
                    await context.SaveChangesAsync();
                }

                // 5. Seed Initial Alerts and Cases if empty
                if (!await context.Alerts.AnyAsync())
                {
                    var socLead = await userManager.FindByEmailAsync("soclead@socdesk.local");
                    var analyst1 = await userManager.FindByEmailAsync("analyst@socdesk.local");
                    var analyst2 = await userManager.FindByEmailAsync("analyst2@socdesk.local");

                    var alert1 = new Alert
                    {
                        Title = "Suspicious Mimikatz Credential Dumping Detected",
                        Description = "LSASS process memory access detected by LSASS dump utility on Domain Controller DC01.",
                        Category = AlertCategory.Malware,
                        Severity = SeverityLevel.Critical,
                        SourceIp = "192.168.10.45",
                        DestinationIp = "192.168.1.10",
                        AffectedHost = "DC01.corp.internal",
                        DetectionTimestamp = DateTime.UtcNow.AddHours(-18),
                        WazuhRuleId = "100201",
                        WazuhAlertId = "WAZUH-ALERT-2026-9041",
                        AlertSource = "Wazuh",
                        Status = AlertStatus.Escalated,
                        DateImported = DateTime.UtcNow.AddHours(-18),
                        IsConvertedToCase = true
                    };

                    var alert2 = new Alert
                    {
                        Title = "High Volume SSH Brute Force Authentication Failure",
                        Description = "More than 250 failed SSH authentication attempts within 60 seconds from external IP 198.51.100.78.",
                        Category = AlertCategory.UnauthorizedAccess,
                        Severity = SeverityLevel.High,
                        SourceIp = "198.51.100.78",
                        DestinationIp = "10.0.0.15",
                        AffectedHost = "bastion-prod.corp.internal",
                        DetectionTimestamp = DateTime.UtcNow.AddHours(-6),
                        WazuhRuleId = "5710",
                        WazuhAlertId = "WAZUH-ALERT-2026-8812",
                        AlertSource = "Wazuh",
                        Status = AlertStatus.Escalated,
                        DateImported = DateTime.UtcNow.AddHours(-6),
                        IsConvertedToCase = true
                    };

                    var alert3 = new Alert
                    {
                        Title = "Executive Phishing Email with Macro Payload",
                        Description = "Inbound email flagged with weaponized Excel spreadsheet targeting CFO mailbox.",
                        Category = AlertCategory.Phishing,
                        Severity = SeverityLevel.High,
                        SourceIp = "203.0.113.44",
                        DestinationIp = "10.0.2.22",
                        AffectedHost = "mailgw01.corp.internal",
                        DetectionTimestamp = DateTime.UtcNow.AddHours(-3),
                        WazuhRuleId = "87012",
                        WazuhAlertId = "WAZUH-ALERT-2026-9210",
                        AlertSource = "Wazuh",
                        Status = AlertStatus.Escalated,
                        DateImported = DateTime.UtcNow.AddHours(-3),
                        IsConvertedToCase = true
                    };

                    var alert4 = new Alert
                    {
                        Title = "Unusual Outbound Data Exfiltration to Unknown IP",
                        Description = "Over 4.2 GB of egress data transferred over port 443 to unclassified cloud VPS.",
                        Category = AlertCategory.SuspiciousNetworkBehavior,
                        Severity = SeverityLevel.Medium,
                        SourceIp = "192.168.10.114",
                        DestinationIp = "45.33.32.156",
                        AffectedHost = "WS-ENG-41.corp.internal",
                        DetectionTimestamp = DateTime.UtcNow.AddHours(-2),
                        WazuhRuleId = "60210",
                        WazuhAlertId = "WAZUH-ALERT-2026-9304",
                        AlertSource = "Wazuh",
                        Status = AlertStatus.New,
                        DateImported = DateTime.UtcNow.AddHours(-2),
                        IsConvertedToCase = false
                    };

                    var alert5 = new Alert
                    {
                        Title = "Multiple Failed Kerberos Pre-Authentication Requests",
                        Description = "Potential Kerberoasting or password spray behavior targeting 34 service accounts.",
                        Category = AlertCategory.UnauthorizedAccess,
                        Severity = SeverityLevel.Low,
                        SourceIp = "192.168.10.88",
                        DestinationIp = "192.168.1.10",
                        AffectedHost = "DC01.corp.internal",
                        DetectionTimestamp = DateTime.UtcNow.AddHours(-1),
                        WazuhRuleId = "60105",
                        WazuhAlertId = "WAZUH-ALERT-2026-9450",
                        AlertSource = "Wazuh",
                        Status = AlertStatus.New,
                        DateImported = DateTime.UtcNow.AddHours(-1),
                        IsConvertedToCase = false
                    };

                    await context.Alerts.AddRangeAsync(alert1, alert2, alert3, alert4, alert5);
                    await context.SaveChangesAsync();

                    // Seed Cases for Alert 1, Alert 2, Alert 3
                    if (socLead != null && analyst1 != null)
                    {
                        // Case 1: Critical InProgress
                        var case1 = new Case
                        {
                            CaseNumber = "SOC-2026-0001",
                            RelatedAlertId = alert1.AlertId,
                            Title = "Active LSASS Memory Access on DC01",
                            Description = "Investigation of suspicious Mimikatz process dumping hashes from LSASS memory on Domain Controller 01.",
                            Category = AlertCategory.Malware,
                            Severity = SeverityLevel.Critical,
                            AssignedAnalystId = analyst1.Id,
                            CreatedById = socLead.Id,
                            DateCreated = DateTime.UtcNow.AddHours(-5),
                            DateAssigned = DateTime.UtcNow.AddHours(-4).AddMinutes(-50),
                            SlaDeadlineUtc = DateTime.UtcNow.AddHours(-4), // Critical (1 hr) - breached
                            CurrentPhase = IncidentPhaseType.Containment,
                            Status = CaseStatus.InProgress
                        };

                        // Case 2: High Closed
                        var case2 = new Case
                        {
                            CaseNumber = "SOC-2026-0002",
                            RelatedAlertId = alert2.AlertId,
                            Title = "SSH Brute Force Attack from External IP",
                            Description = "External attacker attempted dictionary attack on edge bastion host. Block rule deployed on perimeter firewall.",
                            Category = AlertCategory.UnauthorizedAccess,
                            Severity = SeverityLevel.High,
                            AssignedAnalystId = analyst2?.Id ?? analyst1.Id,
                            CreatedById = socLead.Id,
                            DateCreated = DateTime.UtcNow.AddHours(-16),
                            DateAssigned = DateTime.UtcNow.AddHours(-15),
                            SlaDeadlineUtc = DateTime.UtcNow.AddHours(-12),
                            CurrentPhase = IncidentPhaseType.Closure,
                            Status = CaseStatus.Closed,
                            DateClosed = DateTime.UtcNow.AddHours(-11),
                            IsArchived = true,
                            DateArchived = DateTime.UtcNow.AddHours(-10),
                            ClosureRequested = true,
                            ClosureRequestedNotes = "Firewall drop rule applied, logs verified, no breached sessions detected.",
                            ClosureApprovedById = socLead.Id
                        };

                        // Case 3: High Open / Triage
                        var case3 = new Case
                        {
                            CaseNumber = "SOC-2026-0003",
                            RelatedAlertId = alert3.AlertId,
                            Title = "CFO Phishing Attempt with Weaponized Spreadsheet",
                            Description = "Targeted spear-phishing attack against executive mailbox containing VBA macro dropper.",
                            Category = AlertCategory.Phishing,
                            Severity = SeverityLevel.High,
                            AssignedAnalystId = analyst1.Id,
                            CreatedById = socLead.Id,
                            DateCreated = DateTime.UtcNow.AddHours(-2),
                            DateAssigned = DateTime.UtcNow.AddHours(-1).AddMinutes(-30),
                            SlaDeadlineUtc = DateTime.UtcNow.AddHours(2), // 4h SLA from created
                            CurrentPhase = IncidentPhaseType.Triage,
                            Status = CaseStatus.InProgress
                        };

                        await context.Cases.AddRangeAsync(case1, case2, case3);
                        await context.SaveChangesAsync();

                        // Link back alert to case
                        alert1.CaseId = case1.CaseId;
                        alert2.CaseId = case2.CaseId;
                        alert3.CaseId = case3.CaseId;
                        await context.SaveChangesAsync();

                        // Seed Incident Phases for Case 1
                        var phasesCase1 = new List<IncidentPhase>
                        {
                            new() { CaseId = case1.CaseId, PhaseName = IncidentPhaseType.Triage, PhaseOrder = 1, Status = PhaseStatus.Completed, AssignedUserId = analyst1.Id, StartDateUtc = DateTime.UtcNow.AddHours(-4).AddMinutes(-45), CompletionDateUtc = DateTime.UtcNow.AddHours(-4), Notes = "Confirmed LSASS handle opening by unsigned binary located in C:\\Temp." },
                            new() { CaseId = case1.CaseId, PhaseName = IncidentPhaseType.Containment, PhaseOrder = 2, Status = PhaseStatus.InProgress, AssignedUserId = analyst1.Id, StartDateUtc = DateTime.UtcNow.AddHours(-4), Notes = "Network isolation rule pushed to DC01 perimeter interface; investigated active sessions." },
                            new() { CaseId = case1.CaseId, PhaseName = IncidentPhaseType.Eradication, PhaseOrder = 3, Status = PhaseStatus.Pending },
                            new() { CaseId = case1.CaseId, PhaseName = IncidentPhaseType.Recovery, PhaseOrder = 4, Status = PhaseStatus.Pending },
                            new() { CaseId = case1.CaseId, PhaseName = IncidentPhaseType.Closure, PhaseOrder = 5, Status = PhaseStatus.Pending }
                        };

                        // Seed Incident Phases for Case 2 (All completed)
                        var phasesCase2 = new List<IncidentPhase>
                        {
                            new() { CaseId = case2.CaseId, PhaseName = IncidentPhaseType.Triage, PhaseOrder = 1, Status = PhaseStatus.Completed, AssignedUserId = analyst2?.Id ?? analyst1.Id, StartDateUtc = DateTime.UtcNow.AddHours(-15), CompletionDateUtc = DateTime.UtcNow.AddHours(-14).AddMinutes(-30), Notes = "Confirmed repeated SSH failures; no successful logins detected." },
                            new() { CaseId = case2.CaseId, PhaseName = IncidentPhaseType.Containment, PhaseOrder = 2, Status = PhaseStatus.Completed, AssignedUserId = analyst2?.Id ?? analyst1.Id, StartDateUtc = DateTime.UtcNow.AddHours(-14).AddMinutes(-30), CompletionDateUtc = DateTime.UtcNow.AddHours(-13), Notes = "Added 198.51.100.78 to Palo Alto IP blocklist." },
                            new() { CaseId = case2.CaseId, PhaseName = IncidentPhaseType.Eradication, PhaseOrder = 3, Status = PhaseStatus.Completed, AssignedUserId = analyst2?.Id ?? analyst1.Id, StartDateUtc = DateTime.UtcNow.AddHours(-13), CompletionDateUtc = DateTime.UtcNow.AddHours(-12), Notes = "Hardened SSH configuration; disabled password auth completely." },
                            new() { CaseId = case2.CaseId, PhaseName = IncidentPhaseType.Recovery, PhaseOrder = 4, Status = PhaseStatus.Completed, AssignedUserId = analyst2?.Id ?? analyst1.Id, StartDateUtc = DateTime.UtcNow.AddHours(-12), CompletionDateUtc = DateTime.UtcNow.AddHours(-11).AddMinutes(-30), Notes = "Service restarted with key-only auth; monitoring clean for 1 hour." },
                            new() { CaseId = case2.CaseId, PhaseName = IncidentPhaseType.Closure, PhaseOrder = 5, Status = PhaseStatus.Completed, AssignedUserId = socLead.Id, StartDateUtc = DateTime.UtcNow.AddHours(-11).AddMinutes(-30), CompletionDateUtc = DateTime.UtcNow.AddHours(-11), Notes = "SOC Lead closure approved." }
                        };

                        // Seed Incident Phases for Case 3
                        var phasesCase3 = new List<IncidentPhase>
                        {
                            new() { CaseId = case3.CaseId, PhaseName = IncidentPhaseType.Triage, PhaseOrder = 1, Status = PhaseStatus.InProgress, AssignedUserId = analyst1.Id, StartDateUtc = DateTime.UtcNow.AddHours(-1).AddMinutes(-20), Notes = "Analyzing malicious VBA macros and sender SMTP headers." },
                            new() { CaseId = case3.CaseId, PhaseName = IncidentPhaseType.Containment, PhaseOrder = 2, Status = PhaseStatus.Pending },
                            new() { CaseId = case3.CaseId, PhaseName = IncidentPhaseType.Eradication, PhaseOrder = 3, Status = PhaseStatus.Pending },
                            new() { CaseId = case3.CaseId, PhaseName = IncidentPhaseType.Recovery, PhaseOrder = 4, Status = PhaseStatus.Pending },
                            new() { CaseId = case3.CaseId, PhaseName = IncidentPhaseType.Closure, PhaseOrder = 5, Status = PhaseStatus.Pending }
                        };

                        await context.IncidentPhases.AddRangeAsync(phasesCase1);
                        await context.IncidentPhases.AddRangeAsync(phasesCase2);
                        await context.IncidentPhases.AddRangeAsync(phasesCase3);

                        // Seed Investigation Notes
                        var note1 = new InvestigationNote
                        {
                            CaseId = case1.CaseId,
                            AuthorId = analyst1.Id,
                            Phase = IncidentPhaseType.Triage,
                            Content = "Checked Sysmon Event ID 10 (ProcessAccess). Target Image: C:\\Windows\\System32\\lsass.exe. Source Image: C:\\Temp\\procdump64.exe. Hashes forwarded to sandbox analysis.",
                            CreatedAtUtc = DateTime.UtcNow.AddHours(-4).AddMinutes(-20)
                        };

                        var note2 = new InvestigationNote
                        {
                            CaseId = case1.CaseId,
                            AuthorId = analyst1.Id,
                            Phase = IncidentPhaseType.Containment,
                            Content = "Host isolation requested via EDR agent. Remote shell established for forensics collection.",
                            CreatedAtUtc = DateTime.UtcNow.AddHours(-3).AddMinutes(-40)
                        };

                        await context.InvestigationNotes.AddRangeAsync(note1, note2);

                        // Seed Response History
                        var history1 = new ResponseHistory
                        {
                            CaseId = case1.CaseId,
                            UserId = socLead.Id,
                            ActivityType = "CaseCreated",
                            Description = "Case converted from Alert WAZUH-ALERT-2026-9041 and created by Marcus Vance.",
                            TimestampUtc = DateTime.UtcNow.AddHours(-5)
                        };

                        var history2 = new ResponseHistory
                        {
                            CaseId = case1.CaseId,
                            UserId = socLead.Id,
                            ActivityType = "CaseAssigned",
                            Description = "Case assigned to SOC Analyst Elena Rostova.",
                            NewValue = analyst1.FullName,
                            TimestampUtc = DateTime.UtcNow.AddHours(-4).AddMinutes(-50)
                        };

                        var history3 = new ResponseHistory
                        {
                            CaseId = case1.CaseId,
                            UserId = analyst1.Id,
                            ActivityType = "PhaseAdvanced",
                            Description = "Phase 'Triage' marked as Completed. Transitioned to 'Containment'.",
                            PreviousValue = "Triage",
                            NewValue = "Containment",
                            TimestampUtc = DateTime.UtcNow.AddHours(-4)
                        };

                        await context.ResponseHistories.AddRangeAsync(history1, history2, history3);

                        // Seed Case Assignments
                        await context.CaseAssignments.AddAsync(new CaseAssignment
                        {
                            CaseId = case1.CaseId,
                            AssignedToUserId = analyst1.Id,
                            AssignedByUserId = socLead.Id,
                            AssignedAtUtc = DateTime.UtcNow.AddHours(-4).AddMinutes(-50),
                            Notes = "High priority investigation on primary domain controller."
                        });

                        // Seed SLA Tracking
                        var criticalSla = await context.SlaSettings.FirstOrDefaultAsync(s => s.Severity == SeverityLevel.Critical);
                        if (criticalSla != null)
                        {
                            await context.SlaTrackings.AddAsync(new SlaTracking
                            {
                                CaseId = case1.CaseId,
                                SlaSettingId = criticalSla.SlaSettingId,
                                TargetDeadlineUtc = case1.SlaDeadlineUtc ?? DateTime.UtcNow,
                                ElapsedMinutes = 300,
                                RemainingMinutes = 0,
                                IsBreached = true,
                                BreachedAtUtc = case1.DateCreated.AddHours(1),
                                ComplianceStatus = ComplianceStatus.Breached,
                                LastCalculatedAtUtc = DateTime.UtcNow
                            });
                        }

                        var highSla = await context.SlaSettings.FirstOrDefaultAsync(s => s.Severity == SeverityLevel.High);
                        if (highSla != null)
                        {
                            await context.SlaTrackings.AddAsync(new SlaTracking
                            {
                                CaseId = case3.CaseId,
                                SlaSettingId = highSla.SlaSettingId,
                                TargetDeadlineUtc = case3.SlaDeadlineUtc ?? DateTime.UtcNow.AddHours(2),
                                ElapsedMinutes = 120,
                                RemainingMinutes = 120,
                                IsBreached = false,
                                ComplianceStatus = ComplianceStatus.WithinSLA,
                                LastCalculatedAtUtc = DateTime.UtcNow
                            });
                        }

                        // Seed Audit Log
                        await context.AuditLogs.AddAsync(new AuditLog
                        {
                            UserId = socLead.Id,
                            UserEmail = socLead.Email,
                            Action = "AlertConvertedToCase",
                            EntityName = "Case",
                            EntityId = case1.CaseId.ToString(),
                            Details = $"Alert ID {alert1.AlertId} converted to Case {case1.CaseNumber}",
                            TimestampUtc = DateTime.UtcNow.AddHours(-5),
                            IpAddress = "127.0.0.1"
                        });

                        await context.SaveChangesAsync();
                    }
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "An error occurred during database seeding: {Message}", ex.Message);
            }
        }
    }
}
