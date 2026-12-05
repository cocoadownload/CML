using CML.Models;
using CML.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CML.Controllers
{
    [Authorize(Roles = "مدیر کل,مدیر سایت")]
    public class UsersController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public UsersController(UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager)
        {
            _userManager = userManager;
            _roleManager = roleManager;
        }

        private async Task<List<string>> GetAssignableRoleNamesAsync()
        {
            return await _roleManager.Roles
                .Where(r => r.Name != null && r.Name != "مدیر کل")
                .OrderBy(r => r.Name)
                .Select(r => r.Name!)
                .ToListAsync();
        }

        private async Task PopulateRolesViewBagAsync()
        {
            var roleNames = await GetAssignableRoleNamesAsync();
            ViewBag.Roles = roleNames
                .Select(name => new SelectListItem { Value = name, Text = name })
                .ToList();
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
            await PopulateRolesViewBagAsync();
            return View(new RegisterVM
            {
                Username = "",
                Password = "",
                FirstName = "",
                LastName = "",
                NationalCode = "",
                Email = "",
                PhoneNumber = "",
                SelectedRoles = new List<string>()
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(RegisterVM model)
        {
            var assignableRoles = await GetAssignableRoleNamesAsync();
            var selectedRoles = (model.SelectedRoles ?? new List<string>())
                .Select(r => r?.Trim())
                .Where(r => !string.IsNullOrWhiteSpace(r))
                .Select(r => assignableRoles.FirstOrDefault(ar => string.Equals(ar, r, StringComparison.OrdinalIgnoreCase)))
                .Where(r => r != null)
                .Distinct()
                .Cast<string>()
                .ToList();

            if (selectedRoles.Count == 0)
            {
                ModelState.AddModelError("SelectedRoles", "انتخاب حداقل یک نقش کاربری الزامی است.");
            }

            if (ModelState.IsValid)
            {
                var trimmedUsername = model.Username.Trim();
                if (string.Equals(trimmedUsername, "admin", StringComparison.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError("Username", "استفاده از نام کاربری رزروشده admin مجاز نیست.");
                }
                else
                {
                    var existUser = await _userManager.FindByNameAsync(trimmedUsername);
                    if (existUser != null)
                    {
                        ModelState.AddModelError("Username", "این نام کاربری از قبل در سامانه ثبت شده است.");
                    }
                    else
                    {
                        var existNationalCode = await _userManager.Users.AnyAsync(u => u.NationalCode == model.NationalCode.Trim());
                        if (existNationalCode)
                        {
                            ModelState.AddModelError("NationalCode", "این کد ملی از قبل در سامانه ثبت شده است.");
                        }
                        else
                        {
                            var user = new ApplicationUser
                            {
                                UserName = trimmedUsername,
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
                                await _userManager.AddToRolesAsync(user, selectedRoles);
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
            }

            ViewBag.Active = "active_users";
            await PopulateRolesViewBagAsync();
            model.SelectedRoles = selectedRoles;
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

            if (!User.IsInRole("مدیر کل") && await _userManager.IsInRoleAsync(user, "مدیر کل"))
            {
                TempData["ErrorMessage"] = "شما مجاز به ویرایش اطلاعات حساب دارای نقش «مدیر کل» نیستید.";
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
            var currentRoles = isAdminUser ? new List<string> { "مدیر کل" } : roles.ToList();

            var model = new UserEditVM
            {
                Id = user.Id,
                UserName = user.UserName ?? "",
                FirstName = user.FirstName,
                LastName = user.LastName,
                NationalCode = user.NationalCode,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                SelectedRoles = currentRoles,
                IsActive = isAdminUser ? true : user.IsActive,
                IsCurrentLoggedInUser = isCurrentLoggedInUser,
                IsAdminUser = isAdminUser,
                CanEditRole = canEditRole,
                EmailConfirmed = user.EmailConfirmed,
                PhoneNumberConfirmed = user.PhoneNumberConfirmed
            };

            ViewBag.Active = "active_users";
            // نقش «مدیر کل» تنها برای admin است و برای سایر کاربران قابل انتخاب نیست
            await PopulateRolesViewBagAsync();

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

            if (!User.IsInRole("مدیر کل") && await _userManager.IsInRoleAsync(user, "مدیر کل"))
            {
                TempData["ErrorMessage"] = "شما مجاز به ویرایش اطلاعات حساب دارای نقش «مدیر کل» نیستید.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            var canEditRole = !isCurrentLoggedInUser && !isAdminUser;

            model.IsCurrentLoggedInUser = isCurrentLoggedInUser;
            model.IsAdminUser = isAdminUser;
            model.CanEditRole = canEditRole;

            var assignableRoles = await GetAssignableRoleNamesAsync();
            var selectedRoles = new List<string>();
            if (canEditRole)
            {
                selectedRoles = (model.SelectedRoles ?? new List<string>())
                    .Select(r => r?.Trim())
                    .Where(r => !string.IsNullOrWhiteSpace(r))
                    .Select(r => assignableRoles.FirstOrDefault(ar => string.Equals(ar, r, StringComparison.OrdinalIgnoreCase)))
                    .Where(r => r != null)
                    .Distinct()
                    .Cast<string>()
                    .ToList();

                if (selectedRoles.Count == 0)
                {
                    ModelState.AddModelError("SelectedRoles", "انتخاب حداقل یک نقش کاربری الزامی است.");
                }
            }
            else
            {
                var existingUserRoles = await _userManager.GetRolesAsync(user);
                selectedRoles = isAdminUser ? new List<string> { "مدیر کل" } : existingUserRoles.ToList();
                model.SelectedRoles = selectedRoles;
            }

            if (ModelState.IsValid)
            {
                var trimmedUsername = model.UserName.Trim();

                if (isAdminUser && !string.Equals(trimmedUsername, "admin", StringComparison.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError("UserName", "نام کاربری مدیر کل (admin) قابل تغییر نیست.");
                }
                else if (!isAdminUser && string.Equals(trimmedUsername, "admin", StringComparison.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError("UserName", "استفاده از نام کاربری رزروشده admin مجاز نیست.");
                }

                // Check username uniqueness
                var existingUserWithUsername = await _userManager.FindByNameAsync(trimmedUsername);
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
                    var usernameChanged = !string.Equals(user.UserName, trimmedUsername, StringComparison.OrdinalIgnoreCase);

                    user.UserName = trimmedUsername;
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
                        bool shouldInvalidateSessions = usernameChanged || !user.IsActive;

                        // مدیریت نقش:
                        // ۱. کاربر جاری نباید بتواند نقش خود را تغییر دهد
                        // ۲. نقش مدیر کل برای admin توسط هیچ‌کس قابل ویرایش نیست
                        // ۳. سایر کاربران می‌توانند یک یا چند نقش به جز مدیر کل دریافت کنند
                        if (canEditRole)
                        {
                            var currentRoles = await _userManager.GetRolesAsync(user);
                            var rolesToRemove = currentRoles.Except(selectedRoles, StringComparer.OrdinalIgnoreCase).ToList();
                            var rolesToAdd = selectedRoles.Except(currentRoles, StringComparer.OrdinalIgnoreCase).ToList();

                            if (rolesToRemove.Count > 0)
                            {
                                await _userManager.RemoveFromRolesAsync(user, rolesToRemove);
                                shouldInvalidateSessions = true;
                            }
                            if (rolesToAdd.Count > 0)
                            {
                                await _userManager.AddToRolesAsync(user, rolesToAdd);
                                shouldInvalidateSessions = true;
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
                            shouldInvalidateSessions = true;
                        }

                        if (shouldInvalidateSessions && !isCurrentLoggedInUser)
                        {
                            await _userManager.UpdateSecurityStampAsync(user);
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
            await PopulateRolesViewBagAsync();
            if (canEditRole)
            {
                model.SelectedRoles = selectedRoles;
            }
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateRoles(string userId, List<string>? selectedRoles)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                TempData["ErrorMessage"] = "شناسه کاربر نامعتبر است.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null || user.IsDeleted)
            {
                TempData["ErrorMessage"] = "کاربر مورد نظر یافت نشد.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            var currentLoggedInUser = await _userManager.GetUserAsync(User);
            if (currentLoggedInUser != null && currentLoggedInUser.Id == user.Id)
            {
                TempData["ErrorMessage"] = "شما نمی‌توانید نقش حساب کاربری جاری خود را تغییر دهید.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            if (string.Equals(user.UserName, "admin", StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = "نقش حساب کاربری اصلی مدیر کل (admin) قابل تغییر نیست.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            if (!User.IsInRole("مدیر کل") && await _userManager.IsInRoleAsync(user, "مدیر کل"))
            {
                TempData["ErrorMessage"] = "شما مجاز به تغییر نقش حساب دارای نقش «مدیر کل» نیستید.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            var assignableRoles = await GetAssignableRoleNamesAsync();
            var validSelectedRoles = (selectedRoles ?? new List<string>())
                .Select(r => r?.Trim())
                .Where(r => !string.IsNullOrWhiteSpace(r))
                .Select(r => assignableRoles.FirstOrDefault(ar => string.Equals(ar, r, StringComparison.OrdinalIgnoreCase)))
                .Where(r => r != null)
                .Distinct()
                .Cast<string>()
                .ToList();

            if (validSelectedRoles.Count == 0)
            {
                TempData["ErrorMessage"] = "انتخاب حداقل یک نقش کاربری الزامی است.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            var currentRoles = await _userManager.GetRolesAsync(user);
            var rolesToRemove = currentRoles.Except(validSelectedRoles, StringComparer.OrdinalIgnoreCase).ToList();
            var rolesToAdd = validSelectedRoles.Except(currentRoles, StringComparer.OrdinalIgnoreCase).ToList();

            if (rolesToRemove.Count > 0)
            {
                var removeResult = await _userManager.RemoveFromRolesAsync(user, rolesToRemove);
                if (!removeResult.Succeeded)
                {
                    TempData["ErrorMessage"] = string.Join(" | ", removeResult.Errors.Select(e => e.Description));
                    return RedirectToAction("Index", "Settings", new { tab = "users" });
                }
            }

            if (rolesToAdd.Count > 0)
            {
                var addResult = await _userManager.AddToRolesAsync(user, rolesToAdd);
                if (!addResult.Succeeded)
                {
                    TempData["ErrorMessage"] = string.Join(" | ", addResult.Errors.Select(e => e.Description));
                    return RedirectToAction("Index", "Settings", new { tab = "users" });
                }
            }

            if (rolesToRemove.Count > 0 || rolesToAdd.Count > 0)
            {
                await _userManager.UpdateSecurityStampAsync(user);
            }

            TempData["SuccessMessage"] = $"نقش‌های کاربر «{user.FirstName} {user.LastName}» با موفقیت به‌روزرسانی شد.";
            return RedirectToAction("Index", "Settings", new { tab = "users" });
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

            if (!User.IsInRole("مدیر کل") && await _userManager.IsInRoleAsync(user, "مدیر کل"))
            {
                TempData["ErrorMessage"] = "شما مجاز به تغییر وضعیت حساب دارای نقش «مدیر کل» نیستید.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            user.IsActive = !user.IsActive;
            var result = await _userManager.UpdateAsync(user);

            if (result.Succeeded)
            {
                if (!user.IsActive)
                {
                    await _userManager.UpdateSecurityStampAsync(user);
                }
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

            if (!User.IsInRole("مدیر کل") && await _userManager.IsInRoleAsync(user, "مدیر کل"))
            {
                TempData["ErrorMessage"] = "شما مجاز به حذف حساب دارای نقش «مدیر کل» نیستید.";
                return RedirectToAction("Index", "Settings", new { tab = "users" });
            }

            // Soft delete: keep in database for relations and history, but mark as deleted
            user.IsDeleted = true;
            user.IsActive = false;
            var result = await _userManager.UpdateAsync(user);

            if (result.Succeeded)
            {
                await _userManager.UpdateSecurityStampAsync(user);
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
            var superAdminIds = !User.IsInRole("مدیر کل")
                ? (await _userManager.GetUsersInRoleAsync("مدیر کل")).Select(u => u.Id).ToHashSet()
                : new HashSet<string>();

            // Remove current user, admin user, and super-admin users (for non-super-admins) from critical actions
            var eligibleIds = selectedUserIds
                .Where(id => id != currentUserId && (adminUserId == null || id != adminUserId) && !superAdminIds.Contains(id))
                .ToList();
            bool protectedUserWasSelected = selectedUserIds.Any(id => id == currentUserId || (adminUserId != null && id == adminUserId) || superAdminIds.Contains(id));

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
                            await _userManager.UpdateSecurityStampAsync(u);
                            deactivatedCount++;
                        }
                    }
                    TempData["SuccessMessage"] = $"تعداد {deactivatedCount} کاربر با موفقیت غیرفعال شدند." + (protectedUserWasSelected ? " (حساب‌های محافظت‌شده مستثنی شدند)" : "");
                    break;

                case "activate":
                    var usersToActivate = await _userManager.Users
                        .Where(u => selectedUserIds.Contains(u.Id) && !superAdminIds.Contains(u.Id) && !u.IsDeleted)
                        .ToListAsync();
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
                            await _userManager.UpdateSecurityStampAsync(u);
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
