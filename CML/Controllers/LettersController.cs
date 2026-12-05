using System.Globalization;
using System.Security.Cryptography;
using CML.Context;
using CML.Models;
using CML.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;

namespace CML.Controllers
{
    [Authorize]
    public class LettersController : Controller
    {
        private const long MaxAttachmentSizeBytes = 25 * 1024 * 1024; // 25 MB
        private static readonly HashSet<string> AllowedAttachmentExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".jpg", ".jpeg", ".png", ".zip", ".rar", ".txt"
        };
        private static readonly HashSet<string> InlinePreviewExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf", ".jpg", ".jpeg", ".png"
        };

        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _hostingEnvironment;
        private readonly ILogger<LettersController> _logger;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly Services.IUserHierarchyService _hierarchyService;

        public LettersController(AppDbContext context,
            IWebHostEnvironment hostingEnvironment,
            ILogger<LettersController> logger,
            UserManager<ApplicationUser> userManager,
            Services.IUserHierarchyService hierarchyService)
        {
            _context = context;
            _hostingEnvironment = hostingEnvironment;
            _logger = logger;
            _userManager = userManager;
            _hierarchyService = hierarchyService;
        }

        private string GetPrivateUploadsFolder()
        {
            var folder = Path.Combine(_hostingEnvironment.ContentRootPath, "PrivateUploads");
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }
            return folder;
        }

        private async Task<(bool IsValid, string? ErrorMessage)> ValidateAttachmentAsync(IFormFile file)
        {
            if (file.Length <= 0)
                return (false, "فایل پیوست نمی‌تواند خالی باشد.");

            if (file.Length > MaxAttachmentSizeBytes)
                return (false, $"حجم فایل «{Path.GetFileName(file.FileName)}» نباید بیشتر از ۲۵ مگابایت باشد.");

            var rawName = Path.GetFileName(file.FileName);
            var ext = Path.GetExtension(rawName);
            if (string.IsNullOrWhiteSpace(ext) || !AllowedAttachmentExtensions.Contains(ext))
            {
                return (false, $"فرمت فایل «{rawName}» مجاز نیست. فرمت‌های مجاز: pdf, doc, docx, xls, xlsx, jpg, jpeg, png, zip, rar, txt");
            }

            var header = new byte[Math.Min(512, (int)file.Length)];
            await using var stream = file.OpenReadStream();
            var read = await stream.ReadAsync(header.AsMemory(0, header.Length));

            if (!MatchesFileSignature(ext, header.AsSpan(0, read)))
            {
                return (false, $"محتوای فایل «{rawName}» با پسوند آن مطابقت ندارد یا نامعتبر است.");
            }

            return (true, null);
        }

        private static bool MatchesFileSignature(string ext, ReadOnlySpan<byte> header)
        {
            switch (ext.ToLowerInvariant())
            {
                case ".pdf":
                    return header.Length >= 4 && header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46; // %PDF
                case ".jpg":
                case ".jpeg":
                    return header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
                case ".png":
                    return header.Length >= 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                           header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A;
                case ".zip":
                case ".docx":
                case ".xlsx":
                    return header.Length >= 2 && header[0] == 0x50 && header[1] == 0x4B; // PK
                case ".doc":
                case ".xls":
                    return (header.Length >= 4 && header[0] == 0xD0 && header[1] == 0xCF && header[2] == 0x11 && header[3] == 0xE0) ||
                           (header.Length >= 2 && header[0] == 0x50 && header[1] == 0x4B);
                case ".rar":
                    return header.Length >= 4 && header[0] == 0x52 && header[1] == 0x61 && header[2] == 0x72 && header[3] == 0x21; // Rar!
                case ".txt":
                    for (int i = 0; i < header.Length; i++)
                    {
                        if (header[i] == 0x00) return false;
                    }
                    return true;
                default:
                    return false;
            }
        }

        private static string BuildSafeAttachmentFileName(string originalFileName)
        {
            var baseName = Path.GetFileName(originalFileName);
            var ext = Path.GetExtension(baseName).ToLowerInvariant();
            var nameOnly = Path.GetFileNameWithoutExtension(baseName);
            var cleanedChars = nameOnly
                .Select(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '_')
                .ToArray();
            var cleanedName = new string(cleanedChars).Trim('_');
            if (string.IsNullOrWhiteSpace(cleanedName))
                cleanedName = "file";
            if (cleanedName.Length > 60)
                cleanedName = cleanedName[..60];

            var randomSuffix = RandomNumberGenerator.GetInt32(1000, 9999);
            return $"{DateTime.UtcNow:yyyyMMddHHmmssfff}_{randomSuffix}_{cleanedName}{ext}";
        }

        private async Task<bool> CanAccessLetterAsync(Letter letter, ApplicationUser currentUser)
        {
            if (User.IsInRole("مدیر کل")) return true;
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
            if (dateParts.Length != 3 ||
                !int.TryParse(changePersianNumbersToEnglish(dateParts[0]), out int year) ||
                !int.TryParse(changePersianNumbersToEnglish(dateParts[1]), out int month) ||
                !int.TryParse(changePersianNumbersToEnglish(dateParts[2]), out int day))
            {
                throw new ArgumentException("فرمت تاریخ وارد شده معتبر نیست.");
            }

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
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            var users = _context.Users.ToList();
            var types = _context.typeOfLetter.ToList();
            ViewBag.TypeLetter = new SelectList(types, "Type_Id", "Type_Description");
            ViewBag.UsersList = new SelectList(users, "Id", "UserName");

            if (!string.IsNullOrEmpty(letterVM.PersianDate))
            {
                try
                {
                    letterVM.Letter_Date = ConvertPersianDateToDateTime(letterVM.PersianDate);
                }
                catch (ArgumentException ex)
                {
                    ModelState.AddModelError("PersianDate", ex.Message);
                }
            }

            if (letterVM.AttachFiles != null)
            {
                foreach (var file in letterVM.AttachFiles)
                {
                    if (file != null && file.Length > 0)
                    {
                        var validation = await ValidateAttachmentAsync(file);
                        if (!validation.IsValid)
                        {
                            ModelState.AddModelError("AttachFiles", validation.ErrorMessage ?? "فایل پیوست نامعتبر است.");
                            break;
                        }
                    }
                }
            }

            if (ModelState.IsValid)
            {
                Letter Letter = new Letter
                {
                    Letter_Id = 0,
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

                if (letterVM.AttachFiles != null)
                {
                    var uploadsFolder = GetPrivateUploadsFolder();
                    foreach (var file in letterVM.AttachFiles)
                    {
                        if (file != null && file.Length > 0)
                        {
                            var uniqueFileName = BuildSafeAttachmentFileName(file.FileName);
                            var filePath = Path.Combine(uploadsFolder, uniqueFileName);

                            await using (var fileStream = new FileStream(filePath, FileMode.CreateNew))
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
                        }
                    }
                    await _context.SaveChangesAsync();
                }

                CreaterLetter createrLetter = new CreaterLetter()
                {
                    User_Id = currentUser.Id,
                    Letter_Id = Letter.Letter_Id,
                };
                _context.createrLetter.Add(createrLetter);
                await _context.SaveChangesAsync();
                return RedirectToAction("Assigned", "Home");
            }
            return View(letterVM);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var letter = await _context.letter.Include(x => x.Users).Include(x => x.Attachs).Include(x => x.Responsives)
                .FirstOrDefaultAsync(x => x.Letter_Id == id);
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
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            var letter = await _context.letter.Include(x => x.Users).Include(x => x.Attachs).Include(x => x.Responsives)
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
                try
                {
                    letterVM.Letter_Date = ConvertPersianDateToDateTime(letterVM.PersianDate);
                }
                catch (ArgumentException ex)
                {
                    ModelState.AddModelError("PersianDate", ex.Message);
                }
            }

            if (letterVM.AttachFiles != null)
            {
                foreach (var file in letterVM.AttachFiles)
                {
                    if (file != null && file.Length > 0)
                    {
                        var validation = await ValidateAttachmentAsync(file);
                        if (!validation.IsValid)
                        {
                            ModelState.AddModelError("AttachFiles", validation.ErrorMessage ?? "فایل پیوست نامعتبر است.");
                            break;
                        }
                    }
                }
            }

            if (ModelState.IsValid)
            {
                if (letterVM.Letter_Date.HasValue && !string.IsNullOrEmpty(letterVM.PersianDate))
                {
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
                foreach (var user in letterVM.User)
                {
                    var existUser = await _userManager.FindByIdAsync(user);
                    if (existUser != null) { letter.Users.Add(existUser); }
                }

                _context.Update(letter);
                await _context.SaveChangesAsync();
                if (letterVM.Desc_Assign != null)
                {
                    string currentDateTime = DateTime.Now.GetPersianDate();

                    Responsives responsives = new Responsives
                    {
                        Res_Text = letterVM.Desc_Assign,
                        Res_Date = currentDateTime,
                        Letter_Id = letter.Letter_Id,
                        Letters = letter,
                        User_Id = currentUser.UserName ?? string.Empty
                    };
                    _context.responsives.Add(responsives);
                }

                if (letterVM.AttachFiles != null)
                {
                    var uploadsFolder = GetPrivateUploadsFolder();
                    foreach (var file in letterVM.AttachFiles)
                    {
                        if (file != null && file.Length > 0)
                        {
                            var uniqueFileName = BuildSafeAttachmentFileName(file.FileName);
                            var filePath = Path.Combine(uploadsFolder, uniqueFileName);

                            await using (var fileStream = new FileStream(filePath, FileMode.CreateNew))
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
            letterVM.AttachFileName = letter.Attachs.Select(x => x.Attach_Name).ToList();
            letterVM.Responsives = letter.Responsives.Select(u => new ResponsivesVM
            {
                Letter_Id = u.Letter_Id,
                Res_Date = u.Res_Date,
                User_Id = u.User_Id,
                Res_Text = u.Res_Text
            }).ToList();
            var users = _context.Users.ToList();
            var types = _context.typeOfLetter.ToList();
            ViewBag.TypeLetter = new SelectList(types, "Type_Id", "Type_Description");
            ViewBag.UsersList = new SelectList(users, "Id", "UserName");

            return View(letterVM);
        }

        [HttpGet("Letters/Attachment/{id:int}/{fileName}")]
        public async Task<IActionResult> DownloadFile(int id, string fileName)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            var letter = await _context.letter
                .Include(x => x.Users)
                .Include(x => x.Attachs)
                .FirstOrDefaultAsync(x => x.Letter_Id == id);
            if (letter == null) return NotFound();

            if (!await CanAccessLetterAsync(letter, currentUser))
            {
                return Forbid();
            }

            var safeFileName = Path.GetFileName(fileName);
            if (string.IsNullOrWhiteSpace(safeFileName) || safeFileName != fileName)
            {
                return BadRequest();
            }

            var attach = letter.Attachs.FirstOrDefault(a => a.Attach_Name == safeFileName);
            if (attach == null)
            {
                return NotFound();
            }

            var privateBase = Path.GetFullPath(GetPrivateUploadsFolder());
            var privatePath = Path.GetFullPath(Path.Combine(privateBase, safeFileName));
            string? resolvedPath = null;

            if (privatePath.StartsWith(privateBase + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                System.IO.File.Exists(privatePath))
            {
                resolvedPath = privatePath;
            }
            else
            {
                var legacyBase = Path.GetFullPath(Path.Combine(_hostingEnvironment.WebRootPath, "uploads"));
                var legacyPath = Path.GetFullPath(Path.Combine(legacyBase, safeFileName));
                if (legacyPath.StartsWith(legacyBase + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                    System.IO.File.Exists(legacyPath))
                {
                    resolvedPath = legacyPath;
                }
            }

            if (resolvedPath == null)
            {
                return NotFound();
            }

            Response.Headers["X-Content-Type-Options"] = "nosniff";
            var ext = Path.GetExtension(safeFileName);
            var provider = new FileExtensionContentTypeProvider();
            if (!provider.TryGetContentType(safeFileName, out var contentType) ||
                !AllowedAttachmentExtensions.Contains(ext))
            {
                contentType = "application/octet-stream";
            }

            if (InlinePreviewExtensions.Contains(ext))
            {
                return PhysicalFile(resolvedPath, contentType);
            }

            return PhysicalFile(resolvedPath, contentType, safeFileName);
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
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Seened(int id)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            var letter = await _context.letter.Include(x => x.Users).FirstOrDefaultAsync(x => x.Letter_Id == id);
            if (letter == null) return NotFound();

            if (!await CanAccessLetterAsync(letter, currentUser))
            {
                return Forbid();
            }

            var existing = await _context.seenLetter
                .FirstOrDefaultAsync(s => s.Letter_Id == id && s.User_Id == currentUser.Id);
            if (existing != null)
            {
                return Json(existing.Seen_Id);
            }

            SeenLetter seened = new SeenLetter
            {
                Letter_Id = id,
                User_Id = currentUser.Id
            };
            _context.seenLetter.Add(seened);
            await _context.SaveChangesAsync();
            return Json(seened.Seen_Id);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveFile(string? fileName, int? id)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return Unauthorized();

            if (string.IsNullOrWhiteSpace(fileName) || id == null)
            {
                return BadRequest();
            }

            var letter = await _context.letter
                .Include(l => l.Users)
                .Include(l => l.Attachs)
                .FirstOrDefaultAsync(e => e.Letter_Id == id);
            if (letter == null)
            {
                return NotFound();
            }

            if (!await CanAccessLetterAsync(letter, currentUser))
            {
                return Forbid();
            }

            var safeFileName = Path.GetFileName(fileName);
            var attachToRemove = letter.Attachs.FirstOrDefault(a => a.Attach_Name == safeFileName);
            if (attachToRemove == null)
            {
                return NotFound();
            }

            attachToRemove.IsDeleted = true;
            await _context.SaveChangesAsync();

            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                return Json(new { success = true });
            }

            return RedirectToAction("Edit", new { id = id });
        }
    }
}
