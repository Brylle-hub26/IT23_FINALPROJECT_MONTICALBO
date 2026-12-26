using System;
using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Models;
using IT23_FINALPROJECT_MONTICALBO.Models.Enums;

namespace IT23_FINALPROJECT_MONTICALBO.Services
{
    public class SlaComplianceSummary
    {
        public int TotalActiveTracked { get; set; }
        public int WithinSlaCount { get; set; }
        public int WarningCount { get; set; }
        public int BreachedCount { get; set; }
        public double CompliancePercentage { get; set; }
    }

    public interface ISlaService
    {
        Task<DateTime> CalculateDeadlineAsync(SeverityLevel severity, DateTime startDateUtc);
        Task UpdateCaseSlaTrackingAsync(int caseId);
        Task RecalculateAllActiveCasesAsync();
        Task<SlaComplianceSummary> GetSlaComplianceSummaryAsync();
    }
}
