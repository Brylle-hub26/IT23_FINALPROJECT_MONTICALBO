# SOCdesk: Web-Based Security Operations Center Case Management System

## 1. Project Overview & Architecture
**SOCdesk** is an enterprise-grade Security Operations Center (SOC) Case Management System designed for IT Security departments. It bridges the gap between automated threat detection (via Wazuh SIEM) and human-led incident response, handling alert ingestion, triage, analyst assignment, multi-phase investigation tracking, chain-of-custody evidence vaulting, SLA monitoring, and executive reporting.

### Technology Stack
- **Framework:** ASP.NET Core MVC (.NET 8 / .NET 10 SDK)
- **Language:** C#
- **Database:** Microsoft SQL Server (`SOCdeskDB`)
- **ORM:** Entity Framework Core (Code-First Migrations)
- **Identity & Security:** ASP.NET Core Identity with PBKDF2 Password Hashing, Secure Cookies, Anti-Forgery Tokens, Role-Based Access Control (RBAC)
- **SIEM Integration:** Wazuh REST API (`HttpClient` + JSON parser + High-Fidelity Demo Simulation Mode)
- **Frontend & UX:** Razor Views (.cshtml), HTML5, CSS3, Bootstrap 5, Bootstrap Icons, Chart.js, Inter typography

---

## 2. Seeded User Accounts (Academic Demo)

Default password for all seeded accounts: `Password123!`

| Role | Email | Full Name | Department | Dashboard URL |
| :--- | :--- | :--- | :--- | :--- |
| **System Administrator** | `admin@socdesk.local` | System Administrator | IT Infrastructure | `/Admin/Dashboard` |
| **Administrator (SOC Lead)** | `soclead@socdesk.local` | Marcus Vance | SOC Operations | `/SocLead/Dashboard` |
| **SOC Analyst** | `analyst@socdesk.local` | Elena Rostova | SOC Operations | `/Analyst/Dashboard` |
| **SOC Analyst 2** | `analyst2@socdesk.local` | David Chen | SOC Operations | `/Analyst/Dashboard` |
| **IT Security Officer** | `officer@socdesk.local` | Sarah Sterling | Information Security | `/SecurityOfficer/Dashboard` |

*Note: On the login page, 1-click credential fill buttons are provided for instant evaluation of all 4 roles.*

---

## 3. Entity Relationship Diagram (ERD)

```mermaid
erDiagram
    AspNetUsers ||--o{ Cases : "created by / assigned to"
    AspNetUsers ||--o{ CaseAssignments : "assigned to / by"
    AspNetUsers ||--o{ EvidenceFiles : "uploaded by"
    AspNetUsers ||--o{ InvestigationNotes : "authored by"
    AspNetUsers ||--o{ ResponseHistories : "action performed by"
    AspNetUsers ||--o{ AuditLogs : "executed by"
    
    Alerts ||--o| Cases : "converted to"
    Cases ||--|{ IncidentPhases : "contains (1:5)"
    Cases ||--o{ CaseAssignments : "assignment history"
    Cases ||--o{ EvidenceFiles : "forensic evidence"
    Cases ||--o{ InvestigationNotes : "case notes"
    Cases ||--o{ ResponseHistories : "immutable audit trail"
    Cases ||--o{ SlaTrackings : "SLA lifecycle tracking"
    SlaSettings ||--o{ SlaTrackings : "target thresholds"

    Alerts {
        int AlertId PK
        string Title
        string Description
        int Category
        int Severity
        string SourceIp
        string DestinationIp
        string AffectedHost
        datetime DetectionTimestamp
        string WazuhRuleId
        string WazuhAlertId
        string AlertSource
        int Status
        datetime DateImported
        bool IsConvertedToCase
        int CaseId FK
    }

    Cases {
        int CaseId PK
        string CaseNumber UK
        int RelatedAlertId FK
        string Title
        string Description
        int Category
        int Severity
        string AssignedAnalystId FK
        string CreatedById FK
        datetime DateCreated
        datetime DateAssigned
        datetime SlaDeadlineUtc
        int CurrentPhase
        int Status
        bool ClosureRequested
        string ClosureRequestedNotes
        string ClosureApprovedById FK
        datetime DateClosed
    }

    IncidentPhases {
        int PhaseId PK
        int CaseId FK
        int PhaseName
        int PhaseOrder
        int Status
        string AssignedUserId FK
        datetime StartDateUtc
        datetime CompletionDateUtc
        string Notes
        datetime UpdatedAtUtc
    }

    EvidenceFiles {
        int EvidenceId PK
        int CaseId FK
        string FileName
        string StoredFileName
        string FileType
        bigint FileSize
        string FileLocation
        string UploadedById FK
        datetime UploadDateUtc
        string Description
        string Sha256Hash
    }

    InvestigationNotes {
        int NoteId PK
        int CaseId FK
        string AuthorId FK
        string Content
        int Phase
        datetime CreatedAtUtc
        bool IsInternalOnly
    }

    ResponseHistories {
        int HistoryId PK
        int CaseId FK
        string UserId FK
        string ActivityType
        string Description
        string PreviousValue
        string NewValue
        datetime TimestampUtc
    }

    SlaSettings {
        int SlaSettingId PK
        int Severity UK
        float ResponseTimeHours
        string Description
        bool IsActive
        datetime UpdatedAtUtc
        string UpdatedById FK
    }

    SlaTracking {
        int TrackingId PK
        int CaseId FK
        int SlaSettingId FK
        datetime TargetDeadlineUtc
        int ElapsedMinutes
        int RemainingMinutes
        bool IsBreached
        datetime BreachedAtUtc
        int ComplianceStatus
        datetime LastCalculatedAtUtc
    }

    AuditLogs {
        int AuditLogId PK
        string UserId FK
        string UserEmail
        string Action
        string EntityName
        string EntityId
        string Details
        string IpAddress
        datetime TimestampUtc
    }

    WazuhConfigurations {
        int Id PK
        string ServerUrl
        int ApiPort
        string Username
        string EncryptedPassword
        bool IsActive
        datetime LastSyncUtc
        string SyncStatus
        string LastErrorMessage
        bool VerifySsl
        bool EnableDemoMode
    }
```

---

## 4. Role Permissions Matrix

| Capability | System Administrator | SOC Lead (Admin) | SOC Analyst | IT Security Officer |
| :--- | :---: | :---: | :---: | :---: |
| **Dashboard** | System Admin Ops | SOC Lead Queue | My Assigned Cases | Executive Posture |
| **Manage Users & Roles** | Yes (Full CRUD) | No | No | No |
| **System Audit Logs** | Yes | No | No | No |
| **Wazuh Settings & Demo Toggle** | Yes | No | No | No |
| **Import Wazuh Alerts** | Yes | Yes | No | No |
| **Create / Edit Alerts** | Yes | Yes | No | View Only |
| **Convert Alert to Case** | No | Yes | No | No |
| **Assign / Reassign Case** | No | Yes | No | No |
| **Investigate Cases** | No | Yes (Review) | Assigned Cases Only | View Only |
| **Advance Phases** | No | Yes | Assigned Cases Only | No |
| **Upload Evidence** | No | Yes | Assigned Cases Only | No |
| **Download Evidence** | Yes | Yes | Assigned Cases Only | Yes |
| **Request Closure** | No | No | Assigned Cases Only | No |
| **Approve / Reject Closure**| No | Yes | No | No |
| **Configure SLA Limits** | No | Yes | No | View Only |
| **Export CSV Reports** | Yes | Yes | No | Yes |

---

## 5. Incident Response Workflow

SOCdesk strictly enforces standard cybersecurity incident handling:
1. **Alert Ingestion:** Ingested via Wazuh API or created manually. Duplicate alert IDs are prevented by database constraints.
2. **Alert Triage & Conversion:** The SOC Lead reviews alerts and converts qualified threats into an Incident Case with a designated severity level.
3. **Analyst Assignment:** The SOC Lead assigns the case to a qualified SOC Analyst, triggering automated assignment audit records.
4. **Phase 1 - Triage:** Analyst investigates scope, extracts IOCs, inspects host details, and records forensic notes.
5. **Phase 2 - Containment:** Network isolation, firewall block rules, and account lockouts are deployed to stop lateral movement.
6. **Phase 3 - Eradication:** Root cause analysis, malicious binaries purged, persistence mechanisms neutralized.
7. **Phase 4 - Recovery:** Clean systems restored from secure backups, certificates rotated, normal operations validated.
8. **Phase 5 - Closure:** The Analyst submits a Closure Request with a detailed summary. The system validates that all 4 prior phases are completed. The SOC Lead formally reviews and approves the closure.

---

## 6. How to Run in Visual Studio 2022 & SSMS

1. Open `IT23_FINALPROJECT_MONTICALBO.slnx` in **Visual Studio 2022**.
2. Verify `appsettings.json` connection string:
   ```json
   "ConnectionStrings": {
     "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=SOCdeskDB;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
   }
   ```
   *(Or point to your local SQL Server instance, e.g. `Server=localhost;Database=SOCdeskDB;Trusted_Connection=True;TrustServerCertificate=True`)*
3. In Visual Studio, open **Package Manager Console** (`Tools > NuGet Package Manager > Package Manager Console`) and run:
   ```powershell
   Update-Database
   ```
   *(Note: The application also automatically applies migrations and seeds initial data on startup via `DbInitializer.SeedAsync()`)*
4. Press **F5** or click **Run**.
5. The login screen appears with 1-click test credentials. Sign in as any of the 4 roles to test all dashboards, workflows, evidence uploads, SLA calculations, and reports.
