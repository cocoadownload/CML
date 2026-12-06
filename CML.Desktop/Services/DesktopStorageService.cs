using System.Diagnostics;
using System.IO;
using System.Windows.Media.Imaging;
using CML.Helpers;
using Microsoft.Extensions.Configuration;

namespace CML.Desktop.Services
{
    public sealed class DesktopStorageService
    {
        private readonly IConfiguration _configuration;

        public DesktopStorageService(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public string GetStorageRoot()
        {
            var localOverride = DesktopConfigStore.Load().StorageBasePath;
            if (!string.IsNullOrWhiteSpace(localOverride))
                return localOverride.Trim();

            var fromConfig = _configuration["Storage:BasePath"];
            if (!string.IsNullOrWhiteSpace(fromConfig))
                return fromConfig.Trim();

            // اگر پوشه پروژه وب CML در کنار اجرای برنامه وجود دارد، از همان مسیر مشترک استفاده کن
            var probe = AppContext.BaseDirectory;
            for (int i = 0; i < 6 && !string.IsNullOrEmpty(probe); i++)
            {
                var candidate = Path.Combine(probe, "CML");
                if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "CML.csproj")))
                {
                    return candidate;
                }
                probe = Directory.GetParent(probe)?.FullName;
            }

            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CML",
                "Storage");
        }

        public string GetPrivateUploadsFolder()
        {
            var folder = Path.Combine(GetStorageRoot(), "PrivateUploads");
            Directory.CreateDirectory(folder);
            return folder;
        }

        public string GetLegacyUploadsFolder()
        {
            var folder = Path.Combine(GetStorageRoot(), "wwwroot", "uploads");
            return folder;
        }

        public string GetProfilesFolder()
        {
            var root = GetStorageRoot();
            var wwwrootProfiles = Path.Combine(root, "wwwroot", "uploads", "profiles");
            if (Directory.Exists(Path.Combine(root, "wwwroot")))
            {
                Directory.CreateDirectory(wwwrootProfiles);
                return wwwrootProfiles;
            }

            var fallback = Path.Combine(root, "profiles");
            Directory.CreateDirectory(fallback);
            return fallback;
        }

        public string? ResolveAttachmentPath(string safeFileName)
        {
            var cleanName = Path.GetFileName(safeFileName);
            if (string.IsNullOrWhiteSpace(cleanName)) return null;

            var privateBase = Path.GetFullPath(GetPrivateUploadsFolder());
            var privatePath = Path.GetFullPath(Path.Combine(privateBase, cleanName));
            if (privatePath.StartsWith(privateBase + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                File.Exists(privatePath))
            {
                return privatePath;
            }

            var legacyBase = Path.GetFullPath(GetLegacyUploadsFolder());
            if (Directory.Exists(legacyBase))
            {
                var legacyPath = Path.GetFullPath(Path.Combine(legacyBase, cleanName));
                if (legacyPath.StartsWith(legacyBase + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(legacyPath))
                {
                    return legacyPath;
                }
            }

            return null;
        }

        public async Task<(string SavedFileName, string ContentType)> SaveAttachmentAsync(string sourceFilePath)
        {
            var validation = AttachmentSecurityHelper.ValidateAttachmentFile(sourceFilePath);
            if (!validation.IsValid)
                throw new InvalidOperationException(validation.ErrorMessage ?? "فایل پیوست نامعتبر است.");

            var uniqueName = AttachmentSecurityHelper.BuildSafeAttachmentFileName(sourceFilePath);
            var destPath = Path.Combine(GetPrivateUploadsFolder(), uniqueName);

            await using var source = new FileStream(sourceFilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            await using var dest = new FileStream(destPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await source.CopyToAsync(dest);

            return (uniqueName, AttachmentSecurityHelper.GetMimeType(uniqueName));
        }

        public async Task<string> SaveProfileImageAsync(string sourceFilePath, string? oldProfilePictureRelative)
        {
            var validation = AttachmentSecurityHelper.ValidateProfileImageFile(sourceFilePath);
            if (!validation.IsValid)
                throw new InvalidOperationException(validation.ErrorMessage ?? "فایل تصویر نامعتبر است.");

            var ext = Path.GetExtension(sourceFilePath).ToLowerInvariant();
            var profilesFolder = GetProfilesFolder();
            var fileName = $"{Guid.NewGuid():N}{ext}";
            var destPath = Path.Combine(profilesFolder, fileName);

            await using (var source = new FileStream(sourceFilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            await using (var dest = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await source.CopyToAsync(dest);
            }

            if (!string.IsNullOrWhiteSpace(oldProfilePictureRelative))
            {
                var oldName = Path.GetFileName(oldProfilePictureRelative);
                if (!string.IsNullOrWhiteSpace(oldName))
                {
                    var oldPath = Path.Combine(profilesFolder, oldName);
                    if (File.Exists(oldPath))
                    {
                        try { File.Delete(oldPath); } catch { }
                    }
                }
            }

            return $"/uploads/profiles/{fileName}";
        }

        public BitmapImage? LoadProfileBitmap(string? profilePictureRelative)
        {
            if (string.IsNullOrWhiteSpace(profilePictureRelative)) return null;

            var fileName = Path.GetFileName(profilePictureRelative);
            if (string.IsNullOrWhiteSpace(fileName)) return null;

            var candidate1 = Path.Combine(GetProfilesFolder(), fileName);
            var candidate2 = Path.Combine(GetStorageRoot(), "wwwroot", profilePictureRelative.TrimStart('/', '\\'));
            var actual = File.Exists(candidate1) ? candidate1 : (File.Exists(candidate2) ? candidate2 : null);

            if (actual == null) return null;

            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(actual, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch
            {
                return null;
            }
        }

        public bool OpenAttachmentWithShell(string safeFileName, out string? error)
        {
            error = null;
            var path = ResolveAttachmentPath(safeFileName);
            if (path == null)
            {
                error = "فایل پیوست در مسیر ذخیره‌سازی یافت نشد.";
                return false;
            }

            try
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                return true;
            }
            catch (Exception ex)
            {
                error = $"امکان باز کردن فایل وجود ندارد: {ex.Message}";
                return false;
            }
        }
    }
}
