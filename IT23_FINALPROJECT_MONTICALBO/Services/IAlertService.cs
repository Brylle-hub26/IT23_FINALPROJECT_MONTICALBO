using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Models;
using IT23_FINALPROJECT_MONTICALBO.Models.Enums;

namespace IT23_FINALPROJECT_MONTICALBO.Services
{
    public interface IAlertService
    {
        IQueryable<Alert> GetAlertsQueryable(string? search, AlertCategory? category, SeverityLevel? severity, AlertStatus? status, DateTime? fromDate, DateTime? toDate, bool? isArchived = false);
        Task<Alert?> GetAlertByIdAsync(int alertId);
        Task<Alert> CreateAlertAsync(Alert alert, string createdById);
        Task<bool> UpdateAlertAsync(Alert alert, string userId);
        Task<(bool Success, string Message)> DeleteAlertAsync(int alertId, string userId);
        Task<(bool Success, string Message, int? CaseId)> ConvertToCaseAsync(int alertId, string currentUserId, string? assignedAnalystId = null);
        Task<(bool Success, string Message)> ArchiveAlertAsync(int alertId, string userId);
        Task<(bool Success, string Message)> UnarchiveAlertAsync(int alertId, string userId);
    }
}
