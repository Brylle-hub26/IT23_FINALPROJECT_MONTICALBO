using System;
using System.Linq;
using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Data;
using IT23_FINALPROJECT_MONTICALBO.Models;
using IT23_FINALPROJECT_MONTICALBO.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace IT23_FINALPROJECT_MONTICALBO.Services
{
    public class SlaService : ISlaService
    {
        private readonly ApplicationDbContext _context;

        public SlaService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<DateTime> CalculateDeadlineAsync(SeverityLevel severity, DateTime startDateUtc)
        {
            var setting = await _context.SlaSettings
                .Where(s => s.Severity == severity && s.IsActive)
                .OrderByDescending(s => s.UpdatedAtUtc)
                .FirstOrDefaultAsync();

            double hours = setting?.ResponseTimeHours ?? severity switch
            {
                SeverityLevel.Critical => 1.0,
                SeverityLevel.High => 4.0,
                SeverityLevel.Medium => 8.0,
                _ => 24.0
            };

            return startDateUtc.AddHours(hours);
        }

        public async Task UpdateCaseSlaTrackingAsync(int caseId)
        {
            var caseEntity = await _context.Cases
                .Include(c => c.SlaTrackings)
                .FirstOrDefaultAsync(c => c.CaseId == caseId);

            if (caseEntity == null) return;

            var setting = await _context.SlaSettings
                .FirstOrDefaultAsync(s => s.Severity == caseEntity.Severity && s.IsActive);

            var tracking = caseEntity.SlaTrackings.OrderByDescending(t => t.TrackingId).FirstOrDefault();
            if (tracking == null)
            {
                var deadline = caseEntity.SlaDeadlineUtc ?? await CalculateDeadlineAsync(caseEntity.Severity, caseEntity.DateCreated);
                caseEntity.SlaDeadlineUtc = deadline;

                tracking = new SlaTracking
                {
                    CaseId = caseEntity.CaseId,
                    SlaSettingId = setting?.SlaSettingId,
                    TargetDeadlineUtc = deadline,
                    LastCalculatedAtUtc = DateTime.UtcNow
                };
                await _context.SlaTrackings.AddAsync(tracking);
            }

            var now = DateTime.UtcNow;
            var referenceTime = caseEntity.DateClosed ?? now;
            var elapsed = (int)(referenceTime - caseEntity.DateCreated).TotalMinutes;
            var remaining = (int)(tracking.TargetDeadlineUtc - referenceTime).TotalMinutes;

            tracking.ElapsedMinutes = Math.Max(0, elapsed);
            tracking.RemainingMinutes = remaining;
            tracking.LastCalculatedAtUtc = now;

            if (remaining < 0)
            {
                tracking.IsBreached = true;
                if (!tracking.BreachedAtUtc.HasValue)
                {
                    tracking.BreachedAtUtc = tracking.TargetDeadlineUtc;
                }
                tracking.ComplianceStatus = ComplianceStatus.Breached;
            }
            else if (remaining <= 60) // within 1 hour warning
            {
                tracking.ComplianceStatus = ComplianceStatus.Warning;
            }
            else
            {
                tracking.ComplianceStatus = ComplianceStatus.WithinSLA;
            }

            await _context.SaveChangesAsync();
        }

        public async Task RecalculateAllActiveCasesAsync()
        {
            var activeCases = await _context.Cases
                .Where(c => c.Status != CaseStatus.Closed)
                .Select(c => c.CaseId)
                .ToListAsync();

            foreach (var id in activeCases)
            {
                await UpdateCaseSlaTrackingAsync(id);
            }
        }

        public async Task<SlaComplianceSummary> GetSlaComplianceSummaryAsync()
        {
            await RecalculateAllActiveCasesAsync();

            var activeTrackings = await _context.SlaTrackings
                .Include(t => t.Case)
                .Where(t => t.Case != null && t.Case.Status != CaseStatus.Closed)
                .ToListAsync();

            var total = activeTrackings.Count;
            var breached = activeTrackings.Count(t => t.ComplianceStatus == ComplianceStatus.Breached);
            var warning = activeTrackings.Count(t => t.ComplianceStatus == ComplianceStatus.Warning);
            var within = activeTrackings.Count(t => t.ComplianceStatus == ComplianceStatus.WithinSLA);

            double percentage = total > 0 ? Math.Round(((double)(total - breached) / total) * 100, 1) : 100.0;

            return new SlaComplianceSummary
            {
                TotalActiveTracked = total,
                WithinSlaCount = within,
                WarningCount = warning,
                BreachedCount = breached,
                CompliancePercentage = percentage
            };
        }
    }
}
