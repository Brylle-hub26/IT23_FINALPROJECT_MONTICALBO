using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Models;
using IT23_FINALPROJECT_MONTICALBO.Models.Enums;

namespace IT23_FINALPROJECT_MONTICALBO.Services
{
    public class ReportFilterModel
    {
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public AlertCategory? Category { get; set; }
        public SeverityLevel? Severity { get; set; }
        public string? AnalystId { get; set; }
        public CaseStatus? Status { get; set; }
    }

    public class SecurityAnalyticsReport
    {
        public int TotalAlerts { get; set; }
        public int TotalCases { get; set; }
        public int OpenCases { get; set; }
        public int InProgressCases { get; set; }
        public int PendingApprovalCases { get; set; }
        public int ClosedCases { get; set; }
        public int SlaBreachedCases { get; set; }
        public double SlaComplianceRate { get; set; }

        public Dictionary<string, int> AlertsByCategory { get; set; } = new();
        public Dictionary<string, int> AlertsBySeverity { get; set; } = new();
        public Dictionary<string, int> CasesBySeverity { get; set; } = new();
        public Dictionary<string, int> CasesByCategory { get; set; } = new();
        public Dictionary<string, int> AnalystWorkload { get; set; } = new();
        public Dictionary<string, int> MonthlyIncidentTrends { get; set; } = new();

        public List<Case> FilteredCases { get; set; } = new();
        public List<Alert> FilteredAlerts { get; set; } = new();
    }

    public interface IReportService
    {
        Task<SecurityAnalyticsReport> GenerateAnalyticsReportAsync(ReportFilterModel filter);
        byte[] GenerateCasesPdf(List<Case> cases);
        byte[] GenerateAlertsPdf(List<Alert> alerts);
        byte[] GenerateSlaBreachPdf(List<Case> cases);
    }
}
