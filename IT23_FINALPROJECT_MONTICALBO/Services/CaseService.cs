using System;
using System.Linq;
using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Data;
using IT23_FINALPROJECT_MONTICALBO.Models;
using IT23_FINALPROJECT_MONTICALBO.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace IT23_FINALPROJECT_MONTICALBO.Services
{
    public class CaseService : ICaseService
    {
        private readonly ApplicationDbContext _context;
        private readonly IAuditService _auditService;
        private readonly ISlaService _slaService;

        public CaseService(
            ApplicationDbContext context,
            IAuditService auditService,
            ISlaService slaService)
        {
            _context = context;
            _auditService = auditService;
            _slaService = slaService;
        }

        public IQueryable<Case> GetCasesQueryable(
            string? search,
            SeverityLevel? severity,
            AlertCategory? category,
            CaseStatus? status,
            string? analystId,
            bool? myCasesOnly,
            string? currentUserId,
            DateTime? fromDate,
            DateTime? toDate,
            bool? isArchived = false)
        {
            var query = _context.Cases
                .Include(c => c.AssignedAnalyst)
                .Include(c => c.CreatedBy)
                .Include(c => c.RelatedAlert)
                .Include(c => c.SlaTrackings)
                .AsQueryable();

            if (isArchived.HasValue)
            {
                query = query.Where(c => c.IsArchived == isArchived.Value);
            }

            if (myCasesOnly == true && !string.IsNullOrWhiteSpace(currentUserId))
            {
                query = query.Where(c => c.AssignedAnalystId == currentUserId);
            }
            else if (!string.IsNullOrWhiteSpace(analystId))
            {
                query = query.Where(c => c.AssignedAnalystId == analystId);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(c =>
                    c.CaseNumber.ToLower().Contains(term) ||
                    c.Title.ToLower().Contains(term) ||
                    c.Description.ToLower().Contains(term) ||
                    (c.AssignedAnalyst != null && c.AssignedAnalyst.FullName.ToLower().Contains(term)));
            }

            if (severity.HasValue)
            {
                query = query.Where(c => c.Severity == severity.Value);
            }

            if (category.HasValue)
            {
                query = query.Where(c => c.Category == category.Value);
            }

            if (status.HasValue)
            {
                query = query.Where(c => c.Status == status.Value);
            }

            if (fromDate.HasValue)
            {
                query = query.Where(c => c.DateCreated >= fromDate.Value);
            }

            if (toDate.HasValue)
            {
                query = query.Where(c => c.DateCreated <= toDate.Value.AddDays(1));
            }

            return query.OrderByDescending(c => c.DateCreated);
        }

        public async Task<Case?> GetCaseByIdAsync(int caseId)
        {
            var caseEntity = await _context.Cases
                .AsSplitQuery()
                .Include(c => c.AssignedAnalyst)
                .Include(c => c.CreatedBy)
                .Include(c => c.ClosureApprovedBy)
                .Include(c => c.ArchivedBy)
                .Include(c => c.RelatedAlert)
                .Include(c => c.Phases.OrderBy(p => p.PhaseOrder))
                .Include(c => c.Assignments.OrderByDescending(a => a.AssignedAtUtc))
                    .ThenInclude(a => a.AssignedToUser)
                .Include(c => c.Assignments)
                    .ThenInclude(a => a.AssignedByUser)
                .Include(c => c.EvidenceFiles.OrderByDescending(e => e.UploadDateUtc))
                    .ThenInclude(e => e.UploadedBy)
                .Include(c => c.Notes.OrderByDescending(n => n.CreatedAtUtc))
                    .ThenInclude(n => n.Author)
                .Include(c => c.Histories.OrderByDescending(h => h.TimestampUtc))
                    .ThenInclude(h => h.User)
                .Include(c => c.SlaTrackings)
                .FirstOrDefaultAsync(c => c.CaseId == caseId);

            if (caseEntity != null)
            {
                await _slaService.UpdateCaseSlaTrackingAsync(caseId);
            }

            return caseEntity;
        }

        public async Task<Case> CreateCaseManualAsync(Case newCase, string createdById)
        {
            var currentYear = DateTime.UtcNow.Year;
            var caseCountThisYear = await _context.Cases.CountAsync(c => c.DateCreated.Year == currentYear) + 1;
            newCase.CaseNumber = $"SOC-{currentYear}-{caseCountThisYear:D4}";

            newCase.CreatedById = createdById;
            newCase.DateCreated = DateTime.UtcNow;
            if (!string.IsNullOrWhiteSpace(newCase.AssignedAnalystId))
            {
                newCase.DateAssigned = DateTime.UtcNow;
                newCase.Status = CaseStatus.InProgress;
            }
            else
            {
                newCase.Status = CaseStatus.Open;
            }

            newCase.SlaDeadlineUtc = await _slaService.CalculateDeadlineAsync(newCase.Severity, newCase.DateCreated);
            newCase.CurrentPhase = IncidentPhaseType.Triage;

            await _context.Cases.AddAsync(newCase);
            await _context.SaveChangesAsync();

            // Create initial phases
            var phases = new[]
            {
                new IncidentPhase { CaseId = newCase.CaseId, PhaseName = IncidentPhaseType.Triage, PhaseOrder = 1, Status = PhaseStatus.InProgress, AssignedUserId = newCase.AssignedAnalystId, StartDateUtc = DateTime.UtcNow },
                new IncidentPhase { CaseId = newCase.CaseId, PhaseName = IncidentPhaseType.Containment, PhaseOrder = 2, Status = PhaseStatus.Pending },
                new IncidentPhase { CaseId = newCase.CaseId, PhaseName = IncidentPhaseType.Eradication, PhaseOrder = 3, Status = PhaseStatus.Pending },
                new IncidentPhase { CaseId = newCase.CaseId, PhaseName = IncidentPhaseType.Recovery, PhaseOrder = 4, Status = PhaseStatus.Pending },
                new IncidentPhase { CaseId = newCase.CaseId, PhaseName = IncidentPhaseType.Closure, PhaseOrder = 5, Status = PhaseStatus.Pending }
            };
            await _context.IncidentPhases.AddRangeAsync(phases);

            if (!string.IsNullOrWhiteSpace(newCase.AssignedAnalystId))
            {
                await _context.CaseAssignments.AddAsync(new CaseAssignment
                {
                    CaseId = newCase.CaseId,
                    AssignedToUserId = newCase.AssignedAnalystId,
                    AssignedByUserId = createdById,
                    AssignedAtUtc = DateTime.UtcNow,
                    Notes = "Assigned during initial case creation."
                });
            }

            await _context.ResponseHistories.AddAsync(new ResponseHistory
            {
                CaseId = newCase.CaseId,
                UserId = createdById,
                ActivityType = "CaseCreated",
                Description = $"Case {newCase.CaseNumber} manually created.",
                NewValue = newCase.CaseNumber,
                TimestampUtc = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            await _slaService.UpdateCaseSlaTrackingAsync(newCase.CaseId);
            await _auditService.LogAsync(createdById, null, "CaseCreated", "Case", newCase.CaseId.ToString(), $"Case {newCase.CaseNumber} created.", null);

            return newCase;
        }

        public async Task<bool> UpdateCaseDetailsAsync(int caseId, string title, string description, SeverityLevel severity, AlertCategory category, string userId)
        {
            var caseEntity = await _context.Cases.FindAsync(caseId);
            if (caseEntity == null) return false;

            var oldSeverity = caseEntity.Severity;
            caseEntity.Title = title;
            caseEntity.Description = description;
            caseEntity.Severity = severity;
            caseEntity.Category = category;

            if (oldSeverity != severity)
            {
                caseEntity.SlaDeadlineUtc = await _slaService.CalculateDeadlineAsync(severity, caseEntity.DateCreated);
                await _slaService.UpdateCaseSlaTrackingAsync(caseId);

                await _context.ResponseHistories.AddAsync(new ResponseHistory
                {
                    CaseId = caseId,
                    UserId = userId,
                    ActivityType = "SeverityUpdated",
                    Description = $"Severity level changed from {oldSeverity} to {severity}.",
                    PreviousValue = oldSeverity.ToString(),
                    NewValue = severity.ToString(),
                    TimestampUtc = DateTime.UtcNow
                });
            }

            await _context.SaveChangesAsync();
            await _auditService.LogAsync(userId, null, "CaseUpdated", "Case", caseId.ToString(), $"Updated Case {caseEntity.CaseNumber} details.", null);
            return true;
        }

        public async Task<(bool Success, string Message)> AssignCaseAsync(int caseId, string analystId, string assignedByUserId, string? notes)
        {
            var caseEntity = await _context.Cases
                .Include(c => c.Assignments)
                .Include(c => c.Phases)
                .FirstOrDefaultAsync(c => c.CaseId == caseId);

            if (caseEntity == null)
            {
                return (false, "Case not found.");
            }

            var analyst = await _context.Users.FindAsync(analystId);
            if (analyst == null || !analyst.IsActive)
            {
                return (false, "Target analyst user not found or is currently deactivated.");
            }

            var previousAnalystId = caseEntity.AssignedAnalystId;
            var previousAnalystName = (await _context.Users.FindAsync(previousAnalystId))?.FullName ?? "Unassigned";

            // Mark previous active assignment as ended
            var currentAssignment = caseEntity.Assignments.FirstOrDefault(a => a.IsCurrent);
            if (currentAssignment != null)
            {
                currentAssignment.IsCurrent = false;
                currentAssignment.UnassignedAtUtc = DateTime.UtcNow;
            }

            caseEntity.AssignedAnalystId = analystId;
            caseEntity.DateAssigned = DateTime.UtcNow;
            if (caseEntity.Status == CaseStatus.Open)
            {
                caseEntity.Status = CaseStatus.InProgress;
            }

            // Assign active phase to this analyst
            var activePhase = caseEntity.Phases.FirstOrDefault(p => p.Status == PhaseStatus.InProgress) ??
                              caseEntity.Phases.FirstOrDefault(p => p.Status == PhaseStatus.Pending);
            if (activePhase != null)
            {
                activePhase.AssignedUserId = analystId;
            }

            await _context.CaseAssignments.AddAsync(new CaseAssignment
            {
                CaseId = caseId,
                AssignedToUserId = analystId,
                AssignedByUserId = assignedByUserId,
                AssignedAtUtc = DateTime.UtcNow,
                Notes = notes,
                IsCurrent = true
            });

            await _context.ResponseHistories.AddAsync(new ResponseHistory
            {
                CaseId = caseId,
                UserId = assignedByUserId,
                ActivityType = previousAnalystId == null ? "CaseAssigned" : "AnalystReassigned",
                Description = $"Case assigned to {analyst.FullName}. Notes: {notes ?? "None"}",
                PreviousValue = previousAnalystName,
                NewValue = analyst.FullName,
                TimestampUtc = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            await _auditService.LogAsync(assignedByUserId, null, "CaseAssigned", "Case", caseId.ToString(), $"Case {caseEntity.CaseNumber} assigned to {analyst.FullName}", null);

            return (true, $"Case successfully assigned to {analyst.FullName}.");
        }

        public async Task<(bool Success, string Message)> UpdatePhaseAsync(int caseId, IncidentPhaseType phaseType, PhaseStatus status, string userId, string? notes)
        {
            var caseEntity = await _context.Cases
                .Include(c => c.Phases)
                .FirstOrDefaultAsync(c => c.CaseId == caseId);

            if (caseEntity == null)
            {
                return (false, "Case not found.");
            }

            var targetPhase = caseEntity.Phases.FirstOrDefault(p => p.PhaseName == phaseType);
            if (targetPhase == null)
            {
                return (false, "Phase record not found for this case.");
            }

            var prevStatus = targetPhase.Status;
            targetPhase.Status = status;
            targetPhase.UpdatedAtUtc = DateTime.UtcNow;
            targetPhase.AssignedUserId = userId;
            if (!string.IsNullOrWhiteSpace(notes))
            {
                targetPhase.Notes = (string.IsNullOrWhiteSpace(targetPhase.Notes) ? "" : targetPhase.Notes + "\n") + $"[{DateTime.UtcNow:yyyy-MM-dd HH:mm UTC}] {notes}";
            }

            if (status == PhaseStatus.InProgress && !targetPhase.StartDateUtc.HasValue)
            {
                targetPhase.StartDateUtc = DateTime.UtcNow;
                caseEntity.CurrentPhase = phaseType;
                caseEntity.Status = CaseStatus.InProgress;
            }
            else if (status == PhaseStatus.Completed)
            {
                targetPhase.CompletionDateUtc = DateTime.UtcNow;

                // Move next phase to InProgress if applicable
                var nextPhase = caseEntity.Phases.FirstOrDefault(p => p.PhaseOrder == targetPhase.PhaseOrder + 1 && p.PhaseName != IncidentPhaseType.Closure);
                if (nextPhase != null && nextPhase.Status == PhaseStatus.Pending)
                {
                    nextPhase.Status = PhaseStatus.InProgress;
                    nextPhase.StartDateUtc = DateTime.UtcNow;
                    nextPhase.AssignedUserId = userId;
                    caseEntity.CurrentPhase = nextPhase.PhaseName;
                }
            }

            await _context.ResponseHistories.AddAsync(new ResponseHistory
            {
                CaseId = caseId,
                UserId = userId,
                ActivityType = "PhaseUpdated",
                Description = $"Incident response phase '{phaseType}' status updated from {prevStatus} to {status}. Notes: {notes ?? "None"}",
                PreviousValue = prevStatus.ToString(),
                NewValue = status.ToString(),
                TimestampUtc = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            await _auditService.LogAsync(userId, null, "PhaseUpdated", "IncidentPhase", targetPhase.PhaseId.ToString(), $"Case {caseEntity.CaseNumber} phase {phaseType} updated to {status}", null);

            return (true, $"Phase '{phaseType}' successfully updated to {status}.");
        }

        public async Task<(bool Success, string Message)> AddInvestigationNoteAsync(int caseId, string authorId, string content, IncidentPhaseType phase, bool isInternalOnly)
        {
            if (string.IsNullOrWhiteSpace(content))
            {
                return (false, "Note content cannot be empty.");
            }

            var caseEntity = await _context.Cases.FindAsync(caseId);
            if (caseEntity == null)
            {
                return (false, "Case not found.");
            }

            var note = new InvestigationNote
            {
                CaseId = caseId,
                AuthorId = authorId,
                Content = content.Trim(),
                Phase = phase,
                IsInternalOnly = isInternalOnly,
                CreatedAtUtc = DateTime.UtcNow
            };

            await _context.InvestigationNotes.AddAsync(note);

            await _context.ResponseHistories.AddAsync(new ResponseHistory
            {
                CaseId = caseId,
                UserId = authorId,
                ActivityType = "NoteAdded",
                Description = $"Investigation note added during {phase} phase.",
                NewValue = content.Length > 80 ? content.Substring(0, 77) + "..." : content,
                TimestampUtc = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            return (true, "Investigation note added successfully.");
        }

        public async Task<(bool Success, string Message)> RequestClosureAsync(int caseId, string analystId, string justificationNotes)
        {
            var caseEntity = await _context.Cases
                .Include(c => c.Phases)
                .FirstOrDefaultAsync(c => c.CaseId == caseId);

            if (caseEntity == null)
            {
                return (false, "Case not found.");
            }

            // Verify Incident Workflow: Triage, Containment, Eradication, Recovery MUST be Completed
            var requiredPhases = new[] { IncidentPhaseType.Triage, IncidentPhaseType.Containment, IncidentPhaseType.Eradication, IncidentPhaseType.Recovery };
            var incompletePhases = caseEntity.Phases
                .Where(p => requiredPhases.Contains(p.PhaseName) && p.Status != PhaseStatus.Completed)
                .Select(p => p.PhaseName.ToString())
                .ToList();

            if (incompletePhases.Any())
            {
                return (false, $"Cannot request case closure. The following required incident response phases must be completed first: {string.Join(", ", incompletePhases)}.");
            }

            caseEntity.ClosureRequested = true;
            caseEntity.ClosureRequestedNotes = justificationNotes;
            caseEntity.ClosureRequestedAtUtc = DateTime.UtcNow;
            caseEntity.Status = CaseStatus.PendingClosureApproval;

            await _context.ResponseHistories.AddAsync(new ResponseHistory
            {
                CaseId = caseId,
                UserId = analystId,
                ActivityType = "ClosureRequested",
                Description = $"Analyst requested case closure. Summary: {justificationNotes}",
                NewValue = "PendingClosureApproval",
                TimestampUtc = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            await _auditService.LogAsync(analystId, null, "ClosureRequested", "Case", caseId.ToString(), $"Case {caseEntity.CaseNumber} closure requested.", null);

            return (true, "Case closure request submitted to SOC Lead for review.");
        }

        public async Task<(bool Success, string Message)> ApproveClosureAsync(int caseId, string approverId, bool approved, string? notes)
        {
            var caseEntity = await _context.Cases
                .Include(c => c.Phases)
                .FirstOrDefaultAsync(c => c.CaseId == caseId);

            if (caseEntity == null)
            {
                return (false, "Case not found.");
            }

            if (approved)
            {
                caseEntity.Status = CaseStatus.Closed;
                caseEntity.DateClosed = DateTime.UtcNow;
                caseEntity.ClosureApprovedById = approverId;
                caseEntity.ClosureRequested = false;

                // Mark Closure phase completed
                var closurePhase = caseEntity.Phases.FirstOrDefault(p => p.PhaseName == IncidentPhaseType.Closure);
                if (closurePhase != null)
                {
                    closurePhase.Status = PhaseStatus.Completed;
                    closurePhase.CompletionDateUtc = DateTime.UtcNow;
                    closurePhase.AssignedUserId = approverId;
                    closurePhase.Notes = notes;
                }

                await _context.ResponseHistories.AddAsync(new ResponseHistory
                {
                    CaseId = caseId,
                    UserId = approverId,
                    ActivityType = "CaseClosed",
                    Description = $"SOC Lead approved closure. Remarks: {notes ?? "Authorized case resolution."}",
                    PreviousValue = "PendingClosureApproval",
                    NewValue = "Closed",
                    TimestampUtc = DateTime.UtcNow
                });

                await _slaService.UpdateCaseSlaTrackingAsync(caseId);
                await _context.SaveChangesAsync();
                await _auditService.LogAsync(approverId, null, "CaseClosed", "Case", caseId.ToString(), $"Case {caseEntity.CaseNumber} closure approved.", null);

                return (true, $"Case {caseEntity.CaseNumber} has been successfully closed.");
            }
            else
            {
                // Rejection: return to InProgress
                caseEntity.Status = CaseStatus.InProgress;
                caseEntity.ClosureRequested = false;

                await _context.ResponseHistories.AddAsync(new ResponseHistory
                {
                    CaseId = caseId,
                    UserId = approverId,
                    ActivityType = "ClosureRejected",
                    Description = $"SOC Lead rejected closure request. Feedback: {notes ?? "Further investigation required."}",
                    PreviousValue = "PendingClosureApproval",
                    NewValue = "InProgress",
                    TimestampUtc = DateTime.UtcNow
                });

                await _context.SaveChangesAsync();
                await _auditService.LogAsync(approverId, null, "ClosureRejected", "Case", caseId.ToString(), $"Case {caseEntity.CaseNumber} closure rejected. Returned to InProgress.", null);

                return (true, "Closure request rejected. Case returned to In Progress for further investigation.");
            }
        }

        public async Task<(bool Success, string Message)> ArchiveCaseAsync(int caseId, string userId)
        {
            var c = await _context.Cases.FindAsync(caseId);
            if (c == null) return (false, "Case not found.");

            c.IsArchived = true;
            c.DateArchived = DateTime.UtcNow;
            c.ArchivedById = userId;

            await _context.ResponseHistories.AddAsync(new ResponseHistory
            {
                CaseId = caseId,
                UserId = userId,
                ActivityType = "CaseArchived",
                Description = $"Case '{c.CaseNumber}' was archived.",
                TimestampUtc = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            await _auditService.LogAsync(userId, null, "CaseArchived", "Case", c.CaseId.ToString(), $"Archived incident case '{c.CaseNumber}'.", null);
            return (true, $"Incident Case '{c.CaseNumber}' has been archived.");
        }

        public async Task<(bool Success, string Message)> UnarchiveCaseAsync(int caseId, string userId)
        {
            var c = await _context.Cases.FindAsync(caseId);
            if (c == null) return (false, "Case not found.");

            c.IsArchived = false;
            c.DateArchived = null;
            c.ArchivedById = null;

            await _context.ResponseHistories.AddAsync(new ResponseHistory
            {
                CaseId = caseId,
                UserId = userId,
                ActivityType = "CaseUnarchived",
                Description = $"Case '{c.CaseNumber}' was restored from archives.",
                TimestampUtc = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            await _auditService.LogAsync(userId, null, "CaseUnarchived", "Case", c.CaseId.ToString(), $"Restored incident case '{c.CaseNumber}' from archives.", null);
            return (true, $"Incident Case '{c.CaseNumber}' has been restored from archives.");
        }
    }
}
