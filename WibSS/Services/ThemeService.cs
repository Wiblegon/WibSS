using System;
using System.Windows;
using System.Windows.Media;

namespace WibSS.Services
{
    /// <summary>
    /// Özel tema: kullanıcının seçtiği iki renkten (arka plan + vurgu) tam bir
    /// tema paleti türetir. Arka planın açık/koyu olmasına göre metin, kart,
    /// kenarlık tonları otomatik hesaplanır.
    /// </summary>
    public static class ThemeService
    {
        public static ResourceDictionary BuildCustom(string bgHex, string accentHex)
        {
            var bg = ParseOr(bgHex, Color.FromRgb(0x1E, 0x1F, 0x24));
            var accent = ParseOr(accentHex, Color.FromRgb(0x5B, 0x8C, 0xFF));

            bool lightBg = Luminance(bg) > 0.5;
            var white = Colors.White;
            var black = Colors.Black;

            var text = lightBg ? Color.FromRgb(0x1B, 0x1C, 0x22) : Color.FromRgb(0xF2, 0xF3, 0xF7);
            var card = lightBg ? Mix(bg, white, 0.65) : Mix(bg, white, 0.05);
            var cardHover = lightBg ? Mix(bg, white, 0.35) : Mix(bg, white, 0.09);
            var border = lightBg ? Mix(bg, black, 0.09) : Mix(bg, white, 0.11);
            var textDim = Mix(text, bg, 0.42);
            var accentHover = lightBg ? Mix(accent, black, 0.15) : Mix(accent, white, 0.15);
            var accentText = Luminance(accent) > 0.6
                ? Color.FromRgb(0x1B, 0x1C, 0x22) : Colors.White;
            var switchOff = lightBg ? Mix(bg, black, 0.20) : Mix(bg, white, 0.18);
            var danger = lightBg ? Color.FromRgb(0xE0, 0x3B, 0x3B) : Color.FromRgb(0xFF, 0x5C, 0x5C);

            var d = new ResourceDictionary
            {
                ["Brush.Window"] = Frozen(bg),
                ["Brush.Card"] = Frozen(card),
                ["Brush.CardHover"] = Frozen(cardHover),
                ["Brush.Border"] = Frozen(border),
                ["Brush.Text"] = Frozen(text),
                ["Brush.TextDim"] = Frozen(textDim),
                ["Brush.Accent"] = Frozen(accent),
                ["Brush.AccentHover"] = Frozen(accentHover),
                ["Brush.AccentText"] = Frozen(accentText),
                ["Brush.SwitchOff"] = Frozen(switchOff),
                ["Brush.Danger"] = Frozen(danger),
            };
            return d;
        }

        public static Color ParseOr(string hex, Color fallback)
        {
            try
            {
                var c = (Color)ColorConverter.ConvertFromString(hex.Trim());
                return Color.FromRgb(c.R, c.G, c.B);
            }
            catch
            {
                return fallback;
            }
        }

        public static bool IsValidHex(string hex)
        {
            try { ColorConverter.ConvertFromString(hex.Trim()); return true; }
            catch { return false; }
        }

        private static SolidColorBrush Frozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        private static Color Mix(Color a, Color b, double t)
        {
            return Color.FromRgb(
                (byte)Math.Round(a.R + (b.R - a.R) * t),
                (byte)Math.Round(a.G + (b.G - a.G) * t),
                (byte)Math.Round(a.B + (b.B - a.B) * t));
        }

        private static double Luminance(Color c) =>
            (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;
    }
}
