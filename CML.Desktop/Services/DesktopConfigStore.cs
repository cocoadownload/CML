using System.IO;
using System.Text.Json;
using CML.Services;

namespace CML.Desktop.Services
{
    public sealed class DesktopLocalConfig
    {
        public string? ConnectionString { get; set; }
        public string? StorageBasePath { get; set; }
        public string? LastUsername { get; set; }
        public ThemePreferenceData Theme { get; set; } = new();
    }

    public static class DesktopConfigStore
    {
        private static readonly string ConfigFolder =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CML.Desktop");

        private static readonly string ConfigFile = Path.Combine(ConfigFolder, "config.json");

        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

        public static DesktopLocalConfig Load()
        {
            try
            {
                if (File.Exists(ConfigFile))
                {
                    var json = File.ReadAllText(ConfigFile);
                    var cfg = JsonSerializer.Deserialize<DesktopLocalConfig>(json);
                    if (cfg != null)
                    {
                        cfg.Theme ??= new ThemePreferenceData();
                        return cfg;
                    }
                }
            }
            catch
            {
                // Ignore malformed local config
            }
            return new DesktopLocalConfig();
        }

        public static void Save(DesktopLocalConfig config)
        {
            try
            {
                Directory.CreateDirectory(ConfigFolder);
                var json = JsonSerializer.Serialize(config, JsonOptions);
                File.WriteAllText(ConfigFile, json);
            }
            catch
            {
                // Non-fatal
            }
        }
    }
}
