namespace IT23_FINALPROJECT_MONTICALBO.Models.Enums
{
    public enum AlertCategory
    {
        Phishing = 1,
        Malware = 2,
        UnauthorizedAccess = 3,
        SuspiciousNetworkBehavior = 4
    }

    public enum SeverityLevel
    {
        Low = 1,
        Medium = 2,
        High = 3,
        Critical = 4
    }

    public enum AlertStatus
    {
        New = 1,
        InReview = 2,
        Escalated = 3,
        Closed = 4,
        Ignored = 5
    }

    public enum CaseStatus
    {
        Open = 1,
        InProgress = 2,
        PendingClosureApproval = 3,
        Closed = 4
    }

    public enum IncidentPhaseType
    {
        Triage = 1,
        Containment = 2,
        Eradication = 3,
        Recovery = 4,
        Closure = 5
    }

    public enum PhaseStatus
    {
        Pending = 1,
        InProgress = 2,
        Completed = 3,
        Skipped = 4
    }

    public enum ComplianceStatus
    {
        WithinSLA = 1,
        Warning = 2,
        Breached = 3
    }
}
