using CML.Models;
using CML.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CML.Controllers
{
    [Authorize]
    public class ProfileController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IWebHostEnvironment _webHostEnvironment;

        public ProfileController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IWebHostEnvironment webHostEnvironment)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _webHostEnvironment = webHostEnvironment;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? activeTab = "info")
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Index", "Login");
            }

            var roles = await _userManager.GetRolesAsync(user);
            var model = new ProfileVM
            {
                Id = user.Id,
                Username = user.UserName ?? "",
                FirstName = user.FirstName,
                LastName = user.LastName,
                NationalCode = user.NationalCode,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                RoleName = roles.FirstOrDefault() ?? "کاربر",
                ProfilePictureUrl = user.ProfilePicture
            };

            ViewBag.ActiveTab = activeTab;
            ViewBag.ChangePasswordModel = new ChangePasswordVM();
            return View(model);
        }

        [HttpGet]
        public IActionResult ChangePassword()
        {
            return RedirectToAction("Index", new { activeTab = "password" });
        }

        [HttpPost]
        public async Task<IActionResult> EditProfile(ProfileVM model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Index", "Login");
            }

            var roles = await _userManager.GetRolesAsync(user);
            model.RoleName = roles.FirstOrDefault() ?? "کاربر";
            model.ProfilePictureUrl = user.ProfilePicture;
            ViewBag.ActiveTab = "info";
            ViewBag.ChangePasswordModel = new ChangePasswordVM();

            if (!ModelState.IsValid)
            {
                return View("Index", model);
            }

            // Check if username changed and is taken by another user
            if (!string.Equals(user.UserName, model.Username, StringComparison.OrdinalIgnoreCase))
            {
                var existingUser = await _userManager.FindByNameAsync(model.Username);
                if (existingUser != null && existingUser.Id != user.Id)
                {
                    ModelState.AddModelError("Username", "این نام کاربری توسط کاربر دیگری ثبت شده است.");
                    return View("Index", model);
                }
            }

            // Check if NationalCode is taken by another user
            if (!string.IsNullOrEmpty(model.NationalCode) && !string.Equals(user.NationalCode, model.NationalCode, StringComparison.OrdinalIgnoreCase))
            {
                var existingNational = await _userManager.Users.AnyAsync(u => u.Id != user.Id && u.NationalCode == model.NationalCode);
                if (existingNational)
                {
                    ModelState.AddModelError("NationalCode", "این کد ملی توسط کاربر دیگری ثبت شده است.");
                    return View("Index", model);
                }
            }

            // Handle Profile Picture Upload
            if (model.NewProfilePicture != null && model.NewProfilePicture.Length > 0)
            {
                var ext = Path.GetExtension(model.NewProfilePicture.FileName).ToLowerInvariant();
                var allowedExts = new[] { ".jpg", ".jpeg", ".png" };
                if (!allowedExts.Contains(ext))
                {
                    ModelState.AddModelError("NewProfilePicture", "فرمت فایل تصویر مجاز نیست. فرمت‌های مجاز: jpg, jpeg, png");
                    return View("Index", model);
                }

                if (model.NewProfilePicture.Length > 5 * 1024 * 1024)
                {
                    ModelState.AddModelError("NewProfilePicture", "حجم تصویر نباید بیشتر از 5 مگابایت باشد.");
                    return View("Index", model);
                }

                var profilesFolder = Path.Combine(_webHostEnvironment.WebRootPath, "uploads", "profiles");
                if (!Directory.Exists(profilesFolder))
                {
                    Directory.CreateDirectory(profilesFolder);
                }

                var fileName = $"{Guid.NewGuid():N}{ext}";
                var filePath = Path.Combine(profilesFolder, fileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await model.NewProfilePicture.CopyToAsync(stream);
                }

                // Delete old profile picture if exists
                if (!string.IsNullOrEmpty(user.ProfilePicture))
                {
                    var oldPath = Path.Combine(_webHostEnvironment.WebRootPath, user.ProfilePicture.TrimStart('/'));
                    if (System.IO.File.Exists(oldPath))
                    {
                        try { System.IO.File.Delete(oldPath); } catch { }
                    }
                }

                user.ProfilePicture = $"/uploads/profiles/{fileName}";
            }

            user.FirstName = model.FirstName;
            user.LastName = model.LastName;
            user.NationalCode = model.NationalCode;
            user.Email = model.Email;
            user.NormalizedEmail = model.Email?.ToUpperInvariant();
            user.PhoneNumber = model.PhoneNumber;
            user.UserName = model.Username;
            user.NormalizedUserName = model.Username.ToUpperInvariant();

            var updateResult = await _userManager.UpdateAsync(user);
            if (updateResult.Succeeded)
            {
                await _signInManager.RefreshSignInAsync(user);
                TempData["ProfileSuccess"] = "مشخصات کاربری با موفقیت به‌روزرسانی شد.";
                return RedirectToAction("Index");
            }

            foreach (var err in updateResult.Errors)
            {
                ModelState.AddModelError("", err.Description);
            }

            return View("Index", model);
        }

        [HttpPost]
        public async Task<IActionResult> ChangePassword(ChangePasswordVM changePasswordModel)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Index", "Login");
            }

            ViewBag.ActiveTab = "password";
            ViewBag.ChangePasswordModel = changePasswordModel;

            var roles = await _userManager.GetRolesAsync(user);
            var profileVM = new ProfileVM
            {
                Id = user.Id,
                Username = user.UserName ?? "",
                FirstName = user.FirstName,
                LastName = user.LastName,
                NationalCode = user.NationalCode,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                RoleName = roles.FirstOrDefault() ?? "کاربر",
                ProfilePictureUrl = user.ProfilePicture
            };

            if (!ModelState.IsValid)
            {
                return View("Index", profileVM);
            }

            var result = await _userManager.ChangePasswordAsync(user, changePasswordModel.CurrentPassword, changePasswordModel.NewPassword);
            if (result.Succeeded)
            {
                await _signInManager.RefreshSignInAsync(user);
                TempData["PasswordSuccess"] = "رمز عبور با موفقیت تغییر یافت.";
                return RedirectToAction("Index", new { activeTab = "password" });
            }

            foreach (var err in result.Errors)
            {
                if (err.Code == "PasswordMismatch")
                {
                    ModelState.AddModelError("CurrentPassword", "رمز عبور فعلی اشتباه است.");
                }
                else
                {
                    ModelState.AddModelError("", err.Description);
                }
            }

            return View("Index", profileVM);
        }
    }
}
