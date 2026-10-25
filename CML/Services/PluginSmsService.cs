using Microsoft.Extensions.Options;

namespace CML.Services
{
    public class PluginSmsService : ISmsService
    {
        private readonly SmsSettings _settings;
        private readonly ILogger<PluginSmsService> _logger;

        public PluginSmsService(IOptions<SmsSettings> settings, ILogger<PluginSmsService> logger)
        {
            _settings = settings.Value;
            _logger = logger;
        }

        public bool IsConfigured => _settings.IsEnabled 
                                    && !string.IsNullOrWhiteSpace(_settings.ApiKey);

        public async Task<bool> SendSmsAsync(string phoneNumber, string message)
        {
            if (!IsConfigured)
            {
                _logger.LogWarning("پلاگین ارسال پیامک هنوز تنظیم یا فعال نشده است.");
                return false;
            }

            try
            {
                // این متد برای پلاگین‌های پیامک (کاوه‌نگار، قاصدک، فراز یا اختصاصی) در نظر گرفته شده است
                _logger.LogInformation("ارسال پیامک از طریق پلاگین به {Phone}: {Message}", phoneNumber, message);
                await Task.CompletedTask;
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "خطا در ارسال پیامک به {Phone}", phoneNumber);
                return false;
            }
        }
    }
}
