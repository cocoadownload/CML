using System.Text.Json;
using CML.Context;
using CML.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CML.Services
{
    public class SystemSettingsService : ISystemSettingsService
    {
        private readonly AppDbContext _context;
        private readonly IMemoryCache _cache;
        private readonly IConfiguration _configuration;
        private readonly ILogger<SystemSettingsService> _logger;

        private const string EmailSettingsKey = "Settings_Email";
        private const string SmsSettingsKey = "Settings_Sms";

        public SystemSettingsService(
            AppDbContext context,
            IMemoryCache cache,
            IConfiguration configuration,
            ILogger<SystemSettingsService> logger)
        {
            _context = context;
            _cache = cache;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<EmailSettings> GetEmailSettingsAsync()
        {
            if (_cache.TryGetValue(EmailSettingsKey, out EmailSettings? cached) && cached != null)
            {
                return cached;
            }

            var setting = await _context.AppSettings.FirstOrDefaultAsync(s => s.Key == EmailSettingsKey);
            EmailSettings result;

            if (setting != null && !string.IsNullOrWhiteSpace(setting.Value))
            {
                try
                {
                    result = JsonSerializer.Deserialize<EmailSettings>(setting.Value) ?? new EmailSettings();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "خطا در خواندن تنظیمات ایمیل از دیتابیس.");
                    result = FallbackEmailSettings();
                }
            }
            else
            {
                result = FallbackEmailSettings();
            }

            _cache.Set(EmailSettingsKey, result, TimeSpan.FromHours(1));
            return result;
        }

        public async Task SaveEmailSettingsAsync(EmailSettings settings)
        {
            var json = JsonSerializer.Serialize(settings);
            var record = await _context.AppSettings.FirstOrDefaultAsync(s => s.Key == EmailSettingsKey);
            if (record == null)
            {
                record = new AppSetting
                {
                    Key = EmailSettingsKey,
                    Value = json,
                    Description = "تنظیمات میل‌سرور و ارسال ایمیل",
                    UpdatedAt = DateTime.UtcNow
                };
                _context.AppSettings.Add(record);
            }
            else
            {
                record.Value = json;
                record.UpdatedAt = DateTime.UtcNow;
                _context.AppSettings.Update(record);
            }

            await _context.SaveChangesAsync();
            _cache.Set(EmailSettingsKey, settings, TimeSpan.FromHours(1));
        }

        public async Task<SmsSettings> GetSmsSettingsAsync()
        {
            if (_cache.TryGetValue(SmsSettingsKey, out SmsSettings? cached) && cached != null)
            {
                return cached;
            }

            var setting = await _context.AppSettings.FirstOrDefaultAsync(s => s.Key == SmsSettingsKey);
            SmsSettings result;

            if (setting != null && !string.IsNullOrWhiteSpace(setting.Value))
            {
                try
                {
                    result = JsonSerializer.Deserialize<SmsSettings>(setting.Value) ?? new SmsSettings();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "خطا در خواندن تنظیمات پیامک از دیتابیس.");
                    result = FallbackSmsSettings();
                }
            }
            else
            {
                result = FallbackSmsSettings();
            }

            _cache.Set(SmsSettingsKey, result, TimeSpan.FromHours(1));
            return result;
        }

        public async Task SaveSmsSettingsAsync(SmsSettings settings)
        {
            var json = JsonSerializer.Serialize(settings);
            var record = await _context.AppSettings.FirstOrDefaultAsync(s => s.Key == SmsSettingsKey);
            if (record == null)
            {
                record = new AppSetting
                {
                    Key = SmsSettingsKey,
                    Value = json,
                    Description = "تنظیمات وب‌سرویس پیامک",
                    UpdatedAt = DateTime.UtcNow
                };
                _context.AppSettings.Add(record);
            }
            else
            {
                record.Value = json;
                record.UpdatedAt = DateTime.UtcNow;
                _context.AppSettings.Update(record);
            }

            await _context.SaveChangesAsync();
            _cache.Set(SmsSettingsKey, settings, TimeSpan.FromHours(1));
        }

        private EmailSettings FallbackEmailSettings()
        {
            var settings = new EmailSettings();
            _configuration.GetSection("EmailSettings").Bind(settings);
            return settings;
        }

        private SmsSettings FallbackSmsSettings()
        {
            var settings = new SmsSettings();
            _configuration.GetSection("SmsSettings").Bind(settings);
            return settings;
        }
    }
}
