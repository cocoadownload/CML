using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace CML.Services
{
    public class SmtpEmailService : IEmailService
    {
        private readonly EmailSettings _settings;
        private readonly ILogger<SmtpEmailService> _logger;

        public SmtpEmailService(IOptions<EmailSettings> settings, ILogger<SmtpEmailService> logger)
        {
            _settings = settings.Value;
            _logger = logger;
        }

        public bool IsConfigured => _settings.IsEnabled 
                                    && !string.IsNullOrWhiteSpace(_settings.Host) 
                                    && !string.IsNullOrWhiteSpace(_settings.SenderEmail);

        public async Task<bool> SendEmailAsync(string toEmail, string subject, string body)
        {
            if (!IsConfigured)
            {
                _logger.LogWarning("سرویس ایمیل به درستی پیکربندی نشده است یا غیرفعال است.");
                return false;
            }

            try
            {
                using var client = new SmtpClient(_settings.Host, _settings.Port)
                {
                    EnableSsl = _settings.EnableSsl
                };

                if (!string.IsNullOrWhiteSpace(_settings.UserName))
                {
                    client.UseDefaultCredentials = false;
                    client.Credentials = new NetworkCredential(_settings.UserName, _settings.Password);
                }
                else
                {
                    client.UseDefaultCredentials = true;
                }

                var mailMessage = new MailMessage
                {
                    From = new MailAddress(_settings.SenderEmail, _settings.SenderName),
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
    }
}
