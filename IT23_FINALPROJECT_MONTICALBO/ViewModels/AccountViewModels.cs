using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace IT23_FINALPROJECT_MONTICALBO.ViewModels
{
    public class LoginViewModel
    {
        [Required(ErrorMessage = "Work email address is required.")]
        [EmailAddress(ErrorMessage = "Please enter a valid corporate email address.")]
        [Display(Name = "Corporate Email")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password is required.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Display(Name = "Remember this device")]
        public bool RememberMe { get; set; }

        public string? ReturnUrl { get; set; }
    }

    public class LoginWith2faViewModel
    {
        [Required(ErrorMessage = "Enter the 6-digit code from your authenticator app.")]
        [StringLength(7, ErrorMessage = "The verification code must be 6 digits.", MinimumLength = 6)]
        [DataType(DataType.Text)]
        [Display(Name = "Authenticator Verification Code")]
        public string TwoFactorCode { get; set; } = string.Empty;

        [Display(Name = "Trust this browser for 2FA")]
        public bool RememberMachine { get; set; }

        public bool RememberMe { get; set; }

        public string? ReturnUrl { get; set; }
    }

    public class LoginWithRecoveryCodeViewModel
    {
        [Required(ErrorMessage = "Enter one of your single-use recovery codes.")]
        [DataType(DataType.Text)]
        [Display(Name = "Recovery Code")]
        public string RecoveryCode { get; set; } = string.Empty;

        public string? ReturnUrl { get; set; }
    }

    public class TwoFactorSetupViewModel
    {
        public bool IsTwoFactorEnabled { get; set; }
        public bool HasAuthenticator { get; set; }
        public int RecoveryCodesLeft { get; set; }
        public string SharedKey { get; set; } = string.Empty;
        public string AuthenticatorUri { get; set; } = string.Empty;
        public string QrCodeSvg { get; set; } = string.Empty;
        public List<string>? RecoveryCodes { get; set; }

        [Required(ErrorMessage = "Enter the 6-digit code shown in your authenticator app.")]
        [StringLength(7, ErrorMessage = "Verification code must be 6 digits.", MinimumLength = 6)]
        [DataType(DataType.Text)]
        [Display(Name = "6-Digit Verification Code")]
        public string VerificationCode { get; set; } = string.Empty;
    }

    public class ChangePasswordViewModel
    {
        [Required]
        [DataType(DataType.Password)]
        [Display(Name = "Current Password")]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required]
        [StringLength(100, ErrorMessage = "The {0} must be at least {2} characters long.", MinimumLength = 6)]
        [DataType(DataType.Password)]
        [Display(Name = "New Password")]
        public string NewPassword { get; set; } = string.Empty;

        [DataType(DataType.Password)]
        [Display(Name = "Confirm New Password")]
        [Compare("NewPassword", ErrorMessage = "The new password and confirmation password do not match.")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}
