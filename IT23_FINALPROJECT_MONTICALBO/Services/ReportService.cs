using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Data;
using IT23_FINALPROJECT_MONTICALBO.Models;
using IT23_FINALPROJECT_MONTICALBO.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace IT23_FINALPROJECT_MONTICALBO.Services
{
    public class ReportService : IReportService
    {
        private readonly ApplicationDbContext _context;

        public ReportService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<SecurityAnalyticsReport> GenerateAnalyticsReportAsync(ReportFilterModel filter)
        {
            var report = new SecurityAnalyticsReport();

            // Alerts Query
            var alertsQuery = _context.Alerts.AsQueryable();
            if (filter.FromDate.HasValue) alertsQuery = alertsQuery.Where(a => a.DetectionTimestamp >= filter.FromDate.Value);
            if (filter.ToDate.HasValue) alertsQuery = alertsQuery.Where(a => a.DetectionTimestamp <= filter.ToDate.Value.AddDays(1));
            if (filter.Category.HasValue) alertsQuery = alertsQuery.Where(a => a.Category == filter.Category.Value);
            if (filter.Severity.HasValue) alertsQuery = alertsQuery.Where(a => a.Severity == filter.Severity.Value);

            var alerts = await alertsQuery.ToListAsync();
            report.TotalAlerts = alerts.Count;
            report.FilteredAlerts = alerts;

            report.AlertsByCategory = alerts
                .GroupBy(a => a.Category.ToString())
                .ToDictionary(g => g.Key, g => g.Count());

            report.AlertsBySeverity = alerts
                .GroupBy(a => a.Severity.ToString())
                .ToDictionary(g => g.Key, g => g.Count());

            // Cases Query
            var casesQuery = _context.Cases
                .Include(c => c.AssignedAnalyst)
                .Include(c => c.RelatedAlert)
                .Include(c => c.SlaTrackings)
                .AsQueryable();

            if (filter.FromDate.HasValue) casesQuery = casesQuery.Where(c => c.DateCreated >= filter.FromDate.Value);
            if (filter.ToDate.HasValue) casesQuery = casesQuery.Where(c => c.DateCreated <= filter.ToDate.Value.AddDays(1));
            if (filter.Category.HasValue) casesQuery = casesQuery.Where(c => c.Category == filter.Category.Value);
            if (filter.Severity.HasValue) casesQuery = casesQuery.Where(c => c.Severity == filter.Severity.Value);
            if (!string.IsNullOrWhiteSpace(filter.AnalystId)) casesQuery = casesQuery.Where(c => c.AssignedAnalystId == filter.AnalystId);
            if (filter.Status.HasValue) casesQuery = casesQuery.Where(c => c.Status == filter.Status.Value);

            var cases = await casesQuery.ToListAsync();
            report.TotalCases = cases.Count;
            report.OpenCases = cases.Count(c => c.Status == CaseStatus.Open);
            report.InProgressCases = cases.Count(c => c.Status == CaseStatus.InProgress);
            report.PendingApprovalCases = cases.Count(c => c.Status == CaseStatus.PendingClosureApproval);
            report.ClosedCases = cases.Count(c => c.Status == CaseStatus.Closed);
            report.FilteredCases = cases;

            var breachedCount = cases.Count(c => c.SlaTrackings.Any(t => t.IsBreached) ||
                (c.SlaDeadlineUtc.HasValue && c.Status != CaseStatus.Closed && DateTime.UtcNow > c.SlaDeadlineUtc.Value));
            report.SlaBreachedCases = breachedCount;

            report.SlaComplianceRate = report.TotalCases > 0
                ? Math.Round(((double)(report.TotalCases - breachedCount) / report.TotalCases) * 100, 1)
                : 100.0;

            report.CasesBySeverity = cases
                .GroupBy(c => c.Severity.ToString())
                .ToDictionary(g => g.Key, g => g.Count());

            report.CasesByCategory = cases
                .GroupBy(c => c.Category.ToString())
                .ToDictionary(g => g.Key, g => g.Count());

            report.AnalystWorkload = cases
                .Where(c => c.AssignedAnalyst != null)
                .GroupBy(c => c.AssignedAnalyst!.FullName)
                .ToDictionary(g => g.Key, g => g.Count());

            // Monthly Trend (Last 6 months)
            var now = DateTime.UtcNow;
            for (int i = 5; i >= 0; i--)
            {
                var monthDate = now.AddMonths(-i);
                var monthKey = monthDate.ToString("MMM yyyy", CultureInfo.InvariantCulture);
                var count = cases.Count(c => c.DateCreated.Year == monthDate.Year && c.DateCreated.Month == monthDate.Month);
                report.MonthlyIncidentTrends[monthKey] = count;
            }

            return report;
        }

        public byte[] GenerateCasesPdf(List<Case> cases)
        {
            int closedCount = cases.Count(c => c.Status == CaseStatus.Closed);
            int openCount = cases.Count - closedCount;
            int breachedCount = cases.Count(c =>
                c.SlaTrackings.Any(t => t.IsBreached) ||
                (c.SlaDeadlineUtc.HasValue && c.Status != CaseStatus.Closed && DateTime.UtcNow > c.SlaDeadlineUtc.Value));

            var summary = new List<string>
            {
                $"Total Cases: {cases.Count}",
                $"Active/Open: {openCount}",
                $"Closed: {closedCount}",
                $"SLA Breached: {breachedCount}"
            };

            var columns = new List<PdfReportBuilder.PdfColumn>
            {
                new("Case #", 82),
                new("Incident Title", 195),
                new("Category", 105),
                new("Severity", 65),
                new("Status", 95),
                new("Assigned Analyst", 100),
                new("Created (UTC)", 82),
                new("SLA Status", 70)
            };

            var rows = new List<List<PdfReportBuilder.PdfCell>>();
            foreach (var c in cases)
            {
                var isBreached = c.SlaTrackings.Any(t => t.IsBreached) ||
                    (c.SlaDeadlineUtc.HasValue && c.Status != CaseStatus.Closed && DateTime.UtcNow > c.SlaDeadlineUtc.Value);

                var sevColor = GetSeverityColor(c.Severity);
                var slaText = c.Status == CaseStatus.Closed ? "Met SLA" : (isBreached ? "BREACHED" : "Within SLA");
                var slaColor = isBreached ? (0.86, 0.15, 0.15) : (c.Status == CaseStatus.Closed ? (0.02, 0.59, 0.41) : (0.15, 0.39, 0.92));

                rows.Add(new List<PdfReportBuilder.PdfCell>
                {
                    new(c.CaseNumber, (0.15, 0.39, 0.92), true),
                    new(c.Title, Bold: true),
                    new(c.Category.ToString()),
                    new(c.Severity.ToString(), sevColor, true),
                    new(c.Status.ToString()),
                    new(c.AssignedAnalyst?.FullName ?? "Unassigned"),
                    new(c.DateCreated.ToString("yyyy-MM-dd HH:mm")),
                    new(slaText, slaColor, true)
                });
            }

            return PdfReportBuilder.BuildTableReport(
                "Security Incident Cases Report",
                "Investigation Cases & SLA Ledger",
                summary,
                columns,
                rows);
        }

        public byte[] GenerateAlertsPdf(List<Alert> alerts)
        {
            int escalatedCount = alerts.Count(a => a.IsConvertedToCase);
            int criticalHigh = alerts.Count(a => a.Severity == SeverityLevel.Critical || a.Severity == SeverityLevel.High);

            var summary = new List<string>
            {
                $"Total Alerts: {alerts.Count}",
                $"Critical / High: {criticalHigh}",
                $"Escalated to Cases: {escalatedCount}"
            };

            var columns = new List<PdfReportBuilder.PdfColumn>
            {
                new("ID", 44),
                new("Alert Title", 200),
                new("Category", 105),
                new("Severity", 65),
                new("Status", 70),
                new("Source IP", 85),
                new("Affected Host", 115),
                new("Detected (UTC)", 86)
            };

            var rows = new List<List<PdfReportBuilder.PdfCell>>();
            foreach (var a in alerts)
            {
                rows.Add(new List<PdfReportBuilder.PdfCell>
                {
                    new($"#{a.AlertId}", (0.15, 0.39, 0.92), true),
                    new(a.Title, Bold: true),
                    new(a.Category.ToString()),
                    new(a.Severity.ToString(), GetSeverityColor(a.Severity), true),
                    new(a.Status.ToString()),
                    new(a.SourceIp ?? "N/A"),
                    new(a.AffectedHost ?? "N/A"),
                    new(a.DetectionTimestamp.ToString("yyyy-MM-dd HH:mm"))
                });
            }

            return PdfReportBuilder.BuildTableReport(
                "Security Alerts & Auto-IDS Telemetry Report",
                "Network & Endpoint Threat Detections",
                summary,
                columns,
                rows);
        }

        public byte[] GenerateSlaBreachPdf(List<Case> cases)
        {
            var breached = cases.Where(c =>
                c.SlaTrackings.Any(t => t.IsBreached) ||
                (c.SlaDeadlineUtc.HasValue && c.Status != CaseStatus.Closed && DateTime.UtcNow > c.SlaDeadlineUtc.Value)).ToList();

            var summary = new List<string>
            {
                $"SLA Breached Cases: {breached.Count}",
                $"Critical Breaches: {breached.Count(b => b.Severity == SeverityLevel.Critical)}",
                $"High Breaches: {breached.Count(b => b.Severity == SeverityLevel.High)}"
            };

            var columns = new List<PdfReportBuilder.PdfColumn>
            {
                new("Case #", 85),
                new("Incident Title", 225),
                new("Severity", 70),
                new("Category", 115),
                new("Assigned Analyst", 110),
                new("SLA Deadline (UTC)", 95),
                new("Overdue (hrs)", 70)
            };

            var rows = new List<List<PdfReportBuilder.PdfCell>>();
            foreach (var c in breached)
            {
                var overdueHours = c.SlaDeadlineUtc.HasValue
                    ? Math.Round(Math.Max(0, (DateTime.UtcNow - c.SlaDeadlineUtc.Value).TotalHours), 1)
                    : 0;

                rows.Add(new List<PdfReportBuilder.PdfCell>
                {
                    new(c.CaseNumber, (0.15, 0.39, 0.92), true),
                    new(c.Title, Bold: true),
                    new(c.Severity.ToString(), GetSeverityColor(c.Severity), true),
                    new(c.Category.ToString()),
                    new(c.AssignedAnalyst?.FullName ?? "Unassigned"),
                    new(c.SlaDeadlineUtc?.ToString("yyyy-MM-dd HH:mm") ?? "N/A"),
                    new($"{overdueHours} h", (0.86, 0.15, 0.15), true)
                });
            }

            return PdfReportBuilder.BuildTableReport(
                "SLA Breaches & Compliance Audit Report",
                "Exceeded Response Deadline Ledger",
                summary,
                columns,
                rows);
        }

        private static (double R, double G, double B) GetSeverityColor(SeverityLevel severity) => severity switch
        {
            SeverityLevel.Critical => (0.86, 0.15, 0.15),
            SeverityLevel.High => (0.85, 0.47, 0.02),
            SeverityLevel.Medium => (0.15, 0.39, 0.92),
            _ => (0.02, 0.59, 0.41)
        };
    }
}
