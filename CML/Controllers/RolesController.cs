using CML.Context;
using CML.Models;
using CML.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CML.Controllers
{
    [Authorize(Roles = "مدیر کل,مدیر سایت")]
    public class RolesController : Controller
    {
        private static readonly string[] ProtectedSystemRoles = ["مدیر کل", "مدیر سایت"];

        private readonly AppDbContext _context;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly UserManager<ApplicationUser> _userManager;

        public RolesController(
            AppDbContext context,
            RoleManager<IdentityRole> roleManager,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _roleManager = roleManager;
            _userManager = userManager;
        }

        [HttpGet]
        public IActionResult Index()
        {
            return RedirectToAction("Index", "Settings", new { tab = "roles" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(string roleName)
        {
            if (string.IsNullOrWhiteSpace(roleName))
            {
                TempData["ErrorMessage"] = "نام نقش نمی‌تواند خالی باشد.";
                return RedirectToAction("Index", "Settings", new { tab = "roles" });
            }

            roleName = roleName.Trim();
            if (await _roleManager.RoleExistsAsync(roleName))
            {
                TempData["ErrorMessage"] = "این نقش از قبل در سیستم وجود دارد.";
                return RedirectToAction("Index", "Settings", new { tab = "roles" });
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

            return RedirectToAction("Index", "Settings", new { tab = "roles" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, string roleName)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(roleName))
            {
                TempData["ErrorMessage"] = "اطلاعات ارسالی نامعتبر است.";
                return RedirectToAction("Index", "Settings", new { tab = "roles" });
            }

            var role = await _roleManager.FindByIdAsync(id);
            if (role == null)
            {
                TempData["ErrorMessage"] = "نقش مورد نظر یافت نشد.";
                return RedirectToAction("Index", "Settings", new { tab = "roles" });
            }

            if (ProtectedSystemRoles.Contains(role.Name, StringComparer.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = $"نقش سیستمی «{role.Name}» ثابت بوده و قابل ویرایش نمی‌باشد.";
                return RedirectToAction("Index", "Settings", new { tab = "roles" });
            }

            roleName = roleName.Trim();
            if (ProtectedSystemRoles.Contains(roleName, StringComparer.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = $"نام «{roleName}» به عنوان نقش اختصاصی سامانه محفوظ است.";
                return RedirectToAction("Index", "Settings", new { tab = "roles" });
            }

            var existingWithSameName = await _roleManager.FindByNameAsync(roleName);
            if (existingWithSameName != null && existingWithSameName.Id != id)
            {
                TempData["ErrorMessage"] = "نقشی با این نام قبلاً ثبت شده است.";
                return RedirectToAction("Index", "Settings", new { tab = "roles" });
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

            return RedirectToAction("Index", "Settings", new { tab = "roles" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                TempData["ErrorMessage"] = "شناسه نقش نامعتبر است.";
                return RedirectToAction("Index", "Settings", new { tab = "roles" });
            }

            var role = await _roleManager.FindByIdAsync(id);
            if (role == null)
            {
                TempData["ErrorMessage"] = "نقش مورد نظر یافت نشد.";
                return RedirectToAction("Index", "Settings", new { tab = "roles" });
            }

            if (ProtectedSystemRoles.Contains(role.Name, StringComparer.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = $"نقش سیستمی «{role.Name}» قابل حذف نمی‌باشد.";
                return RedirectToAction("Index", "Settings", new { tab = "roles" });
            }

            var usersInRole = await _userManager.GetUsersInRoleAsync(role.Name ?? "");
            if (usersInRole.Count > 0)
            {
                TempData["ErrorMessage"] = $"امکان حذف نقش «{role.Name}» وجود ندارد زیرا {usersInRole.Count} کاربر به این نقش منتسب هستند. لطفاً ابتدا نقش این کاربران را تغییر دهید.";
                return RedirectToAction("Index", "Settings", new { tab = "roles" });
            }

            await CleanupRoleHierarchyAsync(id);

            var result = await _roleManager.DeleteAsync(role);
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = $"نقش «{role.Name}» با موفقیت حذف گردید.";
            }
            else
            {
                TempData["ErrorMessage"] = string.Join(" | ", result.Errors.Select(e => e.Description));
            }

            return RedirectToAction("Index", "Settings", new { tab = "roles" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkDelete(List<string> selectedRoleIds)
        {
            if (selectedRoleIds == null || selectedRoleIds.Count == 0)
            {
                TempData["ErrorMessage"] = "هیچ نقشی برای حذف گروهی انتخاب نشده است.";
                return RedirectToAction("Index", "Settings", new { tab = "roles" });
            }

            var roles = await _roleManager.Roles.Where(r => selectedRoleIds.Contains(r.Id)).ToListAsync();
            int deletedCount = 0;
            var skippedRoles = new List<string>();

            foreach (var role in roles)
            {
                if (ProtectedSystemRoles.Contains(role.Name, StringComparer.OrdinalIgnoreCase))
                {
                    skippedRoles.Add($"«{role.Name}» (نقش سیستمی)");
                    continue;
                }

                var usersInRole = await _userManager.GetUsersInRoleAsync(role.Name ?? "");
                if (usersInRole.Count > 0)
                {
                    skippedRoles.Add($"«{role.Name}» ({usersInRole.Count} کاربر منتسب)");
                    continue;
                }

                await CleanupRoleHierarchyAsync(role.Id);

                var result = await _roleManager.DeleteAsync(role);
                if (result.Succeeded)
                {
                    deletedCount++;
                }
            }

            if (deletedCount > 0)
            {
                TempData["SuccessMessage"] = $"تعداد {deletedCount} نقش با موفقیت حذف گردید.";
            }

            if (skippedRoles.Count > 0)
            {
                string skippedMsg = $"امکان حذف موارد زیر به دلیل سیستمی بودن یا داشتن کاربر فعال وجود نداشت: {string.Join("، ", skippedRoles)}.";
                TempData["ErrorMessage"] = (TempData["ErrorMessage"] != null ? TempData["ErrorMessage"] + " | " : "") + skippedMsg;
            }

            return RedirectToAction("Index", "Settings", new { tab = "roles" });
        }

        private async Task CleanupRoleHierarchyAsync(string roleId)
        {
            var rh = await _context.RoleHierarchies.FirstOrDefaultAsync(r => r.RoleId == roleId);
            if (rh != null) _context.RoleHierarchies.Remove(rh);

            var childHierarchies = await _context.RoleHierarchies.Where(r => r.ParentRoleId == roleId).ToListAsync();
            foreach (var ch in childHierarchies)
            {
                ch.ParentRoleId = null;
            }

            if (rh != null || childHierarchies.Count > 0)
            {
                await _context.SaveChangesAsync();
            }
        }
    }
}
