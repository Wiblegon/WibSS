using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using WibSS.Services;
using WibSS.UI;
using static WibSS.Services.LangService;
using WF = System.Windows.Forms;
using SD = System.Drawing;

namespace WibSS
{
    public enum CaptureMode { Region, PrimaryMonitor, AllMonitors }

    /// <summary>Bildirim kategorisi — bildirim moduna göre filtrelenir.</summary>
    public enum NotifyKind { General, Share, Ocr }

    public partial class App : System.Windows.Application
    {
        private Mutex? _mutex;
        private EventWaitHandle? _showSignal;
        private HotkeyManager? _hotkeys;
        private WF.NotifyIcon? _tray;
        private CaptureOverlayWindow? _overlay;
        private SettingsWindow? _settingsWindow;
        private bool _hotkeyWarningShown;

        public static new App Current => (App)System.Windows.Application.Current;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Tek örnek: ikinci kez açılırsa ilk örneğe "ayarları göster" sinyali yolla ve çık
            _mutex = new Mutex(true, "WibSS_SingleInstance", out bool createdNew);
            if (!createdNew)
            {
                try
                {
                    using var signal = EventWaitHandle.OpenExisting("WibSS_ShowSettings");
                    signal.Set();
                }
                catch { /* ilk örnek sinyali açamadıysa sessiz geç */ }
                Shutdown();
                return;
            }

            _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "WibSS_ShowSettings");
            var waiter = new Thread(() =>
            {
                while (_showSignal.WaitOne())
                    Dispatcher.BeginInvoke(ShowSettings);
            })
            { IsBackground = true };
            waiter.Start();

            bool firstRun = !SettingsService.SettingsFileExists;
            SettingsService.Load();

            // Varsayılan dil İngilizce; diğer diller ayarlardan seçilince kurulur
            if (string.IsNullOrEmpty(SettingsService.Current.Language))
                SettingsService.Current.Language = "en";
            if (!SettingsService.Current.InstalledLanguages.Contains(SettingsService.Current.Language))
                SettingsService.Current.InstalledLanguages.Add(SettingsService.Current.Language);
            LangService.Load(SettingsService.Current.Language);

            ApplyTheme(SettingsService.Current.Theme);

            _hotkeys = new HotkeyManager();
            _hotkeys.RegionRequested += () => StartCapture(CaptureMode.Region);
            _hotkeys.PrimaryRequested += () => StartCapture(CaptureMode.PrimaryMonitor);
            _hotkeys.AllRequested += () => StartCapture(CaptureMode.AllMonitors);
            _hotkeys.Initialize();

            if (SettingsService.Current.ShowTrayIcon)
                CreateTrayIcon();

            StartupManager.Sync(SettingsService.Current.LaunchAtStartup);

            // Kısayol kaydı başarısızsa hemen uyarma: Windows kabuğu tuşu geç bırakabilir.
            // Önce sessizce birkaç kez yeniden dene, ısrarla olmuyorsa kullanıcıyı uyar.
            if (!_hotkeys.RegionRegistered)
                RetryHotkeyRegistration();

            if (firstRun)
            {
                SettingsService.Save();
                new GuideWindow().Show();
                Notify(L("notif_ready_title"),
                    LF("notif_ready_msg", SettingsService.Current.CaptureRegionHotkey.Display()));
            }

            // Boşta hafif kalmak için: açılış bittikten kısa süre sonra ve düzenli
            // aralıklarla belleği kırp (kullanılmayan sayfaları sisteme iade et)
            var firstTrim = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(5)
            };
            firstTrim.Tick += (_, _) => { firstTrim.Stop(); MemoryService.Trim(); };
            firstTrim.Start();

            var periodicTrim = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromMinutes(10)
            };
            periodicTrim.Tick += (_, _) => MemoryService.Trim();
            periodicTrim.Start();
        }

        // ---------- Yakalama ----------

        public void StartCapture(CaptureMode mode)
        {
            if (_overlay != null)
            {
                _overlay.Activate();
                return;
            }

            // Ayarlar penceresi açıksa görüntüye girmesin
            if (_settingsWindow is { IsVisible: true })
            {
                _settingsWindow.Hide();
                Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Render);
                Thread.Sleep(150);
            }

            CaptureResult cap;
            try
            {
                cap = CaptureService.Capture();
            }
            catch (Exception ex)
            {
                Notify(L("notif_capture_fail"), ex.Message);
                return;
            }

            _overlay = new CaptureOverlayWindow(cap, mode);
            _overlay.Closed += (_, _) =>
            {
                _overlay = null;
                TrimSoon(); // WPF görüntü kaynaklarını bıraktıktan sonra belleği iade et
            };
            _overlay.Show();
            _overlay.Activate();
        }

        /// <summary>Pencere kapanışından kısa süre sonra bellek kırpar (render
        /// iş parçacığının büyük görüntü kaynaklarını bırakmasını bekler).</summary>
        private static void TrimSoon()
        {
            var t = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1.5)
            };
            t.Tick += (_, _) =>
            {
                t.Stop();
                MemoryService.Trim();
            };
            t.Start();
        }

        // ---------- Paylaşım ----------

        public async void ShareScreenshot(byte[] pngBytes)
        {
            Notify(L("notif_share_uploading_title"), L("notif_share_uploading_msg"), NotifyKind.Share);
            try
            {
                var url = await ShareService.UploadAsync(pngBytes);
                await SetClipboardTextAsync(url);
                Notify(L("notif_share_done_title"), LF("notif_share_done_msg", url), NotifyKind.Share);
            }
            catch (Exception ex)
            {
                Notify(L("notif_share_fail_title"), ex.Message, NotifyKind.Share);
            }
        }

        // ---------- Görselden yazıya (OCR) ----------

        public async void OcrScreenshot(byte[] pngBytes)
        {
            try
            {
                var text = await OcrService.RecognizeAsync(pngBytes);
                if (string.IsNullOrWhiteSpace(text))
                {
                    Notify(L("notif_ocr_none"), "", NotifyKind.Ocr);
                    return;
                }

                await SetClipboardTextAsync(text);
                var preview = text.Length > 90 ? text[..90] + "…" : text;
                Notify(L("notif_ocr_done_title"), preview, NotifyKind.Ocr);
            }
            catch (Exception ex)
            {
                Notify(L("notif_ocr_fail_title"), ex.Message, NotifyKind.Ocr);
            }
        }

        private async Task SetClipboardTextAsync(string text)
        {
            await Dispatcher.InvokeAsync(() =>
            {
                for (int i = 0; i < 3; i++)
                {
                    try { System.Windows.Clipboard.SetText(text); break; }
                    catch when (i < 2) { Thread.Sleep(80); }
                    catch { break; }
                }
            });
        }

        // ---------- Tema ----------

        public void ApplyTheme(string theme)
        {
            ResourceDictionary dict;
            if (theme == "Custom")
            {
                dict = ThemeService.BuildCustom(
                    SettingsService.Current.CustomBgColor,
                    SettingsService.Current.CustomAccentColor);
            }
            else
            {
                string file = theme switch
                {
                    "Light" => "Themes/Light.xaml",
                    "Oled" => "Themes/Oled.xaml",
                    _ => "Themes/Dark.xaml"
                };
                dict = new ResourceDictionary { Source = new Uri(file, UriKind.Relative) };
            }
            Resources.MergedDictionaries[0] = dict;
        }

        // ---------- Sistem tepsisi ----------

        public void SetTrayVisible(bool visible)
        {
            if (visible && _tray == null) CreateTrayIcon();
            else if (!visible && _tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
                _tray = null;
            }
        }

        private void CreateTrayIcon()
        {
            _tray = new WF.NotifyIcon
            {
                Icon = LoadAppIcon(),
                Text = "Wib'SS",
                Visible = true
            };
            RebuildTrayMenu();

            _tray.MouseClick += (_, e) =>
            {
                if (e.Button == WF.MouseButtons.Left)
                    StartCapture(CaptureMode.Region);
            };

            // Windows 11 yeni tepsi simgelerini gizli taşma alanına atar;
            // kayıt defterindeki IsPromoted ile saatin yanına sabitlemeyi dene.
            // (Simge sisteme kaydolsun diye kısa bir gecikmeyle.)
            var promote = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(3)
            };
            promote.Tick += (_, _) =>
            {
                promote.Stop();
                TryPromoteTrayIcon();
            };
            promote.Start();
        }

        private static SD.Icon LoadAppIcon()
        {
            // En güvenilir kaynak: exe'nin içine gömülü simge
            try
            {
                var fromExe = SD.Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? "");
                if (fromExe != null) return fromExe;
            }
            catch { }
            try
            {
                return new SD.Icon(Path.Combine(AppContext.BaseDirectory, "Assets", "icon.ico"));
            }
            catch { }
            return SD.SystemIcons.Application;
        }

        private static void TryPromoteTrayIcon()
        {
            try
            {
                using var root = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"Control Panel\NotifyIconSettings");
                if (root == null) return;

                foreach (var name in root.GetSubKeyNames())
                {
                    using var key = root.OpenSubKey(name, writable: true);
                    if (key?.GetValue("ExecutablePath") is string exe &&
                        exe.EndsWith("WibSS.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        key.SetValue("IsPromoted", 1, Microsoft.Win32.RegistryValueKind.DWord);
                    }
                }
            }
            catch { /* en kötü ihtimalle simge taşma alanında kalır */ }
        }

        /// <summary>Dil değiştiğinde tepsi menüsü metinlerini tazeler.</summary>
        public void RebuildTrayMenu()
        {
            if (_tray == null) return;
            var menu = new WF.ContextMenuStrip();
            menu.Items.Add(L("tray_region"), null, (_, _) => StartCapture(CaptureMode.Region));
            menu.Items.Add(L("tray_primary"), null, (_, _) => StartCapture(CaptureMode.PrimaryMonitor));
            menu.Items.Add(L("tray_all"), null, (_, _) => StartCapture(CaptureMode.AllMonitors));
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add(L("tray_settings"), null, (_, _) => ShowSettings());
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add(L("tray_exit"), null, (_, _) => Shutdown());
            _tray.ContextMenuStrip?.Dispose();
            _tray.ContextMenuStrip = menu;
        }

        public void Notify(string title, string message, NotifyKind kind = NotifyKind.General)
        {
            // Bildirim modu filtresi: All | ShareOnly | OcrOnly | None
            var mode = SettingsService.Current.NotificationMode;
            if (mode == "None") return;
            if (mode == "ShareOnly" && kind != NotifyKind.Share) return;
            if (mode == "OcrOnly" && kind != NotifyKind.Ocr) return;

            // Windows balon bildirimleri (oyun modu, odaklanma yardımı vb. yüzünden)
            // güvenilmez; kendi toast penceremizi kullanıyoruz.
            try
            {
                Dispatcher.BeginInvoke(() => ToastWindow.ShowToast(title, message));
            }
            catch { /* bildirim kritik değil */ }
        }

        // ---------- Ayarlar ----------

        public void ShowSettings()
        {
            if (_settingsWindow == null)
            {
                _settingsWindow = new SettingsWindow();
                _settingsWindow.Closed += (_, _) =>
                {
                    _settingsWindow = null;
                    TrimSoon();
                };
            }
            _settingsWindow.Show();
            if (_settingsWindow.WindowState == WindowState.Minimized)
                _settingsWindow.WindowState = WindowState.Normal;
            _settingsWindow.Activate();
        }

        public void ReRegisterHotkeys()
        {
            _hotkeys?.Register();
            if (_hotkeys != null && !_hotkeys.RegionRegistered)
                WarnHotkeyConflict();
        }

        private void RetryHotkeyRegistration()
        {
            int attempts = 0;
            var timer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(3)
            };
            timer.Tick += (_, _) =>
            {
                attempts++;
                _hotkeys!.Register();
                if (_hotkeys.RegionRegistered)
                {
                    timer.Stop();
                }
                else if (attempts >= 5)
                {
                    timer.Stop();
                    WarnHotkeyConflict();
                }
            };
            timer.Start();
        }

        private void WarnHotkeyConflict()
        {
            if (_hotkeyWarningShown) return;
            _hotkeyWarningShown = true;
            System.Windows.MessageBox.Show(
                L("warn_hotkey_msg"), L("warn_hotkey_title"),
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
            }
            _hotkeys?.Dispose();
            _mutex?.Dispose();
            _showSignal?.Dispose();
            base.OnExit(e);
        }
    }
}
