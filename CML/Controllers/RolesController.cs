using CML.Models;
using CML.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CML.Controllers
{
    [Authorize(Roles = "مدیر")]
    public class RolesController : Controller
    {
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly UserManager<ApplicationUser> _userManager;

        public RolesController(RoleManager<IdentityRole> roleManager, UserManager<ApplicationUser> userManager)
        {
            _roleManager = roleManager;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            ViewBag.Active = "active_roles";

            var roles = await _roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
            var roleList = new List<RoleVM>();

            foreach (var role in roles)
            {
                var usersInRole = await _userManager.GetUsersInRoleAsync(role.Name ?? "");
                roleList.Add(new RoleVM
                {
                    Id = role.Id,
                    Name = role.Name ?? "",
                    UsersCount = usersInRole.Count
                });
            }

            return View(roleList);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(string roleName)
        {
            if (string.IsNullOrWhiteSpace(roleName))
            {
                TempData["ErrorMessage"] = "نام نقش نمی‌تواند خالی باشد.";
                return RedirectToAction(nameof(Index));
            }

            roleName = roleName.Trim();
            if (await _roleManager.RoleExistsAsync(roleName))
            {
                TempData["ErrorMessage"] = "این نقش از قبل در سیستم وجود دارد.";
                return RedirectToAction(nameof(Index));
            }

            var result = await _roleManager.CreateAsync(new IdentityRole(roleName));
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = $"نقش «{roleName}» با موفقیت افزوده شد.";
            }
            else
            {
                TempData["ErrorMessage"] = string.Join(" | ", result.Errors.Select(e => e.Description));
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, string roleName)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(roleName))
            {
                TempData["ErrorMessage"] = "اطلاعات ارسالی نامعتبر است.";
                return RedirectToAction(nameof(Index));
            }

            var role = await _roleManager.FindByIdAsync(id);
            if (role == null)
            {
                TempData["ErrorMessage"] = "نقش مورد نظر یافت نشد.";
                return RedirectToAction(nameof(Index));
            }

            roleName = roleName.Trim();
            var existingWithSameName = await _roleManager.FindByNameAsync(roleName);
            if (existingWithSameName != null && existingWithSameName.Id != id)
            {
                TempData["ErrorMessage"] = "نقشی با این نام قبلاً ثبت شده است.";
                return RedirectToAction(nameof(Index));
            }

            var oldName = role.Name;
            role.Name = roleName;
            var result = await _roleManager.UpdateAsync(role);

            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = $"نام نقش از «{oldName}» به «{roleName}» تغییر یافت.";
            }
            else
            {
                TempData["ErrorMessage"] = string.Join(" | ", result.Errors.Select(e => e.Description));
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                TempData["ErrorMessage"] = "شناسه نقش نامعتبر است.";
                return RedirectToAction(nameof(Index));
            }

            var role = await _roleManager.FindByIdAsync(id);
            if (role == null)
            {
                TempData["ErrorMessage"] = "نقش مورد نظر یافت نشد.";
                return RedirectToAction(nameof(Index));
            }

            if (string.Equals(role.Name, "مدیر", StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = "نقش مدیر اصلی سیستم قابل حذف نمی‌باشد.";
                return RedirectToAction(nameof(Index));
            }

            var usersInRole = await _userManager.GetUsersInRoleAsync(role.Name ?? "");
            if (usersInRole.Count > 0)
            {
                TempData["ErrorMessage"] = $"امکان حذف نقش «{role.Name}» وجود ندارد زیرا {usersInRole.Count} کاربر به این نقش منتسب هستند. لطفاً ابتدا نقش این کاربران را تغییر دهید.";
                return RedirectToAction(nameof(Index));
            }

            var result = await _roleManager.DeleteAsync(role);
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = $"نقش «{role.Name}» با موفقیت حذف گردید.";
            }
            else
            {
                TempData["ErrorMessage"] = string.Join(" | ", result.Errors.Select(e => e.Description));
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
