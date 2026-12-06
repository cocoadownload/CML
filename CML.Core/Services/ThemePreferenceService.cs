using System.Text.Json;
using System.Text.RegularExpressions;
using CML.Context;
using CML.Models;
using Microsoft.EntityFrameworkCore;

namespace CML.Services
{
    public sealed class ThemePreferenceData
    {
        public string Mode { get; set; } = "light";
        public string Preset { get; set; } = "amber";
        public string Accent { get; set; } = "#f59e0b";
    }

    public static class ThemePreferenceStore
    {
        public static readonly IReadOnlyList<(string Key, string Title, string Hex)> Presets = new[]
        {
            ("amber", "کهربایی", "#f59e0b"),
            ("ocean", "لاجوردی", "#2563eb"),
            ("emerald", "زمردی", "#0d9488"),
            ("indigo", "بنفش سلطنتی", "#6366f1"),
            ("rose", "یاقوتی", "#e11d48"),
            ("forest", "سبز مدرن", "#16a34a")
        };

        public static async Task<ThemePreferenceData> LoadForUserAsync(AppDbContext context, string userId)
        {
            var result = new ThemePreferenceData();
            if (string.IsNullOrWhiteSpace(userId)) return result;

            var setting = await context.AppSettings.AsNoTracking()
                .FirstOrDefaultAsync(s => s.Key == $"UserTheme_{userId}");
            if (setting == null || string.IsNullOrWhiteSpace(setting.Value)) return result;

            try
            {
                using var doc = JsonDocument.Parse(setting.Value);
                var root = doc.RootElement;
                if (root.TryGetProperty("mode", out var modeProp) &&
                    string.Equals(modeProp.GetString(), "dark", StringComparison.OrdinalIgnoreCase))
                {
                    result.Mode = "dark";
                }
                if (root.TryGetProperty("preset", out var presetProp) && !string.IsNullOrWhiteSpace(presetProp.GetString()))
                {
                    result.Preset = presetProp.GetString()!;
                }
                if (root.TryGetProperty("accent", out var accentProp))
                {
                    var accent = accentProp.GetString()?.Trim();
                    if (!string.IsNullOrEmpty(accent) && Regex.IsMatch(accent, "^#[0-9A-Fa-f]{6}$"))
                    {
                        result.Accent = accent.ToLowerInvariant();
                    }
                }
            }
            catch
            {
                // Ignore malformed JSON
            }

            return result;
        }

        public static async Task SaveForUserAsync(AppDbContext context, string userId, string userName, ThemePreferenceData pref)
        {
            var mode = string.Equals(pref.Mode, "dark", StringComparison.OrdinalIgnoreCase) ? "dark" : "light";
            var accent = Regex.IsMatch(pref.Accent ?? "", "^#[0-9A-Fa-f]{6}$")
                ? pref.Accent!.Trim().ToLowerInvariant()
                : "#f59e0b";
            var preset = Regex.IsMatch(pref.Preset ?? "", "^[a-zA-Z0-9_-]{1,30}$")
                ? pref.Preset!.Trim()
                : "custom";

            var key = $"UserTheme_{userId}";
            var payload = JsonSerializer.Serialize(new { mode, preset, accent });

            var setting = await context.AppSettings.FirstOrDefaultAsync(s => s.Key == key);
            if (setting == null)
            {
                context.AppSettings.Add(new AppSetting
                {
                    Key = key,
                    Value = payload,
                    Description = $"تنظیمات تم شخصی کاربر {userName}",
                    UpdatedAt = DateTime.UtcNow
                });
            }
            else
            {
                setting.Value = payload;
                setting.UpdatedAt = DateTime.UtcNow;
                context.AppSettings.Update(setting);
            }

            await context.SaveChangesAsync();
        }
    }
}
