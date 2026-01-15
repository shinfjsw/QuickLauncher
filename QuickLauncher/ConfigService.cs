using System;
using System.IO;
using System.Text.Json;

namespace QuickLauncher
{
    public static class ConfigService
    {
        private static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QuickLauncher", "Config");
        private static readonly string ConfigPath = Path.Combine(Dir, "launcher_config.json");

        public static LauncherConfig Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    var json = File.ReadAllText(ConfigPath);
                    return JsonSerializer.Deserialize<LauncherConfig>(json) ?? new LauncherConfig();
                }
            }
            catch { }
            return new LauncherConfig();
        }

        public static void Save(LauncherConfig cfg)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                var json = JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(ConfigPath, json);
            }
            catch { }
        }
    }
}