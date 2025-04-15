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
using System.Globalization;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory;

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
        private string changePersianNumbersToEnglish(string input)
        {
            string[] persian = new string[10] { "۰", "۱", "۲", "۳", "۴", "۵", "۶", "۷", "۸", "۹" };

            for (int j = 0; j < persian.Length; j++)
                input = input.Replace(persian[j], j.ToString());

            return input;
        }
        private DateTime ConvertPersianDateToDateTime(string persianDate)
        {
            string[] dateParts = persianDate.Split('/');
            int year = int.Parse(changePersianNumbersToEnglish(dateParts[0]));
            int month = int.Parse(changePersianNumbersToEnglish(dateParts[1]));
            int day = int.Parse(changePersianNumbersToEnglish(dateParts[2]));

            PersianCalendar pc = new PersianCalendar();
            var d = new DateTime(year, month, day, pc);
            return d;
        }
        private IQueryable<Letter> ApplyFilters(IQueryable<Letter> data, FilterVM filterVM)
        {
            if (filterVM.Type_Id is not null)
            {
                data = data.Where(x => x.Type_Id == filterVM.Type_Id);
            }

            if (filterVM.Send_Receive is not null)
            {
                data = data.Where(x => x.Send_Receive == filterVM.Send_Receive);
            }

            if (filterVM.Letter_Title is not null)
            {
                data = data.Where(x => x.Letter_Title != null && x.Letter_Title.Contains(filterVM.Letter_Title));
            }

            if (filterVM.Receiver is not null)
            {
                data = data.Where(x => x.Receiver != null && x.Receiver.Contains(filterVM.Receiver));
            }

            if (filterVM.Sender is not null)
            {
                data = data.Where(x => x.Sender != null && x.Sender.Contains(filterVM.Sender));
            }

            if (filterVM.Letter_Num is not null)
            {
                data = data.Where(x => x.Letter_Num != null && x.Letter_Num.Contains(filterVM.Letter_Num));
            }

            if (filterVM.PersianDate is not null)
            {
                DateTime convertedDate = ConvertPersianDateToDateTime(filterVM.PersianDate);
                data = data.Where(x => x.Letter_Date == convertedDate);
            }

            if (filterVM.Mention_id is not null)
            {
                data = data.Where(x => x.Users.Any(u => u.Id == filterVM.Mention_id));
            }

            if (filterVM.Refrence is not null)
            {
                data = data.Where(x => x.Refrence != null && x.Refrence.Contains(filterVM.Refrence));
            }

            if (filterVM.CreatorUser is not null)
            {
                data = data.Where(x => x.CreaterLetter.User_Id == filterVM.CreatorUser);
            }

            return data;
        }

        [Authorize]
        public async Task<IActionResult> Index(FilterVM filterVM, bool? clearFilters)
        {
            ViewBag.Active = "active1";
            ViewBag.ThisAction = "Index";
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser != null)
            {
                ViewBag.TypeLetter = _context.typeOfLetter.ToList();
                ViewBag.SeenLetters = _context.seenLetter.ToList();
         
                var types = _context.typeOfLetter.ToList();


                ViewBag.UsersList = _context.Users
                .Select(u => new SelectListItem { Value = u.Id, Text = $"{u.FirstName} {u.LastName}" })
                .ToList();

                var data = _context.letter
                    .Include(x => x.Users)
                    .Where(x => (User.IsInRole("مدیر") || x.Users.Any(u => u.Id == currentUser.Id)
                     || _context.createrLetter.Any(cl => cl.User_Id == currentUser.Id && cl.Letter_Id == x.Letter_Id)))
                    .Include(a => a.Attachs)
                    .Include(x => x.CreaterLetter)
                    .ThenInclude(x => x.User)
                    .Include(x => x.Responsives)
                    .AsSplitQuery();

                if (!(clearFilters ?? false))
                {
                    data = ApplyFilters(data, filterVM);
                }

                var response = await data.OrderByDescending(x => x.Letter_Date)
                            .ToPagedListAsync(filterVM.PageNumber, filterVM.PageSize);

                ViewBag.filters = filterVM;
                return View(response);
            }
            return NotFound();
        }

        [Authorize]
        public async Task<IActionResult> Assigned(FilterVM filterVM, bool? clearFilters)
        {
            ViewBag.Active = "active2";
            ViewBag.ThisAction = "Assigned";
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser != null)
            {
                ViewBag.TypeLetter = _context.typeOfLetter.ToList();
                ViewBag.SeenLetters = _context.seenLetter.ToList();
                ViewBag.UsersList = _context.Users
               .Select(u => new SelectListItem { Value = u.Id, Text = $"{u.FirstName} {u.LastName}" })
               .ToList();

                var data = _context.letter
                    .Include(x => x.Users)
                    .Where(x => x.Users.Any(u => u.Id == currentUser.Id))
                    .Include(a => a.Attachs)
                    .Include(x => x.CreaterLetter)
                    .ThenInclude(x => x.User)
                    .Include(x => x.Responsives)
                    .AsSplitQuery();

                if (!(clearFilters ?? false))
                {
                    data = ApplyFilters(data, filterVM);
                }
                var response = await data.OrderByDescending(x => x.Letter_Date)
                            .ToPagedListAsync(filterVM.PageNumber, filterVM.PageSize);

                ViewBag.filters = filterVM;
                return View(response);

            }
            return NotFound();
        }

        [Authorize]
        public async Task<IActionResult> Creater(FilterVM filterVM, bool? clearFilters)
        {
            ViewBag.Active = "active3";
            ViewBag.ThisAction = "Creater";
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser != null)
            {
                ViewBag.TypeLetter = _context.typeOfLetter.ToList();
                ViewBag.SeenLetters = _context.seenLetter.ToList();
                ViewBag.UsersList = _context.Users
               .Select(u => new SelectListItem { Value = u.Id, Text = $"{u.FirstName} {u.LastName}" })
               .ToList();

                var data = _context.letter
                    .Include(x => x.Users)
                    .Include(a => a.Attachs)
                    .Include(x => x.CreaterLetter)
                    .ThenInclude(x => x.User)
                    .Where(l => _context.createrLetter.Any(cl => cl.User_Id == currentUser.Id && cl.Letter_Id == l.Letter_Id))
                    .Include(x => x.Responsives)
                    .AsSplitQuery();

                if (!(clearFilters ?? false))
                {
                    data = ApplyFilters(data, filterVM);
                }
                var response = await data.OrderByDescending(x => x.Letter_Date)
                            .ToPagedListAsync(filterVM.PageNumber, filterVM.PageSize);

                ViewBag.filters = filterVM;
                return View(response);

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
