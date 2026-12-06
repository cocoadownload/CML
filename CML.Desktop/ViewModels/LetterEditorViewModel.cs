using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CML.Context;
using CML.Desktop.Infrastructure;
using CML.Desktop.Services;
using CML.Helpers;
using CML.Models;
using CML.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;

namespace CML.Desktop.ViewModels
{
    public sealed class SelectableUserItem : ObservableObject
    {
        private bool _isSelected;
        public string Id { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;

        public bool IsSelected
        {
            get => _isSelected;
            set => SetProperty(ref _isSelected, value);
        }
    }

    public sealed class PendingAttachmentItem
    {
        public string FullPath { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string SizeText { get; set; } = string.Empty;
    }

    public sealed class LetterEditorViewModel : ObservableObject
    {
        private readonly Action<string> _notifySuccess;
        private readonly Action<string> _notifyError;
        private readonly Action _navigateBack;

        private int? _editingLetterId;
        private bool _isBusy;
        private int? _selectedTypeId;
        private string _sendReceive = string.Empty;
        private string _receiver = string.Empty;
        private string _sender = string.Empty;
        private string _letterTitle = string.Empty;
        private string _letterNum = string.Empty;
        private string _persianDate = string.Empty;
        private string _reference = string.Empty;
        private string _description = string.Empty;
        private string _newReplyText = string.Empty;
        private string _recipientSearch = string.Empty;

        public ObservableCollection<SelectOptionItem<int>> LetterTypes { get; } = new();
        public ObservableCollection<SelectOptionItem<string>> SendReceiveOptions { get; } = new()
        {
            new SelectOptionItem<string> { Value = "", Display = "تعریف نشده" },
            new SelectOptionItem<string> { Value = "Receiver", Display = "سند ارسال شده" },
            new SelectOptionItem<string> { Value = "Sender", Display = "سند دریافت شده" }
        };

        private readonly List<SelectableUserItem> _allRecipients = new();
        public ObservableCollection<SelectableUserItem> FilteredRecipients { get; } = new();
        public ObservableCollection<PendingAttachmentItem> PendingFiles { get; } = new();
        public ObservableCollection<LetterAttachmentItemVM> ExistingAttachments { get; } = new();
        public ObservableCollection<LetterReplyItemVM> ExistingReplies { get; } = new();

        public bool IsEditMode => _editingLetterId.HasValue;
        public string PageHeading => IsEditMode ? "ویرایش سند" : "ایجاد سند جدید";
        public string PageSubheading => IsEditMode
            ? "اطلاعات سند، مخاطبان، پیوست‌ها و پاسخ‌ها را به‌روزرسانی کنید"
            : "مشخصات نامه، مخاطبان و فایل‌های پیوست را وارد نمایید";
        public string SaveButtonText => IsEditMode ? "ذخیره تغییرات" : "ثبت سند";

        public bool IsBusy
        {
            get => _isBusy;
            set => SetProperty(ref _isBusy, value);
        }

        public int? SelectedTypeId
        {
            get => _selectedTypeId;
            set => SetProperty(ref _selectedTypeId, value);
        }

        public string SendReceive
        {
            get => _sendReceive;
            set
            {
                if (SetProperty(ref _sendReceive, value))
                {
                    OnPropertyChanged(nameof(ShowReceiverField));
                    OnPropertyChanged(nameof(ShowSenderField));
                }
            }
        }

        public bool ShowReceiverField => SendReceive == "Receiver";
        public bool ShowSenderField => SendReceive == "Sender";

        public string Receiver
        {
            get => _receiver;
            set => SetProperty(ref _receiver, value);
        }

        public string Sender
        {
            get => _sender;
            set => SetProperty(ref _sender, value);
        }

        public string LetterTitle
        {
            get => _letterTitle;
            set => SetProperty(ref _letterTitle, value);
        }

        public string LetterNum
        {
            get => _letterNum;
            set => SetProperty(ref _letterNum, value);
        }

        public string PersianDate
        {
            get => _persianDate;
            set => SetProperty(ref _persianDate, value);
        }

        public string Reference
        {
            get => _reference;
            set => SetProperty(ref _reference, value);
        }

        public string Description
        {
            get => _description;
            set => SetProperty(ref _description, value);
        }

        public string NewReplyText
        {
            get => _newReplyText;
            set => SetProperty(ref _newReplyText, value);
        }

        public string RecipientSearch
        {
            get => _recipientSearch;
            set
            {
                if (SetProperty(ref _recipientSearch, value))
                {
                    ApplyRecipientFilter();
                }
            }
        }

        public int SelectedRecipientCount => _allRecipients.Count(r => r.IsSelected);

        public RelayCommand PickFilesCommand { get; }
        public RelayCommand<PendingAttachmentItem?> RemovePendingFileCommand { get; }
        public AsyncRelayCommand<LetterAttachmentItemVM?> DeleteExistingAttachmentCommand { get; }
        public RelayCommand<LetterAttachmentItemVM?> OpenExistingAttachmentCommand { get; }
        public AsyncRelayCommand SaveCommand { get; }
        public RelayCommand CancelCommand { get; }

        public LetterEditorViewModel(
            Action<string> notifySuccess,
            Action<string> notifyError,
            Action navigateBack)
        {
            _notifySuccess = notifySuccess;
            _notifyError = notifyError;
            _navigateBack = navigateBack;

            PickFilesCommand = new RelayCommand(PickFiles);
            RemovePendingFileCommand = new RelayCommand<PendingAttachmentItem?>(item =>
            {
                if (item != null) PendingFiles.Remove(item);
            });
            DeleteExistingAttachmentCommand = new AsyncRelayCommand<LetterAttachmentItemVM?>(DeleteExistingAttachmentAsync);
            OpenExistingAttachmentCommand = new RelayCommand<LetterAttachmentItemVM?>(OpenExistingAttachment);
            SaveCommand = new AsyncRelayCommand(SaveAsync, () => !IsBusy);
            CancelCommand = new RelayCommand(_navigateBack);
        }

        public async Task LoadCreateAsync()
        {
            _editingLetterId = null;
            NotifyHeaderProps();
            ResetFields();
            PersianDate = PersianDateHelper.ToPersianDate(DateTime.Now);
            await LoadLookupsAsync(null);
        }

        public async Task<bool> LoadEditAsync(int letterId)
        {
            _editingLetterId = letterId;
            NotifyHeaderProps();
            ResetFields();

            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
            var currentUser = session.CurrentUser;
            if (currentUser == null) return false;

            IsBusy = true;
            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var hierarchy = scope.ServiceProvider.GetRequiredService<IUserHierarchyService>();

                var letter = await db.letter
                    .Include(x => x.Users)
                    .Include(x => x.Attachs)
                    .Include(x => x.Responsives)
                    .FirstOrDefaultAsync(x => x.Letter_Id == letterId);

                if (letter == null)
                {
                    _notifyError("سند مورد نظر یافت نشد.");
                    return false;
                }

                if (!await CanAccessLetterAsync(db, hierarchy, session, letter, currentUser))
                {
                    _notifyError("شما مجوز دسترسی به این سند را ندارید.");
                    return false;
                }

                await LoadLookupsAsync(letter.Users.Select(u => u.Id).ToHashSet());

                SelectedTypeId = letter.Type_Id;
                SendReceive = letter.Send_Receive ?? string.Empty;
                Receiver = letter.Receiver ?? string.Empty;
                Sender = letter.Sender ?? string.Empty;
                LetterTitle = letter.Letter_Title;
                LetterNum = letter.Letter_Num ?? string.Empty;
                PersianDate = letter.Letter_Date.HasValue
                    ? PersianDateHelper.ToPersianDate(letter.Letter_Date.Value)
                    : PersianDateHelper.ToPersianDate(DateTime.Now);
                Reference = letter.Refrence ?? string.Empty;
                Description = letter.Description ?? string.Empty;

                ExistingAttachments.Clear();
                foreach (var a in letter.Attachs)
                {
                    ExistingAttachments.Add(new LetterAttachmentItemVM
                    {
                        AttachId = a.Attach_Id,
                        FileName = a.Attach_Name,
                        DisplayName = a.Attach_Name.Length > 26 && a.Attach_Name.Contains('_')
                            ? a.Attach_Name[(a.Attach_Name.IndexOf('_', a.Attach_Name.IndexOf('_') + 1) + 1)..]
                            : a.Attach_Name,
                        ContentType = a.Attach_Type
                    });
                }

                ExistingReplies.Clear();
                foreach (var r in letter.Responsives.OrderByDescending(x => x.Res_Id))
                {
                    ExistingReplies.Add(new LetterReplyItemVM
                    {
                        UserId = r.User_Id,
                        Text = r.Res_Text,
                        Date = PersianDateHelper.ToPersianDigits(r.Res_Date)
                    });
                }

                return true;
            }
            catch (Exception ex)
            {
                _notifyError($"خطا در بارگذاری سند: {ex.Message}");
                return false;
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void NotifyHeaderProps()
        {
            OnPropertyChanged(nameof(IsEditMode));
            OnPropertyChanged(nameof(PageHeading));
            OnPropertyChanged(nameof(PageSubheading));
            OnPropertyChanged(nameof(SaveButtonText));
        }

        private void ResetFields()
        {
            SelectedTypeId = null;
            SendReceive = string.Empty;
            Receiver = string.Empty;
            Sender = string.Empty;
            LetterTitle = string.Empty;
            LetterNum = string.Empty;
            PersianDate = string.Empty;
            Reference = string.Empty;
            Description = string.Empty;
            NewReplyText = string.Empty;
            RecipientSearch = string.Empty;
            PendingFiles.Clear();
            ExistingAttachments.Clear();
            ExistingReplies.Clear();
        }

        private async Task LoadLookupsAsync(HashSet<string>? preselectedUserIds)
        {
            using var scope = DesktopServiceHost.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var types = await db.typeOfLetter.AsNoTracking().OrderBy(t => t.Type_Id).ToListAsync();
            LetterTypes.Clear();
            foreach (var t in types)
            {
                LetterTypes.Add(new SelectOptionItem<int> { Value = t.Type_Id, Display = t.Type_Description ?? string.Empty });
            }
            if (SelectedTypeId == null && LetterTypes.Count > 0 && !IsEditMode)
            {
                SelectedTypeId = LetterTypes[0].Value;
            }

            var users = await db.Users.AsNoTracking()
                .Where(u => u.IsActive)
                .OrderBy(u => u.FirstName).ThenBy(u => u.LastName)
                .ToListAsync();

            _allRecipients.Clear();
            foreach (var u in users)
            {
                var item = new SelectableUserItem
                {
                    Id = u.Id,
                    DisplayName = $"{u.FirstName} {u.LastName}".Trim(),
                    UserName = u.UserName ?? string.Empty,
                    IsSelected = preselectedUserIds != null && preselectedUserIds.Contains(u.Id)
                };
                item.PropertyChanged += (_, args) =>
                {
                    if (args.PropertyName == nameof(SelectableUserItem.IsSelected))
                        OnPropertyChanged(nameof(SelectedRecipientCount));
                };
                _allRecipients.Add(item);
            }
            ApplyRecipientFilter();
            OnPropertyChanged(nameof(SelectedRecipientCount));
        }

        private void ApplyRecipientFilter()
        {
            FilteredRecipients.Clear();
            var q = RecipientSearch.Trim();
            foreach (var r in _allRecipients)
            {
                if (string.IsNullOrEmpty(q) ||
                    r.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    r.UserName.Contains(q, StringComparison.OrdinalIgnoreCase))
                {
                    FilteredRecipients.Add(r);
                }
            }
        }

        private void PickFiles()
        {
            var dlg = new OpenFileDialog
            {
                Multiselect = true,
                Title = "انتخاب فایل‌های پیوست",
                Filter = "اسناد و تصاویر مجاز|*.pdf;*.doc;*.docx;*.xls;*.xlsx;*.jpg;*.jpeg;*.png;*.zip;*.rar;*.txt"
            };
            if (dlg.ShowDialog() != true) return;

            foreach (var path in dlg.FileNames)
            {
                var validation = AttachmentSecurityHelper.ValidateAttachmentFile(path);
                if (!validation.IsValid)
                {
                    _notifyError(validation.ErrorMessage ?? "فایل پیوست نامعتبر است.");
                    continue;
                }
                if (PendingFiles.Any(p => string.Equals(p.FullPath, path, StringComparison.OrdinalIgnoreCase)))
                    continue;

                var len = new FileInfo(path).Length;
                string sizeText = len >= 1024 * 1024
                    ? $"{len / (1024.0 * 1024.0):F2} MB"
                    : $"{Math.Max(1, len / 1024)} KB";

                PendingFiles.Add(new PendingAttachmentItem
                {
                    FullPath = path,
                    FileName = Path.GetFileName(path),
                    SizeText = sizeText
                });
            }
        }

        private void OpenExistingAttachment(LetterAttachmentItemVM? item)
        {
            if (item == null) return;
            var storage = DesktopServiceHost.Services.GetRequiredService<DesktopStorageService>();
            if (!storage.OpenAttachmentWithShell(item.FileName, out var err))
            {
                _notifyError(err ?? "خطا در باز کردن فایل.");
            }
        }

        private async Task DeleteExistingAttachmentAsync(LetterAttachmentItemVM? item)
        {
            if (item == null || !_editingLetterId.HasValue) return;

            var confirm = MessageBox.Show(
                $"آیا از حذف فایل پیوست «{item.DisplayName}» مطمئن هستید؟",
                "تایید حذف پیوست",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No,
                MessageBoxOptions.RightAlign | MessageBoxOptions.RtlReading);
            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var attach = await db.attach.FirstOrDefaultAsync(a => a.Attach_Id == item.AttachId && a.Letter_Id == _editingLetterId.Value);
                if (attach != null)
                {
                    attach.IsDeleted = true;
                    await db.SaveChangesAsync();
                }
                ExistingAttachments.Remove(item);
                _notifySuccess("فایل پیوست حذف شد.");
            }
            catch (Exception ex)
            {
                _notifyError($"خطا در حذف فایل پیوست: {ex.Message}");
            }
        }

        private async Task SaveAsync()
        {
            if (SelectedTypeId == null || SelectedTypeId <= 0)
            {
                _notifyError("انتخاب نوع سند الزامی است.");
                return;
            }
            if (string.IsNullOrWhiteSpace(LetterTitle))
            {
                _notifyError("عنوان سند الزامی است.");
                return;
            }
            if (!PersianDateHelper.TryParsePersianDate(PersianDate, out var parsedDate))
            {
                _notifyError("لطفاً تاریخ شمسی معتبر با فرمت YYYY/MM/DD وارد نمایید.");
                return;
            }

            var selectedUserIds = _allRecipients.Where(r => r.IsSelected).Select(r => r.Id).ToList();
            if (selectedUserIds.Count == 0)
            {
                _notifyError("باید حداقل یک نفر به عنوان مخاطب (قابل توجه) انتخاب شود.");
                return;
            }

            foreach (var pf in PendingFiles)
            {
                var validation = AttachmentSecurityHelper.ValidateAttachmentFile(pf.FullPath);
                if (!validation.IsValid)
                {
                    _notifyError(validation.ErrorMessage ?? "فایل پیوست نامعتبر است.");
                    return;
                }
            }

            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
            var currentUser = session.CurrentUser;
            if (currentUser == null) return;

            var storage = DesktopServiceHost.Services.GetRequiredService<DesktopStorageService>();

            IsBusy = true;
            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var hierarchy = scope.ServiceProvider.GetRequiredService<IUserHierarchyService>();

                if (!_editingLetterId.HasValue)
                {
                    var letter = new Letter
                    {
                        Letter_Id = 0,
                        Letter_Num = string.IsNullOrWhiteSpace(LetterNum) ? null : LetterNum.Trim(),
                        Letter_Title = LetterTitle.Trim(),
                        Letter_Date = parsedDate,
                        Description = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim(),
                        Receiver = string.IsNullOrWhiteSpace(Receiver) ? null : Receiver.Trim(),
                        Refrence = string.IsNullOrWhiteSpace(Reference) ? null : Reference.Trim(),
                        Sender = string.IsNullOrWhiteSpace(Sender) ? null : Sender.Trim(),
                        Send_Receive = string.IsNullOrWhiteSpace(SendReceive) ? null : SendReceive,
                        Type_Id = SelectedTypeId.Value
                    };

                    foreach (var uid in selectedUserIds)
                    {
                        var u = await db.Users.FirstOrDefaultAsync(x => x.Id == uid);
                        if (u != null) letter.Users.Add(u);
                    }

                    db.letter.Add(letter);
                    await db.SaveChangesAsync();

                    foreach (var pf in PendingFiles)
                    {
                        var (savedName, mime) = await storage.SaveAttachmentAsync(pf.FullPath);
                        db.attach.Add(new Attach
                        {
                            Attach_Name = savedName,
                            Attach_Type = mime,
                            Letters = letter
                        });
                    }

                    db.createrLetter.Add(new CreaterLetter
                    {
                        User_Id = currentUser.Id,
                        Letter_Id = letter.Letter_Id
                    });

                    await db.SaveChangesAsync();
                    await session.RefreshUnreadCountAsync();
                    _notifySuccess("سند جدید با موفقیت ثبت شد.");
                    _navigateBack();
                }
                else
                {
                    var letter = await db.letter
                        .Include(x => x.Users)
                        .Include(x => x.Attachs)
                        .Include(x => x.Responsives)
                        .FirstOrDefaultAsync(x => x.Letter_Id == _editingLetterId.Value);

                    if (letter == null)
                    {
                        _notifyError("سند مورد نظر یافت نشد.");
                        return;
                    }

                    if (!await CanAccessLetterAsync(db, hierarchy, session, letter, currentUser))
                    {
                        _notifyError("شما مجوز ویرایش این سند را ندارید.");
                        return;
                    }

                    letter.Letter_Date = parsedDate;
                    letter.Letter_Num = string.IsNullOrWhiteSpace(LetterNum) ? null : LetterNum.Trim();
                    letter.Letter_Title = LetterTitle.Trim();
                    letter.Description = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim();
                    letter.Receiver = string.IsNullOrWhiteSpace(Receiver) ? null : Receiver.Trim();
                    letter.Refrence = string.IsNullOrWhiteSpace(Reference) ? null : Reference.Trim();
                    letter.Sender = string.IsNullOrWhiteSpace(Sender) ? null : Sender.Trim();
                    letter.Send_Receive = string.IsNullOrWhiteSpace(SendReceive) ? null : SendReceive;
                    letter.Type_Id = SelectedTypeId.Value;

                    // بازنشانی وضعیت مشاهده مخاطبان پس از ویرایش (همسو با کنترلر وب)
                    var existingUserIds = letter.Users.Select(u => u.Id).ToList();
                    var seenRows = await db.seenLetter
                        .Where(s => s.Letter_Id == letter.Letter_Id && existingUserIds.Contains(s.User_Id))
                        .ToListAsync();
                    if (seenRows.Count > 0) db.seenLetter.RemoveRange(seenRows);

                    letter.Users.Clear();
                    foreach (var uid in selectedUserIds)
                    {
                        var u = await db.Users.FirstOrDefaultAsync(x => x.Id == uid);
                        if (u != null) letter.Users.Add(u);
                    }

                    if (!string.IsNullOrWhiteSpace(NewReplyText))
                    {
                        db.responsives.Add(new Responsives
                        {
                            Res_Text = NewReplyText.Trim(),
                            Res_Date = PersianDateHelper.ToPersianDate(DateTime.Now),
                            Letter_Id = letter.Letter_Id,
                            Letters = letter,
                            User_Id = currentUser.UserName ?? string.Empty
                        });
                    }

                    foreach (var pf in PendingFiles)
                    {
                        var (savedName, mime) = await storage.SaveAttachmentAsync(pf.FullPath);
                        db.attach.Add(new Attach
                        {
                            Attach_Name = savedName,
                            Attach_Type = mime,
                            Letters = letter
                        });
                    }

                    await db.SaveChangesAsync();
                    await session.RefreshUnreadCountAsync();
                    _notifySuccess("تغییرات سند با موفقیت ذخیره شد.");
                    _navigateBack();
                }
            }
            catch (Exception ex)
            {
                _notifyError($"خطا در ذخیره‌سازی سند: {ex.Message}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private static async Task<bool> CanAccessLetterAsync(
            AppDbContext db,
            IUserHierarchyService hierarchy,
            DesktopSessionService session,
            Letter letter,
            ApplicationUser currentUser)
        {
            if (session.IsSupremeAdmin) return true;
            var accessible = await hierarchy.GetAllSubordinateUserIdsAsync(currentUser.Id);
            accessible.Add(currentUser.Id);

            bool isRecipient = letter.Users.Any(u => accessible.Contains(u.Id));
            bool isCreator = await db.createrLetter.AnyAsync(cl => accessible.Contains(cl.User_Id) && cl.Letter_Id == letter.Letter_Id);
            return isRecipient || isCreator;
        }
    }
}
