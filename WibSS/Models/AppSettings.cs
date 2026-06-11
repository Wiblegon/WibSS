using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Input;

namespace WibSS.Models
{
    /// <summary>
    /// Bir klavye kısayolu: sanal tuş kodu + değiştirici tuşlar.
    /// Modifiers değerleri RegisterHotKey ile aynıdır: Alt=1, Ctrl=2, Shift=4, Win=8.
    /// </summary>
    public class HotkeyCombo
    {
        public int Key { get; set; }
        public int Modifiers { get; set; }

        public HotkeyCombo() { }
        public HotkeyCombo(int key, int modifiers) { Key = key; Modifiers = modifiers; }

        public bool Matches(int key, int modifiers) => Key == key && Modifiers == modifiers;

        public string Display()
        {
            var parts = new List<string>();
            if ((Modifiers & 2) != 0) parts.Add("Ctrl");
            if ((Modifiers & 4) != 0) parts.Add("Shift");
            if ((Modifiers & 1) != 0) parts.Add("Alt");
            if ((Modifiers & 8) != 0) parts.Add("Win");
            parts.Add(KeyName(Key));
            return string.Join(" + ", parts);
        }

        public static string KeyName(int vk)
        {
            if (vk == 0x2C) return "PrtSc";
            Key key;
            try { key = KeyInterop.KeyFromVirtualKey(vk); }
            catch { return $"VK{vk:X2}"; }

            // D0-D9 -> 0-9 gibi okunabilir isimler
            if (key >= System.Windows.Input.Key.D0 && key <= System.Windows.Input.Key.D9)
                return ((char)('0' + (key - System.Windows.Input.Key.D0))).ToString();
            return key.ToString();
        }
    }

    public class AppSettings
    {
        public string Theme { get; set; } = "Dark"; // Dark | Light | Oled | Custom
        public string CustomBgColor { get; set; } = "#1E1F24";
        public string CustomAccentColor { get; set; } = "#5B8CFF";

        public string Language { get; set; } = "en"; // varsayılan İngilizce

        /// <summary>Kurulu dil paketleri. Yeni dil seçilince kurulup buraya eklenir.</summary>
        public List<string> InstalledLanguages { get; set; } = new List<string> { "en" };

        // Genel kısayollar
        public HotkeyCombo CaptureRegionHotkey { get; set; } = new HotkeyCombo(0x2C, 0);  // PrtSc
        public HotkeyCombo CapturePrimaryHotkey { get; set; } = new HotkeyCombo(0x2C, 4); // Shift+PrtSc
        public HotkeyCombo CaptureAllHotkey { get; set; } = new HotkeyCombo(0x2C, 6);     // Ctrl+Shift+PrtSc

        // Editör kısayolları
        public HotkeyCombo EditorCopyHotkey { get; set; } = new HotkeyCombo(0x43, 2);   // Ctrl+C
        public HotkeyCombo EditorSaveHotkey { get; set; } = new HotkeyCombo(0x53, 2);   // Ctrl+S
        public HotkeyCombo EditorShareHotkey { get; set; } = new HotkeyCombo(0x44, 2);  // Ctrl+D
        public HotkeyCombo EditorOcrHotkey { get; set; } = new HotkeyCombo(0x58, 2);    // Ctrl+X
        public HotkeyCombo EditorRetakeHotkey { get; set; } = new HotkeyCombo(0x5A, 2); // Ctrl+Z

        public string SavePath { get; set; } =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "WibSS");

        /// <summary>Dosya kayıt biçimi: jpeg (yüksek kalite) | png | bmp | tiff</summary>
        public string SaveFormat { get; set; } = "jpeg";

        /// <summary>Bildirim modu: All | ShareOnly | None</summary>
        public string NotificationMode { get; set; } = "All";

        public bool ShowTrayIcon { get; set; } = true;
        public bool LaunchAtStartup { get; set; } = true;

        // Mod kısayolları (yalnızca ilgili mod açıkken geçerli)
        public HotkeyCombo ToolShapeKey { get; set; } = new HotkeyCombo(0x41, 0);   // A (dikdörtgen↔elips)
        public HotkeyCombo ToolArrowKey { get; set; } = new HotkeyCombo(0x53, 0);   // S
        public HotkeyCombo ToolTextKey { get; set; } = new HotkeyCombo(0x44, 0);    // D
        public HotkeyCombo ToolPencilKey { get; set; } = new HotkeyCombo(0x57, 0);  // W
        public HotkeyCombo SelRectKey { get; set; } = new HotkeyCombo(0x31, 0);     // 1
        public HotkeyCombo SelEllipseKey { get; set; } = new HotkeyCombo(0x32, 0);  // 2
        public HotkeyCombo SelFreeKey { get; set; } = new HotkeyCombo(0x33, 0);     // 3

        // Mod eklentileri
        public bool ModPencilShape { get; set; } = false;
        public bool ModSmallKeyboard { get; set; } = false;
        public bool ModShareUpload { get; set; } = true;
        public bool ModCaptureCursor { get; set; } = false;
        public bool ModOcr { get; set; } = false;
        public bool ModSelectShapes { get; set; } = false;
    }
}
