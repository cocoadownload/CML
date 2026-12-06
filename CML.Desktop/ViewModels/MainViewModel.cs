using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CML.Desktop.Infrastructure;
using CML.Desktop.Services;
using CML.Helpers;
using CML.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CML.Desktop.ViewModels
{
    public enum MainNavSection
    {
        AllLetters,
        Inbox,
        SentLetters,
        CreateLetter,
        EditLetter,
        Profile,
        Settings
    }

    public sealed class ThemePresetChip
    {
        public string Key { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Hex { get; set; } = string.Empty;
        public Brush Brush { get; set; } = Brushes.Orange;
    }

    public sealed class MainViewModel : ObservableObject
    {
        private readonly DispatcherTimer _clockTimer;
        private readonly DispatcherTimer _toastTimer;

        private MainNavSection _activeSection = MainNavSection.Inbox;
        private object? _currentContentViewModel;
        private string _currentPersianClock = string.Empty;
        private bool _isSidebarCollapsed;
        private string _customHexInput = "#f59e0b";

        private string? _toastMessage;
        private bool _isToastError;
        private bool _isToastVisible;

        public DesktopSessionService Session { get; }
        public DesktopThemeManager Theme { get; }

        public LettersListViewModel LettersListVM { get; }
        public LetterEditorViewModel LetterEditorVM { get; }
        public ProfileViewModel ProfileVM { get; }
        public SettingsViewModel SettingsVM { get; }

        public ObservableCollection<ThemePresetChip> ThemePresets { get; } = new();

        public MainNavSection ActiveSection
        {
            get => _activeSection;
            set
            {
                if (SetProperty(ref _activeSection, value))
                {
                    OnPropertyChanged(nameof(IsAllActive));
                    OnPropertyChanged(nameof(IsInboxActive));
                    OnPropertyChanged(nameof(IsSentActive));
                    OnPropertyChanged(nameof(IsCreateActive));
                    OnPropertyChanged(nameof(IsSettingsActive));
                    OnPropertyChanged(nameof(CurrentSectionTitle));
                }
            }
        }

        public bool IsAllActive => ActiveSection == MainNavSection.AllLetters;
        public bool IsInboxActive => ActiveSection == MainNavSection.Inbox;
        public bool IsSentActive => ActiveSection == MainNavSection.SentLetters;
        public bool IsCreateActive => ActiveSection == MainNavSection.CreateLetter;
        public bool IsSettingsActive => ActiveSection == MainNavSection.Settings;

        public string CurrentSectionTitle => ActiveSection switch
        {
            MainNavSection.AllLetters => "همه اسناد و نامه‌ها",
            MainNavSection.Inbox => "صندوق ورودی",
            MainNavSection.SentLetters => "اسناد ارسال شده",
            MainNavSection.CreateLetter => "ثبت سند جدید",
            MainNavSection.EditLetter => "ویرایش سند",
            MainNavSection.Profile => "پروفایل کاربری",
            MainNavSection.Settings => "تنظیمات سامانه",
            _ => "سامانه CML"
        };

        public object? CurrentContentViewModel
        {
            get => _currentContentViewModel;
            private set => SetProperty(ref _currentContentViewModel, value);
        }

        public string CurrentPersianClock
        {
            get => _currentPersianClock;
            private set => SetProperty(ref _currentPersianClock, value);
        }

        public bool IsSidebarCollapsed
        {
            get => _isSidebarCollapsed;
            set
            {
                if (SetProperty(ref _isSidebarCollapsed, value))
                {
                    OnPropertyChanged(nameof(SidebarWidth));
                    OnPropertyChanged(nameof(IsSidebarExpanded));
                }
            }
        }

        public bool IsSidebarExpanded => !IsSidebarCollapsed;
        public GridLength SidebarWidth => new(IsSidebarCollapsed ? 74 : 246);

        public string CustomHexInput
        {
            get => _customHexInput;
            set => SetProperty(ref _customHexInput, value);
        }

        public string? ToastMessage
        {
            get => _toastMessage;
            set => SetProperty(ref _toastMessage, value);
        }

        public bool IsToastError
        {
            get => _isToastError;
            set => SetProperty(ref _isToastError, value);
        }

        public bool IsToastVisible
        {
            get => _isToastVisible;
            set => SetProperty(ref _isToastVisible, value);
        }

        public RelayCommand ToggleSidebarCommand { get; }
        public AsyncRelayCommand<MainNavSection> NavigateCommand { get; }
        public AsyncRelayCommand<int> OpenProfileTabCommand { get; }
        public AsyncRelayCommand ToggleThemeModeCommand { get; }
        public AsyncRelayCommand SetLightModeCommand { get; }
        public AsyncRelayCommand SetDarkModeCommand { get; }
        public AsyncRelayCommand<ThemePresetChip?> SelectPresetColorCommand { get; }
        public AsyncRelayCommand ApplyCustomHexCommand { get; }
        public AsyncRelayCommand ResetThemeCommand { get; }
        public RelayCommand DismissToastCommand { get; }
        public RelayCommand LogoutCommand { get; }

        public MainViewModel()
        {
            Session = DesktopServiceHost.Services.GetRequiredService<DesktopSessionService>();
            Theme = DesktopServiceHost.Services.GetRequiredService<DesktopThemeManager>();
            CustomHexInput = Theme.AccentHex;

            foreach (var p in ThemePreferenceStore.Presets)
            {
                var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(p.Hex));
                brush.Freeze();
                ThemePresets.Add(new ThemePresetChip { Key = p.Key, Title = p.Title, Hex = p.Hex, Brush = brush });
            }

            LettersListVM = new LettersListViewModel(ShowSuccess, ShowError, id => _ = OpenEditLetterAsync(id));
            LetterEditorVM = new LetterEditorViewModel(ShowSuccess, ShowError, () => _ = NavigateAsync(MainNavSection.Inbox));
            ProfileVM = new ProfileViewModel(ShowSuccess, ShowError);
            SettingsVM = new SettingsViewModel(ShowSuccess, ShowError);

            ToggleSidebarCommand = new RelayCommand(() => IsSidebarCollapsed = !IsSidebarCollapsed);
            NavigateCommand = new AsyncRelayCommand<MainNavSection>(NavigateAsync);
            OpenProfileTabCommand = new AsyncRelayCommand<int>(tab => OpenProfileAsync(tab));

            ToggleThemeModeCommand = new AsyncRelayCommand(() =>
                Theme.ToggleModeAsync(Session.CurrentUser?.Id, Session.CurrentUser?.UserName));
            SetLightModeCommand = new AsyncRelayCommand(() =>
                Theme.SetThemeAsync("light", Theme.Preset, Theme.AccentHex, Session.CurrentUser?.Id, Session.CurrentUser?.UserName));
            SetDarkModeCommand = new AsyncRelayCommand(() =>
                Theme.SetThemeAsync("dark", Theme.Preset, Theme.AccentHex, Session.CurrentUser?.Id, Session.CurrentUser?.UserName));
            SelectPresetColorCommand = new AsyncRelayCommand<ThemePresetChip?>(async chip =>
            {
                if (chip == null) return;
                CustomHexInput = chip.Hex;
                await Theme.SetThemeAsync(Theme.Mode, chip.Key, chip.Hex, Session.CurrentUser?.Id, Session.CurrentUser?.UserName);
            });
            ApplyCustomHexCommand = new AsyncRelayCommand(async () =>
            {
                var hex = CustomHexInput.Trim();
                if (!hex.StartsWith("#")) hex = "#" + hex;
                if (!Regex.IsMatch(hex, "^#[0-9A-Fa-f]{6}$"))
                {
                    ShowError("فرمت کد رنگ باید به صورت #RRGGBB باشد.");
                    return;
                }
                CustomHexInput = hex.ToLowerInvariant();
                await Theme.SetThemeAsync(Theme.Mode, "custom", CustomHexInput, Session.CurrentUser?.Id, Session.CurrentUser?.UserName);
            });
            ResetThemeCommand = new AsyncRelayCommand(async () =>
            {
                await Theme.ResetAsync(Session.CurrentUser?.Id, Session.CurrentUser?.UserName);
                CustomHexInput = Theme.AccentHex;
            });

            DismissToastCommand = new RelayCommand(() => IsToastVisible = false);
            LogoutCommand = new RelayCommand(() => App.TransitionToAuthWindow());

            _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _clockTimer.Tick += (_, _) => CurrentPersianClock = PersianDateHelper.ToPersianDayHeader(DateTime.Now);
            CurrentPersianClock = PersianDateHelper.ToPersianDayHeader(DateTime.Now);
            _clockTimer.Start();

            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4.5) };
            _toastTimer.Tick += (_, _) =>
            {
                _toastTimer.Stop();
                IsToastVisible = false;
            };
        }

        public async Task InitializeAsync()
        {
            await Session.RefreshCurrentUserAsync();
            await NavigateAsync(MainNavSection.Inbox);
        }

        public async Task NavigateAsync(MainNavSection section)
        {
            switch (section)
            {
                case MainNavSection.AllLetters:
                    ActiveSection = section;
                    CurrentContentViewModel = LettersListVM;
                    LettersListVM.SetScopeAndReset(LetterListScope.All);
                    await LettersListVM.LoadAsync();
                    break;

                case MainNavSection.Inbox:
                    ActiveSection = section;
                    CurrentContentViewModel = LettersListVM;
                    LettersListVM.SetScopeAndReset(LetterListScope.Assigned);
                    await LettersListVM.LoadAsync();
                    break;

                case MainNavSection.SentLetters:
                    ActiveSection = section;
                    CurrentContentViewModel = LettersListVM;
                    LettersListVM.SetScopeAndReset(LetterListScope.Creater);
                    await LettersListVM.LoadAsync();
                    break;

                case MainNavSection.CreateLetter:
                    ActiveSection = section;
                    CurrentContentViewModel = LetterEditorVM;
                    await LetterEditorVM.LoadCreateAsync();
                    break;

                case MainNavSection.Settings:
                    if (!Session.CanManageSettings)
                    {
                        ShowError("شما دسترسی به بخش تنظیمات سامانه ندارید.");
                        return;
                    }
                    ActiveSection = section;
                    CurrentContentViewModel = SettingsVM;
                    await SettingsVM.LoadAllAsync();
                    break;

                case MainNavSection.Profile:
                    await OpenProfileAsync(0);
                    break;
            }
        }

        public async Task OpenProfileAsync(int tabIndex)
        {
            ActiveSection = MainNavSection.Profile;
            CurrentContentViewModel = ProfileVM;
            await ProfileVM.LoadAsync(tabIndex);
        }

        private async Task OpenEditLetterAsync(int letterId)
        {
            if (await LetterEditorVM.LoadEditAsync(letterId))
            {
                ActiveSection = MainNavSection.EditLetter;
                CurrentContentViewModel = LetterEditorVM;
            }
        }

        public void ShowSuccess(string message)
        {
            IsToastError = false;
            ToastMessage = message;
            IsToastVisible = true;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        public void ShowError(string message)
        {
            IsToastError = true;
            ToastMessage = message;
            IsToastVisible = true;
            _toastTimer.Stop();
            _toastTimer.Start();
        }
    }
}
