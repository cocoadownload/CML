namespace CML.Services
{
    public class SmsSettings
    {
        public bool IsEnabled { get; set; } = false;
        public string Provider { get; set; } = "Plugin";
        public string ApiKey { get; set; } = string.Empty;
        public string SenderNumber { get; set; } = string.Empty;
    }
}
