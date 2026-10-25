namespace CML.Services
{
    public interface ISmsService
    {
        bool IsConfigured { get; }
        Task<bool> SendSmsAsync(string phoneNumber, string message);
    }
}
