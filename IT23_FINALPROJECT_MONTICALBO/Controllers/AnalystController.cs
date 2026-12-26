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
    [Authorize(Roles = "SOC Analyst,Administrator,System Administrator")]
    public class AnalystController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ISlaService _slaService;

        public AnalystController(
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
            var currentUserId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(currentUserId))
            {
                return RedirectToAction("Login", "Account");
            }

            await _slaService.RecalculateAllActiveCasesAsync();

            var myCases = await _context.Cases
                .Include(c => c.RelatedAlert)
                .Include(c => c.Phases)
                .Include(c => c.SlaTrackings)
                .Where(c => c.AssignedAnalystId == currentUserId)
                .OrderByDescending(c => c.DateCreated)
                .ToListAsync();

            var assignedCount = myCases.Count;
            var inProgressCount = myCases.Count(c => c.Status == CaseStatus.InProgress);
            var pendingClosureCount = myCases.Count(c => c.Status == CaseStatus.PendingClosureApproval);
            var criticalAssignedCount = myCases.Count(c => c.Severity == SeverityLevel.Critical && c.Status != CaseStatus.Closed);

            var upcomingDeadlines = myCases
                .Where(c => c.Status != CaseStatus.Closed && c.SlaDeadlineUtc.HasValue)
                .OrderBy(c => c.SlaDeadlineUtc)
                .Take(5)
                .ToList();

            var myRecentNotes = await _context.InvestigationNotes
                .Include(n => n.Case)
                .Where(n => n.AuthorId == currentUserId)
                .OrderByDescending(n => n.CreatedAtUtc)
                .Take(5)
                .ToListAsync();

            var vm = new AnalystDashboardViewModel
            {
                MyAssignedCasesCount = assignedCount,
                InProgressCount = inProgressCount,
                PendingClosureCount = pendingClosureCount,
                CriticalAssignedCount = criticalAssignedCount,
                MyCases = myCases.Take(8).ToList(),
                UpcomingSlaDeadlines = upcomingDeadlines,
                MyRecentNotes = myRecentNotes
            };

            return View(vm);
        }
    }
}
