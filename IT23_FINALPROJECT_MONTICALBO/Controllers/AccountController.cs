using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Models;
using IT23_FINALPROJECT_MONTICALBO.Services;
using IT23_FINALPROJECT_MONTICALBO.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace IT23_FINALPROJECT_MONTICALBO.Controllers
{
    public class AccountController : Controller
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IAuditService _auditService;
        private readonly UrlEncoder _urlEncoder;

        public AccountController(
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> userManager,
            IAuditService auditService,
            UrlEncoder urlEncoder)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _auditService = auditService;
            _urlEncoder = urlEncoder;
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity != null && User.Identity.IsAuthenticated)
            {
                return RedirectToUserDashboard();
            }

            ViewData["ReturnUrl"] = returnUrl;
            return View(new LoginViewModel { ReturnUrl = returnUrl });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null)
            {
                ModelState.AddModelError(string.Empty, "Invalid login credentials. Please verify your email and password.");
                return View(model);
            }

            if (!user.IsActive)
            {
                ModelState.AddModelError(string.Empty, "This user account has been deactivated. Please contact your System Administrator.");
                return View(model);
            }

            var result = await _signInManager.PasswordSignInAsync(user.UserName ?? model.Email, model.Password, model.RememberMe, lockoutOnFailure: false);
            if (result.Succeeded)
            {
                user.LastLoginAtUtc = DateTime.UtcNow;
                await _userManager.UpdateAsync(user);

                var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
                await _auditService.LogAsync(user.Id, user.Email, "UserLogin", "ApplicationUser", user.Id, "User authenticated successfully.", ip);

                if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                {
                    return Redirect(model.ReturnUrl);
                }

                return await RedirectToRoleDashboardAsync(user);
            }

            if (result.RequiresTwoFactor)
            {
                return RedirectToAction(nameof(LoginWith2fa), new { returnUrl = model.ReturnUrl, rememberMe = model.RememberMe });
            }

            if (result.IsLockedOut)
            {
                ModelState.AddModelError(string.Empty, "This account is temporarily locked. Please try again later.");
                return View(model);
            }

            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return View(model);
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> LoginWith2fa(bool rememberMe = false, string? returnUrl = null)
        {
            var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
            if (user == null)
            {
                TempData["ErrorMessage"] = "Your two-factor authentication session expired. Please sign in again.";
                return RedirectToAction(nameof(Login), new { returnUrl });
            }

            return View(new LoginWith2faViewModel
            {
                RememberMe = rememberMe,
                ReturnUrl = returnUrl
            });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LoginWith2fa(LoginWith2faViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
            if (user == null)
            {
                TempData["ErrorMessage"] = "Your two-factor authentication session expired. Please sign in again.";
                return RedirectToAction(nameof(Login), new { returnUrl = model.ReturnUrl });
            }

            if (!user.IsActive)
            {
                ModelState.AddModelError(string.Empty, "This user account has been deactivated.");
                return View(model);
            }

            var authenticatorCode = model.TwoFactorCode.Replace(" ", string.Empty).Replace("-", string.Empty);
            var result = await _signInManager.TwoFactorAuthenticatorSignInAsync(authenticatorCode, model.RememberMe, model.RememberMachine);

            if (result.Succeeded)
            {
                user.LastLoginAtUtc = DateTime.UtcNow;
                await _userManager.UpdateAsync(user);

                var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
                await _auditService.LogAsync(user.Id, user.Email, "UserLogin2fa", "ApplicationUser", user.Id, "User authenticated via TOTP Authenticator 2FA.", ip);

                if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                {
                    return Redirect(model.ReturnUrl);
                }

                return await RedirectToRoleDashboardAsync(user);
            }

            if (result.IsLockedOut)
            {
                ModelState.AddModelError(string.Empty, "Account temporarily locked due to repeated invalid verification attempts.");
                return View(model);
            }

            ModelState.AddModelError(nameof(model.TwoFactorCode), "Invalid authenticator verification code. Please check the 6-digit code and try again.");
            return View(model);
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> LoginWithRecoveryCode(string? returnUrl = null)
        {
            var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
            if (user == null)
            {
                TempData["ErrorMessage"] = "Unable to verify two-factor session. Please sign in again.";
                return RedirectToAction(nameof(Login), new { returnUrl });
            }

            return View(new LoginWithRecoveryCodeViewModel { ReturnUrl = returnUrl });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LoginWithRecoveryCode(LoginWithRecoveryCodeViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
            if (user == null)
            {
                TempData["ErrorMessage"] = "Unable to verify two-factor session. Please sign in again.";
                return RedirectToAction(nameof(Login), new { returnUrl = model.ReturnUrl });
            }

            var recoveryCode = model.RecoveryCode.Replace(" ", string.Empty);
            var result = await _signInManager.TwoFactorRecoveryCodeSignInAsync(recoveryCode);

            if (result.Succeeded)
            {
                user.LastLoginAtUtc = DateTime.UtcNow;
                await _userManager.UpdateAsync(user);

                var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
                await _auditService.LogAsync(user.Id, user.Email, "UserLoginRecoveryCode", "ApplicationUser", user.Id, "User authenticated using a single-use 2FA recovery code.", ip);

                if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                {
                    return Redirect(model.ReturnUrl);
                }

                return await RedirectToRoleDashboardAsync(user);
            }

            ModelState.AddModelError(nameof(model.RecoveryCode), "Invalid recovery code entered.");
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user != null)
            {
                await _auditService.LogAsync(user.Id, user.Email, "UserLogout", "ApplicationUser", user.Id, "User signed out.", HttpContext.Connection.RemoteIpAddress?.ToString());
            }

            await _signInManager.SignOutAsync();
            return RedirectToAction("Login", "Account");
        }

        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }

        [HttpGet]
        [Authorize]
        public IActionResult ChangePassword()
        {
            return View(new ChangePasswordViewModel());
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Login");
            }

            var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
            if (result.Succeeded)
            {
                await _signInManager.RefreshSignInAsync(user);
                await _auditService.LogAsync(user.Id, user.Email, "PasswordChanged", "ApplicationUser", user.Id, "User updated their password.", null);
                TempData["SuccessMessage"] = "Your password has been changed successfully.";
                return RedirectToUserDashboard();
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> TwoFactorAuthentication()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction(nameof(Login));

            var vm = await BuildTwoFactorViewModelAsync(user);
            if (TempData["RecoveryCodes"] is string[] codes)
            {
                vm.RecoveryCodes = codes.ToList();
            }

            return View(vm);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EnableAuthenticator(TwoFactorSetupViewModel model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction(nameof(Login));

            if (!ModelState.IsValid)
            {
                var reloadVm = await BuildTwoFactorViewModelAsync(user);
                reloadVm.VerificationCode = model.VerificationCode;
                return View(nameof(TwoFactorAuthentication), reloadVm);
            }

            var verificationCode = model.VerificationCode.Replace(" ", string.Empty).Replace("-", string.Empty);
            var is2faTokenValid = await _userManager.VerifyTwoFactorTokenAsync(
                user,
                _userManager.Options.Tokens.AuthenticatorTokenProvider,
                verificationCode);

            if (!is2faTokenValid)
            {
                ModelState.AddModelError(nameof(model.VerificationCode), "Verification code is invalid or expired. Ensure your device clock is synced and enter the current 6-digit code.");
                var reloadVm = await BuildTwoFactorViewModelAsync(user);
                reloadVm.VerificationCode = model.VerificationCode;
                return View(nameof(TwoFactorAuthentication), reloadVm);
            }

            await _userManager.SetTwoFactorEnabledAsync(user, true);
            await _signInManager.RefreshSignInAsync(user);

            var recoveryCodes = await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
            TempData["RecoveryCodes"] = recoveryCodes?.ToArray() ?? Array.Empty<string>();
            TempData["SuccessMessage"] = "Two-Factor Authentication (Authenticator App) is now active on your account.";

            await _auditService.LogAsync(user.Id, user.Email, "TwoFactorEnabled", "ApplicationUser", user.Id, "User enabled TOTP Authenticator 2FA.", HttpContext.Connection.RemoteIpAddress?.ToString());
            return RedirectToAction(nameof(TwoFactorAuthentication));
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DisableTwoFactor()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction(nameof(Login));

            var disableResult = await _userManager.SetTwoFactorEnabledAsync(user, false);
            if (!disableResult.Succeeded)
            {
                TempData["ErrorMessage"] = "Unexpected error disabling two-factor authentication.";
                return RedirectToAction(nameof(TwoFactorAuthentication));
            }

            await _signInManager.RefreshSignInAsync(user);
            await _auditService.LogAsync(user.Id, user.Email, "TwoFactorDisabled", "ApplicationUser", user.Id, "User disabled TOTP Authenticator 2FA.", HttpContext.Connection.RemoteIpAddress?.ToString());

            TempData["SuccessMessage"] = "Two-Factor Authentication has been disabled for your account.";
            return RedirectToAction(nameof(TwoFactorAuthentication));
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetAuthenticator()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction(nameof(Login));

            await _userManager.SetTwoFactorEnabledAsync(user, false);
            await _userManager.ResetAuthenticatorKeyAsync(user);
            await _signInManager.RefreshSignInAsync(user);
            await _auditService.LogAsync(user.Id, user.Email, "AuthenticatorReset", "ApplicationUser", user.Id, "User reset their TOTP authenticator secret key.", HttpContext.Connection.RemoteIpAddress?.ToString());

            TempData["SuccessMessage"] = "Your authenticator secret key has been regenerated. Scan the new QR code to re-enable 2FA.";
            return RedirectToAction(nameof(TwoFactorAuthentication));
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GenerateRecoveryCodes()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction(nameof(Login));

            if (!await _userManager.GetTwoFactorEnabledAsync(user))
            {
                TempData["ErrorMessage"] = "Enable Two-Factor Authentication before generating recovery codes.";
                return RedirectToAction(nameof(TwoFactorAuthentication));
            }

            var recoveryCodes = await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
            TempData["RecoveryCodes"] = recoveryCodes?.ToArray() ?? Array.Empty<string>();
            TempData["SuccessMessage"] = "Generated 10 new single-use recovery codes. Store them securely.";

            await _auditService.LogAsync(user.Id, user.Email, "RecoveryCodesGenerated", "ApplicationUser", user.Id, "User generated fresh 2FA backup recovery codes.", HttpContext.Connection.RemoteIpAddress?.ToString());
            return RedirectToAction(nameof(TwoFactorAuthentication));
        }

        private async Task<TwoFactorSetupViewModel> BuildTwoFactorViewModelAsync(ApplicationUser user)
        {
            var unformattedKey = await _userManager.GetAuthenticatorKeyAsync(user);
            if (string.IsNullOrEmpty(unformattedKey))
            {
                await _userManager.ResetAuthenticatorKeyAsync(user);
                unformattedKey = await _userManager.GetAuthenticatorKeyAsync(user);
            }

            var email = await _userManager.GetEmailAsync(user) ?? user.UserName ?? "user@socdesk.local";
            var uri = string.Format(
                CultureInfo.InvariantCulture,
                "otpauth://totp/{0}:{1}?secret={2}&issuer={0}&digits=6",
                _urlEncoder.Encode("SOCdesk"),
                _urlEncoder.Encode(email),
                unformattedKey);

            return new TwoFactorSetupViewModel
            {
                IsTwoFactorEnabled = await _userManager.GetTwoFactorEnabledAsync(user),
                HasAuthenticator = !string.IsNullOrEmpty(unformattedKey),
                RecoveryCodesLeft = await _userManager.CountRecoveryCodesAsync(user),
                SharedKey = FormatKey(unformattedKey ?? string.Empty),
                AuthenticatorUri = uri,
                QrCodeSvg = QrCodeSvgGenerator.GenerateSvg(uri, 200)
            };
        }

        private static string FormatKey(string unformattedKey)
        {
            var result = new StringBuilder();
            int currentPosition = 0;
            while (currentPosition + 4 < unformattedKey.Length)
            {
                result.Append(unformattedKey.AsSpan(currentPosition, 4)).Append(' ');
                currentPosition += 4;
            }
            if (currentPosition < unformattedKey.Length)
            {
                result.Append(unformattedKey.AsSpan(currentPosition));
            }
            return result.ToString().ToLowerInvariant();
        }

        private IActionResult RedirectToUserDashboard()
        {
            if (User.IsInRole("System Administrator"))
                return RedirectToAction("Dashboard", "Admin");
            if (User.IsInRole("Administrator"))
                return RedirectToAction("Dashboard", "SocLead");
            if (User.IsInRole("SOC Analyst"))
                return RedirectToAction("Dashboard", "Analyst");
            if (User.IsInRole("IT Security Officer"))
                return RedirectToAction("Dashboard", "SecurityOfficer");

            return RedirectToAction("Index", "Home");
        }

        private async Task<IActionResult> RedirectToRoleDashboardAsync(ApplicationUser user)
        {
            var roles = await _userManager.GetRolesAsync(user);

            if (roles.Contains("System Administrator"))
                return RedirectToAction("Dashboard", "Admin");
            if (roles.Contains("Administrator"))
                return RedirectToAction("Dashboard", "SocLead");
            if (roles.Contains("SOC Analyst"))
                return RedirectToAction("Dashboard", "Analyst");
            if (roles.Contains("IT Security Officer"))
                return RedirectToAction("Dashboard", "SecurityOfficer");

            return RedirectToAction("Index", "Home");
        }
    }
}
