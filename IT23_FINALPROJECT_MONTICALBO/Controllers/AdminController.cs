using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Data;
using IT23_FINALPROJECT_MONTICALBO.Models;
using IT23_FINALPROJECT_MONTICALBO.Services;
using IT23_FINALPROJECT_MONTICALBO.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IT23_FINALPROJECT_MONTICALBO.Controllers
{
    [Authorize(Roles = "System Administrator")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly IWazuhService _wazuhService;
        private readonly IAuditService _auditService;

        public AdminController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            IWazuhService wazuhService,
            IAuditService auditService)
        {
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
            _wazuhService = wazuhService;
            _auditService = auditService;
        }

        public async Task<IActionResult> Dashboard()
        {
            var users = await _userManager.Users.ToListAsync();
            var totalUsers = users.Count;
            var activeUsers = users.Count(u => u.IsActive);
            var inactiveUsers = users.Count(u => !u.IsActive);

            var usersByRole = new Dictionary<string, int>();
            var roles = await _roleManager.Roles.ToListAsync();
            foreach (var role in roles)
            {
                var roleUsers = await _userManager.GetUsersInRoleAsync(role.Name ?? "");
                usersByRole[role.Name ?? ""] = roleUsers.Count;
            }

            var recentLogs = await _context.AuditLogs
                .Include(a => a.User)
                .OrderByDescending(a => a.TimestampUtc)
                .Take(10)
                .ToListAsync();

            var wazuhConfig = await _wazuhService.GetConfigurationAsync();

            var vm = new AdminDashboardViewModel
            {
                TotalUsers = totalUsers,
                ActiveUsers = activeUsers,
                InactiveUsers = inactiveUsers,
                UsersByRole = usersByRole,
                RecentAuditLogs = recentLogs,
                WazuhConfig = wazuhConfig
            };

            return View(vm);
        }

        public async Task<IActionResult> Users(string? search, string? role, bool? activeFilter)
        {
            var query = _userManager.Users.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(u =>
                    u.FullName.ToLower().Contains(term) ||
                    (u.Email != null && u.Email.ToLower().Contains(term)) ||
                    (u.Department != null && u.Department.ToLower().Contains(term)) ||
                    (u.RoleTitle != null && u.RoleTitle.ToLower().Contains(term)));
            }

            if (activeFilter.HasValue)
            {
                query = query.Where(u => u.IsActive == activeFilter.Value);
            }

            var usersList = await query.OrderByDescending(u => u.CreatedAtUtc).ToListAsync();
            var resultList = new List<UserItemViewModel>();

            foreach (var user in usersList)
            {
                var userRoles = await _userManager.GetRolesAsync(user);
                var userRole = userRoles.FirstOrDefault() ?? "Unassigned";

                if (!string.IsNullOrWhiteSpace(role) && userRole != role)
                {
                    continue;
                }

                resultList.Add(new UserItemViewModel
                {
                    Id = user.Id,
                    Email = user.Email ?? "",
                    FullName = user.FullName,
                    RoleTitle = user.RoleTitle,
                    Department = user.Department,
                    Role = userRole,
                    IsActive = user.IsActive,
                    CreatedAtUtc = user.CreatedAtUtc,
                    LastLoginAtUtc = user.LastLoginAtUtc
                });
            }

            var vm = new UserListViewModel
            {
                Users = resultList,
                Search = search,
                SelectedRole = role,
                ActiveFilter = activeFilter
            };

            return View(vm);
        }

        [HttpGet]
        public IActionResult CreateUser()
        {
            return View(new CreateUserViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateUser(CreateUserViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            if (model.Role == "System Administrator")
            {
                ModelState.AddModelError(nameof(model.Role), "System Administrator role cannot be assigned to new accounts.");
                return View(model);
            }

            var existing = await _userManager.FindByEmailAsync(model.Email);
            if (existing != null)
            {
                ModelState.AddModelError(nameof(model.Email), "A user account with this email address already exists.");
                return View(model);
            }

            var newUser = new ApplicationUser
            {
                UserName = model.Email,
                Email = model.Email,
                EmailConfirmed = true,
                FullName = model.FullName,
                RoleTitle = model.RoleTitle,
                Department = model.Department,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            };

            var createResult = await _userManager.CreateAsync(newUser, model.Password);
            if (!createResult.Succeeded)
            {
                foreach (var err in createResult.Errors)
                {
                    ModelState.AddModelError(string.Empty, err.Description);
                }
                return View(model);
            }

            if (!await _roleManager.RoleExistsAsync(model.Role))
            {
                await _roleManager.CreateAsync(new IdentityRole(model.Role));
            }
            await _userManager.AddToRoleAsync(newUser, model.Role);

            var currentUserId = _userManager.GetUserId(User);
            await _auditService.LogAsync(currentUserId, User.Identity?.Name, "UserCreated", "ApplicationUser", newUser.Id, $"Created user account '{newUser.Email}' assigned to role '{model.Role}'.", null);

            TempData["SuccessMessage"] = $"User account '{newUser.FullName}' was created successfully.";
            return RedirectToAction(nameof(Users));
        }

        [HttpGet]
        public async Task<IActionResult> EditUser(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                TempData["ErrorMessage"] = "User not found.";
                return RedirectToAction(nameof(Users));
            }

            var userRoles = await _userManager.GetRolesAsync(user);
            var vm = new EditUserViewModel
            {
                Id = user.Id,
                Email = user.Email ?? "",
                FullName = user.FullName,
                RoleTitle = user.RoleTitle,
                Department = user.Department,
                Role = userRoles.FirstOrDefault() ?? "SOC Analyst",
                IsActive = user.IsActive
            };

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditUser(EditUserViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await _userManager.FindByIdAsync(model.Id);
            if (user == null)
            {
                TempData["ErrorMessage"] = "User not found.";
                return RedirectToAction(nameof(Users));
            }

            user.FullName = model.FullName;
            user.RoleTitle = model.RoleTitle;
            user.Department = model.Department;
            user.IsActive = model.IsActive;

            var updateResult = await _userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                foreach (var err in updateResult.Errors)
                {
                    ModelState.AddModelError(string.Empty, err.Description);
                }
                return View(model);
            }

            var currentRoles = await _userManager.GetRolesAsync(user);
            var currentRole = currentRoles.FirstOrDefault();
            if (model.Role == "System Administrator" && currentRole != "System Administrator")
            {
                ModelState.AddModelError(nameof(model.Role), "Cannot assign the System Administrator role.");
                return View(model);
            }
            if (currentRole != model.Role)
            {
                if (currentRoles.Any())
                {
                    await _userManager.RemoveFromRolesAsync(user, currentRoles);
                }
                if (!await _roleManager.RoleExistsAsync(model.Role))
                {
                    await _roleManager.CreateAsync(new IdentityRole(model.Role));
                }
                await _userManager.AddToRoleAsync(user, model.Role);
            }

            var currentUserId = _userManager.GetUserId(User);
            await _auditService.LogAsync(currentUserId, User.Identity?.Name, "UserUpdated", "ApplicationUser", user.Id, $"Updated account details and role '{model.Role}' for user '{user.Email}'.", null);

            TempData["SuccessMessage"] = $"User '{user.FullName}' details have been updated successfully.";
            return RedirectToAction(nameof(Users));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleUserStatus(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                TempData["ErrorMessage"] = "User not found.";
                return RedirectToAction(nameof(Users));
            }

            var currentUserId = _userManager.GetUserId(User);
            if (user.Id == currentUserId)
            {
                TempData["ErrorMessage"] = "You cannot deactivate your own active System Administrator account.";
                return RedirectToAction(nameof(Users));
            }

            user.IsActive = !user.IsActive;
            await _userManager.UpdateAsync(user);

            var statusStr = user.IsActive ? "Activated" : "Deactivated";
            await _auditService.LogAsync(currentUserId, User.Identity?.Name, $"User{statusStr}", "ApplicationUser", user.Id, $"Account '{user.Email}' was {statusStr.ToLower()}.", null);

            TempData["SuccessMessage"] = $"Account '{user.FullName}' has been {statusStr.ToLower()} successfully.";
            return RedirectToAction(nameof(Users));
        }

        public async Task<IActionResult> AuditLogs(string? search, int page = 1)
        {
            const int pageSize = 25;
            var query = _context.AuditLogs.Include(a => a.User).AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(a =>
                    a.Action.ToLower().Contains(term) ||
                    a.EntityName.ToLower().Contains(term) ||
                    (a.Details != null && a.Details.ToLower().Contains(term)) ||
                    (a.UserEmail != null && a.UserEmail.ToLower().Contains(term)));
            }

            var totalCount = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
            page = Math.Max(1, Math.Min(page, Math.Max(1, totalPages)));

            var logs = await query
                .OrderByDescending(a => a.TimestampUtc)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Search = search;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalCount = totalCount;

            return View(logs);
        }
    }
}
