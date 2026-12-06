namespace CML.Services
{
    public interface ISmsService
    {
        bool IsConfigured { get; }
        Task<bool> SendSmsAsync(string phoneNumber, string message);
        Task<bool> SendWithSettingsAsync(SmsSettings settings, string phoneNumber, string message);
        Task<(bool Success, string? ErrorMessage)> ValidateSettingsAsync(SmsSettings settings);
    }
}
