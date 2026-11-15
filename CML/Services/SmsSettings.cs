namespace CML.Services
{
    public class SmsSettings
    {
        public bool IsEnabled { get; set; } = false;
        public string Provider { get; set; } = "RayganSms";
        public string ApiKey { get; set; } = string.Empty;
        public string SenderNumber { get; set; } = string.Empty;
        public bool IsVerified { get; set; } = false;
        public DateTime? VerifiedAt { get; set; }
    }
}
