using System;
using System.Linq;
using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Data;
using IT23_FINALPROJECT_MONTICALBO.Models;
using IT23_FINALPROJECT_MONTICALBO.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace IT23_FINALPROJECT_MONTICALBO.Services
{
    public class AlertService : IAlertService
    {
        private readonly ApplicationDbContext _context;
        private readonly IAuditService _auditService;
        private readonly ISlaService _slaService;

        public AlertService(
            ApplicationDbContext context,
            IAuditService auditService,
            ISlaService slaService)
        {
            _context = context;
            _auditService = auditService;
            _slaService = slaService;
        }

        public IQueryable<Alert> GetAlertsQueryable(string? search, AlertCategory? category, SeverityLevel? severity, AlertStatus? status, DateTime? fromDate, DateTime? toDate, bool? isArchived = false)
        {
            var query = _context.Alerts
                .Include(a => a.Case)
                .Include(a => a.CreatedBy)
                .AsQueryable();

            if (isArchived.HasValue)
            {
                query = query.Where(a => a.IsArchived == isArchived.Value);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(a =>
                    a.Title.ToLower().Contains(term) ||
                    a.Description.ToLower().Contains(term) ||
                    (a.SourceIp != null && a.SourceIp.Contains(term)) ||
                    (a.DestinationIp != null && a.DestinationIp.Contains(term)) ||
                    (a.AffectedHost != null && a.AffectedHost.ToLower().Contains(term)) ||
                    (a.WazuhAlertId != null && a.WazuhAlertId.ToLower().Contains(term)) ||
                    (a.WazuhRuleId != null && a.WazuhRuleId.Contains(term)));
            }

            if (category.HasValue)
            {
                query = query.Where(a => a.Category == category.Value);
            }

            if (severity.HasValue)
            {
                query = query.Where(a => a.Severity == severity.Value);
            }

            if (status.HasValue)
            {
                query = query.Where(a => a.Status == status.Value);
            }

            if (fromDate.HasValue)
            {
                query = query.Where(a => a.DetectionTimestamp >= fromDate.Value);
            }

            if (toDate.HasValue)
            {
                query = query.Where(a => a.DetectionTimestamp <= toDate.Value.AddDays(1));
            }

            return query.OrderByDescending(a => a.AlertId);
        }

        public async Task<Alert?> GetAlertByIdAsync(int alertId)
        {
            return await _context.Alerts
                .Include(a => a.Case)
                .Include(a => a.CreatedBy)
                .FirstOrDefaultAsync(a => a.AlertId == alertId);
        }

        public async Task<Alert> CreateAlertAsync(Alert alert, string createdById)
        {
            alert.CreatedById = createdById;
            alert.DateImported = DateTime.UtcNow;
            if (alert.DetectionTimestamp == default)
            {
                alert.DetectionTimestamp = DateTime.UtcNow;
            }

            await _context.Alerts.AddAsync(alert);
            await _context.SaveChangesAsync();

            await _auditService.LogAsync(createdById, null, "AlertCreated", "Alert", alert.AlertId.ToString(), $"Manual alert created: {alert.Title}", null);
            return alert;
        }

        public async Task<bool> UpdateAlertAsync(Alert alert, string userId)
        {
            var existing = await _context.Alerts.FindAsync(alert.AlertId);
            if (existing == null) return false;

            // Preserve original identifiers
            existing.Title = alert.Title;
            existing.Description = alert.Description;
            existing.Category = alert.Category;
            existing.Severity = alert.Severity;
            existing.SourceIp = alert.SourceIp;
            existing.DestinationIp = alert.DestinationIp;
            existing.AffectedHost = alert.AffectedHost;
            existing.Status = alert.Status;

            await _context.SaveChangesAsync();
            await _auditService.LogAsync(userId, null, "AlertUpdated", "Alert", alert.AlertId.ToString(), $"Alert modified: {alert.Title}", null);
            return true;
        }

        public async Task<(bool Success, string Message)> DeleteAlertAsync(int alertId, string userId)
        {
            var alert = await _context.Alerts.Include(a => a.Case).FirstOrDefaultAsync(a => a.AlertId == alertId);
            if (alert == null)
            {
                return (false, "Alert not found.");
            }

            if (alert.IsConvertedToCase || alert.CaseId.HasValue)
            {
                return (false, "Cannot delete alert because it is linked to an active security investigation record. Archival required.");
            }

            _context.Alerts.Remove(alert);
            await _context.SaveChangesAsync();

            await _auditService.LogAsync(userId, null, "AlertDeleted", "Alert", alertId.ToString(), $"Alert '{alert.Title}' deleted.", null);
            return (true, "Alert successfully deleted.");
        }

        public async Task<(bool Success, string Message, int? CaseId)> ConvertToCaseAsync(int alertId, string currentUserId, string? assignedAnalystId = null)
        {
            var alert = await _context.Alerts.FirstOrDefaultAsync(a => a.AlertId == alertId);
            if (alert == null)
            {
                return (false, "Alert not found.", null);
            }

            if (alert.IsConvertedToCase && alert.CaseId.HasValue)
            {
                return (false, $"Alert has already been converted to Case ID #{alert.CaseId}.", alert.CaseId);
            }

            // Generate next Case Number
            var currentYear = DateTime.UtcNow.Year;
            var caseCountThisYear = await _context.Cases.CountAsync(c => c.DateCreated.Year == currentYear) + 1;
            var caseNumber = $"SOC-{currentYear}-{caseCountThisYear:D4}";

            var slaDeadline = await _slaService.CalculateDeadlineAsync(alert.Severity, DateTime.UtcNow);

            var newCase = new Case
            {
                CaseNumber = caseNumber,
                RelatedAlertId = alert.AlertId,
                Title = alert.Title,
                Description = alert.Description,
                Category = alert.Category,
                Severity = alert.Severity,
                CreatedById = currentUserId,
                AssignedAnalystId = assignedAnalystId,
                DateCreated = DateTime.UtcNow,
                DateAssigned = !string.IsNullOrWhiteSpace(assignedAnalystId) ? DateTime.UtcNow : null,
                SlaDeadlineUtc = slaDeadline,
                CurrentPhase = IncidentPhaseType.Triage,
                Status = CaseStatus.Open
            };

            await _context.Cases.AddAsync(newCase);
            await _context.SaveChangesAsync();

            // Link alert
            alert.IsConvertedToCase = true;
            alert.CaseId = newCase.CaseId;
            alert.Status = AlertStatus.Escalated;

            // Generate initial phases: Triage -> Containment -> Eradication -> Recovery -> Closure
            var phases = new[]
            {
                new IncidentPhase { CaseId = newCase.CaseId, PhaseName = IncidentPhaseType.Triage, PhaseOrder = 1, Status = PhaseStatus.InProgress, AssignedUserId = assignedAnalystId, StartDateUtc = DateTime.UtcNow },
                new IncidentPhase { CaseId = newCase.CaseId, PhaseName = IncidentPhaseType.Containment, PhaseOrder = 2, Status = PhaseStatus.Pending },
                new IncidentPhase { CaseId = newCase.CaseId, PhaseName = IncidentPhaseType.Eradication, PhaseOrder = 3, Status = PhaseStatus.Pending },
                new IncidentPhase { CaseId = newCase.CaseId, PhaseName = IncidentPhaseType.Recovery, PhaseOrder = 4, Status = PhaseStatus.Pending },
                new IncidentPhase { CaseId = newCase.CaseId, PhaseName = IncidentPhaseType.Closure, PhaseOrder = 5, Status = PhaseStatus.Pending }
            };

            await _context.IncidentPhases.AddRangeAsync(phases);

            // Record assignment if provided
            if (!string.IsNullOrWhiteSpace(assignedAnalystId))
            {
                await _context.CaseAssignments.AddAsync(new CaseAssignment
                {
                    CaseId = newCase.CaseId,
                    AssignedToUserId = assignedAnalystId,
                    AssignedByUserId = currentUserId,
                    AssignedAtUtc = DateTime.UtcNow,
                    Notes = "Assigned during case creation from alert triage."
                });
            }

            // Record Response History
            await _context.ResponseHistories.AddAsync(new ResponseHistory
            {
                CaseId = newCase.CaseId,
                UserId = currentUserId,
                ActivityType = "CaseCreated",
                Description = $"Case {caseNumber} created from Alert #{alert.AlertId}.",
                NewValue = caseNumber,
                TimestampUtc = DateTime.UtcNow
            });

            // Initialize SLA tracking
            await _slaService.UpdateCaseSlaTrackingAsync(newCase.CaseId);

            await _context.SaveChangesAsync();

            await _auditService.LogAsync(currentUserId, null, "AlertConvertedToCase", "Case", newCase.CaseId.ToString(), $"Alert #{alertId} converted to Case {caseNumber}", null);

            return (true, $"Alert successfully converted to Case {caseNumber}.", newCase.CaseId);
        }

        public async Task<(bool Success, string Message)> ArchiveAlertAsync(int alertId, string userId)
        {
            var a = await _context.Alerts.FindAsync(alertId);
            if (a == null) return (false, "Alert not found.");

            a.IsArchived = true;
            a.DateArchived = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            await _auditService.LogAsync(userId, null, "AlertArchived", "Alert", a.AlertId.ToString(), $"Archived alert #{a.AlertId} '{a.Title}'.", null);
            return (true, $"Alert #{a.AlertId} has been archived.");
        }

        public async Task<(bool Success, string Message)> UnarchiveAlertAsync(int alertId, string userId)
        {
            var a = await _context.Alerts.FindAsync(alertId);
            if (a == null) return (false, "Alert not found.");

            a.IsArchived = false;
            a.DateArchived = null;

            await _context.SaveChangesAsync();
            await _auditService.LogAsync(userId, null, "AlertUnarchived", "Alert", a.AlertId.ToString(), $"Restored alert #{a.AlertId} from archives.", null);
            return (true, $"Alert #{a.AlertId} has been restored from archives.");
        }
    }
}
