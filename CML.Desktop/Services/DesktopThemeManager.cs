using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using CML.Context;
using CML.Desktop.Infrastructure;
using CML.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CML.Desktop.Services
{
    public sealed class DesktopThemeManager : ObservableObject
    {
        private readonly IServiceScopeFactory _scopeFactory;

        private string _mode = "light";
        private string _preset = "amber";
        private string _accentHex = "#f59e0b";

        public string Mode
        {
            get => _mode;
            private set => SetProperty(ref _mode, value);
        }

        public string Preset
        {
            get => _preset;
            private set => SetProperty(ref _preset, value);
        }

        public string AccentHex
        {
            get => _accentHex;
            private set => SetProperty(ref _accentHex, value);
        }

        public bool IsDark => string.Equals(Mode, "dark", StringComparison.OrdinalIgnoreCase);

        public DesktopThemeManager(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;
        }

        public void LoadCachedTheme()
        {
            var cfg = DesktopConfigStore.Load();
            ApplyThemeInternal(cfg.Theme.Mode, cfg.Theme.Preset, cfg.Theme.Accent, saveLocal: false);
        }

        public async Task LoadForUserAsync(string userId)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var pref = await ThemePreferenceStore.LoadForUserAsync(db, userId);
                ApplyThemeInternal(pref.Mode, pref.Preset, pref.Accent, saveLocal: true);
            }
            catch
            {
                LoadCachedTheme();
            }
        }

        public async Task SetThemeAsync(string mode, string preset, string accentHex, string? userId = null, string? userName = null)
        {
            ApplyThemeInternal(mode, preset, accentHex, saveLocal: true);

            if (!string.IsNullOrWhiteSpace(userId))
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    await ThemePreferenceStore.SaveForUserAsync(db, userId, userName ?? "", new ThemePreferenceData
                    {
                        Mode = Mode,
                        Preset = Preset,
                        Accent = AccentHex
                    });
                }
                catch
                {
                    // Local cache already saved
                }
            }
        }

        public Task ToggleModeAsync(string? userId = null, string? userName = null)
        {
            var nextMode = IsDark ? "light" : "dark";
            return SetThemeAsync(nextMode, Preset, AccentHex, userId, userName);
        }

        public Task ResetAsync(string? userId = null, string? userName = null)
        {
            return SetThemeAsync("light", "amber", "#f59e0b", userId, userName);
        }

        private void ApplyThemeInternal(string? mode, string? preset, string? accentHex, bool saveLocal)
        {
            var normalizedMode = string.Equals(mode, "dark", StringComparison.OrdinalIgnoreCase) ? "dark" : "light";
            var normalizedAccent = Regex.IsMatch(accentHex ?? "", "^#[0-9A-Fa-f]{6}$")
                ? accentHex!.Trim().ToLowerInvariant()
                : "#f59e0b";
            var normalizedPreset = string.IsNullOrWhiteSpace(preset) ? "custom" : preset.Trim();

            Mode = normalizedMode;
            Preset = normalizedPreset;
            AccentHex = normalizedAccent;
            OnPropertyChanged(nameof(IsDark));

            var primaryColor = ParseColor(normalizedAccent);
            var darkMode = normalizedMode == "dark";
            var mixTarget = darkMode ? Colors.White : Colors.Black;
            var primaryDark = Mix(primaryColor, Colors.Black, 0.16);
            var primaryHover = Mix(primaryColor, mixTarget, darkMode ? 0.14 : 0.18);
            var primarySoft = Color.FromArgb((byte)(darkMode ? 46 : 30), primaryColor.R, primaryColor.G, primaryColor.B);
            var primaryBorder = Color.FromArgb((byte)(darkMode ? 115 : 88), primaryColor.R, primaryColor.G, primaryColor.B);
            var contrastColor = GetContrastColor(primaryColor);

            var res = Application.Current?.Resources;
            if (res != null)
            {
                if (darkMode)
                {
                    SetBrush(res, "BgCanvasBrush", "#0B1120");
                    SetBrush(res, "BgSurfaceBrush", "#111827");
                    SetBrush(res, "BgSurfaceSubtleBrush", "#1E293B");
                    SetBrush(res, "BgElevatedBrush", "#1E293B");
                    SetBrush(res, "SidebarBgBrush", "#090E1A");
                    SetBrush(res, "SidebarTextBrush", "#E2E8F0");
                    SetBrush(res, "SidebarMutedBrush", "#64748B");
                    SetBrush(res, "SidebarBorderBrush", "#1F2937");
                    SetBrush(res, "TextPrimaryBrush", "#F1F5F9");
                    SetBrush(res, "TextSecondaryBrush", "#CBD5E1");
                    SetBrush(res, "TextMutedBrush", "#94A3B8");
                    SetBrush(res, "BorderBrush", "#1F2937");
                    SetBrush(res, "BorderSubtleBrush", "#1E293B");
                    SetBrush(res, "TableHeaderBgBrush", "#1E293B");
                    SetBrush(res, "TableHeaderTextBrush", "#E2E8F0");
                    SetBrush(res, "TableHoverBrush", "#1E293B");
                    SetBrush(res, "TableUnreadBgBrush", "#2B181C");
                    SetBrush(res, "TableReadBgBrush", "#0F2920");
                    SetBrush(res, "DangerSoftBrush", "#3B1820");
                    SetBrush(res, "SuccessSoftBrush", "#103224");
                    SetBrush(res, "WarningSoftBrush", "#3B2810");
                    SetBrush(res, "InfoSoftBrush", "#102A43");
                }
                else
                {
                    SetBrush(res, "BgCanvasBrush", "#F1F5F9");
                    SetBrush(res, "BgSurfaceBrush", "#FFFFFF");
                    SetBrush(res, "BgSurfaceSubtleBrush", "#F8FAFC");
                    SetBrush(res, "BgElevatedBrush", "#FFFFFF");
                    SetBrush(res, "SidebarBgBrush", "#0F172A");
                    SetBrush(res, "SidebarTextBrush", "#CBD5E1");
                    SetBrush(res, "SidebarMutedBrush", "#64748B");
                    SetBrush(res, "SidebarBorderBrush", "#1E293B");
                    SetBrush(res, "TextPrimaryBrush", "#0F172A");
                    SetBrush(res, "TextSecondaryBrush", "#334155");
                    SetBrush(res, "TextMutedBrush", "#64748B");
                    SetBrush(res, "BorderBrush", "#E2E8F0");
                    SetBrush(res, "BorderSubtleBrush", "#F1F5F9");
                    SetBrush(res, "TableHeaderBgBrush", "#F8FAFC");
                    SetBrush(res, "TableHeaderTextBrush", "#1E293B");
                    SetBrush(res, "TableHoverBrush", "#F8FAFC");
                    SetBrush(res, "TableUnreadBgBrush", "#FFF1F2");
                    SetBrush(res, "TableReadBgBrush", "#ECFDF5");
                    SetBrush(res, "DangerSoftBrush", "#FEE2E2");
                    SetBrush(res, "SuccessSoftBrush", "#DCFCE7");
                    SetBrush(res, "WarningSoftBrush", "#FEF3C7");
                    SetBrush(res, "InfoSoftBrush", "#DBEAFE");
                }

                SetBrush(res, "PrimaryBrush", primaryColor);
                SetBrush(res, "PrimaryDarkBrush", primaryDark);
                SetBrush(res, "PrimaryHoverBrush", primaryHover);
                SetBrush(res, "PrimarySoftBrush", primarySoft);
                SetBrush(res, "PrimaryBorderBrush", primaryBorder);
                SetBrush(res, "PrimaryContrastBrush", contrastColor);
            }

            if (saveLocal)
            {
                var cfg = DesktopConfigStore.Load();
                cfg.Theme = new ThemePreferenceData
                {
                    Mode = Mode,
                    Preset = Preset,
                    Accent = AccentHex
                };
                DesktopConfigStore.Save(cfg);
            }
        }

        private static void SetBrush(ResourceDictionary res, string key, string hex)
            => SetBrush(res, key, ParseColor(hex));

        private static void SetBrush(ResourceDictionary res, string key, Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            res[key] = brush;
        }

        private static Color ParseColor(string hex)
            => (Color)ColorConverter.ConvertFromString(hex);

        private static Color Mix(Color c1, Color c2, double weight)
        {
            weight = Math.Clamp(weight, 0, 1);
            byte r = (byte)Math.Round(c1.R * (1 - weight) + c2.R * weight);
            byte g = (byte)Math.Round(c1.G * (1 - weight) + c2.G * weight);
            byte b = (byte)Math.Round(c1.B * (1 - weight) + c2.B * weight);
            return Color.FromRgb(r, g, b);
        }

        private static Color GetContrastColor(Color c)
        {
            static double ToLinear(byte ch)
            {
                double s = ch / 255.0;
                return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
            }

            double lum = 0.2126 * ToLinear(c.R) + 0.7152 * ToLinear(c.G) + 0.0722 * ToLinear(c.B);
            return lum > 0.45 ? ParseColor("#0F172A") : Colors.White;
        }
    }
}
