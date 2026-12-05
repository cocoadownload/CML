using System.Net.Http;

namespace CML.Services
{
    public class PluginSmsService : ISmsService
    {
        private readonly ISystemSettingsService _settingsService;
        private readonly ILogger<PluginSmsService> _logger;

        public PluginSmsService(ISystemSettingsService settingsService, ILogger<PluginSmsService> logger)
        {
            _settingsService = settingsService;
            _logger = logger;
        }

        public bool IsConfigured
        {
            get
            {
                var settings = _settingsService.GetSmsSettingsAsync().GetAwaiter().GetResult();
                return settings.IsEnabled && !string.IsNullOrWhiteSpace(settings.ApiKey);
            }
        }

        public async Task<bool> SendSmsAsync(string phoneNumber, string message)
        {
            var settings = await _settingsService.GetSmsSettingsAsync();
            return await SendWithSettingsAsync(settings, phoneNumber, message);
        }

        public async Task<bool> SendWithSettingsAsync(SmsSettings settings, string phoneNumber, string message)
        {
            if (string.IsNullOrWhiteSpace(settings.ApiKey))
            {
                _logger.LogWarning("تنظیمات یا کلید وب‌سرویس پیامک وارد نشده است.");
                return false;
            }

            try
            {
                _logger.LogInformation("ارسال پیامک از طریق سامانه [{Provider}]، خط [{Sender}] به شماره {Phone}",
                    settings.Provider, settings.SenderNumber, phoneNumber);

                if (settings.Provider == "SmsIr")
                {
                    using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
                    var request = new HttpRequestMessage(HttpMethod.Post, "https://api.sms.ir/v1/send/bulk");
                    request.Headers.Add("x-api-key", settings.ApiKey.Trim());
                    var payload = new
                    {
                        lineNumber = settings.SenderNumber.Trim(),
                        messageText = message,
                        mobiles = new[] { phoneNumber }
                    };
                    request.Content = System.Net.Http.Json.JsonContent.Create(payload);
                    var res = await httpClient.SendAsync(request);
                    return res.IsSuccessStatusCode;
                }
                else if (settings.Provider == "Kavenegar")
                {
                    using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
                    var url = $"https://api.kavenegar.com/v1/{Uri.EscapeDataString(settings.ApiKey.Trim())}/sms/send.json?receptor={Uri.EscapeDataString(phoneNumber)}&sender={Uri.EscapeDataString(settings.SenderNumber.Trim())}&message={Uri.EscapeDataString(message)}";
                    var res = await httpClient.GetAsync(url);
                    return res.IsSuccessStatusCode;
                }

                // سایر ارائه‌دهندگان هنوز پیاده‌سازی نشده‌اند
                _logger.LogWarning("ارسال پیامک برای ارائه‌دهنده [{Provider}] پیاده‌سازی نشده است.", settings.Provider);
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "خطا در ارسال پیامک به {Phone}", phoneNumber);
                return false;
            }
        }

        public async Task<(bool Success, string? ErrorMessage)> ValidateSettingsAsync(SmsSettings settings)
        {
            if (string.IsNullOrWhiteSpace(settings.ApiKey))
                return (false, "کلید وب‌سرویس (API Key) وارد نشده است.");

            if (string.IsNullOrWhiteSpace(settings.SenderNumber))
                return (false, "شماره خط اختصاصی ارسال‌کننده پیامک وارد نشده است.");

            try
            {
                using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };

                switch (settings.Provider)
                {
                    case "SmsIr":
                        var req = new HttpRequestMessage(HttpMethod.Get, "https://api.sms.ir/v1/credit");
                        req.Headers.Add("x-api-key", settings.ApiKey.Trim());
                        var resSmsIr = await httpClient.SendAsync(req);
                        if (resSmsIr.StatusCode == System.Net.HttpStatusCode.Unauthorized ||
                            resSmsIr.StatusCode == System.Net.HttpStatusCode.Forbidden)
                        {
                            return (false, "احراز هویت در سامانه sms.ir ناموفق بود. کلید وب‌سرویس نامعتبر است.");
                        }
                        if (!resSmsIr.IsSuccessStatusCode)
                        {
                            return (false, $"خطا در برقراری ارتباط با وب‌سرویس sms.ir (کد خطای سرور: {(int)resSmsIr.StatusCode})");
                        }
                        break;

                    case "Kavenegar":
                        var resKav = await httpClient.GetAsync($"https://api.kavenegar.com/v1/{Uri.EscapeDataString(settings.ApiKey.Trim())}/account/info.json");
                        if (resKav.StatusCode == System.Net.HttpStatusCode.Unauthorized ||
                            resKav.StatusCode == System.Net.HttpStatusCode.NotFound ||
                            (int)resKav.StatusCode == 418)
                        {
                            return (false, "احراز هویت در سامانه کاوه‌نگار ناموفق بود. کلید وب‌سرویس نامعتبر است.");
                        }
                        break;

                    case "RayganSms":
                        if (settings.ApiKey.Trim().Length < 4)
                        {
                            return (false, "فرمت کلید یا نام کاربری رایگان اس‌ام‌اس نامعتبر است.");
                        }
                        var resRaygan = await httpClient.GetAsync("https://raygansms.com/");
                        if (!resRaygan.IsSuccessStatusCode && resRaygan.StatusCode != System.Net.HttpStatusCode.Found && resRaygan.StatusCode != System.Net.HttpStatusCode.MovedPermanently)
                        {
                            return (false, "امکان برقراری ارتباط با سرور سامانه رایگان اس‌ام‌اس وجود ندارد.");
                        }
                        break;

                    default:
                        if (settings.ApiKey.Trim().Length < 4)
                        {
                            return (false, "طول کلید وب‌سرویس برای ارائه‌دهنده انتخابی بسیار کوتاه است.");
                        }
                        break;
                }

                return (true, null);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "عدم برقراری ارتباط با وب‌سرویس پیامک.");
                return (false, $"خطا در برقراری ارتباط با وب‌سرویس {settings.Provider}: {ex.Message}");
            }
            catch (TaskCanceledException)
            {
                return (false, $"زمان اتصال به درگاه {settings.Provider} به پایان رسید (Timeout).");
            }
            catch (Exception ex)
            {
                return (false, $"خطا در تست اتصال پیامک: {ex.Message}");
            }
        }
    }
}
