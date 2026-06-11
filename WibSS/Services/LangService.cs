using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace WibSS.Services
{
    public sealed class LangInfo
    {
        public string Code { get; }
        public string NativeName { get; }

        public LangInfo(string code, string nativeName)
        {
            Code = code;
            NativeName = nativeName;
        }

        public override string ToString() => NativeName;
    }

    /// <summary>
    /// Çok dilli metin servisi. Diller exe yanındaki Lang\xx.json dosyalarından okunur;
    /// eksik anahtarlar İngilizce'ye düşer. Topluluk yeni dil dosyası ekleyebilir.
    /// </summary>
    public static class LangService
    {
        // Sıralama: önce İngilizce, sonra Türkçe (özel istek), ardından dünyada
        // konuşulma oranına göre (alfabetik DEĞİL).
        public static readonly LangInfo[] Languages =
        {
            new("en", "English"),
            new("tr", "Türkçe"),
            new("zh-CN", "中文（简体）"),
            new("hi", "हिन्दी"),
            new("es", "Español"),
            new("fr", "Français"),
            new("ar", "العربية"),
            new("pt", "Português"),
            new("ru", "Русский"),
            new("id", "Bahasa Indonesia"),
            new("de", "Deutsch"),
            new("ja", "日本語"),
            new("vi", "Tiếng Việt"),
            new("ko", "한국어"),
            new("it", "Italiano"),
            new("pl", "Polski"),
            new("uk", "Українська"),
            new("nl", "Nederlands"),
            new("ro", "Română"),
            new("el", "Ελληνικά"),
            new("hu", "Magyar"),
            new("cs", "Čeština"),
            new("sv", "Svenska"),
            new("da", "Dansk"),
        };

        private static Dictionary<string, string> _strings = new();
        private static Dictionary<string, string> _fallback = new();

        public static string CurrentCode { get; private set; } = "en";

        /// <summary>Dil değiştiğinde açık pencerelerin metinlerini tazelemesi için.</summary>
        public static event Action? LanguageChanged;

        public static void Load(string code)
        {
            _fallback = ReadFile("en");
            var requested = ReadFile(code);
            if (requested.Count > 0)
            {
                _strings = requested;
                CurrentCode = code;
            }
            else
            {
                _strings = _fallback;
                CurrentCode = "en";
            }
            LanguageChanged?.Invoke();
        }

        private static Dictionary<string, string> ReadFile(string code)
        {
            try
            {
                var path = Path.Combine(AppContext.BaseDirectory, "Lang", code + ".json");
                if (!File.Exists(path)) return new Dictionary<string, string>();
                return JsonSerializer.Deserialize<Dictionary<string, string>>(
                    File.ReadAllText(path)) ?? new Dictionary<string, string>();
            }
            catch
            {
                return new Dictionary<string, string>();
            }
        }

        /// <summary>Anahtara karşılık gelen metni döndürür.</summary>
        public static string L(string key)
        {
            if (_strings.TryGetValue(key, out var s)) return s;
            if (_fallback.TryGetValue(key, out var f)) return f;
            return key;
        }

        /// <summary>Biçimli metin: L("x") içindeki {0} {1} doldurulur.</summary>
        public static string LF(string key, params object[] args)
        {
            try { return string.Format(L(key), args); }
            catch { return L(key); }
        }

        /// <summary>İşletim sistemi diline en yakın desteklenen dil kodu.</summary>
        public static string DetectSystemLanguage()
        {
            try
            {
                var culture = System.Globalization.CultureInfo.CurrentUICulture;
                string full = culture.Name;           // ör. "tr-TR", "zh-CN"
                string two = culture.TwoLetterISOLanguageName; // ör. "tr"

                foreach (var l in Languages)
                    if (string.Equals(l.Code, full, StringComparison.OrdinalIgnoreCase))
                        return l.Code;
                if (two == "zh") return "zh-CN";
                foreach (var l in Languages)
                    if (string.Equals(l.Code, two, StringComparison.OrdinalIgnoreCase))
                        return l.Code;
            }
            catch { }
            return "en";
        }
    }
}
