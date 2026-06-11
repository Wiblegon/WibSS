using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WibSS.Models;
using WibSS.Services;
using static WibSS.Services.LangService;
using WF = System.Windows.Forms;

namespace WibSS.UI
{
    public partial class SettingsWindow : Window
    {
        private bool _loading = true;

        // "Beni Şaşırt": birbiriyle uyumlu (arka plan, vurgu) çiftleri
        private static readonly (string Bg, string Accent)[] SurprisePool =
        {
            ("#1E1F24", "#5B8CFF"), ("#0F1115", "#FF6B6B"), ("#11151C", "#4ECDC4"),
            ("#151321", "#B36BFF"), ("#0D1B2A", "#FFB703"), ("#1A1A2E", "#E94560"),
            ("#10221B", "#34C759"), ("#221610", "#FF8A3D"), ("#0E1726", "#2BD4C4"),
            ("#1C1426", "#FF5CA8"), ("#23150F", "#FFCC00"), ("#101820", "#F2AA4C"),
            ("#191D32", "#7FDBFF"), ("#2D132C", "#EE4540"), ("#04293A", "#ECB365"),
            ("#F5F6FA", "#3B6FE0"), ("#FFF8F0", "#E0723B"), ("#F0F7F4", "#2E9E6B"),
        };

        private static readonly string[] FormatValues = { "jpg", "jpeg", "png", "bmp", "tiff" };
        private static readonly string[] NotifValues = { "All", "ShareOnly", "OcrOnly", "None" };
        private DateTime _lastSurprise = DateTime.MinValue;

        public SettingsWindow()
        {
            InitializeComponent();
            BuildLanguageList();
            CmbFormat.Items.Add("JPG");
            CmbFormat.Items.Add("JPEG");
            CmbFormat.Items.Add("PNG");
            CmbFormat.Items.Add("BMP");
            CmbFormat.Items.Add("TIFF");
            ApplyTexts();
            LoadValues();

            // Kapalı açılır menüde fare tekerleği seçimi DEĞİŞTİRMESİN
            // (sayfa kaydırması çalışmaya devam eder)
            BlockClosedWheel(CmbLanguage);
            BlockClosedWheel(CmbFormat);
            BlockClosedWheel(CmbNotif);

            WireHotkeyBox(HkRegion,
                () => SettingsService.Current.CaptureRegionHotkey,
                c => { SettingsService.Current.CaptureRegionHotkey = c; App.Current.ReRegisterHotkeys(); });
            WireHotkeyBox(HkPrimary,
                () => SettingsService.Current.CapturePrimaryHotkey,
                c => { SettingsService.Current.CapturePrimaryHotkey = c; App.Current.ReRegisterHotkeys(); });
            WireHotkeyBox(HkAll,
                () => SettingsService.Current.CaptureAllHotkey,
                c => { SettingsService.Current.CaptureAllHotkey = c; App.Current.ReRegisterHotkeys(); });
            WireHotkeyBox(HkCopy,
                () => SettingsService.Current.EditorCopyHotkey,
                c => SettingsService.Current.EditorCopyHotkey = c);
            WireHotkeyBox(HkSave,
                () => SettingsService.Current.EditorSaveHotkey,
                c => SettingsService.Current.EditorSaveHotkey = c);
            WireHotkeyBox(HkShare,
                () => SettingsService.Current.EditorShareHotkey,
                c => SettingsService.Current.EditorShareHotkey = c);
            WireHotkeyBox(HkOcr,
                () => SettingsService.Current.EditorOcrHotkey,
                c => SettingsService.Current.EditorOcrHotkey = c);
            WireHotkeyBox(HkToolShape,
                () => SettingsService.Current.ToolShapeKey,
                c => SettingsService.Current.ToolShapeKey = c);
            WireHotkeyBox(HkToolArrow,
                () => SettingsService.Current.ToolArrowKey,
                c => SettingsService.Current.ToolArrowKey = c);
            WireHotkeyBox(HkToolText,
                () => SettingsService.Current.ToolTextKey,
                c => SettingsService.Current.ToolTextKey = c);
            WireHotkeyBox(HkToolPencil,
                () => SettingsService.Current.ToolPencilKey,
                c => SettingsService.Current.ToolPencilKey = c);
            WireHotkeyBox(HkSelRect,
                () => SettingsService.Current.SelRectKey,
                c => SettingsService.Current.SelRectKey = c);
            WireHotkeyBox(HkSelEllipse,
                () => SettingsService.Current.SelEllipseKey,
                c => SettingsService.Current.SelEllipseKey = c);
            WireHotkeyBox(HkSelFree,
                () => SettingsService.Current.SelFreeKey,
                c => SettingsService.Current.SelFreeKey = c);
            WireHotkeyBox(HkRetake,
                () => SettingsService.Current.EditorRetakeHotkey,
                c => SettingsService.Current.EditorRetakeHotkey = c);

            _loading = false;
        }

        // ---------- Metinler (dil) ----------

        private void ApplyTexts()
        {
            Title = "Wib'SS — " + L("st_title");
            TbWinTitle.Text = L("st_title");
            BtnHelp.ToolTip = L("st_guide_btn");

            TbSecAppearance.Text = L("st_appearance");
            LblThemeLight.Text = L("st_theme_light");
            LblThemeDark.Text = L("st_theme_dark");
            LblThemeOled.Text = L("st_theme_oled");
            LblThemeCustom.Text = L("st_theme_custom");
            LblCustomBg.Text = L("st_custom_bg");
            LblCustomAccent.Text = L("st_custom_accent");
            LblSurprise.Text = L("st_surprise");

            TbSecLang.Text = L("st_language");

            TbSecGeneral.Text = L("st_general");
            LblTray.Text = L("st_tray");
            InfTray.ToolTip = L("st_tray_desc");
            LblStartup.Text = L("st_startup");
            InfStartup.ToolTip = L("st_startup_desc");
            LblNotif.Text = L("st_notifications");
            RefreshNotifItems();

            TbSecHotkeys.Text = L("st_hotkeys");
            InfHotkeys.ToolTip = L("st_hotkeys_hint");
            LblHkRegion.Text = L("st_hk_region");
            LblHkPrimary.Text = L("st_hk_primary");
            LblHkAll.Text = L("st_hk_all");
            LblHkCopy.Text = L("st_hk_copy");
            LblHkSave.Text = L("st_hk_save");
            LblHkShare.Text = L("st_hk_share");
            LblHkOcr.Text = L("st_hk_ocr");
            LblHkRetake.Text = L("st_hk_retake");
            LblHkToolShape.Text = L("tt_rect") + " / " + L("tt_ellipse");
            LblHkToolArrow.Text = L("tt_arrow");
            LblHkToolText.Text = L("tt_text");
            LblHkToolPencil.Text = L("tt_pencil");
            LblHkSelRect.Text = L("tt_rect");
            LblHkSelEllipse.Text = L("tt_ellipse");
            LblHkSelFree.Text = L("tt_free");

            TbSecSave.Text = L("st_save_loc");
            BtnBrowse.Content = L("st_browse");
            BtnOpenFolder.Content = L("st_open_folder");
            LblSaveFormat.Text = L("st_save_format");

            TbSecMods.Text = L("st_mods");
            InfMods.ToolTip = L("st_mods_desc");
            LblModPencil.Text = L("st_mod_pencil");
            InfModPencil.ToolTip = L("st_mod_pencil_desc");
            LblModSelShapes.Text = L("st_mod_selshapes");
            InfModSelShapes.ToolTip = L("st_mod_selshapes_desc") + "\n\n" + L("st_selshapes_png_warn");
            WarnSelShapes.ToolTip = L("st_selshapes_png_warn");
            LblModSmallKb.Text = L("st_mod_smallkb");
            InfModSmallKb.ToolTip = L("st_mod_smallkb_desc");
            LblModShare.Text = L("st_mod_share");
            InfModShare.ToolTip = L("st_mod_share_desc");
            LblModOcr.Text = L("st_mod_ocr");
            InfModOcr.ToolTip = L("st_mod_ocr_desc");
            LblModCursor.Text = L("st_mod_cursor");
            InfModCursor.ToolTip = L("st_mod_cursor_desc");

            LblVersion.Text = L("st_version");
            BtnQuit.Content = L("st_quit");
        }

        private void LoadValues()
        {
            var s = SettingsService.Current;
            switch (s.Theme)
            {
                case "Light": ThemeLight.IsChecked = true; break;
                case "Oled": ThemeOled.IsChecked = true; break;
                case "Custom": ThemeCustom.IsChecked = true; break;
                default: ThemeDark.IsChecked = true; break;
            }
            UpdateCustomPanel();

            ChkTray.IsChecked = s.ShowTrayIcon;
            ChkStartup.IsChecked = s.LaunchAtStartup;
            ChkModPencil.IsChecked = s.ModPencilShape;
            ChkModSmallKb.IsChecked = s.ModSmallKeyboard;
            ChkModShare.IsChecked = s.ModShareUpload;
            ChkModOcr.IsChecked = s.ModOcr;
            ChkModSelShapes.IsChecked = s.ModSelectShapes;
            ChkModCursor.IsChecked = s.ModCaptureCursor;
            TxtSavePath.Text = s.SavePath;

            int fmtIdx = Array.IndexOf(FormatValues, s.SaveFormat);
            CmbFormat.SelectedIndex = fmtIdx >= 0 ? fmtIdx : 0;
            int ntfIdx = Array.IndexOf(NotifValues, s.NotificationMode);
            CmbNotif.SelectedIndex = ntfIdx >= 0 ? ntfIdx : 0;

            UpdateCustomPreview();
            RefreshHotkeyTexts();
            UpdateModPanels();
            SelectLanguageItem(s.Language);
        }

        private static void BlockClosedWheel(ComboBox cb)
        {
            cb.PreviewMouseWheel += (_, e) =>
            {
                if (cb.IsDropDownOpen) return; // liste açıkken tekerlek normal çalışsın
                e.Handled = true;

                // Olayı üst öğeden yeniden başlat: sayfa kaydırması bozulmasın
                if (cb.Parent is UIElement parent)
                {
                    parent.RaiseEvent(new MouseWheelEventArgs(
                        e.MouseDevice, e.Timestamp, e.Delta)
                    {
                        RoutedEvent = UIElement.MouseWheelEvent,
                        Source = cb
                    });
                }
            };
        }

        private void RefreshNotifItems()
        {
            int selected = CmbNotif.SelectedIndex;
            CmbNotif.Items.Clear();
            CmbNotif.Items.Add(L("ntf_all"));
            CmbNotif.Items.Add(L("ntf_share"));
            CmbNotif.Items.Add(L("ntf_ocr"));
            CmbNotif.Items.Add(L("ntf_none"));
            if (selected >= 0) CmbNotif.SelectedIndex = selected;
        }

        private void CmbNotif_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || CmbNotif.SelectedIndex < 0) return;
            SettingsService.Current.NotificationMode = NotifValues[CmbNotif.SelectedIndex];
            SettingsService.Save();
        }

        private void CmbFormat_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || CmbFormat.SelectedIndex < 0) return;
            SettingsService.Current.SaveFormat = FormatValues[CmbFormat.SelectedIndex];
            SettingsService.Save();
            UpdateModPanels(); // PNG uyarısını tazele
        }

        private void RefreshHotkeyTexts()
        {
            var s = SettingsService.Current;
            HkRegion.Text = s.CaptureRegionHotkey.Display();
            HkPrimary.Text = s.CapturePrimaryHotkey.Display();
            HkAll.Text = s.CaptureAllHotkey.Display();
            HkCopy.Text = s.EditorCopyHotkey.Display();
            HkSave.Text = s.EditorSaveHotkey.Display();
            HkShare.Text = s.EditorShareHotkey.Display();
            HkOcr.Text = s.EditorOcrHotkey.Display();
            HkRetake.Text = s.EditorRetakeHotkey.Display();
            HkToolShape.Text = s.ToolShapeKey.Display();
            HkToolArrow.Text = s.ToolArrowKey.Display();
            HkToolText.Text = s.ToolTextKey.Display();
            HkToolPencil.Text = s.ToolPencilKey.Display();
            HkSelRect.Text = s.SelRectKey.Display();
            HkSelEllipse.Text = s.SelEllipseKey.Display();
            HkSelFree.Text = s.SelFreeKey.Display();
        }

        /// <summary>Mod kısayol panelleri yalnızca ilgili mod açıkken görünür.</summary>
        private void UpdateModPanels()
        {
            var s = SettingsService.Current;
            PnlPencilKeys.Visibility = s.ModPencilShape ? Visibility.Visible : Visibility.Collapsed;
            PnlSelShapeKeys.Visibility = s.ModSelectShapes ? Visibility.Visible : Visibility.Collapsed;
            PnlShareKeys.Visibility = s.ModShareUpload ? Visibility.Visible : Visibility.Collapsed;
            PnlOcrKeys.Visibility = s.ModOcr ? Visibility.Visible : Visibility.Collapsed;

            // Seçim Şekilleri + PNG dışı kayıt biçimi = saydamlık kaybolur uyarısı
            WarnSelShapes.Visibility = s.ModSelectShapes && s.SaveFormat != "png"
                ? Visibility.Visible : Visibility.Collapsed;
        }

        // ---------- Dil listesi ----------

        private void BuildLanguageList()
        {
            // Sıra: İngilizce, Türkçe, sonra konuşulma oranına göre.
            // Klavyeden harfe basınca o harfle başlayan dile atlanır (TextSearch).
            CmbLanguage.Items.Clear();
            foreach (var lang in Languages)
                CmbLanguage.Items.Add(lang);
        }

        private void SelectLanguageItem(string code)
        {
            foreach (var item in CmbLanguage.Items)
            {
                if (item is LangInfo li && li.Code == code)
                {
                    CmbLanguage.SelectedItem = item;
                    return;
                }
            }
        }

        private void CmbLanguage_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            if (CmbLanguage.SelectedItem is not LangInfo li) return;
            if (li.Code == SettingsService.Current.Language) return;

            var s = SettingsService.Current;
            if (!s.InstalledLanguages.Contains(li.Code))
            {
                // Dil paketi kurulu değil: kurulum adımı (kısa bekleme + bildirim)
                CmbLanguage.IsEnabled = false;
                App.Current.Notify(L("st_lang_installing"), li.NativeName);

                var t = new System.Windows.Threading.DispatcherTimer
                {
                    Interval = TimeSpan.FromSeconds(1)
                };
                t.Tick += (_, _) =>
                {
                    t.Stop();
                    s.InstalledLanguages.Add(li.Code);
                    CmbLanguage.IsEnabled = true;
                    ApplyLanguage(li.Code);
                };
                t.Start();
                return;
            }

            ApplyLanguage(li.Code);
        }

        private void ApplyLanguage(string code)
        {
            SettingsService.Current.Language = code;
            SettingsService.Save();
            LangService.Load(code);
            ApplyTexts();
            App.Current.RebuildTrayMenu();
        }

        // ---------- Kısayol kutusu ----------

        private void WireHotkeyBox(TextBox box, Func<HotkeyCombo> get, Action<HotkeyCombo> set)
        {
            box.GotKeyboardFocus += (_, _) => box.Text = L("press_key");
            box.LostKeyboardFocus += (_, _) => box.Text = get().Display();

            void Capture(System.Windows.Input.KeyEventArgs e)
            {
                e.Handled = true;
                var key = e.Key == Key.System ? e.SystemKey : e.Key;

                if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
                    or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin)
                    return; // tek başına değiştirici tuş: bekle

                if (key == Key.Escape)
                {
                    Keyboard.ClearFocus();
                    box.Text = get().Display();
                    return;
                }

                int vk = KeyInterop.VirtualKeyFromKey(key);
                int mods = 0;
                var m = Keyboard.Modifiers;
                if ((m & ModifierKeys.Alt) != 0) mods |= 1;
                if ((m & ModifierKeys.Control) != 0) mods |= 2;
                if ((m & ModifierKeys.Shift) != 0) mods |= 4;
                if ((m & ModifierKeys.Windows) != 0) mods |= 8;

                var combo = new HotkeyCombo(vk, mods);
                set(combo);
                SettingsService.Save();
                box.Text = combo.Display();
                Keyboard.ClearFocus();
            }

            box.PreviewKeyDown += (_, e) =>
            {
                // PrtSc yalnızca KeyUp üretir; onun dışındaki her tuşu burada yakala
                if (e.Key == Key.Snapshot) { e.Handled = true; return; }
                Capture(e);
            };
            box.PreviewKeyUp += (_, e) =>
            {
                if (e.Key == Key.Snapshot) Capture(e);
            };
        }

        // ---------- Tema ----------

        private void Theme_Checked(object sender, RoutedEventArgs e)
        {
            if (_loading)
            {
                UpdateCustomPanel();
                return;
            }
            var theme = (string)((RadioButton)sender).Tag;
            SettingsService.Current.Theme = theme;
            SettingsService.Save();
            App.Current.ApplyTheme(theme);
            UpdateCustomPanel();
        }

        private void UpdateCustomPanel()
        {
            if (CustomColorsPanel != null)
                CustomColorsPanel.Visibility = ThemeCustom.IsChecked == true
                    ? Visibility.Visible : Visibility.Collapsed;
        }

        // ---------- Özel tema renkleri ----------

        private void BtnPickBg_Click(object sender, RoutedEventArgs e) =>
            PickColor(isBg: true);

        private void BtnPickAccent_Click(object sender, RoutedEventArgs e) =>
            PickColor(isBg: false);

        private void PickColor(bool isBg)
        {
            var currentHex = isBg ? SettingsService.Current.CustomBgColor
                                  : SettingsService.Current.CustomAccentColor;
            var current = ThemeService.ParseOr(currentHex, Colors.Gray);

            var picked = ColorPickerWindow.Pick(this, current,
                isBg ? L("st_custom_bg") : L("st_custom_accent"));
            if (picked is Color c)
                SetCustomColor($"#{c.R:X2}{c.G:X2}{c.B:X2}", isBg);
        }

        private void BtnSurprise_Click(object sender, RoutedEventArgs e)
        {
            // Spam koruması: 0,1 sn bekleme
            var now = DateTime.UtcNow;
            if ((now - _lastSurprise).TotalMilliseconds < 100) return;
            _lastSurprise = now;

            var pick = SurprisePool[Random.Shared.Next(SurprisePool.Length)];
            SettingsService.Current.CustomBgColor = pick.Bg;
            SettingsService.Current.CustomAccentColor = pick.Accent;
            SettingsService.Save();
            UpdateCustomPreview();

            // Şaşırtma her zaman özel temayı giydirir
            if (ThemeCustom.IsChecked == true)
                App.Current.ApplyTheme("Custom");
            else
                ThemeCustom.IsChecked = true; // Theme_Checked tetiklenir, tema uygulanır
        }

        private void SetCustomColor(string hex, bool isBg)
        {
            if (isBg)
                SettingsService.Current.CustomBgColor = hex;
            else
                SettingsService.Current.CustomAccentColor = hex;
            SettingsService.Save();
            UpdateCustomPreview();
            if (SettingsService.Current.Theme == "Custom")
                App.Current.ApplyTheme("Custom");
        }

        private void UpdateCustomPreview()
        {
            var bg = ThemeService.ParseOr(SettingsService.Current.CustomBgColor,
                Color.FromRgb(0x1E, 0x1F, 0x24));
            var accent = ThemeService.ParseOr(SettingsService.Current.CustomAccentColor,
                Color.FromRgb(0x5B, 0x8C, 0xFF));
            CustomPreview.Background = new SolidColorBrush(bg);
            CustomPreviewAccent.Background = new SolidColorBrush(accent);
            BtnPickBg.Background = new SolidColorBrush(bg);
            BtnPickAccent.Background = new SolidColorBrush(accent);
        }

        // ---------- Anahtarlar ----------

        private void ChkTray_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            bool on = ChkTray.IsChecked == true;
            SettingsService.Current.ShowTrayIcon = on;
            SettingsService.Save();
            App.Current.SetTrayVisible(on);
        }

        private void ChkStartup_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            bool on = ChkStartup.IsChecked == true;
            SettingsService.Current.LaunchAtStartup = on;
            SettingsService.Save();
            StartupManager.Sync(on);
        }

        private void ChkModPencil_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            SettingsService.Current.ModPencilShape = ChkModPencil.IsChecked == true;
            SettingsService.Save();
            UpdateModPanels();
        }

        private void ChkModShare_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            SettingsService.Current.ModShareUpload = ChkModShare.IsChecked == true;
            SettingsService.Save();
            UpdateModPanels();
        }

        private void ChkModCursor_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            SettingsService.Current.ModCaptureCursor = ChkModCursor.IsChecked == true;
            SettingsService.Save();
        }

        private void ChkModOcr_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            SettingsService.Current.ModOcr = ChkModOcr.IsChecked == true;
            SettingsService.Save();
            UpdateModPanels();
        }

        private void ChkModSelShapes_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            SettingsService.Current.ModSelectShapes = ChkModSelShapes.IsChecked == true;
            SettingsService.Save();
            UpdateModPanels();
        }

        private void ChkModSmallKb_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            bool on = ChkModSmallKb.IsChecked == true;
            var s = SettingsService.Current;
            s.ModSmallKeyboard = on;

            // Kısayolları otomatik entegre et
            if (on)
            {
                s.CaptureRegionHotkey = new HotkeyCombo(0x48, 1);  // Alt+H
                s.CapturePrimaryHotkey = new HotkeyCombo(0x48, 3); // Ctrl+Alt+H
                s.CaptureAllHotkey = new HotkeyCombo(0x48, 5);     // Shift+Alt+H
            }
            else
            {
                s.CaptureRegionHotkey = new HotkeyCombo(0x2C, 0);  // PrtSc
                s.CapturePrimaryHotkey = new HotkeyCombo(0x2C, 4); // Shift+PrtSc
                s.CaptureAllHotkey = new HotkeyCombo(0x2C, 6);     // Ctrl+Shift+PrtSc
            }
            SettingsService.Save();
            App.Current.ReRegisterHotkeys();
            RefreshHotkeyTexts();
        }

        // ---------- Kayıt konumu ----------

        private void BtnBrowse_Click(object sender, RoutedEventArgs e)
        {
            using var dlg = new WF.FolderBrowserDialog
            {
                Description = L("st_folder_desc"),
                UseDescriptionForTitle = true,
                SelectedPath = Directory.Exists(SettingsService.Current.SavePath)
                    ? SettingsService.Current.SavePath : ""
            };
            if (dlg.ShowDialog() == WF.DialogResult.OK)
            {
                SettingsService.Current.SavePath = dlg.SelectedPath;
                SettingsService.Save();
                TxtSavePath.Text = dlg.SelectedPath;
            }
        }

        private void BtnOpenFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dir = SettingsService.Current.SavePath;
                Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", dir);
            }
            catch { /* klasör açılamadıysa kritik değil */ }
        }

        // ---------- Pencere ----------

        private void BtnHelp_Click(object sender, RoutedEventArgs e)
        {
            var guide = new GuideWindow { Owner = this };
            guide.Show();
        }

        private void BtnMin_Click(object sender, RoutedEventArgs e) =>
            WindowState = WindowState.Minimized;

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();

        private void BtnQuit_Click(object sender, RoutedEventArgs e) =>
            App.Current.Shutdown();
    }
}
