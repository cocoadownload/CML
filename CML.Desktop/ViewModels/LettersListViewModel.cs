using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CML.Context;
using CML.Desktop.Infrastructure;
using CML.Desktop.Services;
using CML.Helpers;
using CML.Lib;
using CML.Models;
using CML.Services;
using CML.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;

namespace CML.Desktop.ViewModels
{
    public enum LetterListScope
    {
        All,
        Assigned,
        Creater
    }

    public sealed class LetterAttachmentItemVM
    {
        public int AttachId { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
    }

    public sealed class LetterReplyItemVM
    {
        public string UserId { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
    }

    public sealed class LetterRowViewModel : ObservableObject
    {
        private bool _isSelected;
        private bool _isSeen;

        public int LetterId { get; set; }
        public string LetterNum { get; set; } = string.Empty;
        public string LetterTitle { get; set; } = string.Empty;
        public string PersianDate { get; set; } = string.Empty;
        public string TypeDescription { get; set; } = string.Empty;
        public string CreatorFullName { get; set; } = string.Empty;
        public string SendReceiveCode { get; set; } = string.Empty;
        public string SendReceiveDisplay { get; set; } = string.Empty;
        public string PartyDisplay { get; set; } = string.Empty;
        public string Reference { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string RecipientsDisplay { get; set; } = string.Empty;

        public ObservableCollection<LetterAttachmentItemVM> Attachments { get; } = new();
        public ObservableCollection<LetterReplyItemVM> Replies { get; } = new();

        public int AttachmentsCount => Attachments.Count;
        public int RepliesCount => Replies.Count;

        public bool IsSelected
        {
            get => _isSelected;
            set => SetProperty(ref _isSelected, value);
        }

        public bool IsSeen
        {
            get => _isSeen;
            set
            {
                if (SetProperty(ref _isSeen, value))
                    OnPropertyChanged(nameof(SeenStatusText));
            }
        }

        public string SeenStatusText => IsSeen ? "خوانده‌شده" : "خوانده‌نشده";
    }

    public sealed class SelectOptionItem<T>
    {
        public T Value { get; set; } = default!;
        public string Display { get; set; } = string.Empty;
    }

    public sealed class LettersListViewModel : ObservableObject
    {
        private readonly Action<string> _notifySuccess;
        private readonly Action<string> _notifyError;
        private readonly Action<int> _openEditLetter;

        private LetterListScope _scope;
        private bool _isBusy;
        private string _quickSearch = string.Empty;
        private bool _onlyUnread;
        private bool _isAllSelected;
        private string _selectedBulkAction = string.Empty;
        private LetterRowViewModel? _selectedLetter;
        private string _newReplyText = string.Empty;

        private int _pageNumber = 1;
        private int _pageSize = 20;
        private int _totalCount;
        private int _totalPages = 1;

        public FilterVM ActiveFilter { get; private set; } = new();

        public ObservableCollection<LetterRowViewModel> Letters { get; } = new();
        public ObservableCollection<SelectOptionItem<int?>> LetterTypes { get; } = new();
        public ObservableCollection<SelectOptionItem<string?>> UsersLookup { get; } = new();
        public ObservableCollection<int> PageSizeOptions { get; } = new() { 10, 20, 50, 100 };

        public ObservableCollection<SelectOptionItem<string>> BulkActions { get; } = new()
        {
            new SelectOptionItem<string> { Value = "", Display = "عملیات گروهی..." },
            new SelectOptionItem<string> { Value = "markAsRead", Display = "علامت‌گذاری به عنوان خوانده شده" },
            new SelectOptionItem<string> { Value = "markAsUnread", Display = "علامت‌گذاری به عنوان خوانده نشده" },
            new SelectOptionItem<string> { Value = "delete", Display = "حذف نامه‌های انتخاب شده" }
        };

        public LetterListScope Scope
        {
            get => _scope;
            set
            {
                if (SetProperty(ref _scope, value))
                {
                    OnPropertyChanged(nameof(ScopeTitle));
                    OnPropertyChanged(nameof(ScopeSubtitle));
                }
            }
        }

        public string ScopeTitle => Scope switch
        {
            LetterListScope.All => "همه اسناد و مکاتبات",
            LetterListScope.Assigned => "صندوق ورودی (اسناد دریافت شده)",
            LetterListScope.Creater => "اسناد ارسال شده",
            _ => "اسناد"
        };

        public string ScopeSubtitle => $"مجموع {PersianDateHelper.ToPersianDigits(TotalCount.ToString())} سند مطابق فیلترهای فعال";

        public bool IsBusy
        {
            get => _isBusy;
            set => SetProperty(ref _isBusy, value);
        }

        public string QuickSearch
        {
            get => _quickSearch;
            set => SetProperty(ref _quickSearch, value);
        }

        public bool OnlyUnread
        {
            get => _onlyUnread;
            set
            {
                if (SetProperty(ref _onlyUnread, value))
                {
                    ActiveFilter.OnlyUnread = value ? true : null;
                    PageNumber = 1;
                    _ = LoadAsync();
                }
            }
        }

        public bool IsAllSelected
        {
            get => _isAllSelected;
            set
            {
                if (SetProperty(ref _isAllSelected, value))
                {
                    foreach (var row in Letters)
                        row.IsSelected = value;
                    OnPropertyChanged(nameof(SelectedCount));
                }
            }
        }

        public int SelectedCount => Letters.Count(x => x.IsSelected);

        public string SelectedBulkAction
        {
            get => _selectedBulkAction;
            set => SetProperty(ref _selectedBulkAction, value);
        }

        public LetterRowViewModel? SelectedLetter
        {
            get => _selectedLetter;
            set
            {
                if (SetProperty(ref _selectedLetter, value))
                {
                    NewReplyText = string.Empty;
                }
            }
        }

        public string NewReplyText
        {
            get => _newReplyText;
            set => SetProperty(ref _newReplyText, value);
        }

        public int PageNumber
        {
            get => _pageNumber;
            set
            {
                if (SetProperty(ref _pageNumber, value))
                    OnPropertyChanged(nameof(PaginationSummary));
            }
        }

        public int PageSize
        {
            get => _pageSize;
            set
            {
                if (SetProperty(ref _pageSize, value))
                {
                    PageNumber = 1;
                    _ = LoadAsync();
                }
            }
        }

        public int TotalCount
        {
            get => _totalCount;
            private set
            {
                if (SetProperty(ref _totalCount, value))
                {
                    OnPropertyChanged(nameof(ScopeSubtitle));
                    OnPropertyChanged(nameof(PaginationSummary));
                }
            }
        }

        public int TotalPages
        {
            get => _totalPages;
            private set
            {
                if (SetProperty(ref _totalPages, value))
                {
                    OnPropertyChanged(nameof(PaginationSummary));
                    OnPropertyChanged(nameof(CanGoPrev));
                    OnPropertyChanged(nameof(CanGoNext));
                }
            }
        }

        public bool CanGoPrev => PageNumber > 1;
        public bool CanGoNext => PageNumber < TotalPages;

        public bool HasActiveFilters =>
            !string.IsNullOrWhiteSpace(QuickSearch) ||
            ActiveFilter.Type_Id.HasValue ||
            !string.IsNullOrWhiteSpace(ActiveFilter.Send_Receive) ||
            !string.IsNullOrWhiteSpace(ActiveFilter.Letter_Title) ||
            !string.IsNullOrWhiteSpace(ActiveFilter.Receiver) ||
            !string.IsNullOrWhiteSpace(ActiveFilter.Sender) ||
            !string.IsNullOrWhiteSpace(ActiveFilter.Letter_Num) ||
            !string.IsNullOrWhiteSpace(ActiveFilter.PersianDate) ||
            !string.IsNullOrWhiteSpace(ActiveFilter.Refrence) ||
            !string.IsNullOrWhiteSpace(ActiveFilter.Mention_id) ||
            !string.IsNullOrWhiteSpace(ActiveFilter.CreatorUser) ||
            ActiveFilter.OnlyUnread == true;

        public string PaginationSummary =>
            $"صفحه {PersianDateHelper.ToPersianDigits(PageNumber.ToString())} از {PersianDateHelper.ToPersianDigits(Math.Max(1, TotalPages).ToString())} ({PersianDateHelper.ToPersianDigits(TotalCount.ToString())} سند)";

        public AsyncRelayCommand RefreshCommand { get; }
        public AsyncRelayCommand ApplyQuickSearchCommand { get; }
        public AsyncRelayCommand ClearFiltersCommand { get; }
        public AsyncRelayCommand ExecuteBulkCommand { get; }
        public AsyncRelayCommand FirstPageCommand { get; }
        public AsyncRelayCommand PrevPageCommand { get; }
        public AsyncRelayCommand NextPageCommand { get; }
        public AsyncRelayCommand LastPageCommand { get; }
        public RelayCommand<LetterRowViewModel?> EditLetterCommand { get; }
        public AsyncRelayCommand<LetterRowViewModel?> DeleteLetterCommand { get; }
        public AsyncRelayCommand<LetterRowViewModel?> MarkAsReadCommand { get; }
        public AsyncRelayCommand<LetterAttachmentItemVM?> OpenAttachmentCommand { get; }
        public AsyncRelayCommand<LetterAttachmentItemVM?> SaveAttachmentAsCommand { get; }
        public AsyncRelayCommand AddReplyCommand { get; }

        public LettersListViewModel(
            Action<string> notifySuccess,
            Action<string> notifyError,
            Action<int> openEditLetter)
        {
            _notifySuccess = notifySuccess;
            _notifyError = notifyError;
            _openEditLetter = openEditLetter;

            RefreshCommand = new AsyncRelayCommand(LoadAsync, () => !IsBusy);
            ApplyQuickSearchCommand = new AsyncRelayCommand(() =>
            {
                PageNumber = 1;
                return LoadAsync();
            });
            ClearFiltersCommand = new AsyncRelayCommand(ClearFiltersAsync);
            ExecuteBulkCommand = new AsyncRelayCommand(ExecuteBulkAsync, () => !IsBusy);

            FirstPageCommand = new AsyncRelayCommand(() => GoToPageAsync(1));
            PrevPageCommand = new AsyncRelayCommand(() => GoToPageAsync(PageNumber - 1));
            NextPageCommand = new AsyncRelayCommand(() => GoToPageAsync(PageNumber + 1));
            LastPageCommand = new AsyncRelayCommand(() => GoToPageAsync(TotalPages));

            EditLetterCommand = new RelayCommand<LetterRowViewModel?>(row =>
            {
                if (row != null) _openEditLetter(row.LetterId);
            });
            DeleteLetterCommand = new AsyncRelayCommand<LetterRowViewModel?>(DeleteSingleLetterAsync);
            MarkAsReadCommand = new AsyncRelayCommand<LetterRowViewModel?>(MarkSingleReadAsync);
            OpenAttachmentCommand = new AsyncRelayCommand<LetterAttachmentItemVM?>(OpenAttachmentAsync);
            SaveAttachmentAsCommand = new AsyncRelayCommand<LetterAttachmentItemVM?>(SaveAttachmentAsAsync);
            AddReplyCommand = new AsyncRelayCommand(AddReplyAsync);
        }

        public void SetScopeAndReset(LetterListScope scope)
        {
            Scope = scope;
            PageNumber = 1;
            SelectedLetter = null;
        }

        public async Task ApplyAdvancedFilterAsync(FilterVM filter)
        {
            ActiveFilter = filter;
            OnlyUnread = filter.OnlyUnread == true;
            PageNumber = 1;
            await LoadAsync();
        }

        private async Task ClearFiltersAsync()
        {
            QuickSearch = string.Empty;
            ActiveFilter = new FilterVM();
            _onlyUnread = false;
            OnPropertyChanged(nameof(OnlyUnread));
            OnPropertyChanged(nameof(HasActiveFilters));
            PageNumber = 1;
            await LoadAsync();
        }

        private Task GoToPageAsync(int page)
        {
            page = Math.Clamp(page, 1, Math.Max(1, TotalPages));
            if (page == PageNumber) return Task.CompletedTask;
            PageNumber = page;
            return LoadAsync();
        }

        public async Task LoadAsync()
        {
            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
            var currentUser = session.CurrentUser;
            if (currentUser == null) return;

            IsBusy = true;
            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var hierarchy = scope.ServiceProvider.GetRequiredService<IUserHierarchyService>();

                var types = await db.typeOfLetter.AsNoTracking().OrderBy(t => t.Type_Id).ToListAsync();
                LetterTypes.Clear();
                LetterTypes.Add(new SelectOptionItem<int?> { Value = null, Display = "همه انواع" });
                foreach (var t in types)
                {
                    LetterTypes.Add(new SelectOptionItem<int?> { Value = t.Type_Id, Display = t.Type_Description ?? string.Empty });
                }

                var users = await db.Users.AsNoTracking()
                    .OrderBy(u => u.FirstName).ThenBy(u => u.LastName)
                    .ToListAsync();
                UsersLookup.Clear();
                UsersLookup.Add(new SelectOptionItem<string?> { Value = null, Display = "همه کاربران" });
                foreach (var u in users)
                {
                    UsersLookup.Add(new SelectOptionItem<string?>
                    {
                        Value = u.Id,
                        Display = $"{u.FirstName} {u.LastName} ({u.UserName})".Trim()
                    });
                }

                bool isManager = session.IsSupremeAdmin;
                var accessibleIds = new List<string> { currentUser.Id };
                if (!isManager)
                {
                    var subIds = await hierarchy.GetAllSubordinateUserIdsAsync(currentUser.Id);
                    accessibleIds.AddRange(subIds);
                }

                IQueryable<Letter> query = db.letter
                    .Include(x => x.Users)
                    .Include(x => x.Attachs)
                    .Include(x => x.CreaterLetter)
                    .ThenInclude(x => x.User)
                    .Include(x => x.Responsives)
                    .AsSplitQuery();

                query = Scope switch
                {
                    LetterListScope.All => query.Where(x =>
                        isManager ||
                        x.Users.Any(u => accessibleIds.Contains(u.Id)) ||
                        db.createrLetter.Any(cl => accessibleIds.Contains(cl.User_Id) && cl.Letter_Id == x.Letter_Id)),
                    LetterListScope.Assigned => query.Where(x =>
                        isManager || x.Users.Any(u => accessibleIds.Contains(u.Id))),
                    LetterListScope.Creater => query.Where(x =>
                        isManager || db.createrLetter.Any(cl => accessibleIds.Contains(cl.User_Id) && cl.Letter_Id == x.Letter_Id)),
                    _ => query
                };

                query = ApplyQueryFilters(query, db, currentUser.Id);

                var paged = await query.OrderByDescending(x => x.Letter_Date).ThenByDescending(x => x.Letter_Id)
                    .ToPagedListAsync(PageNumber, PageSize);

                var pageLetterIds = paged.Items.Select(l => l.Letter_Id).ToList();
                var seenIds = (await db.seenLetter
                    .AsNoTracking()
                    .Where(sl => sl.User_Id == currentUser.Id && pageLetterIds.Contains(sl.Letter_Id))
                    .Select(sl => sl.Letter_Id)
                    .ToListAsync()).ToHashSet();

                var typeMap = types.ToDictionary(t => t.Type_Id, t => t.Type_Description);

                int? previouslySelectedId = SelectedLetter?.LetterId;

                Letters.Clear();
                foreach (var l in paged.Items)
                {
                    var sendRecDisplay = l.Send_Receive switch
                    {
                        "Sender" => "سند دریافت شده",
                        "Receiver" => "سند ارسال شده",
                        _ => "تعریف نشده"
                    };

                    var party = l.Send_Receive switch
                    {
                        "Sender" => l.Sender ?? "—",
                        "Receiver" => l.Receiver ?? "—",
                        _ => !string.IsNullOrWhiteSpace(l.Sender) ? l.Sender : (!string.IsNullOrWhiteSpace(l.Receiver) ? l.Receiver : "—")
                    };

                    var row = new LetterRowViewModel
                    {
                        LetterId = l.Letter_Id,
                        LetterNum = l.Letter_Num ?? "—",
                        LetterTitle = l.Letter_Title,
                        PersianDate = l.Letter_Date.HasValue
                            ? PersianDateHelper.ToPersianDigits(PersianDateHelper.ToPersianDate(l.Letter_Date.Value))
                            : "—",
                        TypeDescription = typeMap.GetValueOrDefault(l.Type_Id) ?? "نامشخص",
                        CreatorFullName = l.CreaterLetter?.User != null
                            ? $"{l.CreaterLetter.User.FirstName} {l.CreaterLetter.User.LastName}".Trim()
                            : "کاربر بایگانی‌شده",
                        SendReceiveCode = l.Send_Receive ?? "",
                        SendReceiveDisplay = sendRecDisplay,
                        PartyDisplay = party,
                        Reference = l.Refrence ?? "—",
                        Description = l.Description ?? string.Empty,
                        RecipientsDisplay = l.Users.Count > 0
                            ? string.Join("، ", l.Users.Select(u => $"{u.FirstName} {u.LastName}".Trim()))
                            : "—",
                        IsSeen = seenIds.Contains(l.Letter_Id)
                    };

                    row.PropertyChanged += (_, args) =>
                    {
                        if (args.PropertyName == nameof(LetterRowViewModel.IsSelected))
                            OnPropertyChanged(nameof(SelectedCount));
                    };

                    foreach (var a in l.Attachs)
                    {
                        row.Attachments.Add(new LetterAttachmentItemVM
                        {
                            AttachId = a.Attach_Id,
                            FileName = a.Attach_Name,
                            DisplayName = a.Attach_Name.Length > 26 && a.Attach_Name.Contains('_')
                                ? a.Attach_Name[(a.Attach_Name.IndexOf('_', a.Attach_Name.IndexOf('_') + 1) + 1)..]
                                : a.Attach_Name,
                            ContentType = a.Attach_Type
                        });
                    }

                    foreach (var r in l.Responsives.OrderByDescending(x => x.Res_Id))
                    {
                        row.Replies.Add(new LetterReplyItemVM
                        {
                            UserId = r.User_Id,
                            Text = r.Res_Text,
                            Date = PersianDateHelper.ToPersianDigits(r.Res_Date)
                        });
                    }

                    Letters.Add(row);
                }

                TotalCount = paged.TotalCount;
                TotalPages = paged.TotalPages;
                _isAllSelected = false;
                OnPropertyChanged(nameof(IsAllSelected));
                OnPropertyChanged(nameof(SelectedCount));
                OnPropertyChanged(nameof(HasActiveFilters));

                if (previouslySelectedId.HasValue)
                {
                    SelectedLetter = Letters.FirstOrDefault(x => x.LetterId == previouslySelectedId.Value);
                }

                await session.RefreshUnreadCountAsync();
            }
            catch (Exception ex)
            {
                _notifyError($"خطا در بارگذاری اسناد: {ex.Message}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private IQueryable<Letter> ApplyQueryFilters(IQueryable<Letter> data, AppDbContext db, string currentUserId)
        {
            if (!string.IsNullOrWhiteSpace(QuickSearch))
            {
                var q = QuickSearch.Trim();
                data = data.Where(x =>
                    (x.Letter_Title != null && x.Letter_Title.Contains(q)) ||
                    (x.Letter_Num != null && x.Letter_Num.Contains(q)) ||
                    (x.Sender != null && x.Sender.Contains(q)) ||
                    (x.Receiver != null && x.Receiver.Contains(q)) ||
                    (x.Refrence != null && x.Refrence.Contains(q)));
            }

            if (ActiveFilter.Type_Id.HasValue)
                data = data.Where(x => x.Type_Id == ActiveFilter.Type_Id.Value);

            if (!string.IsNullOrWhiteSpace(ActiveFilter.Send_Receive))
                data = data.Where(x => x.Send_Receive == ActiveFilter.Send_Receive);

            if (!string.IsNullOrWhiteSpace(ActiveFilter.Letter_Title))
                data = data.Where(x => x.Letter_Title != null && x.Letter_Title.Contains(ActiveFilter.Letter_Title.Trim()));

            if (!string.IsNullOrWhiteSpace(ActiveFilter.Receiver))
                data = data.Where(x => x.Receiver != null && x.Receiver.Contains(ActiveFilter.Receiver.Trim()));

            if (!string.IsNullOrWhiteSpace(ActiveFilter.Sender))
                data = data.Where(x => x.Sender != null && x.Sender.Contains(ActiveFilter.Sender.Trim()));

            if (!string.IsNullOrWhiteSpace(ActiveFilter.Letter_Num))
                data = data.Where(x => x.Letter_Num != null && x.Letter_Num.Contains(ActiveFilter.Letter_Num.Trim()));

            if (!string.IsNullOrWhiteSpace(ActiveFilter.PersianDate) &&
                PersianDateHelper.TryParsePersianDate(ActiveFilter.PersianDate, out var dt))
            {
                data = data.Where(x => x.Letter_Date == dt);
            }

            if (!string.IsNullOrWhiteSpace(ActiveFilter.Mention_id))
                data = data.Where(x => x.Users.Any(u => u.Id == ActiveFilter.Mention_id));

            if (!string.IsNullOrWhiteSpace(ActiveFilter.Refrence))
                data = data.Where(x => x.Refrence != null && x.Refrence.Contains(ActiveFilter.Refrence.Trim()));

            if (!string.IsNullOrWhiteSpace(ActiveFilter.CreatorUser))
                data = data.Where(x => x.CreaterLetter.User_Id == ActiveFilter.CreatorUser);

            if (ActiveFilter.OnlyUnread == true)
            {
                data = data.Where(x =>
                    x.Users.Any(u => u.Id == currentUserId) &&
                    !db.seenLetter.Any(sl => sl.Letter_Id == x.Letter_Id && sl.User_Id == currentUserId));
            }

            return data;
        }

        private async Task ExecuteBulkAsync()
        {
            var selectedIds = Letters.Where(x => x.IsSelected).Select(x => x.LetterId).ToList();
            if (selectedIds.Count == 0)
            {
                _notifyError("هیچ سندی انتخاب نشده است.");
                return;
            }
            if (string.IsNullOrWhiteSpace(SelectedBulkAction))
            {
                _notifyError("لطفاً نوع عملیات گروهی را انتخاب کنید.");
                return;
            }

            if (SelectedBulkAction == "delete")
            {
                var confirm = MessageBox.Show(
                    $"آیا از حذف {selectedIds.Count} سند انتخاب‌شده مطمئن هستید؟",
                    "تایید حذف گروهی",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning,
                    MessageBoxResult.No,
                    MessageBoxOptions.RightAlign | MessageBoxOptions.RtlReading);
                if (confirm != MessageBoxResult.Yes) return;
            }

            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
            var currentUser = session.CurrentUser;
            if (currentUser == null) return;

            IsBusy = true;
            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var hierarchy = scope.ServiceProvider.GetRequiredService<IUserHierarchyService>();

                bool isManager = session.IsSupremeAdmin;
                var accessibleIds = new List<string> { currentUser.Id };
                if (!isManager)
                {
                    accessibleIds.AddRange(await hierarchy.GetAllSubordinateUserIdsAsync(currentUser.Id));
                }

                switch (SelectedBulkAction)
                {
                    case "markAsRead":
                        var accessibleForRead = await db.letter
                            .Where(l => selectedIds.Contains(l.Letter_Id) &&
                                        (isManager || l.Users.Any(u => accessibleIds.Contains(u.Id))))
                            .Select(l => l.Letter_Id)
                            .ToListAsync();

                        var alreadySeen = await db.seenLetter
                            .Where(sl => sl.User_Id == currentUser.Id && accessibleForRead.Contains(sl.Letter_Id))
                            .Select(sl => sl.Letter_Id)
                            .ToListAsync();

                        var toAdd = accessibleForRead.Except(alreadySeen)
                            .Select(id => new SeenLetter { Letter_Id = id, User_Id = currentUser.Id })
                            .ToList();

                        if (toAdd.Count > 0)
                        {
                            await db.seenLetter.AddRangeAsync(toAdd);
                            await db.SaveChangesAsync();
                        }
                        _notifySuccess($"{accessibleForRead.Count} سند به عنوان خوانده شده علامت‌گذاری شد.");
                        break;

                    case "markAsUnread":
                        var seenToRemove = await db.seenLetter
                            .Where(sl => sl.User_Id == currentUser.Id && selectedIds.Contains(sl.Letter_Id))
                            .ToListAsync();
                        if (seenToRemove.Count > 0)
                        {
                            db.seenLetter.RemoveRange(seenToRemove);
                            await db.SaveChangesAsync();
                        }
                        _notifySuccess($"{seenToRemove.Count} سند به عنوان خوانده نشده علامت‌گذاری شد.");
                        break;

                    case "delete":
                        var lettersToDelete = await db.letter
                            .Include(l => l.Users)
                            .Where(l => selectedIds.Contains(l.Letter_Id) &&
                                        (isManager || l.Users.Any(u => accessibleIds.Contains(u.Id)) ||
                                         db.createrLetter.Any(cl => accessibleIds.Contains(cl.User_Id) && cl.Letter_Id == l.Letter_Id)))
                            .ToListAsync();

                        foreach (var l in lettersToDelete) l.IsDeleted = true;
                        await db.SaveChangesAsync();
                        _notifySuccess($"{lettersToDelete.Count} سند با موفقیت حذف شد.");
                        break;
                }

                SelectedBulkAction = string.Empty;
                await LoadAsync();
            }
            catch (Exception ex)
            {
                _notifyError($"خطا در اجرای عملیات گروهی: {ex.Message}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task DeleteSingleLetterAsync(LetterRowViewModel? row)
        {
            if (row == null) return;
            var confirm = MessageBox.Show(
                $"آیا از حذف سند «{row.LetterTitle}» مطمئن هستید؟",
                "تایید حذف سند",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No,
                MessageBoxOptions.RightAlign | MessageBoxOptions.RtlReading);
            if (confirm != MessageBoxResult.Yes) return;

            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
            var currentUser = session.CurrentUser;
            if (currentUser == null) return;

            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var letter = await db.letter.Include(l => l.Users).FirstOrDefaultAsync(l => l.Letter_Id == row.LetterId);
                if (letter == null)
                {
                    _notifyError("سند مورد نظر یافت نشد.");
                    return;
                }

                letter.IsDeleted = true;
                await db.SaveChangesAsync();
                _notifySuccess("سند با موفقیت حذف شد.");
                await LoadAsync();
            }
            catch (Exception ex)
            {
                _notifyError($"خطا در حذف سند: {ex.Message}");
            }
        }

        private async Task MarkSingleReadAsync(LetterRowViewModel? row)
        {
            if (row == null) return;
            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
            var currentUser = session.CurrentUser;
            if (currentUser == null) return;

            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var exists = await db.seenLetter.AnyAsync(s => s.Letter_Id == row.LetterId && s.User_Id == currentUser.Id);
                if (!exists)
                {
                    db.seenLetter.Add(new SeenLetter { Letter_Id = row.LetterId, User_Id = currentUser.Id });
                    await db.SaveChangesAsync();
                }
                row.IsSeen = true;
                await session.RefreshUnreadCountAsync();
            }
            catch (Exception ex)
            {
                _notifyError($"خطا در ثبت مشاهده سند: {ex.Message}");
            }
        }

        private async Task OpenAttachmentAsync(LetterAttachmentItemVM? item)
        {
            if (item == null) return;
            var storage = DesktopServiceHost.Services.GetRequiredService<DesktopStorageService>();
            if (!storage.OpenAttachmentWithShell(item.FileName, out var err))
            {
                _notifyError(err ?? "خطا در باز کردن فایل.");
                return;
            }
            if (SelectedLetter != null && !SelectedLetter.IsSeen)
            {
                await MarkSingleReadAsync(SelectedLetter);
            }
        }

        private async Task SaveAttachmentAsAsync(LetterAttachmentItemVM? item)
        {
            if (item == null) return;
            var storage = DesktopServiceHost.Services.GetRequiredService<DesktopStorageService>();
            var sourcePath = storage.ResolveAttachmentPath(item.FileName);
            if (sourcePath == null)
            {
                _notifyError("فایل پیوست در مسیر ذخیره‌سازی یافت نشد.");
                return;
            }

            var dlg = new SaveFileDialog
            {
                FileName = item.DisplayName,
                Filter = "همه فایل‌ها (*.*)|*.*"
            };
            if (dlg.ShowDialog() == true)
            {
                File.Copy(sourcePath, dlg.FileName, overwrite: true);
                _notifySuccess("فایل با موفقیت ذخیره شد.");
                if (SelectedLetter != null && !SelectedLetter.IsSeen)
                {
                    await MarkSingleReadAsync(SelectedLetter);
                }
            }
        }

        private async Task AddReplyAsync()
        {
            if (SelectedLetter == null || string.IsNullOrWhiteSpace(NewReplyText))
            {
                _notifyError("لطفاً متن پاسخ را وارد نمایید.");
                return;
            }

            var session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
            var currentUser = session.CurrentUser;
            if (currentUser == null) return;

            try
            {
                using var scope = DesktopServiceHost.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var letter = await db.letter.FirstOrDefaultAsync(l => l.Letter_Id == SelectedLetter.LetterId);
                if (letter == null)
                {
                    _notifyError("سند یافت نشد.");
                    return;
                }

                var nowPersian = PersianDateHelper.ToPersianDate(DateTime.Now);
                var reply = new Responsives
                {
                    Letter_Id = letter.Letter_Id,
                    Letters = letter,
                    Res_Date = nowPersian,
                    Res_Text = NewReplyText.Trim(),
                    User_Id = currentUser.UserName ?? string.Empty
                };

                db.responsives.Add(reply);
                await db.SaveChangesAsync();

                NewReplyText = string.Empty;
                _notifySuccess("پاسخ شما با موفقیت ثبت شد.");
                await LoadAsync();
            }
            catch (Exception ex)
            {
                _notifyError($"خطا در ثبت پاسخ: {ex.Message}");
            }
        }
    }
}
