using CML.Models;
using CML.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;

namespace CML.Controllers
{
    [Authorize(Roles = "مدیر")]
    public class RegisterController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public RegisterController(UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager)
        {
            _userManager = userManager;
            _roleManager = roleManager;
        }

        public IActionResult Index()
        {
            ViewBag.Active = "active5";
            ViewBag.Roles = _roleManager.Roles.Select(r => new SelectListItem { Value = r.Id, Text = r.Name }).ToList();
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Register(RegisterVM registerVM)
        {
            if (ModelState.IsValid)
            {
                var existUser = await _userManager.FindByNameAsync(registerVM.Username);
                if (existUser != null)
                {
                    ModelState.AddModelError("Username", "این نام کاربری موجود است");
                }
                else
                {
                    // Check if NationalCode already exists
                    var existNationalCode = await _userManager.Users.AnyAsync(u => u.NationalCode == registerVM.NationalCode);
                    if (existNationalCode)
                    {
                        ModelState.AddModelError("NationalCode", "این کد ملی قبلاً ثبت شده است");
                    }
                    else
                    {
                        var user = new ApplicationUser
                        {
                            UserName = registerVM.Username,
                            FirstName = registerVM.FirstName,
                            LastName = registerVM.LastName,
                            Email = registerVM.Email,
                            PhoneNumber = registerVM.PhoneNumber,
                            NationalCode = registerVM.NationalCode
                        };
                        var result = await _userManager.CreateAsync(user, registerVM.Password);

                        if (result.Succeeded)
                        {
                            var role = await _roleManager.FindByIdAsync(registerVM.RoleStr);
                            if (role != null && role.Name != null)
                            {
                                await _userManager.AddToRoleAsync(user, role.Name);
                                return RedirectToAction("Index", "Home");
                            }
                            else
                            {
                                ModelState.AddModelError("RoleStr", "نقش انتخابی معتبر نیست");
                            }
                        }
                        else
                        {
                            foreach (var error in result.Errors)
                            {
                                ModelState.AddModelError("", error.Description);
                            }
                        }
                    }
                }
            }

            ViewBag.Active = "active5";
            ViewBag.Roles = _roleManager.Roles.Select(r => new SelectListItem { Value = r.Id, Text = r.Name }).ToList();
            return View("Index", registerVM);
        }
    }
}
