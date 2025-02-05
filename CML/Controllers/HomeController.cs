using CML.Context;
using CML.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

namespace CML.Controllers
{
    public class HomeController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ILogger<HomeController> _logger;
        private readonly AppDbContext _context;
        public HomeController(UserManager<ApplicationUser> userManager,
                AppDbContext context,
                ILogger<HomeController> logger)
        {
            _context = context;
            _logger = logger;
            _userManager = userManager;
        }

        [Authorize]
        public async Task<IActionResult> Index()
        {
            ViewBag.Active = "active1";
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser != null)
            {
                ViewBag.TypeLetter = _context.typeOfLetter.ToList();
                ViewBag.SeenLetters = _context.seenLetter.ToList();

                IQueryable<Letter> query = _context.letter
                    .Include(x => x.Users)
                    .Include(a => a.Attachs)
                    .Include(x=>x.CreaterLetter)
                    .Include(x => x.Responsives);

                if (!User.IsInRole("مدیر"))
                {
                    query = query.Where(x => x.Users.Any(u => u.Id == currentUser.Id) ||
                        _context.createrLetter.Any(cl => cl.User_Id == currentUser.Id && cl.Letter_Id == x.Letter_Id));
                }

                var data = await query.OrderByDescending(x => x.Letter_Date).ToListAsync();
                return View(data);
            }
            return NotFound();
        }

        [Authorize]
        public async Task<IActionResult> Assigned()
        {
            ViewBag.Active = "active2";
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser != null)
            {
                ViewBag.TypeLetter = _context.typeOfLetter.ToList();
                ViewBag.SeenLetters = _context.seenLetter.ToList();

                var data = await _context.letter
                    .Include(x => x.Users)
                    .Where(x => x.Users.Any(u => u.Id == currentUser.Id))
                    .Include(a => a.Attachs)
                    .Include(x => x.CreaterLetter)
                    .Include(x => x.Responsives)
                    .OrderByDescending(x => x.Letter_Date)
                    .ToListAsync();
                return View(data);
            }
            return NotFound();
        }

        [Authorize]
        public async Task<IActionResult> Creater()
        {
            ViewBag.Active = "active3";
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser != null)
            {
                ViewBag.TypeLetter = _context.typeOfLetter.ToList();
                ViewBag.SeenLetters = _context.seenLetter.ToList();

                var data = await _context.letter
                    .Include(x => x.Users)
                    .Include(a => a.Attachs)
                    .Include(x => x.CreaterLetter)
                    .Include(x => x.Responsives)
                    .Where(l => _context.createrLetter.Any(cl => cl.User_Id == currentUser.Id && cl.Letter_Id == l.Letter_Id))
                    .OrderByDescending(x => x.Letter_Date)
                    .ToListAsync();
                return View(data);
            }
            return NotFound();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
