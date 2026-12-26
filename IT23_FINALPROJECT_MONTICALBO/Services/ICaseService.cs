using System;
using System.Linq;
using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Models;
using IT23_FINALPROJECT_MONTICALBO.Models.Enums;

namespace IT23_FINALPROJECT_MONTICALBO.Services
{
    public interface ICaseService
    {
        IQueryable<Case> GetCasesQueryable(
            string? search,
            SeverityLevel? severity,
            AlertCategory? category,
            CaseStatus? status,
            string? analystId,
            bool? myCasesOnly,
            string? currentUserId,
            DateTime? fromDate,
            DateTime? toDate,
            bool? isArchived = false);

        Task<Case?> GetCaseByIdAsync(int caseId);
        Task<Case> CreateCaseManualAsync(Case newCase, string createdById);
        Task<bool> UpdateCaseDetailsAsync(int caseId, string title, string description, SeverityLevel severity, AlertCategory category, string userId);
        Task<(bool Success, string Message)> AssignCaseAsync(int caseId, string analystId, string assignedByUserId, string? notes);
        Task<(bool Success, string Message)> UpdatePhaseAsync(int caseId, IncidentPhaseType phaseType, PhaseStatus status, string userId, string? notes);
        Task<(bool Success, string Message)> AddInvestigationNoteAsync(int caseId, string authorId, string content, IncidentPhaseType phase, bool isInternalOnly);
        Task<(bool Success, string Message)> RequestClosureAsync(int caseId, string analystId, string justificationNotes);
        Task<(bool Success, string Message)> ApproveClosureAsync(int caseId, string approverId, bool approved, string? notes);
        Task<(bool Success, string Message)> ArchiveCaseAsync(int caseId, string userId);
        Task<(bool Success, string Message)> UnarchiveCaseAsync(int caseId, string userId);
    }
}
