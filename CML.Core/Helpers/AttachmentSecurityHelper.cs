using System.Security.Cryptography;

namespace CML.Helpers
{
    public static class AttachmentSecurityHelper
    {
        public const long MaxAttachmentSizeBytes = 25 * 1024 * 1024; // 25 MB
        public const long MaxProfileImageSizeBytes = 5 * 1024 * 1024; // 5 MB

        public static readonly HashSet<string> AllowedAttachmentExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".jpg", ".jpeg", ".png", ".zip", ".rar", ".txt"
        };

        public static readonly HashSet<string> AllowedProfileImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png"
        };

        public static (bool IsValid, string? ErrorMessage) ValidateAttachmentFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return (false, "فایل انتخاب‌شده یافت نشد.");

            var info = new FileInfo(filePath);
            var rawName = info.Name;
            if (info.Length <= 0)
                return (false, $"فایل پیوست «{rawName}» نمی‌تواند خالی باشد.");

            if (info.Length > MaxAttachmentSizeBytes)
                return (false, $"حجم فایل «{rawName}» نباید بیشتر از ۲۵ مگابایت باشد.");

            var ext = Path.GetExtension(rawName);
            if (string.IsNullOrWhiteSpace(ext) || !AllowedAttachmentExtensions.Contains(ext))
                return (false, $"فرمت فایل «{rawName}» مجاز نیست. فرمت‌های مجاز: pdf, doc, docx, xls, xlsx, jpg, jpeg, png, zip, rar, txt");

            using var stream = File.OpenRead(filePath);
            var header = new byte[Math.Min(512, (int)info.Length)];
            var read = stream.Read(header, 0, header.Length);

            if (!MatchesFileSignature(ext, header.AsSpan(0, read)))
                return (false, $"محتوای فایل «{rawName}» با پسوند آن مطابقت ندارد یا نامعتبر است.");

            return (true, null);
        }

        public static (bool IsValid, string? ErrorMessage) ValidateProfileImageFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return (false, "فایل تصویر یافت نشد.");

            var info = new FileInfo(filePath);
            var ext = Path.GetExtension(info.Name).ToLowerInvariant();
            if (!AllowedProfileImageExtensions.Contains(ext))
                return (false, "فرمت فایل تصویر مجاز نیست. فرمت‌های مجاز: jpg, jpeg, png");

            if (info.Length <= 0 || info.Length > MaxProfileImageSizeBytes)
                return (false, "حجم تصویر باید بین ۱ بایت تا ۵ مگابایت باشد.");

            using var stream = File.OpenRead(filePath);
            var header = new byte[8];
            var read = stream.Read(header, 0, header.Length);

            if (!MatchesFileSignature(ext, header.AsSpan(0, read)))
                return (false, "محتوای فایل تصویر معتبر نیست.");

            return (true, null);
        }

        public static bool MatchesFileSignature(string ext, ReadOnlySpan<byte> header)
        {
            switch (ext.ToLowerInvariant())
            {
                case ".pdf":
                    return header.Length >= 4 && header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46;
                case ".jpg":
                case ".jpeg":
                    return header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
                case ".png":
                    return header.Length >= 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                           header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A;
                case ".zip":
                case ".docx":
                case ".xlsx":
                    return header.Length >= 2 && header[0] == 0x50 && header[1] == 0x4B;
                case ".doc":
                case ".xls":
                    return (header.Length >= 4 && header[0] == 0xD0 && header[1] == 0xCF && header[2] == 0x11 && header[3] == 0xE0) ||
                           (header.Length >= 2 && header[0] == 0x50 && header[1] == 0x4B);
                case ".rar":
                    return header.Length >= 4 && header[0] == 0x52 && header[1] == 0x61 && header[2] == 0x72 && header[3] == 0x21;
                case ".txt":
                    for (int i = 0; i < header.Length; i++)
                    {
                        if (header[i] == 0x00) return false;
                    }
                    return true;
                default:
                    return false;
            }
        }

        public static string BuildSafeAttachmentFileName(string originalFileName)
        {
            var baseName = Path.GetFileName(originalFileName);
            var ext = Path.GetExtension(baseName).ToLowerInvariant();
            var nameOnly = Path.GetFileNameWithoutExtension(baseName);
            var cleanedChars = nameOnly
                .Select(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '_')
                .ToArray();
            var cleanedName = new string(cleanedChars).Trim('_');
            if (string.IsNullOrWhiteSpace(cleanedName))
                cleanedName = "file";
            if (cleanedName.Length > 60)
                cleanedName = cleanedName[..60];

            var randomSuffix = RandomNumberGenerator.GetInt32(1000, 9999);
            return $"{DateTime.UtcNow:yyyyMMddHHmmssfff}_{randomSuffix}_{cleanedName}{ext}";
        }

        public static string GetMimeType(string fileName)
        {
            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            return ext switch
            {
                ".pdf" => "application/pdf",
                ".doc" => "application/msword",
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                ".xls" => "application/vnd.ms-excel",
                ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".zip" => "application/zip",
                ".rar" => "application/x-rar-compressed",
                ".txt" => "text/plain",
                _ => "application/octet-stream"
            };
        }
    }
}
