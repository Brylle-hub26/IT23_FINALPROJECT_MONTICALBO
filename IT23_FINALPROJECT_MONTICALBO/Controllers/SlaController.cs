using System;
using System.Linq;
using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Data;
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
    [Authorize(Roles = "Administrator,System Administrator,IT Security Officer")]
    public class SlaController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ISlaService _slaService;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IAuditService _auditService;

        public SlaController(
            ApplicationDbContext context,
            ISlaService slaService,
            UserManager<ApplicationUser> userManager,
            IAuditService auditService)
        {
            _context = context;
            _slaService = slaService;
            _userManager = userManager;
            _auditService = auditService;
        }

        public async Task<IActionResult> Index()
        {
            await _slaService.RecalculateAllActiveCasesAsync();

            var settings = await _context.SlaSettings
                .Include(s => s.UpdatedBy)
                .OrderBy(s => s.Severity)
                .ToListAsync();

            var summary = await _slaService.GetSlaComplianceSummaryAsync();

            var activeTrackings = await _context.SlaTrackings
                .Include(t => t.Case)
                    .ThenInclude(c => c!.AssignedAnalyst)
                .Include(t => t.SlaSetting)
                .Where(t => t.Case != null && t.Case.Status != CaseStatus.Closed)
                .OrderBy(t => t.RemainingMinutes)
                .ToListAsync();

            var breachedTrackings = activeTrackings
                .Where(t => t.ComplianceStatus == ComplianceStatus.Breached)
                .ToList();

            var vm = new SlaDashboardViewModel
            {
                Settings = settings,
                Summary = summary,
                ActiveTrackings = activeTrackings,
                BreachedTrackings = breachedTrackings
            };

            return View(vm);
        }

        [HttpPost]
        [Authorize(Roles = "Administrator")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int slaSettingId, double responseTimeHours, string? description)
        {
            if (responseTimeHours <= 0 || responseTimeHours > 720)
            {
                TempData["ErrorMessage"] = "Response time must be greater than 0 and less than 720 hours.";
                return RedirectToAction(nameof(Index));
            }

            var setting = await _context.SlaSettings.FindAsync(slaSettingId);
            if (setting == null)
            {
                TempData["ErrorMessage"] = "SLA Setting record not found.";
                return RedirectToAction(nameof(Index));
            }

            var currentUserId = _userManager.GetUserId(User);
            var oldHours = setting.ResponseTimeHours;
            setting.ResponseTimeHours = responseTimeHours;
            setting.Description = description;
            setting.UpdatedAtUtc = DateTime.UtcNow;
            setting.UpdatedById = currentUserId;

            await _context.SaveChangesAsync();

            // Recalculate SLA deadlines for active cases of this severity
            var activeCases = await _context.Cases
                .Where(c => c.Severity == setting.Severity && c.Status != CaseStatus.Closed)
                .ToListAsync();

            foreach (var c in activeCases)
            {
                c.SlaDeadlineUtc = c.DateCreated.AddHours(responseTimeHours);
                await _slaService.UpdateCaseSlaTrackingAsync(c.CaseId);
            }

            await _auditService.LogAsync(currentUserId, User.Identity?.Name, "SlaConfigUpdated", "SlaSetting", slaSettingId.ToString(), $"Updated {setting.Severity} SLA deadline from {oldHours}h to {responseTimeHours}h.", null);

            TempData["SuccessMessage"] = $"SLA deadline for {setting.Severity} severity updated to {responseTimeHours} hours successfully.";
            return RedirectToAction(nameof(Index));
        }
    }
}
