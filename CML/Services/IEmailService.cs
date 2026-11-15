namespace CML.Services
{
    public interface IEmailService
    {
        bool IsConfigured { get; }
        Task<bool> SendEmailAsync(string toEmail, string subject, string body);
        Task<bool> SendWithSettingsAsync(EmailSettings settings, string toEmail, string subject, string body);
        Task<(bool Success, string? ErrorMessage)> ValidateSettingsAsync(EmailSettings settings);
    }
}
