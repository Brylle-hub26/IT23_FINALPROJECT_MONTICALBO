using System;
using System.Linq;
using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Models;
using IT23_FINALPROJECT_MONTICALBO.Models.Enums;
using IT23_FINALPROJECT_MONTICALBO.Services;
using IT23_FINALPROJECT_MONTICALBO.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IT23_FINALPROJECT_MONTICALBO.Controllers
{
    [Authorize]
    public class CasesController : Controller
    {
        private readonly ICaseService _caseService;
        private readonly IAlertService _alertService;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ISlaService _slaService;

        public CasesController(
            ICaseService caseService,
            IAlertService alertService,
            UserManager<ApplicationUser> userManager,
            ISlaService slaService)
        {
            _caseService = caseService;
            _alertService = alertService;
            _userManager = userManager;
            _slaService = slaService;
        }

        public async Task<IActionResult> Index(
            string? search,
            SeverityLevel? severity,
            AlertCategory? category,
            CaseStatus? status,
            string? analystId,
            bool? myCasesOnly,
            DateTime? fromDate,
            DateTime? toDate,
            int page = 1)
        {
            const int pageSize = 15;
            var currentUserId = _userManager.GetUserId(User);
            var isAnalyst = User.IsInRole("SOC Analyst") && !User.IsInRole("Administrator") && !User.IsInRole("System Administrator");

            // SOC Analyst can only access assigned cases
            if (isAnalyst)
            {
                myCasesOnly = true;
            }

            var query = _caseService.GetCasesQueryable(
                search,
                severity,
                category,
                status,
                analystId,
                myCasesOnly,
                currentUserId,
                fromDate,
                toDate);

            var totalCount = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
            page = Math.Max(1, Math.Min(page, Math.Max(1, totalPages)));

            var cases = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var analysts = await _userManager.GetUsersInRoleAsync("SOC Analyst");

            var vm = new CaseListViewModel
            {
                Cases = cases,
                Search = search,
                Severity = severity,
                Category = category,
                Status = status,
                AnalystId = analystId,
                MyCasesOnly = myCasesOnly ?? false,
                FromDate = fromDate,
                ToDate = toDate,
                CurrentPage = page,
                TotalPages = totalPages,
                TotalCount = totalCount,
                Analysts = analysts.Where(u => u.IsActive).ToList()
            };

            return View(vm);
        }

        public async Task<IActionResult> Details(int id)
        {
            var caseEntity = await _caseService.GetCaseByIdAsync(id);
            if (caseEntity == null)
            {
                TempData["ErrorMessage"] = "Case not found.";
                return RedirectToAction(nameof(Index));
            }

            var currentUserId = _userManager.GetUserId(User);
            var isLead = User.IsInRole("Administrator");
            var isSysAdmin = User.IsInRole("System Administrator");
            var isOfficer = User.IsInRole("IT Security Officer");
            var isAssignedAnalyst = caseEntity.AssignedAnalystId == currentUserId;

            // Strict authorization check: Analyst can only view assigned cases
            if (User.IsInRole("SOC Analyst") && !isLead && !isSysAdmin && !isOfficer && !isAssignedAnalyst)
            {
                TempData["ErrorMessage"] = "Access Denied: You are only authorized to access incident cases assigned to your account.";
                return RedirectToAction("Dashboard", "Analyst");
            }

            var analysts = await _userManager.GetUsersInRoleAsync("SOC Analyst");

            var vm = new CaseDetailsViewModel
            {
                Case = caseEntity,
                CanManageCase = isLead || isSysAdmin,
                CanAssign = isLead,
                CanAdvancePhases = (isAssignedAnalyst || isLead) && caseEntity.Status != CaseStatus.Closed,
                CanUploadEvidence = (isAssignedAnalyst || isLead || isSysAdmin) && caseEntity.Status != CaseStatus.Closed,
                CanAddNotes = (isAssignedAnalyst || isLead) && caseEntity.Status != CaseStatus.Closed,
                CanRequestClosure = isAssignedAnalyst && caseEntity.Status != CaseStatus.Closed && !caseEntity.ClosureRequested,
                CanApproveClosure = isLead && caseEntity.Status == CaseStatus.PendingClosureApproval,
                CanArchive = (isLead || isSysAdmin || isOfficer) && caseEntity.Status == CaseStatus.Closed && !caseEntity.IsArchived,
                CanUnarchive = (isLead || isSysAdmin || isOfficer) && caseEntity.IsArchived,
                AvailableAnalysts = analysts.Where(u => u.IsActive).ToList(),
                ActiveSlaTracking = caseEntity.SlaTrackings.OrderByDescending(t => t.TrackingId).FirstOrDefault()
            };

            return View(vm);
        }

        [HttpGet]
        [Authorize(Roles = "Administrator,System Administrator")]
        public async Task<IActionResult> Create(int? alertId)
        {
            var analysts = await _userManager.GetUsersInRoleAsync("SOC Analyst");
            var vm = new CreateCaseViewModel
            {
                RelatedAlertId = alertId,
                Analysts = analysts.Where(u => u.IsActive).ToList()
            };

            return View(vm);
        }

        [HttpPost]
        [Authorize(Roles = "Administrator,System Administrator")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateCaseViewModel model)
        {
            if (!ModelState.IsValid)
            {
                var analysts = await _userManager.GetUsersInRoleAsync("SOC Analyst");
                model.Analysts = analysts.Where(u => u.IsActive).ToList();
                return View(model);
            }

            var currentUserId = _userManager.GetUserId(User) ?? "";
            var newCase = new Case
            {
                Title = model.Title,
                Description = model.Description,
                Category = model.Category,
                Severity = model.Severity,
                AssignedAnalystId = model.AssignedAnalystId,
                RelatedAlertId = model.RelatedAlertId
            };

            var created = await _caseService.CreateCaseManualAsync(newCase, currentUserId);
            TempData["SuccessMessage"] = $"Incident Case {created.CaseNumber} created successfully.";
            return RedirectToAction(nameof(Details), new { id = created.CaseId });
        }

        [HttpPost]
        [Authorize(Roles = "Administrator")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Assign(int caseId, string analystId, string? notes)
        {
            var currentUserId = _userManager.GetUserId(User) ?? "";
            var result = await _caseService.AssignCaseAsync(caseId, analystId, currentUserId, notes);

            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
            }
            else
            {
                TempData["ErrorMessage"] = result.Message;
            }

            return RedirectToAction(nameof(Details), new { id = caseId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AdvancePhase(int caseId, IncidentPhaseType phaseType, PhaseStatus status, string? notes)
        {
            var caseEntity = await _caseService.GetCaseByIdAsync(caseId);
            if (caseEntity == null)
            {
                TempData["ErrorMessage"] = "Case not found.";
                return RedirectToAction(nameof(Index));
            }

            var currentUserId = _userManager.GetUserId(User) ?? "";
            var isAssignedAnalyst = caseEntity.AssignedAnalystId == currentUserId;
            var isLead = User.IsInRole("Administrator");

            if (!isAssignedAnalyst && !isLead)
            {
                TempData["ErrorMessage"] = "Unauthorized: Only the assigned analyst or SOC Lead may update incident response phases.";
                return RedirectToAction(nameof(Details), new { id = caseId });
            }

            var result = await _caseService.UpdatePhaseAsync(caseId, phaseType, status, currentUserId, notes);
            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
            }
            else
            {
                TempData["ErrorMessage"] = result.Message;
            }

            return RedirectToAction(nameof(Details), new { id = caseId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddNote(int caseId, string content, IncidentPhaseType phase, bool isInternalOnly)
        {
            var currentUserId = _userManager.GetUserId(User) ?? "";
            var caseEntity = await _caseService.GetCaseByIdAsync(caseId);
            if (caseEntity == null)
            {
                TempData["ErrorMessage"] = "Case not found.";
                return RedirectToAction(nameof(Index));
            }

            var isAssignedAnalyst = caseEntity.AssignedAnalystId == currentUserId;
            var isLead = User.IsInRole("Administrator");

            if (!isAssignedAnalyst && !isLead)
            {
                TempData["ErrorMessage"] = "Unauthorized to add notes to this case.";
                return RedirectToAction(nameof(Details), new { id = caseId });
            }

            var result = await _caseService.AddInvestigationNoteAsync(caseId, currentUserId, content, phase, isInternalOnly);
            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
            }
            else
            {
                TempData["ErrorMessage"] = result.Message;
            }

            return RedirectToAction(nameof(Details), new { id = caseId });
        }

        [HttpPost]
        [Authorize(Roles = "SOC Analyst")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RequestClosure(int caseId, string justificationNotes)
        {
            var currentUserId = _userManager.GetUserId(User) ?? "";
            var caseEntity = await _caseService.GetCaseByIdAsync(caseId);
            if (caseEntity == null || caseEntity.AssignedAnalystId != currentUserId)
            {
                TempData["ErrorMessage"] = "Unauthorized: You can only request closure on cases assigned to your account.";
                return RedirectToAction(nameof(Index));
            }

            var result = await _caseService.RequestClosureAsync(caseId, currentUserId, justificationNotes);
            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
            }
            else
            {
                TempData["ErrorMessage"] = result.Message;
            }

            return RedirectToAction(nameof(Details), new { id = caseId });
        }

        [HttpPost]
        [Authorize(Roles = "Administrator")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveClosure(int caseId, bool approved, string? remarks)
        {
            var currentUserId = _userManager.GetUserId(User) ?? "";
            var result = await _caseService.ApproveClosureAsync(caseId, currentUserId, approved, remarks);

            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
            }
            else
            {
                TempData["ErrorMessage"] = result.Message;
            }

            return RedirectToAction(nameof(Details), new { id = caseId });
        }

        [HttpGet]
        public async Task<IActionResult> Archives(
            string? search,
            SeverityLevel? severity,
            AlertCategory? category,
            DateTime? fromDate,
            DateTime? toDate,
            string tab = "cases")
        {
            var currentUserId = _userManager.GetUserId(User);
            var isAnalyst = User.IsInRole("SOC Analyst") && !User.IsInRole("Administrator") && !User.IsInRole("System Administrator");

            var casesQuery = _caseService.GetCasesQueryable(
                search,
                severity,
                category,
                null,
                null,
                false, // All roles can search all historical archived records for threat intelligence
                currentUserId,
                fromDate,
                toDate,
                isArchived: true);

            var archivedCases = await casesQuery.ToListAsync();

            var alertsQuery = _alertService.GetAlertsQueryable(
                search,
                category,
                severity,
                null,
                fromDate,
                toDate,
                isArchived: true);

            var archivedAlerts = await alertsQuery.ToListAsync();

            var vm = new ArchivesViewModel
            {
                ArchivedCases = archivedCases,
                ArchivedAlerts = archivedAlerts,
                Search = search,
                Severity = severity,
                Category = category,
                FromDate = fromDate,
                ToDate = toDate,
                ActiveTab = tab,
                TotalCasesCount = archivedCases.Count,
                TotalAlertsCount = archivedAlerts.Count
            };

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrator,System Administrator,IT Security Officer")]
        public async Task<IActionResult> Archive(int id, string? returnUrl)
        {
            var currentUserId = _userManager.GetUserId(User);
            var (success, message) = await _caseService.ArchiveCaseAsync(id, currentUserId ?? "");
            if (success) TempData["SuccessMessage"] = message;
            else TempData["ErrorMessage"] = message;

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);

            return RedirectToAction(nameof(Archives));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrator,System Administrator,IT Security Officer")]
        public async Task<IActionResult> Unarchive(int id, string? returnUrl)
        {
            var currentUserId = _userManager.GetUserId(User);
            var (success, message) = await _caseService.UnarchiveCaseAsync(id, currentUserId ?? "");
            if (success) TempData["SuccessMessage"] = message;
            else TempData["ErrorMessage"] = message;

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);

            return RedirectToAction(nameof(Archives));
        }
    }
}
