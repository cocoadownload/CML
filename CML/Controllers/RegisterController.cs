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
    [Authorize(Roles = "مدیر کل,مدیر سایت,مدیر")]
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
            return RedirectToAction("Create", "Users");
        }

        [HttpPost]
        public async Task<IActionResult> Register(RegisterVM registerVM)
        {
            return RedirectToAction("Create", "Users");
        }
    }
}
