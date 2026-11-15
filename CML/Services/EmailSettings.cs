namespace CML.Services
{
    public class EmailSettings
    {
        public bool IsEnabled { get; set; } = false;
        public string Host { get; set; } = string.Empty;
        public int Port { get; set; } = 587;
        public bool EnableSsl { get; set; } = true;
        public string UserName { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string SenderEmail { get; set; } = string.Empty;
        public string SenderName { get; set; } = "سامانه CML";
        public bool IsVerified { get; set; } = false;
        public DateTime? VerifiedAt { get; set; }
    }
}
