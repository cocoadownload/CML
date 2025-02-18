using CML.Context;
using CML.Lib;
using CML.Models;
using CML.ViewModels;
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
        public async Task<IActionResult> Index(PageFilter filter)
        {
            ViewBag.Active = "active1";
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser != null)
            {
                ViewBag.TypeLetter = _context.typeOfLetter.ToList();
                ViewBag.SeenLetters = _context.seenLetter.ToList();


                var data = await _context.letter
                    .Include(x => x.Users)
                    .Where(x => (User.IsInRole("مدیر") || x.Users.Any(u => u.Id == currentUser.Id)
                     ||_context.createrLetter.Any(cl => cl.User_Id == currentUser.Id && cl.Letter_Id == x.Letter_Id)))
                    .Include(a => a.Attachs)
                    .Include(x=>x.CreaterLetter)
                    .ThenInclude(x => x.User)
                    .Include(x => x.Responsives)
                    .AsSplitQuery()
                    .OrderByDescending(x => x.Letter_Date)
                    .ToPagedListAsync(filter.PageNumber, filter.PageSize);

                //var data = await query.OrderByDescending(x => x.Letter_Date).ToListAsync();
                //if (!User.IsInRole("مدیر"))
            //    //{
            //    data = data.Where(x => x.Users.Any(u => u.Id == currentUser.Id)

            //    ||
            //        _context.createrLetter.Any(cl => cl.User_Id == currentUser.Id && cl.Letter_Id == x.Letter_Id)
            //        ).ToList();
            //}


            return View(data);
            }
            return NotFound();
        }

        [Authorize]
        public async Task<IActionResult> Assigned(PageFilter filter)
        {
            ViewBag.Active = "active2";
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser != null)
            {
                ViewBag.TypeLetter = _context.typeOfLetter.ToList();
                ViewBag.SeenLetters = _context.seenLetter.ToList();


                //var data = await _context.letter
                //    .Include(x => x.Users)
                //    .Where(x => x.Users.Any(u => u.Id == currentUser.Id))
                //    .Include(a => a.Attachs)
                //    .Include(x => x.CreaterLetter)
                //    .ThenInclude(x=>x.User)
                //    .Include(x => x.Responsives)
                //    .AsSplitQuery()
                //    .OrderByDescending(x => x.Letter_Date)
                //    .ToListAsync();

                var data = await _context.letter
                    .Include(x => x.Users)
                    .Where(x => x.Users.Any(u => u.Id == currentUser.Id))
                    .Include(a => a.Attachs)
                    .Include(x => x.CreaterLetter)
                    .ThenInclude(x => x.User)
                    .Include(x => x.Responsives)
                    .AsSplitQuery()
                    .OrderByDescending(x => x.Letter_Date)
                    .ToPagedListAsync(filter.PageNumber, filter.PageSize);

                return View(data);
            }
            return NotFound();
        }

        [Authorize]
        public async Task<IActionResult> Creater(PageFilter filter)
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
                    .ThenInclude(x => x.User)
                    .Where(l => _context.createrLetter.Any(cl => cl.User_Id == currentUser.Id && cl.Letter_Id == l.Letter_Id))
                    .Include(x => x.Responsives)
                    .AsSplitQuery()
                    .OrderByDescending(x => x.Letter_Date)
                     .ToPagedListAsync(filter.PageNumber, filter.PageSize);

               // data = data.Where(x => _context.createrLetter.Any(cl => cl.User_Id == currentUser.Id && cl.Letter_Id == x.Letter_Id)).ToList();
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
