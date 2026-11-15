using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using CML.Context;
using CML.Models;
using CML.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics.Metrics;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace CML.Controllers
{
    public class LettersController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _hostingEnvironment;
        private readonly ILogger<LettersController> _logger;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly Services.IUserHierarchyService _hierarchyService;

        public LettersController(AppDbContext context,
            IWebHostEnvironment hostingEnvironment ,
            ILogger<LettersController> logger ,
            UserManager<ApplicationUser> userManager,
            Services.IUserHierarchyService hierarchyService)
            
        {
            _context = context;
            _hostingEnvironment = hostingEnvironment;
            _logger = logger;
            _userManager = userManager;
            _hierarchyService = hierarchyService;
        }

        private async Task<bool> CanAccessLetterAsync(Letter letter, ApplicationUser currentUser)
        {
            if (User.IsInRole("مدیر کل") || User.IsInRole("مدیر سایت") || User.IsInRole("مدیر")) return true;
            var accessibleIds = await _hierarchyService.GetAllSubordinateUserIdsAsync(currentUser.Id);
            accessibleIds.Add(currentUser.Id);

            var isRecipient = letter.Users.Any(u => accessibleIds.Contains(u.Id));
            var isCreator = await _context.createrLetter.AnyAsync(cl => accessibleIds.Contains(cl.User_Id) && cl.Letter_Id == letter.Letter_Id);

            return isRecipient || isCreator;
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
            try
            {
                DateTime convertedDate = pc.ToDateTime(year, month, day, 0, 0, 0, 0);
                return convertedDate;
            }
            catch (ArgumentOutOfRangeException ex)
            {
                _logger.LogError($"Invalid Persian date: {persianDate}. Error: {ex.Message}");
                throw new ArgumentException("تاریخ وارد شده معتبر نیست.");
            }
        }

        [Authorize]
        public IActionResult Create()
        {
            ViewBag.Active = "active4";
            var users = _context.Users.ToList();
            var types = _context.typeOfLetter.ToList();
            ViewBag.TypeLetter = new SelectList(types, "Type_Id", "Type_Description");
            ViewBag.UsersList = new SelectList(users, "Id", "UserName");
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(LetterVM letterVM)
        {
            var users = _context.Users.ToList();
            var types = _context.typeOfLetter.ToList();
            ViewBag.TypeLetter = new SelectList(types, "Type_Id", "Type_Description");
            ViewBag.UsersList = new SelectList(users, "Id", "UserName");
            if (!string.IsNullOrEmpty(letterVM.PersianDate))
            {
                DateTime convertedDate = ConvertPersianDateToDateTime(letterVM.PersianDate);
                letterVM.Letter_Date = convertedDate;
            }

            Letter Letter = new Letter
            {
                Letter_Id = letterVM.Letter_Id,
                Letter_Num = letterVM.Letter_Num,
                Letter_Title = letterVM.Letter_Title,
                Letter_Date = letterVM.Letter_Date,
                Description = letterVM.Description,
                Receiver = letterVM.Receiver,
                Refrence = letterVM.Refrence,
                Sender = letterVM.Sender,
                Send_Receive = letterVM.Send_Receive,
                Type_Id = letterVM.Type_Id,
            };
            
            if (ModelState.IsValid)
            {
                foreach (var userId in letterVM.Mention_id)
                {
                    var existUser = await _userManager.FindByIdAsync(userId);
                    if (existUser != null)
                    {
                        Letter.Users.Add(existUser);
                    }
                }
                if (Letter.Letter_Date.HasValue)
                {
                    Letter.Letter_Date = Letter.Letter_Date.Value;
                }
                _context.Add(Letter);
                await _context.SaveChangesAsync();

                if (letterVM.AttachFiles != null) {
                    foreach (var file in letterVM.AttachFiles) { 
                        if (file != null && file.Length > 0)
                        {
                            var uploadsFolder = Path.Combine(_hostingEnvironment.WebRootPath, "uploads");
                            if (!Directory.Exists(uploadsFolder))
                            {
                                Directory.CreateDirectory(uploadsFolder);
                            }
                            Random rnd = new Random();
                            var uniqueFileName = DateTime.Now.ToString("yyyyMMddHHmmssfff") + '_' + rnd.Next(1, 11) + '_' + file.FileName;
                            var filePath = Path.Combine(uploadsFolder, uniqueFileName);

                            using (var fileStream = new FileStream(filePath, FileMode.Create))
                            {
                                await file.CopyToAsync(fileStream);
                            }
                            Attach attach = new Attach
                            {
                                Attach_Name = uniqueFileName,
                                Attach_Type = file.ContentType,
                                Letters = Letter,
                            };
                            
                            _context.attach.Add(attach);
                            await _context.SaveChangesAsync();
                        }
                    }
                }
                var currentUser = await _userManager.GetUserAsync(User);
                CreaterLetter createrLetter = new CreaterLetter()
                {
                    User_Id = currentUser.Id,
                    Letter_Id = Letter.Letter_Id,
                };
                _context.createrLetter.Add(createrLetter);
                await _context.SaveChangesAsync();
                return RedirectToAction("Assigned","Home");
            }
            return View(letterVM);
        }
        
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Edit(int id)
        {
           
            var letter = await _context.letter.Include(x => x.Users).Include(x=>x.Attachs).Include(x => x.Responsives)
                .FirstOrDefaultAsync(x=>x.Letter_Id == id);
            if (letter == null)
            {
                return NotFound();
            }

            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();
            if (!await CanAccessLetterAsync(letter, currentUser))
            {
                return Forbid();
            }

            var letterEditVM = new LetterEditVM
            {
                Letter_Id = letter.Letter_Id,
                Letter_Num = letter.Letter_Num,
                Letter_Title = letter.Letter_Title,
                Letter_Date = letter.Letter_Date,
                Description = letter.Description,
                Receiver = letter.Receiver,
                Refrence = letter.Refrence,
                Sender = letter.Sender,
                Send_Receive = letter.Send_Receive,
                Type_Id = letter.Type_Id,
                Desc_Assign = letter.Desc_Assign,
                AttachFileName = letter.Attachs.Select(x => x.Attach_Name).ToList(),
                User = letter.Users.Select(x => x.Id).ToList(),
                Responsives = letter.Responsives.Select(u => new ResponsivesVM
                {
                    Letter_Id = u.Letters.Letter_Id,
                    Res_Date = u.Res_Date,
                    User_Id = u.User_Id,
                    Res_Text = u.Res_Text
                }).ToList()
        };

            
            var users = _context.Users.ToList();
            var types = _context.typeOfLetter.ToList();
            ViewBag.TypeLetter = new SelectList(types, "Type_Id", "Type_Description");
            ViewBag.UsersList = new SelectList(users, "Id", "UserName");
           
            return View(letterEditVM);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, LetterEditVM letterVM)
        {
            if (ModelState.IsValid)
            {
                var currentUser = await _userManager.GetUserAsync(User);
                if (currentUser == null) return Unauthorized();

                var letter = await _context.letter.Include(x => x.Users)
                    .FirstOrDefaultAsync(x => x.Letter_Id == id);
                if (letter == null)
                {
                    return NotFound();
                }

                if (!await CanAccessLetterAsync(letter, currentUser))
                {
                    return Forbid();
                }
                if (!string.IsNullOrEmpty(letterVM.PersianDate))
                {
                    DateTime convertedDate = ConvertPersianDateToDateTime(letterVM.PersianDate);
                    letterVM.Letter_Date = convertedDate;
                    letter.Letter_Date = letterVM.Letter_Date;
                }
                letter.Letter_Num = letterVM.Letter_Num;
                letter.Letter_Title = letterVM.Letter_Title;
                letter.Description = letterVM.Description;
                letter.Receiver = letterVM.Receiver;
                letter.Refrence = letterVM.Refrence;
                letter.Sender = letterVM.Sender;
                letter.Send_Receive = letterVM.Send_Receive;
                letter.Type_Id = letterVM.Type_Id;
                
                
                foreach (var seen in letter.Users)
                {
                    var existSeen = await _context.seenLetter.FirstOrDefaultAsync(x => x.Letter_Id == letter.Letter_Id && x.User_Id == seen.Id);
                    if (existSeen != null) { _context.seenLetter.Remove(existSeen); }
                }
                letter.Users.Clear();
                foreach(var user in letterVM.User) 
                {
                    var existUser = await _userManager.FindByIdAsync(user);
                    if (existUser != null) { letter.Users.Add(existUser); }
                }
                
                _context.Update(letter);
                await _context.SaveChangesAsync();
                if(letterVM.Desc_Assign != null)
{
                    string currentDateTime = DateTime.Now.GetPersianDate();

                    Responsives responsives = new Responsives
                    {
                        Res_Text = letterVM.Desc_Assign,
                        Res_Date = currentDateTime,
                        Letter_Id = letter.Letter_Id,
                        Letters = letter,
                        User_Id = currentUser.UserName
                    };
                    _context.responsives.Add(responsives);
                }

                if (letterVM.AttachFiles != null)
                {
                    foreach (var file in letterVM.AttachFiles)
                    {
                        if (file != null && file.Length > 0)
                        {
                            var uploadsFolder = Path.Combine(_hostingEnvironment.WebRootPath, "uploads");
                            if (!Directory.Exists(uploadsFolder))
                            {
                                Directory.CreateDirectory(uploadsFolder);
                            }
                            Random rnd = new Random();
                            var uniqueFileName = DateTime.Now.ToString("yyyyMMddHHmmssfff") +'_' + rnd.Next(1, 11) + '_' + file.FileName;
                            var filePath = Path.Combine(uploadsFolder, uniqueFileName);

                            using (var fileStream = new FileStream(filePath, FileMode.Create))
                            {
                                await file.CopyToAsync(fileStream);
                            }
                            Attach attach = new Attach
                            {
                                Attach_Name = uniqueFileName,
                                Attach_Type = file.ContentType,
                                Letters = letter,
                            };

                            _context.attach.Add(attach);
                            
                        }
                    }
                }
                await _context.SaveChangesAsync();
                return RedirectToAction("Assigned", "Home");
            }
            var users = _context.Users.ToList();
            var types = _context.typeOfLetter.ToList();
            ViewBag.TypeLetter = new SelectList(types, "Type_Id", "Type_Description");
            ViewBag.UsersList = new SelectList(users, "Id", "UserName");

            return View(letterVM);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var letter = await _context.letter.Include(x => x.Users).FirstOrDefaultAsync(x => x.Letter_Id == id);
            if (letter == null)
            {
                return NotFound();
            }

            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();
            if (!await CanAccessLetterAsync(letter, currentUser))
            {
                return Forbid();
            }

            letter.IsDeleted = true;
            await _context.SaveChangesAsync();

            var referer = Request.Headers["Referer"].ToString();
            if (!string.IsNullOrEmpty(referer) && referer.Contains("Assigned"))
            {
                return RedirectToAction("Assigned", "Home");
            }
            if (!string.IsNullOrEmpty(referer) && referer.Contains("Creater"))
            {
                return RedirectToAction("Creater", "Home");
            }
            return RedirectToAction("Index", "Home");
        }
        
        private bool LetterExists(int id)
        {
            return _context.letter.Any(e => e.Letter_Id == id);
        }

        [HttpPost]
        public async Task<IActionResult> Seened(int id)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) { return NotFound(); };
            SeenLetter seened = new SeenLetter
            {
                Letter_Id = id,
                User_Id = currentUser.Id
            };
            _context.seenLetter.Add(seened);
            await _context.SaveChangesAsync();
            return Json(seened.Seen_Id);
        }
        public async Task<IActionResult> RemoveFile(string? fileName, int? id)
        {
            if (fileName != null && id != null)
            {
                var letter = await _context.letter.Include(l => l.Attachs)
                    .FirstOrDefaultAsync(e => e.Letter_Id == id);

                if (letter != null)
                {
                    var attachToRemove = letter.Attachs.FirstOrDefault(a => a.Attach_Name == fileName);
                    if (attachToRemove != null)
                    {
                        attachToRemove.IsDeleted = true;
                        await _context.SaveChangesAsync();
                    }
                }
            }
            return RedirectToAction("Edit", new { id = id });
        }
    }
}
