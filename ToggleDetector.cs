using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace ImeReconvert
{
    // 自动探测当前输入法的“中/英切换键”。
    // 原理：在一个受控的测试输入框里，用候选键切换 -> 敲一个字母 -> 看是直接上屏(英文)还是进组合(中文)，
    // 状态发生变化说明该候选键就是切换键。全程只操作自己的测试框，不影响用户的文档。
    internal static class ToggleDetector
    {
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

        public static string Detect()
        {
            string found = null;
            bool dark = UiTheme.Dark();
            Color bg = dark ? UiTheme.DarkBg : UiTheme.LightBg;
            Color fg = dark ? UiTheme.DarkFg : UiTheme.LightFg;
            Color fieldBg = dark ? UiTheme.DarkField : UiTheme.LightField;

            using (var lblFont = UiTheme.Font(9.5f))
            using (var tbFont = UiTheme.Font(11f))
            using (var f = new Form
            {
                TopMost = true,
                StartPosition = FormStartPosition.CenterScreen,
                FormBorderStyle = FormBorderStyle.FixedToolWindow,
                ControlBox = false,
                Text = "自动检测输入法切换键",
                ShowInTaskbar = false,
                AutoScaleMode = AutoScaleMode.None,
                BackColor = bg,
                ForeColor = fg
            })
            {
                float s = f.DeviceDpi / 96f;
                int S(int v) => (int)Math.Round(v * s);
                f.ClientSize = new Size(S(332), S(104));

                var lbl = new Label
                {
                    Left = S(16), Top = S(12), Width = S(300), Height = S(40),
                    Text = "正在自动检测“中/英切换键”，请勿操作键盘鼠标……",
                    Font = lblFont,
                    ForeColor = fg,
                    BackColor = Color.Transparent
                };
                var tb = new TextBox
                {
                    Left = S(16), Top = S(58), Width = S(300),
                    Font = tbFont,
                    BackColor = fieldBg,
                    ForeColor = fg,
                    BorderStyle = BorderStyle.FixedSingle
                };
                f.Controls.Add(lbl);
                f.Controls.Add(tb);

                f.HandleCreated += (sender, e) =>
                {
                    try
                    {
                        int round = 2;
                        DwmSetWindowAttribute(f.Handle, 33, ref round, sizeof(int));
                        int d = dark ? 1 : 0;
                        if (DwmSetWindowAttribute(f.Handle, 20, ref d, sizeof(int)) != 0)
                            DwmSetWindowAttribute(f.Handle, 19, ref d, sizeof(int));
                    }
                    catch { }
                };

                try
                {
                    f.Show();
                    SetForegroundWindow(f.Handle);
                    f.Activate();
                    tb.Focus();
                    Pump(300);

                    string[] cands = { "Shift", "Ctrl", "Ctrl+Space", "Shift+Space" };
                    foreach (var c in cands)
                    {
                        if (f.IsDisposed || !f.Visible) break;
                        bool before = EnglishMode(tb);
                        SendToggle(c);
                        Pump(240);
                        bool after = EnglishMode(tb);
                        if (before != after)
                        {
                            // 复原到检测前的输入状态
                            SendToggle(c);
                            Pump(200);
                            found = c;
                            break;
                        }
                    }
                }
                catch { }
                finally
                {
                    try { f.Close(); } catch { }
                }
            }
            return found;
        }

        // true = 英文（字母直接上屏）；false = 中文（进入候选组合）
        private static bool EnglishMode(TextBox tb)
        {
            try { tb.Clear(); } catch { }
            Native.Tap(0x51); // Q
            Pump(160);
            bool eng = false;
            try { eng = tb.Text.IndexOf('q') >= 0 || tb.Text.IndexOf('Q') >= 0; } catch { }
            Native.Tap(Native.VK_ESCAPE); // 取消组合
            Pump(90);
            Native.Tap(Native.VK_ESCAPE);
            Pump(40);
            try { tb.Clear(); } catch { }
            return eng;
        }

        private static void SendToggle(string name)
        {
            switch (name)
            {
                case "Shift": Native.Tap(0xA0, 20); break;
                case "Ctrl": Native.Tap(0xA2, 20); break;
                case "Alt": Native.Tap(0xA4, 20); break;
                case "Ctrl+Space":
                    Native.SendKey(0xA2, false); Thread.Sleep(15); Native.Tap(Native.VK_SPACE, 15); Native.SendKey(0xA2, true); break;
                case "Shift+Space":
                    Native.SendKey(0xA0, false); Thread.Sleep(15); Native.Tap(Native.VK_SPACE, 15); Native.SendKey(0xA0, true); break;
                default: Native.Tap(0xA0); break;
            }
        }

        private static void Pump(int ms)
        {
            int end = unchecked(Environment.TickCount + ms);
            while (unchecked(Environment.TickCount - end) < 0)
            {
                Application.DoEvents();
                Thread.Sleep(8);
            }
        }
    }
}
