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
    [Authorize(Roles = "Administrator,System Administrator")]
    public class SocLeadController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ISlaService _slaService;

        public SocLeadController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            ISlaService slaService)
        {
            _context = context;
            _userManager = userManager;
            _slaService = slaService;
        }

        public async Task<IActionResult> Dashboard()
        {
            await _slaService.RecalculateAllActiveCasesAsync();

            var totalAlerts = await _context.Alerts.CountAsync();
            var cases = await _context.Cases
                .Include(c => c.AssignedAnalyst)
                .Include(c => c.SlaTrackings)
                .ToListAsync();

            var totalCases = cases.Count;
            var openCases = cases.Count(c => c.Status == CaseStatus.Open);
            var inProgressCases = cases.Count(c => c.Status == CaseStatus.InProgress);
            var closedCases = cases.Count(c => c.Status == CaseStatus.Closed);
            var critHighCount = cases.Count(c => c.Severity == SeverityLevel.Critical || c.Severity == SeverityLevel.High);
            var breachedCount = cases.Count(c => c.SlaTrackings.Any(t => t.IsBreached) ||
                (c.SlaDeadlineUtc.HasValue && c.Status != CaseStatus.Closed && DateTime.UtcNow > c.SlaDeadlineUtc.Value));

            var analystWorkload = cases
                .Where(c => c.AssignedAnalyst != null && c.Status != CaseStatus.Closed)
                .GroupBy(c => c.AssignedAnalyst!.FullName)
                .ToDictionary(g => g.Key, g => g.Count());

            var recentCases = cases
                .OrderByDescending(c => c.DateCreated)
                .Take(5)
                .ToList();

            var pendingApprovals = cases
                .Where(c => c.Status == CaseStatus.PendingClosureApproval || c.ClosureRequested)
                .OrderByDescending(c => c.ClosureRequestedAtUtc ?? c.DateCreated)
                .ToList();

            var recentActivities = await _context.ResponseHistories
                .Include(h => h.Case)
                .Include(h => h.User)
                .OrderByDescending(h => h.TimestampUtc)
                .Take(7)
                .ToListAsync();

            var vm = new SocLeadDashboardViewModel
            {
                TotalAlerts = totalAlerts,
                TotalCases = totalCases,
                OpenCases = openCases,
                InProgressCases = inProgressCases,
                ClosedCases = closedCases,
                CriticalAndHighCount = critHighCount,
                SlaBreachedCount = breachedCount,
                AnalystWorkload = analystWorkload,
                RecentCases = recentCases,
                RecentActivities = recentActivities,
                PendingApprovalCases = pendingApprovals
            };

            return View(vm);
        }
    }
}
