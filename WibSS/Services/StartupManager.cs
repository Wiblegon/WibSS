using System;
using Microsoft.Win32;

namespace WibSS.Services
{
    public static class StartupManager
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "WibSS";

        /// <summary>
        /// Ayar açıksa Run anahtarını güncel exe yoluyla yazar (exe taşınırsa kendini onarır),
        /// kapalıysa siler.
        /// </summary>
        public static void Sync(bool enabled)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
                if (key == null) return;

                if (enabled)
                {
                    var exe = Environment.ProcessPath;
                    if (!string.IsNullOrEmpty(exe))
                        key.SetValue(ValueName, $"\"{exe}\"");
                }
                else
                {
                    if (key.GetValue(ValueName) != null)
                        key.DeleteValue(ValueName, throwOnMissingValue: false);
                }
            }
            catch
            {
                // Kayıt defteri erişimi reddedilirse sessizce geç
            }
        }
    }
}
