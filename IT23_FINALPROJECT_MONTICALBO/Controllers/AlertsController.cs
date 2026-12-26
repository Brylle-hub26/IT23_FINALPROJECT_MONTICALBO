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
    public class AlertsController : Controller
    {
        private readonly IAlertService _alertService;
        private readonly IWazuhService _wazuhService;
        private readonly INetworkDetectionService _networkDetectionService;
        private readonly UserManager<ApplicationUser> _userManager;

        public AlertsController(
            IAlertService alertService,
            IWazuhService wazuhService,
            INetworkDetectionService networkDetectionService,
            UserManager<ApplicationUser> userManager)
        {
            _alertService = alertService;
            _wazuhService = wazuhService;
            _networkDetectionService = networkDetectionService;
            _userManager = userManager;
        }

        [Authorize(Roles = "Administrator,System Administrator,IT Security Officer")]
        public async Task<IActionResult> Index(
            string? search,
            AlertCategory? category,
            SeverityLevel? severity,
            AlertStatus? status,
            DateTime? fromDate,
            DateTime? toDate,
            int page = 1)
        {
            var snapshot = _networkDetectionService.GetCurrentSnapshot();
            if (!snapshot.LastScanUtc.HasValue)
            {
                var scanResult = await _networkDetectionService.ScanNetworkAndDetectThreatsAsync(
                    _userManager.GetUserId(User),
                    isAutomatic: true);
                snapshot = scanResult.Snapshot;
            }

            const int pageSize = 15;
            var query = _alertService.GetAlertsQueryable(search, category, severity, status, fromDate, toDate);

            var totalCount = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
            page = Math.Max(1, Math.Min(page, Math.Max(1, totalPages)));

            var alerts = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var vm = new AlertListViewModel
            {
                Alerts = alerts,
                Search = search,
                Category = category,
                Severity = severity,
                Status = status,
                FromDate = fromDate,
                ToDate = toDate,
                CurrentPage = page,
                TotalPages = totalPages,
                TotalCount = totalCount,
                NetworkMonitor = snapshot
            };

            return View(vm);
        }

        public async Task<IActionResult> Details(int id)
        {
            var alert = await _alertService.GetAlertByIdAsync(id);
            if (alert == null)
            {
                TempData["ErrorMessage"] = "Alert not found.";
                return RedirectToAction(nameof(Index));
            }

            var analysts = await _userManager.GetUsersInRoleAsync("SOC Analyst");
            ViewBag.Analysts = analysts.Where(u => u.IsActive).ToList();

            return View(alert);
        }

        [HttpGet]
        [Authorize(Roles = "Administrator,System Administrator")]
        public IActionResult Create()
        {
            return View(new CreateAlertViewModel());
        }

        [HttpPost]
        [Authorize(Roles = "Administrator,System Administrator")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateAlertViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var currentUserId = _userManager.GetUserId(User) ?? "";
            var alert = new Alert
            {
                Title = model.Title,
                Description = model.Description,
                Category = model.Category,
                Severity = model.Severity,
                SourceIp = model.SourceIp,
                DestinationIp = model.DestinationIp,
                AffectedHost = model.AffectedHost,
                DetectionTimestamp = DateTime.UtcNow,
                AlertSource = "Manual",
                Status = AlertStatus.New,
                IsConvertedToCase = false
            };

            var created = await _alertService.CreateAlertAsync(alert, currentUserId);
            TempData["SuccessMessage"] = $"Alert #{created.AlertId} created successfully.";
            return RedirectToAction(nameof(Details), new { id = created.AlertId });
        }

        [HttpGet]
        [Authorize(Roles = "Administrator,System Administrator")]
        public async Task<IActionResult> Edit(int id)
        {
            var alert = await _alertService.GetAlertByIdAsync(id);
            if (alert == null)
            {
                TempData["ErrorMessage"] = "Alert not found.";
                return RedirectToAction(nameof(Index));
            }

            return View(alert);
        }

        [HttpPost]
        [Authorize(Roles = "Administrator,System Administrator")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Alert model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var currentUserId = _userManager.GetUserId(User) ?? "";
            var updated = await _alertService.UpdateAlertAsync(model, currentUserId);
            if (!updated)
            {
                TempData["ErrorMessage"] = "Failed to update alert. Alert may not exist.";
                return RedirectToAction(nameof(Index));
            }

            TempData["SuccessMessage"] = "Alert details updated successfully.";
            return RedirectToAction(nameof(Details), new { id = model.AlertId });
        }

        [HttpPost]
        [Authorize(Roles = "Administrator,System Administrator")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var currentUserId = _userManager.GetUserId(User) ?? "";
            var result = await _alertService.DeleteAlertAsync(id, currentUserId);

            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
            }
            else
            {
                TempData["ErrorMessage"] = result.Message;
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [Authorize(Roles = "Administrator")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConvertToCase(int alertId, string? analystId)
        {
            var currentUserId = _userManager.GetUserId(User) ?? "";
            var result = await _alertService.ConvertToCaseAsync(alertId, currentUserId, analystId);

            if (result.Success && result.CaseId.HasValue)
            {
                TempData["SuccessMessage"] = result.Message;
                return RedirectToAction("Details", "Cases", new { id = result.CaseId.Value });
            }

            TempData["ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Details), new { id = alertId });
        }

        [HttpPost]
        [Authorize(Roles = "Administrator,System Administrator")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ScanNetwork()
        {
            var currentUserId = _userManager.GetUserId(User);
            var result = await _networkDetectionService.ScanNetworkAndDetectThreatsAsync(currentUserId, isAutomatic: false);

            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
            }
            else
            {
                TempData["ErrorMessage"] = result.Message;
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        [Authorize(Roles = "Administrator,System Administrator,IT Security Officer")]
        public async Task<IActionResult> LiveStatus()
        {
            var snapshot = _networkDetectionService.GetCurrentSnapshot();
            var activeCount = await _alertService.GetAlertsQueryable(null, null, null, null, null, null).CountAsync();
            var latestAlertId = await _alertService.GetAlertsQueryable(null, null, null, null, null, null)
                .Select(a => (int?)a.AlertId)
                .FirstOrDefaultAsync() ?? 0;

            return Json(new
            {
                lastScanUtc = snapshot.LastScanUtc?.ToString("yyyy-MM-dd HH:mm:ss 'UTC'") ?? "Pending",
                totalDevices = snapshot.TotalDevicesDetected,
                suspiciousDevices = snapshot.SuspiciousDeviceCount,
                activeAlertsCount = activeCount,
                latestAlertId = latestAlertId,
                summary = snapshot.LastScanSummary
            });
        }

        [HttpPost]
        [Authorize(Roles = "Administrator,System Administrator,IT Security Officer")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Archive(int id, string? returnUrl)
        {
            var currentUserId = _userManager.GetUserId(User) ?? "";
            var (success, message) = await _alertService.ArchiveAlertAsync(id, currentUserId);
            if (success) TempData["SuccessMessage"] = message;
            else TempData["ErrorMessage"] = message;

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);

            return RedirectToAction("Archives", "Cases", new { tab = "alerts" });
        }

        [HttpPost]
        [Authorize(Roles = "Administrator,System Administrator,IT Security Officer")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Unarchive(int id, string? returnUrl)
        {
            var currentUserId = _userManager.GetUserId(User) ?? "";
            var (success, message) = await _alertService.UnarchiveAlertAsync(id, currentUserId);
            if (success) TempData["SuccessMessage"] = message;
            else TempData["ErrorMessage"] = message;

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);

            return RedirectToAction("Archives", "Cases", new { tab = "alerts" });
        }
    }
}
