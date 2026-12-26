using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Models;
using IT23_FINALPROJECT_MONTICALBO.Services;
using IT23_FINALPROJECT_MONTICALBO.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace IT23_FINALPROJECT_MONTICALBO.Controllers
{
    [Authorize(Roles = "System Administrator")]
    public class SettingsController : Controller
    {
        private readonly IWazuhService _wazuhService;
        private readonly IAuditService _auditService;
        private readonly UserManager<ApplicationUser> _userManager;

        public SettingsController(
            IWazuhService wazuhService,
            IAuditService auditService,
            UserManager<ApplicationUser> userManager)
        {
            _wazuhService = wazuhService;
            _auditService = auditService;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var config = await _wazuhService.GetConfigurationAsync();
            var vm = new WazuhSettingsViewModel
            {
                ServerUrl = config.ServerUrl,
                ApiPort = config.ApiPort,
                Username = config.Username,
                VerifySsl = config.VerifySsl,
                EnableDemoMode = config.EnableDemoMode,
                SyncStatus = config.SyncStatus,
                LastSyncUtc = config.LastSyncUtc,
                LastErrorMessage = config.LastErrorMessage
            };

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveWazuh(WazuhSettingsViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View("Index", model);
            }

            var config = new WazuhConfiguration
            {
                ServerUrl = model.ServerUrl,
                ApiPort = model.ApiPort,
                Username = model.Username,
                EncryptedPassword = model.Password,
                VerifySsl = model.VerifySsl,
                EnableDemoMode = model.EnableDemoMode
            };

            await _wazuhService.SaveConfigurationAsync(config);

            var currentUserId = _userManager.GetUserId(User);
            await _auditService.LogAsync(currentUserId, User.Identity?.Name, "WazuhSettingsUpdated", "WazuhConfiguration", "1", $"Wazuh server set to {model.ServerUrl}:{model.ApiPort}. Demo mode: {model.EnableDemoMode}.", null);

            TempData["SuccessMessage"] = "Wazuh integration settings have been saved successfully.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TestConnection()
        {
            var success = await _wazuhService.TestConnectionAsync();
            if (success)
            {
                TempData["SuccessMessage"] = "Wazuh API connectivity test succeeded! Connection is healthy.";
            }
            else
            {
                TempData["ErrorMessage"] = "Wazuh API connectivity test failed. Please verify the server URL, port, and credentials or enable Demo Mode.";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
