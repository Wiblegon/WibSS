using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using WibSS.Models;

namespace WibSS.Services
{
    /// <summary>
    /// Global kısayol tuşlarını dinler. İki katmanlıdır:
    ///
    /// 1) RegisterHotKey — normal yol, her tuş kombinasyonu için çalışır.
    /// 2) Düşük seviyeli klavye kancası (WH_KEYBOARD_LL) — yalnızca kısayolda PrtSc
    ///    varken kurulur. Windows kabuğu PrtSc'yi kendi Ekran Alıntısı aracına
    ///    yönlendirip tuşu yutabildiği için, kanca tuşu kabuktan ÖNCE yakalayıp
    ///    Wib'SS'e teslim eder. (ShareX gibi araçların kullandığı yöntem.)
    ///
    /// Kanca eşleşen tuşu yuttuğunda sistem WM_HOTKEY üretmez; bu sayede aynı
    /// kısayol iki kez tetiklenmez.
    /// </summary>
    public sealed class HotkeyManager : IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const int ID_REGION = 1;
        private const int ID_PRIMARY = 2;
        private const int ID_ALL = 3;
        private const int VK_SNAPSHOT = 0x2C;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        // --- Düşük seviyeli kanca ---
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_KEYUP = 0x0101;
        private const int WM_SYSKEYUP = 0x0105;

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn,
            IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll")]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetModuleHandle(string? lpModuleName);

        private HwndSource? _source;
        private IntPtr _hook = IntPtr.Zero;
        private LowLevelKeyboardProc? _hookProc; // GC'ye karşı referans tutulmalı
        private bool _swallowSnapshotUp;
        private Dispatcher? _dispatcher;

        public event Action? RegionRequested;
        public event Action? PrimaryRequested;
        public event Action? AllRequested;

        /// <summary>Bölge yakalama kısayolu etkin mi (kanca veya kayıt yoluyla)?</summary>
        public bool RegionRegistered { get; private set; }

        public void Initialize()
        {
            _dispatcher = Dispatcher.CurrentDispatcher;
            var p = new HwndSourceParameters("WibSS.Hotkeys")
            {
                Width = 0,
                Height = 0,
                PositionX = 0,
                PositionY = 0,
                WindowStyle = unchecked((int)0x80000000) // WS_POPUP, görünmez
            };
            _source = new HwndSource(p);
            _source.AddHook(WndProc);
            Register();
        }

        public void Register()
        {
            if (_source == null) return;
            var hwnd = _source.Handle;

            UnregisterHotKey(hwnd, ID_REGION);
            UnregisterHotKey(hwnd, ID_PRIMARY);
            UnregisterHotKey(hwnd, ID_ALL);

            var s = SettingsService.Current;
            bool regionOk = RegisterHotKey(hwnd, ID_REGION,
                (uint)s.CaptureRegionHotkey.Modifiers, (uint)s.CaptureRegionHotkey.Key);
            RegisterHotKey(hwnd, ID_PRIMARY,
                (uint)s.CapturePrimaryHotkey.Modifiers, (uint)s.CapturePrimaryHotkey.Key);
            RegisterHotKey(hwnd, ID_ALL,
                (uint)s.CaptureAllHotkey.Modifiers, (uint)s.CaptureAllHotkey.Key);

            UpdateLowLevelHook();

            bool hookActive = _hook != IntPtr.Zero;
            RegionRegistered = regionOk ||
                (hookActive && s.CaptureRegionHotkey.Key == VK_SNAPSHOT);
        }

        private void UpdateLowLevelHook()
        {
            var s = SettingsService.Current;
            bool needed = s.CaptureRegionHotkey.Key == VK_SNAPSHOT ||
                          s.CapturePrimaryHotkey.Key == VK_SNAPSHOT ||
                          s.CaptureAllHotkey.Key == VK_SNAPSHOT;

            if (needed && _hook == IntPtr.Zero)
            {
                _hookProc = HookCallback;
                _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _hookProc,
                    GetModuleHandle(null), 0);
            }
            else if (!needed && _hook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hook);
                _hook = IntPtr.Zero;
                _hookProc = null;
            }
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                int vk = Marshal.ReadInt32(lParam); // KBDLLHOOKSTRUCT.vkCode

                if (vk == VK_SNAPSHOT)
                {
                    if (msg is WM_KEYDOWN or WM_SYSKEYDOWN)
                    {
                        int mods = CurrentModifiers();
                        var s = SettingsService.Current;

                        Action? action = null;
                        if (s.CaptureRegionHotkey.Key == VK_SNAPSHOT &&
                            s.CaptureRegionHotkey.Modifiers == mods)
                            action = () => RegionRequested?.Invoke();
                        else if (s.CapturePrimaryHotkey.Key == VK_SNAPSHOT &&
                                 s.CapturePrimaryHotkey.Modifiers == mods)
                            action = () => PrimaryRequested?.Invoke();
                        else if (s.CaptureAllHotkey.Key == VK_SNAPSHOT &&
                                 s.CaptureAllHotkey.Modifiers == mods)
                            action = () => AllRequested?.Invoke();

                        if (action != null)
                        {
                            _swallowSnapshotUp = true;
                            _dispatcher?.BeginInvoke(action);
                            return (IntPtr)1; // tuşu yut: kabuğa/diğerlerine gitmesin
                        }
                    }
                    else if (msg is WM_KEYUP or WM_SYSKEYUP && _swallowSnapshotUp)
                    {
                        // Basışı yuttuysak bırakışı da yut (kabuk bırakışta tetiklenebilir)
                        _swallowSnapshotUp = false;
                        return (IntPtr)1;
                    }
                }
            }
            return CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        private static int CurrentModifiers()
        {
            int mods = 0;
            if ((GetAsyncKeyState(0x12) & 0x8000) != 0) mods |= 1; // Alt
            if ((GetAsyncKeyState(0x11) & 0x8000) != 0) mods |= 2; // Ctrl
            if ((GetAsyncKeyState(0x10) & 0x8000) != 0) mods |= 4; // Shift
            if (((GetAsyncKeyState(0x5B) | GetAsyncKeyState(0x5C)) & 0x8000) != 0) mods |= 8; // Win
            return mods;
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY)
            {
                switch (wParam.ToInt32())
                {
                    case ID_REGION:
                        RegionRequested?.Invoke();
                        handled = true;
                        break;
                    case ID_PRIMARY:
                        PrimaryRequested?.Invoke();
                        handled = true;
                        break;
                    case ID_ALL:
                        AllRequested?.Invoke();
                        handled = true;
                        break;
                }
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            if (_hook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hook);
                _hook = IntPtr.Zero;
                _hookProc = null;
            }
            if (_source != null)
            {
                UnregisterHotKey(_source.Handle, ID_REGION);
                UnregisterHotKey(_source.Handle, ID_PRIMARY);
                UnregisterHotKey(_source.Handle, ID_ALL);
                _source.RemoveHook(WndProc);
                _source.Dispose();
                _source = null;
            }
        }
    }
}
