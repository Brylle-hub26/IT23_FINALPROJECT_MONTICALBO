using System;
using System.Collections.Generic;
using IT23_FINALPROJECT_MONTICALBO.Models;

namespace IT23_FINALPROJECT_MONTICALBO.ViewModels
{
    public class AdminDashboardViewModel
    {
        public int TotalUsers { get; set; }
        public int ActiveUsers { get; set; }
        public int InactiveUsers { get; set; }
        public Dictionary<string, int> UsersByRole { get; set; } = new();
        public List<AuditLog> RecentAuditLogs { get; set; } = new();
        public WazuhConfiguration? WazuhConfig { get; set; }
    }

    public class SocLeadDashboardViewModel
    {
        public int TotalAlerts { get; set; }
        public int TotalCases { get; set; }
        public int OpenCases { get; set; }
        public int InProgressCases { get; set; }
        public int ClosedCases { get; set; }
        public int CriticalAndHighCount { get; set; }
        public int SlaBreachedCount { get; set; }
        public Dictionary<string, int> AnalystWorkload { get; set; } = new();
        public List<Case> RecentCases { get; set; } = new();
        public List<ResponseHistory> RecentActivities { get; set; } = new();
        public List<Case> PendingApprovalCases { get; set; } = new();
    }

    public class AnalystDashboardViewModel
    {
        public int MyAssignedCasesCount { get; set; }
        public int InProgressCount { get; set; }
        public int PendingClosureCount { get; set; }
        public int CriticalAssignedCount { get; set; }
        public List<Case> MyCases { get; set; } = new();
        public List<Case> UpcomingSlaDeadlines { get; set; } = new();
        public List<InvestigationNote> MyRecentNotes { get; set; } = new();
    }

    public class SecurityOfficerDashboardViewModel
    {
        public int TotalIncidents { get; set; }
        public int OpenCases { get; set; }
        public int ClosedCases { get; set; }
        public double SlaCompliancePercentage { get; set; }
        public int BreachedCasesCount { get; set; }
        public Dictionary<string, int> IncidentsBySeverity { get; set; } = new();
        public Dictionary<string, int> CasesByCategory { get; set; } = new();
        public Dictionary<string, int> MonthlyIncidentTrends { get; set; } = new();
        public List<Case> RecentSecurityCases { get; set; } = new();
    }
}
