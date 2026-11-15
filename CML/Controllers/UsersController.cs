using CML.Models;
using CML.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CML.Controllers
{
    [Authorize(Roles = "مدیر کل,مدیر سایت,مدیر")]
    public class UsersController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public UsersController(UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager)
        {
            _userManager = userManager;
            _roleManager = roleManager;
        }

        [HttpGet]
        public IActionResult Index()
        {
            return RedirectToAction("Index", "Settings", new { tab = "users" });
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            ViewBag.Active = "active_users";
            var roles = await _roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
            ViewBag.Roles = roles
                .Where(r => r.Name != "مدیر کل" && r.Name != "مدیر")
                .Select(r => new SelectListItem { Value = r.Name, Text = r.Name })
                .ToList();
            return View(new RegisterVM { Username = "", Password = "", FirstName = "", LastName = "", NationalCode = "", Email = "", PhoneNumber = "", RoleStr = "" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(RegisterVM model)
        {
            if (ModelState.IsValid)
            {
                var existUser = await _userManager.FindByNameAsync(model.Username);
                if (existUser != null)
                {
                    ModelState.AddModelError("Username", "این نام کاربری از قبل در سامانه ثبت شده است.");
                }
                else
                {
                    var existNationalCode = await _userManager.Users.AnyAsync(u => u.NationalCode == model.NationalCode);
                    if (existNationalCode)
                    {
                        ModelState.AddModelError("NationalCode", "این کد ملی از قبل در سامانه ثبت شده است.");
                    }
                    else
                    {
                        var user = new ApplicationUser
                        {
                            UserName = model.Username.Trim(),
                            FirstName = model.FirstName.Trim(),
                            LastName = model.LastName.Trim(),
                            Email = model.Email.Trim(),
                            PhoneNumber = model.PhoneNumber.Trim(),
                            NationalCode = model.NationalCode.Trim(),
                            IsActive = true,
                            IsDeleted = false
                        };

                        var result = await _userManager.CreateAsync(user, model.Password);
                        if (result.Succeeded)
                        {
                            // نقش «مدیر کل» به هیچ کاربر جدیدی داده نمی‌شود (مخصوص کاربر admin)
                            var targetRole = (!string.IsNullOrWhiteSpace(model.RoleStr) && model.RoleStr != "مدیر کل" && model.RoleStr != "مدیر")
                                ? model.RoleStr
                                : "کاربر";

                            if (await _roleManager.RoleExistsAsync(targetRole))
                            {
                                await _userManager.AddToRoleAsync(user, targetRole);
                            }
                            TempData["SuccessMessage"] = $"کاربر «{user.FirstName} {user.LastName}» با موفقیت افزوده شد.";
                            return RedirectToAction("Index", "Settings", new { tab = "users" });
                        }

                        foreach (var error in result.Errors)
                        {
                            ModelState.AddModelError("", error.Description);
                        }
                    }
                }
            }

            ViewBag.Active = "active_users";
            var allRoles = await _roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
            ViewBag.Roles = allRoles
                .Where(r => r.Name != "مدیر کل" && r.Name != "مدیر")
                .Select(r => new SelectListItem { Value = r.Name, Text = r.Name })
                .ToList();
            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                TempData["ErrorMessage"] = "شناسه کاربر نامعتبر است.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            var user = await _userManager.FindByIdAsync(id);
            if (user == null || user.IsDeleted)
            {
                TempData["ErrorMessage"] = "کاربر مورد نظر یافت نشد.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            var currentLoggedInUser = await _userManager.GetUserAsync(User);
            var isCurrentLoggedInUser = currentLoggedInUser != null && currentLoggedInUser.Id == user.Id;
            var isAdminUser = string.Equals(user.UserName, "admin", StringComparison.OrdinalIgnoreCase);

            // اطلاعات مدیر کل (admin) فقط و فقط توسط خود مدیر کل قابل ویرایش است
            if (isAdminUser && !isCurrentLoggedInUser)
            {
                TempData["ErrorMessage"] = "اطلاعات و مشخصات حساب کاربری مدیر کل (admin) تنها توسط خود شخص مدیر کل قابل ویرایش است.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            var canEditRole = !isCurrentLoggedInUser && !isAdminUser;

            if (isAdminUser && (!user.IsActive || user.IsDeleted))
            {
                user.IsActive = true;
                user.IsDeleted = false;
                await _userManager.UpdateAsync(user);
            }

            var roles = await _userManager.GetRolesAsync(user);
            var currentRole = isAdminUser ? "مدیر کل" : (roles.FirstOrDefault() ?? "");

            var model = new UserEditVM
            {
                Id = user.Id,
                UserName = user.UserName ?? "",
                FirstName = user.FirstName,
                LastName = user.LastName,
                NationalCode = user.NationalCode,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                SelectedRole = currentRole,
                IsActive = isAdminUser ? true : user.IsActive,
                IsCurrentLoggedInUser = isCurrentLoggedInUser,
                IsAdminUser = isAdminUser,
                CanEditRole = canEditRole,
                EmailConfirmed = user.EmailConfirmed,
                PhoneNumberConfirmed = user.PhoneNumberConfirmed
            };

            ViewBag.Active = "active_users";
            // نقش «مدیر کل» تنها برای admin است و برای سایر کاربران قابل انتخاب نیست
            var allRoles = await _roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
            ViewBag.Roles = allRoles
                .Where(r => r.Name != "مدیر کل" && r.Name != "مدیر")
                .Select(r => new SelectListItem { Value = r.Name, Text = r.Name })
                .ToList();

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(UserEditVM model)
        {
            var user = await _userManager.FindByIdAsync(model.Id);
            if (user == null || user.IsDeleted)
            {
                TempData["ErrorMessage"] = "کاربر مورد نظر یافت نشد.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            var currentLoggedInUser = await _userManager.GetUserAsync(User);
            var isCurrentLoggedInUser = currentLoggedInUser != null && currentLoggedInUser.Id == user.Id;
            var isAdminUser = string.Equals(user.UserName, "admin", StringComparison.OrdinalIgnoreCase);

            // اطلاعات مدیر کل (admin) فقط و فقط توسط خود مدیر کل قابل ویرایش است
            if (isAdminUser && !isCurrentLoggedInUser)
            {
                TempData["ErrorMessage"] = "اطلاعات حساب کاربری مدیر کل (admin) تنها توسط خود مدیر کل قابل ویرایش است.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            var canEditRole = !isCurrentLoggedInUser && !isAdminUser;

            model.IsCurrentLoggedInUser = isCurrentLoggedInUser;
            model.IsAdminUser = isAdminUser;
            model.CanEditRole = canEditRole;

            if (ModelState.IsValid)
            {
                // Check username uniqueness
                var existingUserWithUsername = await _userManager.FindByNameAsync(model.UserName.Trim());
                if (existingUserWithUsername != null && existingUserWithUsername.Id != user.Id)
                {
                    ModelState.AddModelError("UserName", "این نام کاربری متعلق به کاربر دیگری است.");
                }

                // Check national code uniqueness
                if (!string.IsNullOrWhiteSpace(model.NationalCode))
                {
                    var existNationalCode = await _userManager.Users.AnyAsync(u => u.Id != user.Id && u.NationalCode == model.NationalCode.Trim());
                    if (existNationalCode)
                    {
                        ModelState.AddModelError("NationalCode", "این کد ملی متعلق به کاربر دیگری است.");
                    }
                }

                if (ModelState.IsValid)
                {
                    user.UserName = model.UserName.Trim();
                    user.FirstName = model.FirstName.Trim();
                    user.LastName = model.LastName.Trim();
                    user.Email = model.Email?.Trim();
                    user.PhoneNumber = model.PhoneNumber?.Trim();
                    user.NationalCode = model.NationalCode?.Trim();

                    // تایید دستی ایمیل و شماره همراه توسط مدیران
                    user.EmailConfirmed = model.EmailConfirmed;
                    user.PhoneNumberConfirmed = model.PhoneNumberConfirmed;

                    // If user is editing themselves or target is admin, strictly prevent deactivating
                    if (isCurrentLoggedInUser || isAdminUser)
                    {
                        user.IsActive = true; // Always stays active
                        user.IsDeleted = false;
                    }
                    else
                    {
                        user.IsActive = model.IsActive;
                    }

                    var updateResult = await _userManager.UpdateAsync(user);
                    if (updateResult.Succeeded)
                    {
                        // مدیریت نقش:
                        // ۱. کاربر جاری نباید بتواند نقش خود را تغییر دهد
                        // ۲. نقش مدیر کل برای admin توسط هیچ‌کس قابل ویرایش نیست
                        // ۳. سایر کاربران می‌توانند نقشی به جز مدیر کل دریافت کنند
                        if (!isCurrentLoggedInUser && !isAdminUser)
                        {
                            if (!string.IsNullOrWhiteSpace(model.SelectedRole) && model.SelectedRole != "مدیر کل" && model.SelectedRole != "مدیر")
                            {
                                var currentRoles = await _userManager.GetRolesAsync(user);
                                if (!currentRoles.Contains(model.SelectedRole))
                                {
                                    await _userManager.RemoveFromRolesAsync(user, currentRoles);
                                    if (await _roleManager.RoleExistsAsync(model.SelectedRole))
                                    {
                                        await _userManager.AddToRoleAsync(user, model.SelectedRole);
                                    }
                                }
                            }
                        }
                        else if (isAdminUser)
                        {
                            // اطمینان از اینکه admin همواره نقش مدیر کل را دارد
                            var currentRoles = await _userManager.GetRolesAsync(user);
                            if (!currentRoles.Contains("مدیر کل"))
                            {
                                await _userManager.AddToRoleAsync(user, "مدیر کل");
                            }
                        }

                        // Optional: Password reset if provided
                        if (!string.IsNullOrWhiteSpace(model.NewPassword))
                        {
                            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
                            var resetPassResult = await _userManager.ResetPasswordAsync(user, token, model.NewPassword);
                            if (!resetPassResult.Succeeded)
                            {
                                TempData["ErrorMessage"] = "اطلاعات کاربر ذخیره شد اما خطا در تغییر رمز عبور رخ داد: " + string.Join(" | ", resetPassResult.Errors.Select(e => e.Description));
                                return RedirectToAction("Index", "Settings", new { tab = "users" });
                            }
                        }

                        TempData["SuccessMessage"] = $"مشخصات کاربر «{user.FirstName} {user.LastName}» با موفقیت به‌روزرسانی شد.";
                        return RedirectToAction("Index", "Settings", new { tab = "users" });
                    }

                    foreach (var error in updateResult.Errors)
                    {
                        ModelState.AddModelError("", error.Description);
                    }
                }
            }

            ViewBag.Active = "active_users";
            var allRoles = await _roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
            ViewBag.Roles = allRoles.Select(r => new SelectListItem { Value = r.Name, Text = r.Name }).ToList();
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleStatus(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                TempData["ErrorMessage"] = "شناسه کاربر نامعتبر است.";
                return RedirectToAction(nameof(Index));
            }

            var currentLoggedInUser = await _userManager.GetUserAsync(User);
            if (currentLoggedInUser != null && currentLoggedInUser.Id == id)
            {
                TempData["ErrorMessage"] = "شما نمی‌توانید حساب کاربری جاری خود را غیرفعال کنید.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            var user = await _userManager.FindByIdAsync(id);
            if (user == null || user.IsDeleted)
            {
                TempData["ErrorMessage"] = "کاربر مورد نظر یافت نشد.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            if (string.Equals(user.UserName, "admin", StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = "امکان غیرفعال‌سازی یا تغییر وضعیت حساب کاربری اصلی مدیر کل (admin) وجود ندارد.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            user.IsActive = !user.IsActive;
            var result = await _userManager.UpdateAsync(user);

            if (result.Succeeded)
            {
                string statusText = user.IsActive ? "فعال" : "غیرفعال";
                TempData["SuccessMessage"] = $"وضعیت کاربر «{user.FirstName} {user.LastName}» به «{statusText}» تغییر یافت.";
            }
            else
            {
                TempData["ErrorMessage"] = string.Join(" | ", result.Errors.Select(e => e.Description));
            }

            return RedirectToAction("Index", "Settings", new { tab = "users" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                TempData["ErrorMessage"] = "شناسه کاربر نامعتبر است.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            var currentLoggedInUser = await _userManager.GetUserAsync(User);
            if (currentLoggedInUser != null && currentLoggedInUser.Id == id)
            {
                TempData["ErrorMessage"] = "شما نمی‌توانید حساب کاربری جاری خود را حذف کنید.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            var user = await _userManager.FindByIdAsync(id);
            if (user == null || user.IsDeleted)
            {
                TempData["ErrorMessage"] = "کاربر مورد نظر یافت نشد.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            if (string.Equals(user.UserName, "admin", StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = "امکان حذف حساب کاربری اصلی مدیر کل (admin) وجود ندارد.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            // Soft delete: keep in database for relations and history, but mark as deleted
            user.IsDeleted = true;
            user.IsActive = false;
            var result = await _userManager.UpdateAsync(user);

            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = $"کاربر «{user.FirstName} {user.LastName}» با موفقیت حذف گردید. سوابق نامه‌های وی در پایگاه داده بایگانی شد.";
            }
            else
            {
                TempData["ErrorMessage"] = string.Join(" | ", result.Errors.Select(e => e.Description));
            }

            return RedirectToAction("Index", "Settings", new { tab = "users" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkAction(List<string> selectedUserIds, string bulkActionType)
        {
            if (selectedUserIds == null || selectedUserIds.Count == 0)
            {
                TempData["ErrorMessage"] = "هیچ کاربری برای انجام عملیات گروهی انتخاب نشده است.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            var currentLoggedInUser = await _userManager.GetUserAsync(User);
            var currentUserId = currentLoggedInUser?.Id;
            var adminUser = await _userManager.FindByNameAsync("admin");
            var adminUserId = adminUser?.Id;

            // Remove current user and admin user from critical actions (deactivate or delete)
            var eligibleIds = selectedUserIds
                .Where(id => id != currentUserId && (adminUserId == null || id != adminUserId))
                .ToList();
            bool protectedUserWasSelected = selectedUserIds.Any(id => id == currentUserId || (adminUserId != null && id == adminUserId));

            switch (bulkActionType?.ToLower())
            {
                case "deactivate":
                    if (eligibleIds.Count == 0 && protectedUserWasSelected)
                    {
                        TempData["ErrorMessage"] = "امکان غیرفعال‌سازی حساب‌های کاربری محافظت‌شده (کاربر جاری یا حساب اصلی admin) وجود ندارد.";
                        return RedirectToAction("Index", "Settings", new { tab = "users" });
                    }

                    var usersToDeactivate = await _userManager.Users.Where(u => eligibleIds.Contains(u.Id)).ToListAsync();
                    int deactivatedCount = 0;
                    foreach (var u in usersToDeactivate)
                    {
                        if (u.IsActive && !string.Equals(u.UserName, "admin", StringComparison.OrdinalIgnoreCase))
                        {
                            u.IsActive = false;
                            await _userManager.UpdateAsync(u);
                            deactivatedCount++;
                        }
                    }
                    TempData["SuccessMessage"] = $"تعداد {deactivatedCount} کاربر با موفقیت غیرفعال شدند." + (protectedUserWasSelected ? " (حساب‌های محافظت‌شده مستثنی شدند)" : "");
                    break;

                case "activate":
                    var usersToActivate = await _userManager.Users.Where(u => selectedUserIds.Contains(u.Id)).ToListAsync();
                    int activatedCount = 0;
                    foreach (var u in usersToActivate)
                    {
                        if (!u.IsActive)
                        {
                            u.IsActive = true;
                            await _userManager.UpdateAsync(u);
                            activatedCount++;
                        }
                    }
                    TempData["SuccessMessage"] = $"تعداد {activatedCount} کاربر با موفقیت فعال شدند.";
                    break;

                case "delete":
                    if (eligibleIds.Count == 0 && protectedUserWasSelected)
                    {
                        TempData["ErrorMessage"] = "امکان حذف حساب‌های کاربری محافظت‌شده (کاربر جاری یا حساب اصلی admin) وجود ندارد.";
                        return RedirectToAction("Index", "Settings", new { tab = "users" });
                    }

                    var usersToDelete = await _userManager.Users.Where(u => eligibleIds.Contains(u.Id)).ToListAsync();
                    int deletedCount = 0;
                    foreach (var u in usersToDelete)
                    {
                        if (!string.Equals(u.UserName, "admin", StringComparison.OrdinalIgnoreCase))
                        {
                            u.IsDeleted = true;
                            u.IsActive = false;
                            await _userManager.UpdateAsync(u);
                            deletedCount++;
                        }
                    }
                    TempData["SuccessMessage"] = $"تعداد {deletedCount} کاربر با موفقیت حذف گردیدند (سوابق در پایگاه داده بایگانی شد)." + (protectedUserWasSelected ? " (حساب‌های محافظت‌شده مستثنی شدند)" : "");
                    break;

                default:
                    TempData["ErrorMessage"] = "نوع عملیات گروهی انتخاب شده نامعتبر است.";
                    break;
            }

            return RedirectToAction("Index", "Settings", new { tab = "users" });
        }
    }
}
