using CML.Models;
using CML.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CML.Controllers
{
    [Authorize(Roles = "مدیر")]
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
        public async Task<IActionResult> Index(string? search, string? roleFilter, string? statusFilter)
        {
            ViewBag.Active = "active_users";

            var roles = await _roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
            ViewBag.Roles = roles.Select(r => new SelectListItem { Value = r.Name, Text = r.Name }).ToList();
            ViewBag.Search = search;
            ViewBag.RoleFilter = roleFilter;
            ViewBag.StatusFilter = statusFilter;

            var query = _userManager.Users.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();
                query = query.Where(u =>
                    (u.UserName != null && u.UserName.Contains(search)) ||
                    u.FirstName.Contains(search) ||
                    u.LastName.Contains(search) ||
                    (u.NationalCode != null && u.NationalCode.Contains(search)) ||
                    (u.PhoneNumber != null && u.PhoneNumber.Contains(search)) ||
                    (u.Email != null && u.Email.Contains(search)));
            }

            if (!string.IsNullOrWhiteSpace(statusFilter))
            {
                if (statusFilter == "active")
                    query = query.Where(u => u.IsActive);
                else if (statusFilter == "inactive")
                    query = query.Where(u => !u.IsActive);
            }

            var users = await query.OrderBy(u => u.LastName).ThenBy(u => u.FirstName).ToListAsync();
            var userList = new List<UserListVM>();

            foreach (var user in users)
            {
                var userRoles = await _userManager.GetRolesAsync(user);
                var roleName = userRoles.FirstOrDefault() ?? "بدون نقش";

                if (!string.IsNullOrWhiteSpace(roleFilter) && !string.Equals(roleName, roleFilter, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                userList.Add(new UserListVM
                {
                    Id = user.Id,
                    UserName = user.UserName ?? "",
                    FirstName = user.FirstName,
                    LastName = user.LastName,
                    NationalCode = user.NationalCode,
                    Email = user.Email,
                    PhoneNumber = user.PhoneNumber,
                    ProfilePicture = user.ProfilePicture,
                    RoleName = roleName,
                    IsActive = user.IsActive
                });
            }

            return View(userList);
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            ViewBag.Active = "active_users";
            var roles = await _roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
            ViewBag.Roles = roles.Select(r => new SelectListItem { Value = r.Name, Text = r.Name }).ToList();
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
                            if (!string.IsNullOrWhiteSpace(model.RoleStr))
                            {
                                if (await _roleManager.RoleExistsAsync(model.RoleStr))
                                {
                                    await _userManager.AddToRoleAsync(user, model.RoleStr);
                                }
                            }
                            TempData["SuccessMessage"] = $"کاربر «{user.FirstName} {user.LastName}» با موفقیت افزوده شد.";
                            return RedirectToAction(nameof(Index));
                        }

                        foreach (var error in result.Errors)
                        {
                            ModelState.AddModelError("", error.Description);
                        }
                    }
                }
            }

            ViewBag.Active = "active_users";
            var roles = await _roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
            ViewBag.Roles = roles.Select(r => new SelectListItem { Value = r.Name, Text = r.Name }).ToList();
            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                TempData["ErrorMessage"] = "شناسه کاربر نامعتبر است.";
                return RedirectToAction(nameof(Index));
            }

            var user = await _userManager.FindByIdAsync(id);
            if (user == null || user.IsDeleted)
            {
                TempData["ErrorMessage"] = "کاربر مورد نظر یافت نشد.";
                return RedirectToAction(nameof(Index));
            }

            var roles = await _userManager.GetRolesAsync(user);
            var model = new UserEditVM
            {
                Id = user.Id,
                UserName = user.UserName ?? "",
                FirstName = user.FirstName,
                LastName = user.LastName,
                NationalCode = user.NationalCode,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                SelectedRole = roles.FirstOrDefault() ?? "",
                IsActive = user.IsActive
            };

            ViewBag.Active = "active_users";
            var allRoles = await _roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
            ViewBag.Roles = allRoles.Select(r => new SelectListItem { Value = r.Name, Text = r.Name }).ToList();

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
                return RedirectToAction(nameof(Index));
            }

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

                    // If user is editing themselves, prevent deactivating themselves
                    var currentLoggedInUser = await _userManager.GetUserAsync(User);
                    if (currentLoggedInUser != null && currentLoggedInUser.Id == user.Id)
                    {
                        user.IsActive = true; // Stay active
                    }
                    else
                    {
                        user.IsActive = model.IsActive;
                    }

                    var updateResult = await _userManager.UpdateAsync(user);
                    if (updateResult.Succeeded)
                    {
                        // Handle Role update
                        if (!string.IsNullOrWhiteSpace(model.SelectedRole))
                        {
                            var currentRoles = await _userManager.GetRolesAsync(user);
                            if (!currentRoles.Contains(model.SelectedRole))
                            {
                                // If current user is modifying own role away from مدیر, check if other admins exist
                                if (currentLoggedInUser != null && currentLoggedInUser.Id == user.Id && currentRoles.Contains("مدیر") && model.SelectedRole != "مدیر")
                                {
                                    TempData["ErrorMessage"] = "شما نمی‌توانید نقش مدیر را از حساب خود حذف کنید.";
                                }
                                else
                                {
                                    await _userManager.RemoveFromRolesAsync(user, currentRoles);
                                    if (await _roleManager.RoleExistsAsync(model.SelectedRole))
                                    {
                                        await _userManager.AddToRoleAsync(user, model.SelectedRole);
                                    }
                                }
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
                                return RedirectToAction(nameof(Index));
                            }
                        }

                        TempData["SuccessMessage"] = $"مشخصات کاربر «{user.FirstName} {user.LastName}» با موفقیت به‌روزرسانی شد.";
                        return RedirectToAction(nameof(Index));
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
                TempData["ErrorMessage"] = "امکان غیرفعال‌سازی حساب کاربری جاری وجود ندارد.";
                return RedirectToAction(nameof(Index));
            }

            var user = await _userManager.FindByIdAsync(id);
            if (user == null || user.IsDeleted)
            {
                TempData["ErrorMessage"] = "کاربر مورد نظر یافت نشد.";
                return RedirectToAction(nameof(Index));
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

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                TempData["ErrorMessage"] = "شناسه کاربر نامعتبر است.";
                return RedirectToAction(nameof(Index));
            }

            var currentLoggedInUser = await _userManager.GetUserAsync(User);
            if (currentLoggedInUser != null && currentLoggedInUser.Id == id)
            {
                TempData["ErrorMessage"] = "شما نمی‌توانید حساب کاربری جاری خود را حذف کنید.";
                return RedirectToAction(nameof(Index));
            }

            var user = await _userManager.FindByIdAsync(id);
            if (user == null || user.IsDeleted)
            {
                TempData["ErrorMessage"] = "کاربر مورد نظر یافت نشد.";
                return RedirectToAction(nameof(Index));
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

            return RedirectToAction(nameof(Index));
        }
    }
}
