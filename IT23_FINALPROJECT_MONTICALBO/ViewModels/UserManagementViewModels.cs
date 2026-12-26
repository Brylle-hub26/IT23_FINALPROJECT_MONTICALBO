using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using IT23_FINALPROJECT_MONTICALBO.Models;

namespace IT23_FINALPROJECT_MONTICALBO.ViewModels
{
    public class UserItemViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string? RoleTitle { get; set; }
        public string? Department { get; set; }
        public string Role { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public System.DateTime CreatedAtUtc { get; set; }
        public System.DateTime? LastLoginAtUtc { get; set; }
    }

    public class UserListViewModel
    {
        public List<UserItemViewModel> Users { get; set; } = new();
        public string? Search { get; set; }
        public string? SelectedRole { get; set; }
        public bool? ActiveFilter { get; set; }
    }

    public class CreateUserViewModel
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        [Display(Name = "Full Name")]
        public string FullName { get; set; } = string.Empty;

        [MaxLength(100)]
        [Display(Name = "Job / Role Title")]
        public string? RoleTitle { get; set; }

        [MaxLength(100)]
        public string? Department { get; set; }

        [Required]
        [Display(Name = "System Role")]
        public string Role { get; set; } = "SOC Analyst";

        [Required]
        [StringLength(100, MinimumLength = 6)]
        [DataType(DataType.Password)]
        public string Password { get; set; } = "Password123!";

        [DataType(DataType.Password)]
        [Compare("Password", ErrorMessage = "Password and confirmation do not match.")]
        public string ConfirmPassword { get; set; } = "Password123!";
    }

    public class EditUserViewModel
    {
        [Required]
        public string Id { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        [Display(Name = "Full Name")]
        public string FullName { get; set; } = string.Empty;

        [MaxLength(100)]
        [Display(Name = "Job / Role Title")]
        public string? RoleTitle { get; set; }

        [MaxLength(100)]
        public string? Department { get; set; }

        [Required]
        [Display(Name = "System Role")]
        public string Role { get; set; } = string.Empty;

        [Display(Name = "Account Is Active")]
        public bool IsActive { get; set; }
    }
}
