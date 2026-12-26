using System.Linq;
using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Models;
using IT23_FINALPROJECT_MONTICALBO.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace IT23_FINALPROJECT_MONTICALBO.Controllers
{
    [Authorize]
    public class ReportsController : Controller
    {
        private readonly IReportService _reportService;
        private readonly UserManager<ApplicationUser> _userManager;

        public ReportsController(
            IReportService reportService,
            UserManager<ApplicationUser> userManager)
        {
            _reportService = reportService;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index(ReportFilterModel filter)
        {
            var analysts = await _userManager.GetUsersInRoleAsync("SOC Analyst");
            ViewBag.Analysts = analysts.Where(u => u.IsActive).ToList();

            var report = await _reportService.GenerateAnalyticsReportAsync(filter);
            ViewBag.Filter = filter;

            return View(report);
        }

        public async Task<IActionResult> Print(ReportFilterModel filter)
        {
            var report = await _reportService.GenerateAnalyticsReportAsync(filter);
            ViewBag.Filter = filter;
            return View(report);
        }

        [Authorize(Roles = "Administrator,System Administrator,IT Security Officer")]
        public async Task<IActionResult> ExportCasesPdf(ReportFilterModel filter)
        {
            var report = await _reportService.GenerateAnalyticsReportAsync(filter);
            var bytes = _reportService.GenerateCasesPdf(report.FilteredCases);
            var fileName = $"SOCdesk_Cases_Report_{System.DateTime.UtcNow:yyyyMMdd_HHmmss}.pdf";
            return File(bytes, "application/pdf", fileName);
        }

        [Authorize(Roles = "Administrator,System Administrator,IT Security Officer")]
        public async Task<IActionResult> ExportAlertsPdf(ReportFilterModel filter)
        {
            var report = await _reportService.GenerateAnalyticsReportAsync(filter);
            var bytes = _reportService.GenerateAlertsPdf(report.FilteredAlerts);
            var fileName = $"SOCdesk_Alerts_Report_{System.DateTime.UtcNow:yyyyMMdd_HHmmss}.pdf";
            return File(bytes, "application/pdf", fileName);
        }

        [Authorize(Roles = "Administrator,System Administrator,IT Security Officer")]
        public async Task<IActionResult> ExportSlaPdf(ReportFilterModel filter)
        {
            var report = await _reportService.GenerateAnalyticsReportAsync(filter);
            var bytes = _reportService.GenerateSlaBreachPdf(report.FilteredCases);
            var fileName = $"SOCdesk_SLA_Breach_Report_{System.DateTime.UtcNow:yyyyMMdd_HHmmss}.pdf";
            return File(bytes, "application/pdf", fileName);
        }
    }
}
