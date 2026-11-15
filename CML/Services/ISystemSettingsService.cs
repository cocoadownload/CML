namespace CML.Services
{
    public interface ISystemSettingsService
    {
        Task<EmailSettings> GetEmailSettingsAsync();
        Task SaveEmailSettingsAsync(EmailSettings settings);
        Task<SmsSettings> GetSmsSettingsAsync();
        Task SaveSmsSettingsAsync(SmsSettings settings);
    }
}
