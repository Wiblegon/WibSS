using System;
using System.IO;
using System.Text.Json;
using WibSS.Models;

namespace WibSS.Services
{
    public static class SettingsService
    {
        private static readonly string Dir =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WibSS");
        private static readonly string FilePath = Path.Combine(Dir, "settings.json");

        private static readonly JsonSerializerOptions JsonOpts = new JsonSerializerOptions
        {
            WriteIndented = true
        };

        public static AppSettings Current { get; private set; } = new AppSettings();

        public static bool SettingsFileExists => File.Exists(FilePath);

        public static void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var json = File.ReadAllText(FilePath);
                    Current = JsonSerializer.Deserialize<AppSettings>(json, JsonOpts) ?? new AppSettings();
                }
            }
            catch
            {
                // Bozuk ayar dosyası: varsayılanlara dön
                Current = new AppSettings();
            }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, JsonOpts));
            }
            catch
            {
                // Kayıt başarısız olsa bile uygulama çalışmaya devam etmeli
            }
        }
    }
}
