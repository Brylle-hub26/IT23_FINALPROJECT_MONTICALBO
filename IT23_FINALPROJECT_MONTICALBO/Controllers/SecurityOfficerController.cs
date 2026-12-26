using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Data;
using IT23_FINALPROJECT_MONTICALBO.Models;
using IT23_FINALPROJECT_MONTICALBO.Models.Enums;
using IT23_FINALPROJECT_MONTICALBO.Services;
using IT23_FINALPROJECT_MONTICALBO.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IT23_FINALPROJECT_MONTICALBO.Controllers
{
    [Authorize(Roles = "IT Security Officer,Administrator,System Administrator")]
    public class SecurityOfficerController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ISlaService _slaService;

        public SecurityOfficerController(
            ApplicationDbContext context,
            ISlaService slaService)
        {
            _context = context;
            _slaService = slaService;
        }

        public async Task<IActionResult> Dashboard()
        {
            await _slaService.RecalculateAllActiveCasesAsync();

            var cases = await _context.Cases
                .Include(c => c.AssignedAnalyst)
                .Include(c => c.RelatedAlert)
                .Include(c => c.SlaTrackings)
                .ToListAsync();

            var totalIncidents = cases.Count;
            var openCases = cases.Count(c => c.Status != CaseStatus.Closed);
            var closedCases = cases.Count(c => c.Status == CaseStatus.Closed);

            var breachedCount = cases.Count(c => c.SlaTrackings.Any(t => t.IsBreached) ||
                (c.SlaDeadlineUtc.HasValue && c.Status != CaseStatus.Closed && DateTime.UtcNow > c.SlaDeadlineUtc.Value));

            var complianceRate = totalIncidents > 0
                ? Math.Round(((double)(totalIncidents - breachedCount) / totalIncidents) * 100, 1)
                : 100.0;

            var incidentsBySeverity = cases
                .GroupBy(c => c.Severity.ToString())
                .ToDictionary(g => g.Key, g => g.Count());

            var casesByCategory = cases
                .GroupBy(c => c.Category.ToString())
                .ToDictionary(g => g.Key, g => g.Count());

            var monthlyTrends = new System.Collections.Generic.Dictionary<string, int>();
            var now = DateTime.UtcNow;
            for (int i = 5; i >= 0; i--)
            {
                var monthDate = now.AddMonths(-i);
                var monthKey = monthDate.ToString("MMM yyyy", CultureInfo.InvariantCulture);
                var count = cases.Count(c => c.DateCreated.Year == monthDate.Year && c.DateCreated.Month == monthDate.Month);
                monthlyTrends[monthKey] = count;
            }

            var recentCases = cases
                .OrderByDescending(c => c.DateCreated)
                .Take(8)
                .ToList();

            var vm = new SecurityOfficerDashboardViewModel
            {
                TotalIncidents = totalIncidents,
                OpenCases = openCases,
                ClosedCases = closedCases,
                SlaCompliancePercentage = complianceRate,
                BreachedCasesCount = breachedCount,
                IncidentsBySeverity = incidentsBySeverity,
                CasesByCategory = casesByCategory,
                MonthlyIncidentTrends = monthlyTrends,
                RecentSecurityCases = recentCases
            };

            return View(vm);
        }
    }
}
