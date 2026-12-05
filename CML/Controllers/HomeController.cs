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
    [Authorize]
    public class HomeController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ILogger<HomeController> _logger;
        private readonly AppDbContext _context;
        private readonly Services.IUserHierarchyService _hierarchyService;

        public HomeController(UserManager<ApplicationUser> userManager,
                AppDbContext context,
                ILogger<HomeController> logger,
                Services.IUserHierarchyService hierarchyService)
        {
            _context = context;
            _logger = logger;
            _userManager = userManager;
            _hierarchyService = hierarchyService;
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
        private IQueryable<Letter> ApplyFilters(IQueryable<Letter> data, FilterVM filterVM, string? currentUserId = null)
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

            if (filterVM.OnlyUnread == true && !string.IsNullOrEmpty(currentUserId))
            {
                data = data.Where(x => x.Users.Any(u => u.Id == currentUserId) &&
                                       !_context.seenLetter.Any(sl => sl.Letter_Id == x.Letter_Id && sl.User_Id == currentUserId));
            }

            return data;
        }

        public async Task<IActionResult> Index(FilterVM filterVM, bool? clearFilters)
        {
            ViewBag.Active = "active1";
            ViewBag.ThisAction = "Index";
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser != null)
            {
                ViewBag.TypeLetter = _context.typeOfLetter.ToList();

                ViewBag.UsersList = _context.Users
                .Select(u => new SelectListItem { Value = u.Id, Text = $"{u.FirstName} {u.LastName}" })
                .ToList();

                var isManager = User.IsInRole("مدیر کل");
                var accessibleUserIds = new List<string> { currentUser.Id };
                if (!isManager)
                {
                    var subIds = await _hierarchyService.GetAllSubordinateUserIdsAsync(currentUser.Id);
                    accessibleUserIds.AddRange(subIds);
                }

                var data = _context.letter
                    .Include(x => x.Users)
                    .Where(x => isManager
                        || x.Users.Any(u => accessibleUserIds.Contains(u.Id))
                        || _context.createrLetter.Any(cl => accessibleUserIds.Contains(cl.User_Id) && cl.Letter_Id == x.Letter_Id))
                    .Include(a => a.Attachs)
                    .Include(x => x.CreaterLetter)
                    .ThenInclude(x => x.User)
                    .Include(x => x.Responsives)
                    .AsSplitQuery();

                if (!(clearFilters ?? false))
                {
                    data = ApplyFilters(data, filterVM, currentUser.Id);
                }

                var unreadInboxCount = await _context.letter
                    .Where(l => l.Users.Any(u => u.Id == currentUser.Id) &&
                                !_context.seenLetter.Any(sl => sl.Letter_Id == l.Letter_Id && sl.User_Id == currentUser.Id))
                    .CountAsync();
                ViewBag.UnreadInboxCount = unreadInboxCount;
                ViewData["UnreadInboxCount"] = unreadInboxCount;

                var response = await data.OrderByDescending(x => x.Letter_Date)
                            .ToPagedListAsync(filterVM.PageNumber, filterVM.PageSize);

                var pageLetterIds = response.Items.Select(l => l.Letter_Id).ToList();
                ViewBag.SeenLetters = await _context.seenLetter
                    .Where(sl => pageLetterIds.Contains(sl.Letter_Id))
                    .ToListAsync();

                ViewBag.filters = filterVM;
                return View(response);
            }
            return NotFound();
        }

        public async Task<IActionResult> Assigned(FilterVM filterVM, bool? clearFilters)
        {
            ViewBag.Active = "active2";
            ViewBag.ThisAction = "Assigned";
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser != null)
            {
                ViewBag.TypeLetter = _context.typeOfLetter.ToList();
                ViewBag.UsersList = _context.Users
               .Select(u => new SelectListItem { Value = u.Id, Text = $"{u.FirstName} {u.LastName}" })
               .ToList();

                var isManager = User.IsInRole("مدیر کل");
                var accessibleUserIds = new List<string> { currentUser.Id };
                if (!isManager)
                {
                    var subIds = await _hierarchyService.GetAllSubordinateUserIdsAsync(currentUser.Id);
                    accessibleUserIds.AddRange(subIds);
                }

                var data = _context.letter
                    .Include(x => x.Users)
                    .Where(x => isManager || x.Users.Any(u => accessibleUserIds.Contains(u.Id)))
                    .Include(a => a.Attachs)
                    .Include(x => x.CreaterLetter)
                    .ThenInclude(x => x.User)
                    .Include(x => x.Responsives)
                    .AsSplitQuery();

                if (!(clearFilters ?? false))
                {
                    data = ApplyFilters(data, filterVM, currentUser.Id);
                }

                var unreadInboxCount = await _context.letter
                    .Where(l => l.Users.Any(u => u.Id == currentUser.Id) &&
                                !_context.seenLetter.Any(sl => sl.Letter_Id == l.Letter_Id && sl.User_Id == currentUser.Id))
                    .CountAsync();
                ViewBag.UnreadInboxCount = unreadInboxCount;
                ViewData["UnreadInboxCount"] = unreadInboxCount;

                var response = await data.OrderByDescending(x => x.Letter_Date)
                            .ToPagedListAsync(filterVM.PageNumber, filterVM.PageSize);

                var pageLetterIds = response.Items.Select(l => l.Letter_Id).ToList();
                ViewBag.SeenLetters = await _context.seenLetter
                    .Where(sl => pageLetterIds.Contains(sl.Letter_Id))
                    .ToListAsync();

                ViewBag.filters = filterVM;
                return View(response);

            }
            return NotFound();
        }

        public async Task<IActionResult> Creater(FilterVM filterVM, bool? clearFilters)
        {
            ViewBag.Active = "active3";
            ViewBag.ThisAction = "Creater";
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser != null)
            {
                ViewBag.TypeLetter = _context.typeOfLetter.ToList();
                ViewBag.UsersList = _context.Users
               .Select(u => new SelectListItem { Value = u.Id, Text = $"{u.FirstName} {u.LastName}" })
               .ToList();

                var isManager = User.IsInRole("مدیر کل");
                var accessibleUserIds = new List<string> { currentUser.Id };
                if (!isManager)
                {
                    var subIds = await _hierarchyService.GetAllSubordinateUserIdsAsync(currentUser.Id);
                    accessibleUserIds.AddRange(subIds);
                }

                var data = _context.letter
                    .Include(x => x.Users)
                    .Include(a => a.Attachs)
                    .Include(x => x.CreaterLetter)
                    .ThenInclude(x => x.User)
                    .Where(l => isManager || _context.createrLetter.Any(cl => accessibleUserIds.Contains(cl.User_Id) && cl.Letter_Id == l.Letter_Id))
                    .Include(x => x.Responsives)
                    .AsSplitQuery();

                if (!(clearFilters ?? false))
                {
                    data = ApplyFilters(data, filterVM, currentUser.Id);
                }

                var unreadInboxCount = await _context.letter
                    .Where(l => l.Users.Any(u => u.Id == currentUser.Id) &&
                                !_context.seenLetter.Any(sl => sl.Letter_Id == l.Letter_Id && sl.User_Id == currentUser.Id))
                    .CountAsync();
                ViewBag.UnreadInboxCount = unreadInboxCount;
                ViewData["UnreadInboxCount"] = unreadInboxCount;

                var response = await data.OrderByDescending(x => x.Letter_Date)
                            .ToPagedListAsync(filterVM.PageNumber, filterVM.PageSize);

                var pageLetterIds = response.Items.Select(l => l.Letter_Id).ToList();
                ViewBag.SeenLetters = await _context.seenLetter
                    .Where(sl => pageLetterIds.Contains(sl.Letter_Id))
                    .ToListAsync();

                ViewBag.filters = filterVM;
                return View(response);

            }
            return NotFound();
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkAction(string actionType, List<int> selectedLetterIds)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            if (selectedLetterIds == null || !selectedLetterIds.Any())
            {
                TempData["ErrorMessage"] = "هیچ نامه‌ای انتخاب نشده است.";
                return RedirectToAction("Assigned");
            }

            var isManager = User.IsInRole("مدیر کل");
            var accessibleUserIds = new List<string> { currentUser.Id };
            if (!isManager)
            {
                var subIds = await _hierarchyService.GetAllSubordinateUserIdsAsync(currentUser.Id);
                accessibleUserIds.AddRange(subIds);
            }

            switch (actionType)
            {
                case "markAsRead":
                    var accessibleLetterIdsForRead = await _context.letter
                        .Where(l => selectedLetterIds.Contains(l.Letter_Id) &&
                                    (isManager || l.Users.Any(u => accessibleUserIds.Contains(u.Id))))
                        .Select(l => l.Letter_Id)
                        .ToListAsync();

                    var alreadySeen = await _context.seenLetter
                        .Where(sl => sl.User_Id == currentUser.Id && accessibleLetterIdsForRead.Contains(sl.Letter_Id))
                        .Select(sl => sl.Letter_Id)
                        .ToListAsync();

                    var toAdd = accessibleLetterIdsForRead
                        .Except(alreadySeen)
                        .Select(id => new SeenLetter
                        {
                            Letter_Id = id,
                            User_Id = currentUser.Id
                        })
                        .ToList();

                    if (toAdd.Any())
                    {
                        await _context.seenLetter.AddRangeAsync(toAdd);
                        await _context.SaveChangesAsync();
                    }
                    TempData["SuccessMessage"] = $"{accessibleLetterIdsForRead.Count} نامه به عنوان خوانده شده علامت‌گذاری شد.";
                    break;

                case "markAsUnread":
                    var seenToRemove = await _context.seenLetter
                        .Where(sl => sl.User_Id == currentUser.Id && selectedLetterIds.Contains(sl.Letter_Id))
                        .ToListAsync();

                    if (seenToRemove.Any())
                    {
                        _context.seenLetter.RemoveRange(seenToRemove);
                        await _context.SaveChangesAsync();
                    }
                    TempData["SuccessMessage"] = $"{seenToRemove.Count} نامه به عنوان خوانده نشده علامت‌گذاری شد.";
                    break;

                case "delete":
                    var lettersToDelete = await _context.letter
                        .Include(l => l.Users)
                        .Where(l => selectedLetterIds.Contains(l.Letter_Id) &&
                                    (isManager || l.Users.Any(u => accessibleUserIds.Contains(u.Id))))
                        .ToListAsync();

                    foreach (var letter in lettersToDelete)
                    {
                        letter.IsDeleted = true;
                    }
                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = $"{lettersToDelete.Count} نامه با موفقیت حذف شد.";
                    break;

                default:
                    TempData["ErrorMessage"] = "عملیات انتخاب شده نامعتبر است.";
                    break;
            }

            return RedirectToAction("Assigned");
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
