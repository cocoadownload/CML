using CML.Models;
using CML.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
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
                if (existUser == null)
                {
                    var user = new ApplicationUser
                    {
                        UserName = registerVM.Username,
                        FirstName = registerVM.FirstName,
                        LastName = registerVM.LastName,
                    };
                    await _userManager.CreateAsync(user, registerVM.Password);

                    var role = await _roleManager.FindByIdAsync(registerVM.RoleStr);
                    if (role != null && role.Name != null)
                    {
                        await _userManager.AddToRoleAsync(user, role.Name);
                        return RedirectToAction("Index", "Home");
                    }
                    else
                    {
                        ModelState.AddModelError("RoleStr", "Invalid role ID");
                    }
                }
                else
                {
                    ModelState.AddModelError("Username", "این نام کاربری موجود است");
                }
            }
            return RedirectToAction("Index", "Home");
        }
    }
}