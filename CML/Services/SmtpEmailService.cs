using System.Net;
using System.Net.Mail;

namespace CML.Services
{
    public class SmtpEmailService : IEmailService
    {
        private readonly ISystemSettingsService _settingsService;
        private readonly ILogger<SmtpEmailService> _logger;

        public SmtpEmailService(ISystemSettingsService settingsService, ILogger<SmtpEmailService> logger)
        {
            _settingsService = settingsService;
            _logger = logger;
        }

        public bool IsConfigured
        {
            get
            {
                var settings = _settingsService.GetEmailSettingsAsync().GetAwaiter().GetResult();
                return settings.IsEnabled && !string.IsNullOrWhiteSpace(settings.Host) && !string.IsNullOrWhiteSpace(settings.SenderEmail);
            }
        }

        public async Task<bool> SendEmailAsync(string toEmail, string subject, string body)
        {
            var settings = await _settingsService.GetEmailSettingsAsync();
            return await SendWithSettingsAsync(settings, toEmail, subject, body);
        }

        public async Task<bool> SendWithSettingsAsync(EmailSettings settings, string toEmail, string subject, string body)
        {
            if (string.IsNullOrWhiteSpace(settings.Host) || string.IsNullOrWhiteSpace(settings.SenderEmail))
            {
                _logger.LogWarning("مشخصات سرور یا آدرس ایمیل فرستنده وارد نشده است.");
                return false;
            }

            try
            {
                using var client = new SmtpClient(settings.Host, settings.Port)
                {
                    EnableSsl = settings.EnableSsl,
                    Timeout = 10000 // 10s timeout
                };

                if (!string.IsNullOrWhiteSpace(settings.UserName))
                {
                    client.UseDefaultCredentials = false;
                    client.Credentials = new NetworkCredential(settings.UserName, settings.Password);
                }
                else
                {
                    client.UseDefaultCredentials = true;
                }

                var mailMessage = new MailMessage
                {
                    From = new MailAddress(settings.SenderEmail, string.IsNullOrWhiteSpace(settings.SenderName) ? "سامانه CML" : settings.SenderName),
                    Subject = subject,
                    Body = body,
                    IsBodyHtml = true
                };

                mailMessage.To.Add(toEmail);

                await client.SendMailAsync(mailMessage);
                _logger.LogInformation("ایمیل با موفقیت به {Email} ارسال شد.", toEmail);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "خطا در ارسال ایمیل به {Email}", toEmail);
                return false;
            }
        }

        public async Task<(bool Success, string? ErrorMessage)> ValidateSettingsAsync(EmailSettings settings)
        {
            if (string.IsNullOrWhiteSpace(settings.Host))
                return (false, "آدرس سرور SMTP (Host) وارد نشده است.");

            if (settings.Port <= 0 || settings.Port > 65535)
                return (false, "شماره پورت سرور SMTP معتبر نیست (باید عددی بین ۱ تا ۶۵۵۳۵ باشد).");

            if (string.IsNullOrWhiteSpace(settings.SenderEmail))
                return (false, "آدرس ایمیل فرستنده وارد نشده است.");

            try
            {
                var host = settings.Host.Trim();
                IPAddress[] addresses;
                if (IPAddress.TryParse(host, out var parsedIp))
                {
                    addresses = new[] { parsedIp };
                }
                else
                {
                    addresses = await Dns.GetHostAddressesAsync(host);
                }

                foreach (var addr in addresses)
                {
                    var bytes = addr.GetAddressBytes();
                    if (addr.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
                        bytes.Length == 4 && bytes[0] == 169 && bytes[1] == 254)
                    {
                        return (false, "آدرس میزبان نامعتبر است (دسترسی به آدرس‌های Link-Local مجاز نیست).");
                    }

                    if (addr.IsIPv6LinkLocal)
                    {
                        return (false, "آدرس میزبان نامعتبر است (دسترسی به آدرس‌های Link-Local مجاز نیست).");
                    }
                }

                using var tcpClient = new System.Net.Sockets.TcpClient();
                var connectTask = tcpClient.ConnectAsync(host, settings.Port);
                var timeoutTask = Task.Delay(5000);
                var completed = await Task.WhenAny(connectTask, timeoutTask);
                if (completed == timeoutTask)
                {
                    return (false, $"زمان اتصال به سرور {settings.Host}:{settings.Port} به پایان رسید (Timeout). لطفاً آدرس سرور و پورت را بررسی فرمایید.");
                }
                await connectTask;

                System.IO.Stream stream = tcpClient.GetStream();
                System.Net.Security.SslStream? implicitSslStream = null;
                if (settings.EnableSsl && settings.Port == 465)
                {
                    implicitSslStream = new System.Net.Security.SslStream(stream, false);
                    await implicitSslStream.AuthenticateAsClientAsync(host);
                    stream = implicitSslStream;
                }

                using var _ = implicitSslStream;
                var reader = new System.IO.StreamReader(stream, System.Text.Encoding.ASCII);
                var writer = new System.IO.StreamWriter(stream, System.Text.Encoding.ASCII) { AutoFlush = true };

                // 1. دریافت پیام خوش‌آمدگویی (Greeting Banner 220)
                var bannerTask = reader.ReadLineAsync();
                if (await Task.WhenAny(bannerTask, Task.Delay(4000)) != bannerTask)
                {
                    return (false, "سرور ایمیل در زمان مقرر پاسخ اولیه ارسال نکرد.");
                }
                var banner = await bannerTask;
                if (banner == null || !banner.StartsWith("220"))
                {
                    return (false, $"پاسخ اولیه سرور با استاندارد SMTP همخوانی ندارد: {banner}");
                }

                // 2. ارسال دستور EHLO
                await writer.WriteLineAsync("EHLO localhost");
                string? responseLine;
                while ((responseLine = await reader.ReadLineAsync()) != null)
                {
                    if (responseLine.Length >= 4 && responseLine[3] == ' ')
                        break;
                    if (responseLine.Length >= 3 && !responseLine.StartsWith("250"))
                        break;
                }

                // 3. در صورت فعال بودن SSL و پورت‌های STARTTLS (معمولاً 587 یا 25)
                if (settings.EnableSsl && settings.Port != 465)
                {
                    await writer.WriteLineAsync("STARTTLS");
                    var tlsResponse = await reader.ReadLineAsync();
                    if (tlsResponse != null && tlsResponse.StartsWith("220"))
                    {
                        var sslStream = new System.Net.Security.SslStream(stream, false);
                        await sslStream.AuthenticateAsClientAsync(settings.Host.Trim());
                        stream = sslStream;
                        reader = new System.IO.StreamReader(stream, System.Text.Encoding.ASCII);
                        writer = new System.IO.StreamWriter(stream, System.Text.Encoding.ASCII) { AutoFlush = true };

                        // ارسال مجدد EHLO پس از برقراری نشست امن TLS
                        await writer.WriteLineAsync("EHLO localhost");
                        while ((responseLine = await reader.ReadLineAsync()) != null)
                        {
                            if (responseLine.Length >= 4 && responseLine[3] == ' ')
                                break;
                        }
                    }
                }

                // 4. تست احراز هویت با نام کاربری و کلمه عبور در صورت وجود
                if (!string.IsNullOrWhiteSpace(settings.UserName) && !string.IsNullOrWhiteSpace(settings.Password))
                {
                    await writer.WriteLineAsync("AUTH LOGIN");
                    var authPrompt1 = await reader.ReadLineAsync();
                    if (authPrompt1 != null && authPrompt1.StartsWith("334"))
                    {
                        var userBase64 = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(settings.UserName.Trim()));
                        await writer.WriteLineAsync(userBase64);
                        var authPrompt2 = await reader.ReadLineAsync();
                        if (authPrompt2 != null && authPrompt2.StartsWith("334"))
                        {
                            var passBase64 = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(settings.Password));
                            await writer.WriteLineAsync(passBase64);
                            var authResult = await reader.ReadLineAsync();
                            if (authResult != null && !authResult.StartsWith("235"))
                            {
                                return (false, $"احراز هویت ناموفق بود: نام کاربری یا کلمه عبور سرور ایمیل نادرست است ({authResult})");
                            }
                        }
                    }
                }

                // 5. ارسال QUIT و بستن مودبانه نشست
                await writer.WriteLineAsync("QUIT");
                return (true, null);
            }
            catch (System.Security.Authentication.AuthenticationException authEx)
            {
                _logger.LogWarning(authEx, "خطای SSL/TLS در اتصال به سرور SMTP");
                return (false, $"خطای گواهی امنیتی یا SSL/TLS در اتصال به سرور: {authEx.Message}");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "تست ارتباط با سرور SMTP با خطا مواجه شد.");
                return (false, $"عدم برقراری ارتباط با سرور SMTP: {ex.Message}");
            }
        }
    }
}
