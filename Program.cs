using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Windows.Forms;

namespace ImeReconvert
{
    // ============================================================
    //  ImeReconvert —— 英文状态下误打的拼音，一键回灌给输入法转中文
    //
    //  不依赖读取输入法中英状态（微信输入法/TSF 读不到），改为：
    //    · 记录最近连续输入的字母
    //    · 触发键（默认 Ctrl+Alt+R，可自定义）按下时，删掉这些字母，
    //      按你设置的“中/英切换键”切到中文，再把字母重新敲一遍让输入法组词。
    // ============================================================

    internal static class Native
    {
        public const int WH_KEYBOARD_LL = 13;
        public const int WH_MOUSE_LL = 14;

        public const int WM_KEYDOWN = 0x0100;
        public const int WM_SYSKEYDOWN = 0x0104;

        public const int WM_LBUTTONDOWN = 0x0201;
        public const int WM_RBUTTONDOWN = 0x0204;
        public const int WM_MBUTTONDOWN = 0x0207;

        public const uint LLKHF_INJECTED = 0x10;

        public const uint INPUT_KEYBOARD = 1;
        public const uint KEYEVENTF_KEYUP = 0x0002;
        public const uint MAPVK_VK_TO_VSC = 0;

        public const ushort VK_BACK = 0x08;
        public const ushort VK_SPACE = 0x20;
        public const ushort VK_CAPITAL = 0x14;
        public const ushort VK_SHIFT = 0x10;
        public const ushort VK_CONTROL = 0x11;
        public const ushort VK_MENU = 0x12;
        public const ushort VK_LEFT = 0x25;
        public const ushort VK_RIGHT = 0x27;
        public const ushort VK_END = 0x23;
        public const ushort VK_C = 0x43;
        public const ushort VK_ESCAPE = 0x1B;
        public const ushort VK_LWIN = 0x5B;
        public const ushort VK_RWIN = 0x5C;

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int x, y; }

        [StructLayout(LayoutKind.Sequential)]
        public struct MSLLHOOKSTRUCT { public POINT pt; public uint mouseData, flags, time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        public struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Explicit)]
        public struct InputUnion { [FieldOffset(0)] public KEYBDINPUT ki; [FieldOffset(0)] public MOUSEINPUT mi; }

        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT { public uint type; public InputUnion U; }

        public delegate IntPtr LowLevelProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)] public static extern IntPtr GetModuleHandle(string lpModuleName);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")] public static extern short GetKeyState(int nVirtKey);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        [DllImport("user32.dll", SetLastError = true)] public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
        [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint uCode, uint uMapType);
        [DllImport("imm32.dll")] public static extern IntPtr ImmGetContext(IntPtr hWnd);
        [DllImport("imm32.dll")] public static extern bool ImmReleaseContext(IntPtr hWnd, IntPtr hIMC);
        [DllImport("imm32.dll")] public static extern bool ImmGetConversionStatus(IntPtr hIMC, out uint lpfdwConversion, out uint lpfdwSentence);
        [DllImport("imm32.dll")] public static extern bool ImmSetConversionStatus(IntPtr hIMC, uint fdwConversion, uint fdwSentence);
        [DllImport("imm32.dll")] public static extern bool ImmSetOpenStatus(IntPtr hIMC, bool fOpen);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pdwProcessId);
        [DllImport("user32.dll")] public static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgui);
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] public static extern IntPtr GetKeyboardLayout(uint idThread);
        [DllImport("imm32.dll")] public static extern IntPtr ImmGetDefaultIMEWnd(IntPtr hWnd);
        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        public struct GUITHREADINFO
        {
            public int cbSize;
            public int flags;
            public IntPtr hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize, hwndCaret;
            public RECT rcCaret;
        }

        public const uint WM_COPY = 0x0301;

        public static IntPtr FocusHwnd()
        {
            IntPtr fg = GetForegroundWindow();
            uint tid = GetWindowThreadProcessId(fg, out _);
            var g = new GUITHREADINFO { cbSize = Marshal.SizeOf(typeof(GUITHREADINFO)) };
            if (GetGUIThreadInfo(tid, ref g) && g.hwndFocus != IntPtr.Zero) return g.hwndFocus;
            return fg;
        }

        public const uint IME_CMODE_NATIVE = 0x0001;
        public const uint WM_IME_CONTROL = 0x0283;
        public const uint IMC_GETCONVERSIONMODE = 0x0001;
        public const uint IMC_SETCONVERSIONMODE = 0x0002;
        public const uint IMC_GETOPENSTATUS = 0x0005;
        public const uint IMC_SETOPENSTATUS = 0x0006;
        public const uint SMTO_ABORTIFHUNG = 0x0002;

        public static bool EvalChineseImeState(ushort langId, long openStatus, uint convMode)
        {
            if ((langId & 0xFF) == 0x09) return false;
            return (openStatus > 0) && ((convMode & IME_CMODE_NATIVE) != 0);
        }

        public static bool IsCapsLockOn() => (GetKeyState(VK_CAPITAL) & 0x0001) != 0;

        public static bool ShouldIgnoreForChineseIme(bool isCapsLockOn, bool isChineseImeMode) => !isCapsLockOn && isChineseImeMode;

        private static bool TryQueryImeWnd(IntPtr hwnd, out IntPtr imeWnd, out long open, out uint conv)
        {
            imeWnd = IntPtr.Zero;
            open = -1;
            conv = 0;
            if (hwnd == IntPtr.Zero) return false;
            imeWnd = ImmGetDefaultIMEWnd(hwnd);
            if (imeWnd == IntPtr.Zero) return false;
            bool okOpen = SendMessageTimeout(imeWnd, WM_IME_CONTROL, (IntPtr)IMC_GETOPENSTATUS, IntPtr.Zero, SMTO_ABORTIFHUNG, 30, out IntPtr rOpen) != IntPtr.Zero;
            bool okConv = SendMessageTimeout(imeWnd, WM_IME_CONTROL, (IntPtr)IMC_GETCONVERSIONMODE, IntPtr.Zero, SMTO_ABORTIFHUNG, 30, out IntPtr rConv) != IntPtr.Zero;
            if (okOpen) open = rOpen.ToInt64();
            if (okConv) conv = unchecked((uint)rConv.ToInt64());
            return okOpen || okConv;
        }

        public static bool TryGetImeStatus(out IntPtr imeWnd, out IntPtr hkl, out ushort langId, out long open, out uint conv)
        {
            imeWnd = IntPtr.Zero;
            hkl = IntPtr.Zero;
            langId = 0;
            open = -1;
            conv = 0;

            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero) return false;

            uint tid = GetWindowThreadProcessId(fg, out _);
            hkl = GetKeyboardLayout(tid);
            langId = unchecked((ushort)(hkl.ToInt64() & 0xFFFF));
            if ((langId & 0xFF) == 0x09) return false;

            IntPtr focus = FocusHwnd();
            bool ok = TryQueryImeWnd(focus, out imeWnd, out open, out conv);
            if (focus != fg && (!ok || (open <= 0 && conv == 0)))
            {
                if (TryQueryImeWnd(fg, out IntPtr imeFg, out long openFg, out uint convFg) &&
                    imeFg != imeWnd && (!ok || openFg > 0 || convFg != 0))
                {
                    imeWnd = imeFg;
                    open = openFg;
                    conv = convFg;
                    ok = true;
                }
            }
            return ok && imeWnd != IntPtr.Zero;
        }

        public static void ForceChineseViaImeWnd()
        {
            if (!TryGetImeStatus(out IntPtr imeWnd, out _, out _, out _, out uint conv)) return;
            SendMessageTimeout(imeWnd, WM_IME_CONTROL, (IntPtr)IMC_SETOPENSTATUS, (IntPtr)1, SMTO_ABORTIFHUNG, 50, out _);
            SendMessageTimeout(imeWnd, WM_IME_CONTROL, (IntPtr)IMC_SETCONVERSIONMODE, (IntPtr)(conv | IME_CMODE_NATIVE), SMTO_ABORTIFHUNG, 50, out _);
        }

        public static bool IsChineseImeMode(out string diag)
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero) { diag = "fg=0"; return false; }

            if (!TryGetImeStatus(out IntPtr imeWnd, out IntPtr hkl, out ushort langId, out long open, out uint conv))
            {
                diag = (langId & 0xFF) == 0x09
                    ? $"hkl=0x{hkl.ToInt64():X} (en-layout)"
                    : $"hkl=0x{hkl.ToInt64():X} ime=0";
                return false;
            }

            bool chinese = EvalChineseImeState(langId, open, conv);
            diag = $"hkl=0x{hkl.ToInt64():X} ime=0x{imeWnd.ToInt64():X} open={open} conv=0x{conv:X}";
            return chinese;
        }

        private static int _inputSize = -1;
        private static int InputSize { get { if (_inputSize < 0) _inputSize = Marshal.SizeOf(typeof(INPUT)); return _inputSize; } }

        public static void SendKey(ushort vk, bool up)
        {
            INPUT[] a = new INPUT[1];
            a[0].type = INPUT_KEYBOARD;
            a[0].U.ki.wVk = vk;
            a[0].U.ki.wScan = (ushort)MapVirtualKey(vk, MAPVK_VK_TO_VSC);
            a[0].U.ki.dwFlags = up ? KEYEVENTF_KEYUP : 0;
            SendInput(1, a, InputSize);
        }
        public static void Tap(ushort vk, int holdMs = 8) { SendKey(vk, false); Thread.Sleep(holdMs); SendKey(vk, true); }
        public static bool Down(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

        public struct KeyEv { public ushort vk; public bool up; public KeyEv(ushort v, bool u) { vk = v; up = u; } }

        // 一次性把整串按键事件连同发出去，事件之间几乎零间隔（用于"无闪烁"替换）
        public static void SendEvents(List<KeyEv> evs)
        {
            if (evs == null || evs.Count == 0) return;
            INPUT[] arr = new INPUT[evs.Count];
            for (int i = 0; i < evs.Count; i++)
            {
                arr[i].type = INPUT_KEYBOARD;
                arr[i].U.ki.wVk = evs[i].vk;
                arr[i].U.ki.wScan = (ushort)MapVirtualKey(evs[i].vk, MAPVK_VK_TO_VSC);
                arr[i].U.ki.dwFlags = evs[i].up ? KEYEVENTF_KEYUP : 0;
                arr[i].U.ki.time = 0;
                arr[i].U.ki.dwExtraInfo = IntPtr.Zero;
            }
            SendInput((uint)arr.Length, arr, InputSize);
        }
    }

    internal sealed class AppSettings
    {
        public string Trigger { get; set; } = "Ctrl+Alt+R";
        public string ImeToggle { get; set; } = "Auto";  // Auto=启动时自动探测；也可为 Shift/Ctrl/... 
        public bool AutoCommit { get; set; } = false;
        public bool Beep { get; set; } = true;
        public bool Enabled { get; set; } = true;

        public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ImeReconvert");
        public static string FilePath => Path.Combine(Dir, "settings.json");
        public static string LogPath => Path.Combine(Dir, "log.txt");

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath));
                    if (s != null) return s;
                }
            }
            catch { }
            return new AppSettings();
        }
        public void Save()
        {
            try { Directory.CreateDirectory(Dir); File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true })); }
            catch { }
        }
    }

    internal static class Hotkey
    {
        public sealed class Parsed { public ushort Vk; public bool Ctrl, Alt, Shift; }

        private static readonly (string Name, Keys Key)[] NamedKeys =
        {
            ("`", Keys.Oemtilde), ("-", Keys.OemMinus), ("=", Keys.Oemplus),
            ("[", Keys.OemOpenBrackets), ("]", Keys.OemCloseBrackets), ("\\", Keys.OemPipe),
            (";", Keys.OemSemicolon), ("'", Keys.OemQuotes), (",", Keys.Oemcomma),
            (".", Keys.OemPeriod), ("/", Keys.OemQuestion), ("Space", Keys.Space),
            ("Enter", Keys.Enter), ("Tab", Keys.Tab), ("Esc", Keys.Escape), ("Backspace", Keys.Back)
        };

        public static bool TryParse(string text, out Parsed p)
        {
            p = new Parsed();
            if (string.IsNullOrWhiteSpace(text)) return false;
            string[] parts = text.Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return false;
            string main = parts[parts.Length - 1].Trim();
            for (int i = 0; i < parts.Length - 1; i++)
            {
                string m = parts[i].Trim().ToLowerInvariant();
                if (m == "ctrl" || m == "control") p.Ctrl = true;
                else if (m == "alt" || m == "menu") p.Alt = true;
                else if (m == "shift") p.Shift = true;
                else return false;
            }
            return TryResolveKey(main, out p.Vk);
        }

        public static bool TryResolveKey(string name, out ushort vk)
        {
            vk = 0;
            if (string.IsNullOrEmpty(name)) return false;
            name = name.Trim();
            if (name.Length > 1 && name.IndexOf(',') >= 0) return false;
            if (name.Length == 1)
            {
                char c = char.ToUpperInvariant(name[0]);
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) { vk = c; return true; }
            }
            if ((name[0] == 'F' || name[0] == 'f') && int.TryParse(name.Substring(1), out int fn) && fn >= 1 && fn <= 24)
            { vk = (ushort)(0x70 + (fn - 1)); return true; }
            foreach (var nk in NamedKeys)
                if (string.Equals(nk.Name, name, StringComparison.OrdinalIgnoreCase)) { vk = (ushort)nk.Key; return true; }
            if (!int.TryParse(name, out _) && Enum.TryParse<Keys>(name, true, out Keys k) && (int)k > 0 && (int)k <= 0xFFFF && !IsModifierKey(k)) { vk = (ushort)k; return true; }
            return false;
        }

        internal static bool IsModifierKey(Keys k)
        {
            switch (k)
            {
                case Keys.ShiftKey: case Keys.ControlKey: case Keys.Menu:
                case Keys.LShiftKey: case Keys.RShiftKey: case Keys.LControlKey: case Keys.RControlKey: case Keys.LMenu: case Keys.RMenu:
                case Keys.LWin: case Keys.RWin: case Keys.Shift: case Keys.Control: case Keys.Alt:
                    return true;
                default: return false;
            }
        }

        public static string Build(Keys mods, Keys key)
        {
            var parts = new List<string>();
            if ((mods & Keys.Control) != 0) parts.Add("Ctrl");
            if ((mods & Keys.Alt) != 0) parts.Add("Alt");
            if ((mods & Keys.Shift) != 0) parts.Add("Shift");
            parts.Add(KeyName(key));
            return string.Join("+", parts);
        }

        public static string KeyName(Keys k)
        {
            int code = (int)k;
            if ((code >= 0x41 && code <= 0x5A) || (code >= 0x30 && code <= 0x39)) return ((char)code).ToString();
            if (code >= 0x70 && code <= 0x87) return "F" + (code - 0x70 + 1);
            foreach (var nk in NamedKeys)
                if (nk.Key == k) return nk.Name;
            return k.ToString();
        }
    }

    internal sealed class TrayContext : ApplicationContext
    {
        private const int IDLE_MS = 3000;

        private readonly AppSettings _settings;
        private readonly StringBuilder _buf = new StringBuilder();
        private int _lastTick;
        private bool _enabled;
        private volatile bool _busy;

        private ushort _trigVk;
        private bool _trigCtrl, _trigAlt, _trigShift;

        private IntPtr _kbHook = IntPtr.Zero;
        private IntPtr _mouseHook = IntPtr.Zero;
        private readonly Native.LowLevelProc _kbProc;
        private readonly Native.LowLevelProc _mouseProc;

        private NotifyIcon _tray;
        private SettingsForm _openSettingsForm;
        private Win11MenuForm _openMenu;
        private static readonly object LogLock = new object();

        public TrayContext()
        {
            _settings = AppSettings.Load();
            _enabled = _settings.Enabled;
            if (!ApplyTrigger(_settings.Trigger)) ApplyTrigger("Ctrl+Alt+R");

            _kbProc = KbHook;
            _mouseProc = MouseHook;
            _kbHook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, _kbProc, Native.GetModuleHandle(null), 0);
            _mouseHook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, _mouseProc, Native.GetModuleHandle(null), 0);

            BuildTray();
            Log("started. trigger=" + _settings.Trigger + " toggle=" + _settings.ImeToggle);

            if (string.IsNullOrWhiteSpace(_settings.ImeToggle) ||
                _settings.ImeToggle.Equals("Auto", StringComparison.OrdinalIgnoreCase))
            {
                var t = new System.Windows.Forms.Timer { Interval = 600 };
                t.Tick += (s, e) => { t.Stop(); t.Dispose(); DetectAndSaveToggle(); };
                t.Start();
            }
        }

        private void DetectAndSaveToggle()
        {
            string k = ToggleDetector.Detect();
            if (!string.IsNullOrEmpty(k))
            {
                _settings.ImeToggle = k;
                _settings.Save();
                Log("auto-detect toggle=" + k);
                if (_tray != null) _tray.ShowBalloonTip(2500, "已自动识别切换键", "输入法中/英切换键：" + k, ToolTipIcon.Info);
            }
            else
            {
                Log("auto-detect toggle failed");
                _settings.ImeToggle = "Shift"; // 兜底为最常见的 Shift，避免每次启动重复探测
                _settings.Save();
                if (_tray != null) _tray.ShowBalloonTip(2500, "未能自动识别切换键", "已暂用 Shift；可在设置里手动选择", ToolTipIcon.Warning);
            }
        }

        private bool ApplyTrigger(string text)
        {
            if (!Hotkey.TryParse(text, out var p)) return false;
            _trigVk = p.Vk; _trigCtrl = p.Ctrl; _trigAlt = p.Alt; _trigShift = p.Shift;
            _settings.Trigger = text;
            return true;
        }

        // ---------------- 托盘 ----------------
        private static Icon LoadAppIcon()
        {
            try
            {
                var asm = System.Reflection.Assembly.GetExecutingAssembly();
                using (var s = asm.GetManifestResourceStream("ImeReconvert.app.ico"))
                    if (s != null) return new Icon(s);
            }
            catch { }
            return SystemIcons.Application;
        }

        private void BuildTray()
        {
            _tray = new NotifyIcon { Icon = LoadAppIcon(), Visible = true, Text = "ImeReconvert - 英文误打拼音一键转中文" };
            _tray.MouseUp += (s, e) => { if (e.Button == MouseButtons.Right) ShowTrayMenu(); };
            _tray.DoubleClick += (s, e) => OpenSettings();
            _tray.ShowBalloonTip(4000, "ImeReconvert 已启动",
                "英文态误打拼音后按 " + _settings.Trigger + "（切换键=" + _settings.ImeToggle + "）。双击托盘打开设置。", ToolTipIcon.Info);
        }

        private void ShowTrayMenu()
        {
            if (_openMenu != null && !_openMenu.IsDisposed) _openMenu.Close();
            var items = new List<Win11MenuItem>();
            items.Add(new Win11MenuItem { Text = "设置…", Hint = _settings.Trigger, Icon = IconKind.Settings, Act = OpenSettings });
            items.Add(new Win11MenuItem
            {
                Text = "启用",
                Checked = _enabled,
                IsToggle = true,
                Act = () =>
                {
                    _enabled = !_enabled;
                    if (!_enabled) _buf.Clear();
                    _settings.Enabled = _enabled;
                    _settings.Save();
                    _tray.Text = _enabled ? "ImeReconvert - 英文误打拼音一键转中文" : "ImeReconvert - 已暂停";
                }
            });
            items.Add(Win11MenuItem.Sep());
            items.Add(new Win11MenuItem { Text = "自动检测切换键", Hint = "Shift/Ctrl…", Icon = IconKind.Settings, Act = DetectAndSaveToggle });
            items.Add(new Win11MenuItem { Text = "使用说明", Icon = IconKind.Info, Act = ShowHelp });
            items.Add(new Win11MenuItem { Text = "打开日志", Hint = "log.txt", Icon = IconKind.Log, Act = () => OpenFile(AppSettings.LogPath) });
            items.Add(new Win11MenuItem { Text = "打开配置文件", Hint = "settings.json", Icon = IconKind.Config, Act = () => { _settings.Save(); OpenFile(AppSettings.FilePath); } });
            items.Add(Win11MenuItem.Sep());
            items.Add(new Win11MenuItem { Text = "退出", Icon = IconKind.Exit, Act = ExitApp });
            var menu = new Win11MenuForm(items);
            _openMenu = menu;
            menu.FormClosed += (s, e) => { if (_openMenu == menu) _openMenu = null; };
            menu.ShowAt(Cursor.Position);
        }

        private void OpenSettings()
        {
            if (_openSettingsForm != null && !_openSettingsForm.IsDisposed)
            {
                _openSettingsForm.Activate();
                return;
            }

            bool curAutoStart = StartupManager.IsEnabled();
            using (var f = new SettingsForm(_settings.Trigger, _settings.ImeToggle, _settings.AutoCommit, _settings.Beep, curAutoStart))
            {
                _openSettingsForm = f;
                try
                {
                    if (f.ShowDialog() != DialogResult.OK) return;
                    if (!ApplyTrigger(f.Trigger))
                    {
                        MessageBox.Show("触发快捷键无法识别，未保存。", "ImeReconvert", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    _settings.ImeToggle = f.ImeToggle;
                    _settings.AutoCommit = f.AutoCommit;
                    _settings.Beep = f.Beep;
                    _settings.Save();

                    if (f.AutoStart != curAutoStart && !StartupManager.SetEnabled(f.AutoStart, out string err))
                    {
                        MessageBox.Show("开机自启设置失败：" + (err ?? "未知错误"), "ImeReconvert", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }

                    _tray.ShowBalloonTip(2500, "已保存",
                        "触发=" + _settings.Trigger + "  切换键=" + _settings.ImeToggle, ToolTipIcon.Info);
                }
                finally
                {
                    _openSettingsForm = null;
                }
            }
        }

        private void ShowHelp()
        {
            MessageBox.Show(
                "用法：\n" +
                "1. 输入法在英文状态时正常打字（例如 nihao），屏幕上会是 nihao。\n" +
                "2. 发现打错，按触发快捷键（默认 Ctrl+Alt+R）。\n" +
                "3. 工具：删掉 nihao → 按你设置的“中/英切换键”切到中文 → 重新敲 nihao 出候选。\n" +
                "4. 空格/数字选词得到“你好”。\n\n" +
                "关键设置（右键托盘→设置）：\n" +
                "· 触发快捷键：任意组合（避开 Ctrl+C 等常用键）。\n" +
                "· 中/英切换键：必须和你输入法实际用的切换键一致。\n" +
                "    微信输入法多半是 Shift（可用 Shift）；微软拼音也是 Shift。\n\n" +
                "若按了没反应：右键托盘→打开日志，看是否记录到 convert。\n" +
                "管理员权限窗口需以管理员身份运行本工具。",
                "ImeReconvert 使用说明", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void OpenFile(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                var psi = new System.Diagnostics.ProcessStartInfo("notepad.exe") { UseShellExecute = false };
                psi.ArgumentList.Add(path);
                System.Diagnostics.Process.Start(psi);
            }
            catch { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_kbHook != IntPtr.Zero) { Native.UnhookWindowsHookEx(_kbHook); _kbHook = IntPtr.Zero; }
                if (_mouseHook != IntPtr.Zero) { Native.UnhookWindowsHookEx(_mouseHook); _mouseHook = IntPtr.Zero; }
                if (_tray != null) { _tray.Visible = false; _tray.Dispose(); _tray = null; }
            }
            base.Dispose(disposing);
        }

        private void ExitApp()
        {
            Dispose();
            ExitThread();
        }

        // ---------------- 钩子 ----------------
        private IntPtr KbHook(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                var info = Marshal.PtrToStructure<Native.KBDLLHOOKSTRUCT>(lParam);
                bool injected = (info.flags & Native.LLKHF_INJECTED) != 0;
                if (!injected && _enabled && !_busy && (msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN))
                {
                    ushort vk = (ushort)info.vkCode;
                    if (IsTrigger(vk))
                    {
                        if (ShouldConvert(out string payload))
                        {
                            bool capsOn = Native.IsCapsLockOn();
                            bool chineseIme = Native.IsChineseImeMode(out string imeDiag);
                            if (Native.ShouldIgnoreForChineseIme(capsOn, chineseIme))
                            {
                                Log("trigger ignored (Chinese IME active): buf='" + payload + "' " + imeDiag);
                                return Native.CallNextHookEx(_kbHook, nCode, wParam, lParam);
                            }
                            _buf.Clear();
                            _busy = true;
                            var th = new Thread(() => { try { DoConvert(payload, imeDiag, capsOn); } catch (Exception ex) { Log("convert error: " + ex.Message); } finally { _busy = false; } });
                            th.SetApartmentState(ApartmentState.STA);
                            th.IsBackground = true;
                            th.Start();
                            return (IntPtr)1;
                        }
                        Log("trigger pressed but conditions not met. buf='" + _buf + "'");
                    }
                    else if (IsLetter(vk))
                    {
                        bool modHeld = Native.Down(Native.VK_CONTROL) || Native.Down(Native.VK_MENU) || Native.Down(Native.VK_LWIN) || Native.Down(Native.VK_RWIN);
                        ApplyTrackedChar(_buf, char.ToLowerInvariant((char)vk), modHeld, false, ref _lastTick, Environment.TickCount, IDLE_MS);
                    }
                    else if (vk == Native.VK_SPACE)
                    {
                        bool modHeld = Native.Down(Native.VK_CONTROL) || Native.Down(Native.VK_MENU) || Native.Down(Native.VK_SHIFT) || Native.Down(Native.VK_LWIN) || Native.Down(Native.VK_RWIN);
                        ApplyTrackedChar(_buf, ' ', modHeld, true, ref _lastTick, Environment.TickCount, IDLE_MS);
                    }
                    else if (vk == Native.VK_BACK)
                    {
                        bool modHeld = Native.Down(Native.VK_CONTROL) || Native.Down(Native.VK_MENU) || Native.Down(Native.VK_LWIN) || Native.Down(Native.VK_RWIN);
                        ApplyBackspace(_buf, modHeld, ref _lastTick, Environment.TickCount, IDLE_MS);
                    }
                    else if (IsBoundary(vk)) _buf.Clear();
                }
            }
            return Native.CallNextHookEx(_kbHook, nCode, wParam, lParam);
        }

        private IntPtr MouseHook(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                if (msg == Native.WM_LBUTTONDOWN || msg == Native.WM_RBUTTONDOWN || msg == Native.WM_MBUTTONDOWN) _buf.Clear();
            }
            return Native.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private bool IsTrigger(ushort vk)
        {
            if (vk != _trigVk) return false;
            return Native.Down(Native.VK_CONTROL) == _trigCtrl
                && Native.Down(Native.VK_MENU) == _trigAlt
                && Native.Down(Native.VK_SHIFT) == _trigShift;
        }

        private static bool IsLetter(ushort vk) => vk >= 0x41 && vk <= 0x5A;

        internal static bool IsBoundary(ushort vk)
        {
            if (vk >= 0x30 && vk <= 0x39) return true; // 数字（选词）
            if (vk >= 0x60 && vk <= 0x69) return true; // 小键盘数字
            switch (vk)
            {
                case 0x09: case 0x0D: case 0x1B: case 0x2D:
                case 0x25: case 0x26: case 0x27: case 0x28:
                case 0x24: case 0x23: case 0x21: case 0x22: case 0x2E:
                case 0xBE: case 0xBC: case 0xBA: case 0xBF:
                case 0xBD: case 0xBB: case 0xDC: case 0xDE: case 0xDB: case 0xDD: case 0xC0:
                    return true;
                default: return false;
            }
        }

        internal static void ApplyTrackedChar(StringBuilder buf, char ch, bool hasBlockingMod, bool requireNonEmpty, ref int lastTick, int nowTick, int idleMs, int maxLen = 128)
        {
            if (hasBlockingMod) { buf.Clear(); return; }
            if (unchecked(nowTick - lastTick) > idleMs) buf.Clear();
            if (requireNonEmpty && buf.Length == 0) return;
            buf.Append(ch);
            lastTick = nowTick;
            if (buf.Length > maxLen) buf.Remove(0, buf.Length - maxLen);
        }

        internal static void ApplyBackspace(StringBuilder buf, bool hasCtrlOrAlt, ref int lastTick, int nowTick, int idleMs)
        {
            if (hasCtrlOrAlt) { buf.Clear(); return; }
            if (buf.Length == 0) return;
            if (unchecked(nowTick - lastTick) > idleMs) { buf.Clear(); return; }
            buf.Remove(buf.Length - 1, 1);
            lastTick = nowTick;
        }

        private bool ShouldConvert(out string payload)
        {
            payload = null;
            if (_buf.Length == 0) return false;
            if (unchecked(Environment.TickCount - _lastTick) > IDLE_MS) return false;
            string s = _buf.ToString();
            if (!IsPlausiblePinyin(s)) return false;
            payload = s;
            return true;
        }

        internal static bool IsPlausiblePinyin(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length > 128) return false;
            bool vowel = false;
            foreach (char c in s)
            {
                if (c == ' ') continue;
                if (c < 'a' || c > 'z') return false;
                if (c == 'a' || c == 'e' || c == 'i' || c == 'o' || c == 'u' || c == 'v') vowel = true;
            }
            return vowel;
        }

        // ---------------- 修饰键处理 ----------------
        private static readonly ushort[] ModKeys =
        {
            0x11,0xA2,0xA3, // Ctrl
            0x12,0xA4,0xA5, // Alt
            0x10,0xA0,0xA1  // Shift
        };

        private void EnsureModifiersReleased()
        {
            bool hadMods = false;
            foreach (var vk in ModKeys) { if (Native.Down(vk)) { hadMods = true; break; } }

            if (hadMods)
            {
                int waited = 0;
                while (waited < 1000)
                {
                    bool any = false;
                    foreach (var vk in ModKeys) if (Native.Down(vk)) { any = true; break; }
                    if (!any) break;
                    Thread.Sleep(15); waited += 15;
                }
                foreach (var vk in ModKeys)
                {
                    if (Native.Down(vk)) Native.SendKey(vk, true);
                }
            }

            if (_trigCtrl || _trigAlt || _trigShift)
                Native.SendKey(_trigVk, true);

            Thread.Sleep(hadMods ? 35 : 15);
        }

        // ---------------- 切换键 ----------------
        private void SendImeToggle()
        {
            string t = (_settings.ImeToggle ?? "Shift").Trim().ToLowerInvariant();
            switch (t)
            {
                case "shift": case "lshift": Native.Tap(0xA0, 20); break;
                case "rshift": Native.Tap(0xA1, 20); break;
                case "ctrl": case "lctrl": Native.Tap(0xA2, 20); break;
                case "alt": case "lalt": Native.Tap(0xA4, 20); break;
                case "capslock": Native.Tap(Native.VK_CAPITAL, 20); break;
                case "ctrl+space":
                    Native.SendKey(0xA2, false); Thread.Sleep(15); Native.Tap(Native.VK_SPACE, 15); Native.SendKey(0xA2, true); break;
                case "shift+space":
                    Native.SendKey(0xA0, false); Thread.Sleep(15); Native.Tap(Native.VK_SPACE, 15); Native.SendKey(0xA0, true); break;
                default: Native.Tap(0xA0, 20); break;
            }
        }

        private bool EnsureCapsLockOff()
        {
            if (!Native.IsCapsLockOn()) return false;
            Native.Tap(Native.VK_CAPITAL, 20);
            for (int waited = 0; waited < 120; waited += 15)
            {
                Thread.Sleep(15);
                if (!Native.IsCapsLockOn()) break;
            }
            Log("  CapsLock turned off (stillOn=" + Native.IsCapsLockOn() + ")");
            for (int waited = 0; waited < 45; waited += 15)
            {
                Thread.Sleep(15);
                if (Native.IsChineseImeMode(out _)) break;
            }
            return true;
        }

        private bool SwitchToChineseAndVerify(bool capsWasOn)
        {
            if (capsWasOn || Native.IsCapsLockOn())
                EnsureCapsLockOff();

            if (Native.IsChineseImeMode(out string alreadyDiag))
            {
                Log("  already in Chinese mode (" + alreadyDiag + "), skip toggle");
                Thread.Sleep(20);
                return true;
            }

            bool hasIme = Native.TryGetImeStatus(out _, out _, out _, out _, out _);
            SendImeToggle();

            if (!hasIme)
            {
                Thread.Sleep(70);
                return true;
            }

            string diag = "";
            for (int waited = 0; waited < 180; waited += 15)
            {
                Thread.Sleep(15);
                if (Native.IsChineseImeMode(out diag))
                {
                    Log("  switched to Chinese (" + diag + ")");
                    Thread.Sleep(20);
                    return true;
                }
            }

            Native.ForceChineseViaImeWnd();
            ForceChineseNative();
            for (int waited = 0; waited < 60; waited += 15)
            {
                Thread.Sleep(15);
                if (Native.IsChineseImeMode(out diag))
                {
                    Log("  switched to Chinese via IMC (" + diag + ")");
                    Thread.Sleep(20);
                    return true;
                }
            }

            SendImeToggle();
            for (int waited = 0; waited < 200; waited += 15)
            {
                Thread.Sleep(15);
                if (Native.IsChineseImeMode(out diag))
                {
                    Log("  switched to Chinese on retry (" + diag + ")");
                    Thread.Sleep(20);
                    return true;
                }
            }

            Log("  abort: IME stayed non-Chinese after toggle retry (" + diag + ")");
            return false;
        }

        // 兜底：对 IMM32 型输入法(如微软拼音)可强制 NATIVE；对微信(TSF)无效但不报错
        private void ForceChineseNative()
        {
            IntPtr hwnd = Native.GetForegroundWindow();
            IntPtr himc = Native.ImmGetContext(hwnd);
            if (himc == IntPtr.Zero) return;
            uint conv = 0, sent = 0;
            if (Native.ImmGetConversionStatus(himc, out conv, out sent))
            {
                Native.ImmSetOpenStatus(himc, true);
                Native.ImmSetConversionStatus(himc, conv | Native.IME_CMODE_NATIVE, sent);
            }
            Native.ImmReleaseContext(hwnd, himc);
        }

        private static bool ToggleUsesShift(string imeToggle)
        {
            string t = (imeToggle ?? "").Trim().ToLowerInvariant();
            return t == "shift" || t == "lshift" || t == "rshift" || t == "capslock" || t == "auto";
        }

        // ---------------- 核心：回灌 ----------------
        private void DoConvert(string s, string imeDiag = "", bool capsWasOn = false)
        {
            Log("convert start: '" + s + "' toggle=" + _settings.ImeToggle + " caps=" + capsWasOn + " front='" + FrontTitle() + "' " + imeDiag);
            if (_settings.Beep) { try { SystemSounds.Beep.Play(); } catch { } }

            EnsureModifiersReleased();

            bool shiftToggle = ToggleUsesShift(_settings.ImeToggle);
            bool converted = false;
            if (!shiftToggle)
            {
                int r;
                try { r = TrySelectReplace(s, capsWasOn); }
                catch (Exception ex) { Log("select-replace error: " + ex.Message); r = 0; }

                if (r == 1)
                {
                    // 已就地替换成组合串
                    converted = true;
                }
                else
                {
                    // 选区方案失败：先把可能被 Shift+Left 挪走的光标复位到行尾，再决定
                    Native.Tap(Native.VK_END);
                    Thread.Sleep(25);
                    Log("  seamless r=" + r + ", caret restored");

                    if (r == 0)
                    {
                        // 还没切过中英，安全地退回“清空再输入”
                        Log("  fallback clear+retype");
                        converted = DoClearRetype(s, capsWasOn);
                    }
                    else
                    {
                        // 已切到中文但选区丢了，强行动作可能重复；只复位不插入
                        Log("  abort (selection lost after toggle)");
                        Log("convert done");
                        return;
                    }
                }
            }
            else
            {
                Log("  切换键是 Shift，选中与切中英冲突 -> 改用清空再输入");
                converted = DoClearRetype(s, capsWasOn);
            }

            if (converted && _settings.AutoCommit) { Thread.Sleep(130); Native.Tap(Native.VK_SPACE); }
            Log("convert done");
        }

        private static string ClipGet()
        {
            try { return Clipboard.ContainsText() ? Clipboard.GetText() : null; } catch { return null; }
        }
        private static void ClipSetSafe(string text)
        {
            try { if (text == null) Clipboard.Clear(); else Clipboard.SetText(text); } catch { }
        }

// 无闪烁：Shift 选中（自适应校正）→ Ctrl+C 哨兵校验 → 切中文 → 再校验 → 组合串替换
        // 返回 1=成功，0=选区未建立(可安全回退)，-1=切换后选区丢失
        private int TrySelectReplace(string s, bool capsWasOn)
        {
            Log("  seamless try: N=" + s.Length);
            bool hadText = false; string prev = null;
            try { hadText = Clipboard.ContainsText(); prev = hadText ? Clipboard.GetText() : null; } catch { }

            string sentinel = "IME_RECONVERT_" + Guid.NewGuid().ToString("N");
            try
            {
                SelectBack(s.Length);
                Thread.Sleep(30);
                string got = CopyAndRead(sentinel);

                for (int i = 0; i < 3 && got != null && got != sentinel; i++)
                {
                    string g = got.Trim('\r', '\n');
                    if (string.Equals(g, s, StringComparison.OrdinalIgnoreCase)) break;

                    int delta;
                    if (g.EndsWith(s, StringComparison.OrdinalIgnoreCase)) delta = -(g.Length - s.Length);
                    else if (g.Length > 0 && s.EndsWith(g, StringComparison.OrdinalIgnoreCase)) delta = s.Length - g.Length;
                    else break;
                    if (delta == 0) break;

                    Log("  adjust selection by " + delta + " (got='" + g + "', N=" + s.Length + ")");
                    SelectAdjust(delta);
                    Thread.Sleep(25);
                    got = CopyAndRead(sentinel);
                }

                if (got == null || got == sentinel || !string.Equals(got.Trim('\r', '\n'), s, StringComparison.OrdinalIgnoreCase))
                {
                    Log("  select verify FAILED (got='" + (got ?? "<null>") + "')");
                    return 0;
                }

                if (!SwitchToChineseAndVerify(capsWasOn))
                    return -1;

                string got2 = CopyAndRead(sentinel);
                if (got2 == null || got2 == sentinel || !string.Equals(got2.Trim('\r', '\n'), s, StringComparison.OrdinalIgnoreCase))
                {
                    Log("  selection lost after toggle (got='" + (got2 ?? "<null>") + "')");
                    return -1;
                }

                Native.SendEvents(BuildRetypeEvents(s));
                Log("  seamless select-replace OK '" + s + "'");
                return 1;
            }
            finally
            {
                ClipSetSafe(hadText ? prev : null);
            }
        }

        private static void SelectBack(int n)
        {
            var ev = new List<Native.KeyEv>();
            ev.Add(new Native.KeyEv(Native.VK_SHIFT, false));
            for (int i = 0; i < n; i++) { ev.Add(new Native.KeyEv(Native.VK_LEFT, false)); ev.Add(new Native.KeyEv(Native.VK_LEFT, true)); }
            ev.Add(new Native.KeyEv(Native.VK_SHIFT, true));
            Native.SendEvents(ev);
        }

        // delta>0: 向左扩展选区；delta<0: 从左侧收缩选区
        private static void SelectAdjust(int delta)
        {
            int count = Math.Abs(delta);
            if (count == 0) return;
            ushort vk = delta > 0 ? Native.VK_LEFT : Native.VK_RIGHT;
            var ev = new List<Native.KeyEv>();
            ev.Add(new Native.KeyEv(Native.VK_SHIFT, false));
            for (int i = 0; i < count; i++) { ev.Add(new Native.KeyEv(vk, false)); ev.Add(new Native.KeyEv(vk, true)); }
            ev.Add(new Native.KeyEv(Native.VK_SHIFT, true));
            Native.SendEvents(ev);
        }

        private static string CopyAndRead(string sentinel)
        {
            // 1) Ctrl+C
            ClipSetSafe(sentinel);
            SendCombo(Native.VK_CONTROL, Native.VK_C);
            Thread.Sleep(70);
            string got = ClipGet();
            if (got != null && got != sentinel) return got;

            // 2) WM_COPY 直接发给焦点控件（绕过快捷键拦截，标准编辑控件可靠）
            ClipSetSafe(sentinel);
            IntPtr focus = Native.FocusHwnd();
            if (focus != IntPtr.Zero)
                Native.SendMessage(focus, Native.WM_COPY, IntPtr.Zero, IntPtr.Zero);
            Thread.Sleep(70);
            got = ClipGet();
            if (got != null && got != sentinel) return got;

            // 3) Ctrl+Insert
            ClipSetSafe(sentinel);
            SendCombo(Native.VK_CONTROL, 0x2D); // VK_INSERT
            Thread.Sleep(70);
            return ClipGet();
        }

        private static void SendCombo(ushort mod, ushort key)
        {
            var ev = new List<Native.KeyEv>();
            ev.Add(new Native.KeyEv(mod, false));
            ev.Add(new Native.KeyEv(key, false));
            ev.Add(new Native.KeyEv(key, true));
            ev.Add(new Native.KeyEv(mod, true));
            Native.SendEvents(ev);
        }

        internal static List<Native.KeyEv> BuildRetypeEvents(string s)
        {
            var typeEv = new List<Native.KeyEv>();
            foreach (char c in s)
            {
                if (c == ' ') continue;
                ushort vk = (ushort)char.ToUpperInvariant(c);
                typeEv.Add(new Native.KeyEv(vk, false));
                typeEv.Add(new Native.KeyEv(vk, true));
            }
            return typeEv;
        }

        private bool DoClearRetype(string s, bool capsWasOn)
        {
            // 先切中文并校验确实已进入中文态，再分两批完成"退格"与"重打"，避免输入法在未切换或清字竞态下输出英文
            if (!SwitchToChineseAndVerify(capsWasOn)) return false;

            var backEv = new List<Native.KeyEv>();
            for (int i = 0; i < s.Length; i++) { backEv.Add(new Native.KeyEv(Native.VK_BACK, false)); backEv.Add(new Native.KeyEv(Native.VK_BACK, true)); }
            Native.SendEvents(backEv);

            Thread.Sleep(15);

            Native.SendEvents(BuildRetypeEvents(s));
            Log("  clear+retype (verified) '" + s + "'");
            return true;
        }

        private static string FrontTitle()
        {
            var sb = new StringBuilder(256);
            try { Native.GetWindowText(Native.GetForegroundWindow(), sb, 256); } catch { }
            return sb.ToString();
        }

        private static void Log(string msg)
        {
            try
            {
                Directory.CreateDirectory(AppSettings.Dir);
                lock (LogLock)
                {
                    var fi = new FileInfo(AppSettings.LogPath);
                    if (fi.Exists && fi.Length > 1024 * 1024)
                        File.Move(AppSettings.LogPath, AppSettings.LogPath + ".old", true);
                    File.AppendAllText(AppSettings.LogPath,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + msg + Environment.NewLine);
                }
            }
            catch { }
        }
    }

    internal static class Program
    {
        private static List<Win11MenuItem> SampleItems()
        {
            var items = new List<Win11MenuItem>();
            items.Add(new Win11MenuItem { Text = "设置…", Hint = "Alt+D", Icon = IconKind.Settings, Act = () => { } });
            items.Add(new Win11MenuItem { Text = "启用", Checked = true, IsToggle = true, Act = () => { } });
            items.Add(Win11MenuItem.Sep());
            items.Add(new Win11MenuItem { Text = "使用说明", Icon = IconKind.Info, Act = () => { } });
            items.Add(new Win11MenuItem { Text = "打开日志", Hint = "log.txt", Icon = IconKind.Log, Act = () => { } });
            items.Add(new Win11MenuItem { Text = "打开配置文件", Hint = "settings.json", Icon = IconKind.Config, Act = () => { } });
            items.Add(Win11MenuItem.Sep());
            items.Add(new Win11MenuItem { Text = "退出", Icon = IconKind.Exit, Act = () => { } });
            return items;
        }

        [STAThread]
        private static void Main(string[] args)
        {
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (args.Length > 0 && args[0] == "--self-test")
            {
                Environment.ExitCode = RunSelfTest();
                return;
            }

            if (args.Length > 0 && (args[0] == "--render-settings" || args[0] == "--render-settings-collapsed"))
            {
                bool collapsed = args[0] == "--render-settings-collapsed";
                string path = args.Length > 1 ? args[1] : "settings.png";
                using (var f = new SettingsForm("F9", "Shift", false, true))
                {
                    f.Show();
                    f.Opacity = 1;
                    if (collapsed)
                    {
                        f.DebugCollapseAll();
                        PumpMs(450);
                    }
                    f.Refresh();
                    var dump = new StringBuilder();
                    foreach (Control c in f.Controls)
                        dump.AppendLine(c.GetType().Name + " " + c.Bounds + " v=" + c.Visible + " en=" + c.Enabled);
                    File.WriteAllText(path + ".layout.txt", dump.ToString());
                    using (var bmp = new Bitmap(f.Width, f.Height))
                    {
                        f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                    }
                    f.Close();
                }
                return;
            }

            if (args.Length > 0 && args[0] == "--render-dropdown")
            {
                string path = args.Length > 1 ? args[1] : "dropdown.png";
                using (var f = new SettingsForm("F9", "Shift", false, true))
                {
                    f.Show();
                    f.Opacity = 1;
                    f.Refresh();
                    var pop = f.DebugOpenDropdown();
                    PumpMs(350);
                    var dump = new StringBuilder();
                    dump.AppendLine("Form: " + f.Bounds + " op=" + f.Opacity);
                    if (pop != null && !pop.IsDisposed)
                    {
                        pop.Refresh();
                        dump.AppendLine("Popup: " + pop.Bounds + " op=" + pop.Opacity + " vis=" + pop.Visible);
                        var union = Rectangle.Union(f.Bounds, pop.Bounds);
                        using (var bmp = new Bitmap(union.Width, union.Height))
                        using (var g = Graphics.FromImage(bmp))
                        {
                            g.Clear(f.BackColor);
                            using (var fbmp = new Bitmap(f.Width, f.Height))
                            {
                                f.DrawToBitmap(fbmp, new Rectangle(0, 0, f.Width, f.Height));
                                g.DrawImageUnscaled(fbmp, f.Left - union.Left, f.Top - union.Top);
                            }
                            using (var pbmp = new Bitmap(pop.Width, pop.Height))
                            {
                                pop.DrawToBitmap(pbmp, new Rectangle(0, 0, pop.Width, pop.Height));
                                g.DrawImageUnscaled(pbmp, pop.Left - union.Left, pop.Top - union.Top);
                                pbmp.Save(path + ".popup.png", System.Drawing.Imaging.ImageFormat.Png);
                            }
                            bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                        }
                        pop.Close();
                    }
                    File.WriteAllText(path + ".layout.txt", dump.ToString());
                    f.Close();
                }
                return;
            }

            if (args.Length > 0 && args[0] == "--preview-menu")
            {
                var m = new Win11MenuForm(SampleItems());
                m.ShowAt(new Point(Screen.PrimaryScreen.WorkingArea.Width / 2 - 100, 180));
                Application.Run(m);
                return;
            }

            if (args.Length > 0 && args[0] == "--render-menu")
            {
                string path = args.Length > 1 ? args[1] : "menu.png";
                using (var m = new Win11MenuForm(SampleItems()))
                {
                    m.ShowAt(new Point(200, 200));
                    PumpMs(250);
                    m.Refresh();
                    using (var bmp = new Bitmap(m.Width, m.Height))
                    {
                        m.DrawToBitmap(bmp, new Rectangle(0, 0, m.Width, m.Height));
                        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                    }
                    m.Close();
                }
                return;
            }

            using (var single = new System.Threading.Mutex(true, "ImeReconvert_SingleInstance", out bool isFirst))
            {
                if (!isFirst) return;
                Application.Run(new TrayContext());
            }
        }

        private static void PumpMs(int ms)
        {
            int end = unchecked(Environment.TickCount + ms);
            while (unchecked(Environment.TickCount - end) < 0)
            {
                Application.DoEvents();
                Thread.Sleep(10);
            }
        }

        private static void InvokeMouse(Control c, string method, MouseButtons btn, int x, int y)
        {
            var mi = c.GetType().GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            mi.Invoke(c, new object[] { new MouseEventArgs(btn, 1, x, y, 0) });
        }

        private static int RunSelfTest()
        {
            var failures = new List<string>();
            using (var host = new Form
            {
                ShowInTaskbar = false,
                StartPosition = FormStartPosition.Manual,
                Location = new Point(-2000, -2000),
                Size = new Size(400, 400)
            })
            {
                host.Show();

                // 1) Initial ON switch must be settled without animation
                var swOn = new FluentToggleSwitch(false, true) { Width = 40, Height = 20 };
                host.Controls.Add(swOn);
                if (!swOn.Checked || Math.Abs(swOn.Position - 1f) > 0.001f || swOn.IsAnimating)
                    failures.Add($"Test 1 failed: Checked={swOn.Checked}, Pos={swOn.Position}, Anim={swOn.IsAnimating}");

                // 2) Clicking on right side of ON switch toggles to OFF
                InvokeMouse(swOn, "OnMouseDown", MouseButtons.Left, 34, 10);
                InvokeMouse(swOn, "OnMouseUp", MouseButtons.Left, 34, 10);
                if (swOn.Checked)
                    failures.Add("Test 2 failed: clicking right side of ON switch did not toggle to false");

                // 3) Clicking on left side of OFF switch toggles to ON
                swOn.SetCheckedImmediate(false);
                InvokeMouse(swOn, "OnMouseDown", MouseButtons.Left, 6, 10);
                InvokeMouse(swOn, "OnMouseUp", MouseButtons.Left, 6, 10);
                if (!swOn.Checked)
                    failures.Add("Test 3 failed: clicking left side of OFF switch did not toggle to true");

                // 4a) Dragging OFF switch past midpoint -> ON
                swOn.SetCheckedImmediate(false);
                InvokeMouse(swOn, "OnMouseDown", MouseButtons.Left, 6, 10);
                InvokeMouse(swOn, "OnMouseMove", MouseButtons.Left, 28, 10);
                InvokeMouse(swOn, "OnMouseUp", MouseButtons.Left, 28, 10);
                if (!swOn.Checked)
                    failures.Add("Test 4a failed: dragging past midpoint did not set Checked=true");

                // 4b) Dragging ON switch back below midpoint -> OFF
                swOn.SetCheckedImmediate(true);
                InvokeMouse(swOn, "OnMouseDown", MouseButtons.Left, 34, 10);
                InvokeMouse(swOn, "OnMouseMove", MouseButtons.Left, 20, 10);
                InvokeMouse(swOn, "OnMouseMove", MouseButtons.Left, 6, 10);
                InvokeMouse(swOn, "OnMouseUp", MouseButtons.Left, 6, 10);
                if (swOn.Checked)
                    failures.Add("Test 4b failed: dragging below midpoint did not set Checked=false");

                // 5) SettingsCard exact collapsed & expanded heights + dropdown positioning
                var c1 = new SettingsCard(false) { Width = 640 };
                c1.EnableExpander("A", "desc");
                c1.AddRow("R1", "d1", 40, new FluentToggleSwitch(false, false) { Size = new Size(40, 20) });
                c1.AddRow("R2", "d2", 40, new FluentToggleSwitch(false, true) { Size = new Size(40, 20) });

                var c2 = new SettingsCard(false) { Width = 640 };
                c2.EnableExpander("B", "desc");
                c2.AddRow("R1", "d1", 40, new FluentToggleSwitch(false, false) { Size = new Size(40, 20) });
                c2.AddRow("R2", "d2", 40, new FluentToggleSwitch(false, true) { Size = new Size(40, 20) });
                c2.AddRow("R3", "d3", 40, new FluentToggleSwitch(false, true) { Size = new Size(40, 20) });

                host.Controls.Add(c1);
                host.Controls.Add(c2);
                if (c1.Height != c1.ExpectedExpandedHeight || c2.Height != c2.ExpectedExpandedHeight)
                    failures.Add($"Test 5a failed: expanded heights c1={c1.Height}/{c1.ExpectedExpandedHeight}, c2={c2.Height}/{c2.ExpectedExpandedHeight}");

                c1.SetExpanded(false);
                c2.SetExpanded(false);
                PumpMs(350);
                if (c1.Height != c1.ExpectedHeaderHeight || c2.Height != c2.ExpectedHeaderHeight || c1.Height != c2.Height)
                    failures.Add($"Test 5b failed: collapsed heights c1={c1.Height}/{c1.ExpectedHeaderHeight}, c2={c2.Height}/{c2.ExpectedHeaderHeight}");

                using (var sf = new SettingsForm("Ctrl+Alt+R", "Shift", false, true))
                {
                    sf.Show();
                    sf.Opacity = 1;
                    var pop = sf.DebugOpenDropdown();
                    PumpMs(280);
                    if (pop == null || pop.IsDisposed || !pop.Visible || Math.Abs(pop.Opacity - 1.0) > 0.05 || pop.Height <= 0)
                        failures.Add($"Test 5c failed: popup did not settle visible (op={pop?.Opacity}, h={pop?.Height})");
                    else if (pop.Region != null)
                    {
                        using (var g = pop.CreateGraphics())
                        {
                            var rb = pop.Region.GetBounds(g);
                            if (rb.Height < pop.Height - 1)
                                failures.Add($"Test 5d failed: popup Region clipped height ({rb.Height} < {pop.Height})");
                        }
                    }
                    pop?.Close();
                    sf.Close();
                }

                // 7) Chinese IME state evaluation
                if (!Native.EvalChineseImeState(0x0804, 1, 0x401) || !Native.EvalChineseImeState(0x0804, 1, 0x001))
                    failures.Add("Test 7a failed: Chinese active IME state should return true");
                if (Native.EvalChineseImeState(0x0804, 1, 0x400) || Native.EvalChineseImeState(0x0804, 1, 0x000))
                    failures.Add("Test 7b failed: English Shift-toggled IME state should return false");
                if (Native.EvalChineseImeState(0x0804, 0, 0x401))
                    failures.Add("Test 7c failed: closed IME state should return false");
                if (Native.EvalChineseImeState(0x0409, 1, 0x401))
                    failures.Add("Test 7d failed: English keyboard layout should return false");

                // 8) StartupManager XML generation
                string xml = StartupManager.BuildTaskXml(@"C:\Test Path\ImeReconvert.exe", "S-1-5-21-123");
                var doc = new System.Xml.XmlDocument();
                doc.LoadXml(xml);
                if (!xml.Contains("<RunLevel>HighestAvailable</RunLevel>") ||
                    !xml.Contains("<DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>") ||
                    !xml.Contains("<ExecutionTimeLimit>PT0S</ExecutionTimeLimit>"))
                    failures.Add("Test 8 failed: StartupManager XML missing required task attributes");

                // 9) Backspace edits buffer rather than clearing it
                var bsBuf = new StringBuilder("nihao");
                int bsTick = 1000;
                TrayContext.ApplyBackspace(bsBuf, false, ref bsTick, 1100, 3000);
                bsBuf.Append('o');
                if (bsBuf.ToString() != "nihao")
                    failures.Add($"Test 9a failed: expected 'nihao', got '{bsBuf}'");

                TrayContext.ApplyBackspace(bsBuf, false, ref bsTick, 1200, 3000);
                TrayContext.ApplyBackspace(bsBuf, false, ref bsTick, 1250, 3000);
                bsBuf.Append("ao");
                if (bsBuf.ToString() != "nihao")
                    failures.Add($"Test 9b failed: expected 'nihao', got '{bsBuf}'");

                for (int i = 0; i < 10; i++)
                    TrayContext.ApplyBackspace(bsBuf, false, ref bsTick, 1300 + i, 3000);
                if (bsBuf.Length != 0)
                    failures.Add($"Test 9c failed: expected empty after over-backspace, got '{bsBuf}'");

                bsBuf.Append("nihao");
                TrayContext.ApplyBackspace(bsBuf, true, ref bsTick, 1400, 3000);
                if (bsBuf.Length != 0)
                    failures.Add($"Test 9d failed: expected empty after Ctrl+Backspace, got '{bsBuf}'");

                bsBuf.Append("nihao");
                bsTick = 1000;
                TrayContext.ApplyBackspace(bsBuf, false, ref bsTick, 5000, 3000);
                if (bsBuf.Length != 0)
                    failures.Add($"Test 9e failed: expected empty after expired backspace, got '{bsBuf}'");

                // 10) CapsLock + Chinese IME gate
                if (!Native.ShouldIgnoreForChineseIme(false, true))
                    failures.Add("Test 10a failed: CapsLock off + Chinese IME should ignore");
                if (Native.ShouldIgnoreForChineseIme(false, false))
                    failures.Add("Test 10b failed: CapsLock off + English IME should convert");
                if (Native.ShouldIgnoreForChineseIme(true, true))
                    failures.Add("Test 10c failed: CapsLock on + Chinese IME should convert");
                if (Native.ShouldIgnoreForChineseIme(true, false))
                    failures.Add("Test 10d failed: CapsLock on + English IME should convert");

                // 11) Space handling in buffer and retype events
                var spBuf = new StringBuilder();
                int spTick = 1000;
                TrayContext.ApplyTrackedChar(spBuf, ' ', false, true, ref spTick, 1050, 3000);
                if (spBuf.Length != 0)
                    failures.Add($"Test 11a failed: leading space should not be tracked, got '{spBuf}'");

                foreach (char ch in "ni hao")
                    TrayContext.ApplyTrackedChar(spBuf, ch, false, ch == ' ', ref spTick, spTick + 20, 3000);
                if (spBuf.ToString() != "ni hao" || !TrayContext.IsPlausiblePinyin(spBuf.ToString()))
                    failures.Add($"Test 11b failed: expected plausible 'ni hao', got '{spBuf}'");

                var evs = TrayContext.BuildRetypeEvents(spBuf.ToString());
                if (evs.Count != 10)
                    failures.Add($"Test 11c failed: expected 10 retype key events (5 letters x 2), got {evs.Count}");

                TrayContext.ApplyTrackedChar(spBuf, ' ', true, true, ref spTick, spTick + 20, 3000);
                if (spBuf.Length != 0)
                    failures.Add($"Test 11d failed: Shift+Space / modified Space should clear buffer, got '{spBuf}'");

                if (TrayContext.IsPlausiblePinyin("   "))
                    failures.Add("Test 11e failed: whitespace-only should not be plausible pinyin");

                // 12) Hotkey parse and buffer boundary coverage
                if (!Hotkey.TryParse("Ctrl+Alt+R", out var hk) || !hk.Ctrl || !hk.Alt || hk.Shift || hk.Vk != (ushort)Keys.R)
                    failures.Add("Test 12a failed: Ctrl+Alt+R not parsed");
                if (!Hotkey.TryParse("F9", out hk) || hk.Ctrl || hk.Alt || hk.Shift || hk.Vk != 0x78)
                    failures.Add("Test 12b failed: F9 not parsed");
                if (Hotkey.TryParse("Ctrl+Alt", out _))
                    failures.Add("Test 12c failed: modifier-only hotkey should be rejected");
                if (Hotkey.TryParse("ControlKey", out _) || Hotkey.TryParse("ShiftKey", out _) || Hotkey.TryParse("LWin", out _) || Hotkey.TryParse("A, B", out _))
                    failures.Add("Test 12c2 failed: modifier key name or comma list should be rejected");
                if (!Hotkey.TryParse(Hotkey.Build(Keys.Control, Keys.OemSemicolon), out hk) || !hk.Ctrl || hk.Vk != (ushort)Keys.OemSemicolon)
                    failures.Add("Test 12c3 failed: Ctrl+; round-trip failed");
                if (Hotkey.Build(Keys.Control | Keys.Alt, Keys.R) != "Ctrl+Alt+R")
                    failures.Add("Test 12d failed: Hotkey.Build mismatch");
                if (!TrayContext.IsBoundary(0x09) || !TrayContext.IsBoundary(0x60) || !TrayContext.IsBoundary(0xC0) || TrayContext.IsBoundary(0x41))
                    failures.Add("Test 12e failed: boundary key set incomplete");
                foreach (var special in new[] { Keys.Oemtilde, Keys.OemMinus, Keys.Oemplus, Keys.OemOpenBrackets, Keys.OemCloseBrackets, Keys.OemPipe, Keys.OemSemicolon, Keys.OemQuotes, Keys.Oemcomma, Keys.OemPeriod, Keys.OemQuestion, Keys.Space, Keys.Enter, Keys.Tab, Keys.Escape, Keys.Back })
                    if (!Hotkey.TryParse(Hotkey.KeyName(special), out hk) || hk.Vk != (ushort)special)
                        failures.Add("Test 12f failed: KeyName round-trip for " + special);
                if (Hotkey.TryParse("999", out _))
                    failures.Add("Test 12g failed: numeric text should not parse as key");

                using (var m = new Win11MenuForm(SampleItems()))
                {
                    m.ShowAt(new Point(200, 200));
                    PumpMs(250);
                    if (!m.Visible || Math.Abs(m.Opacity - 1.0) > 0.05 || m.Height <= 0)
                        failures.Add($"Test 6a failed: tray menu did not settle visible (op={m.Opacity}, h={m.Height})");
                    else if (m.Region != null)
                    {
                        using (var g = m.CreateGraphics())
                        {
                            var rb = m.Region.GetBounds(g);
                            if (rb.Height < m.Height - 1)
                                failures.Add($"Test 6b failed: tray menu Region clipped height ({rb.Height} < {m.Height})");
                        }
                    }
                    m.Close();
                }

                host.Close();
            }

            if (failures.Count > 0)
            {
                Console.Error.WriteLine(string.Join(Environment.NewLine, failures));
                return 1;
            }
            Console.WriteLine("SELF_TEST_PASS");
            return 0;
        }
    }
}
