using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ImeReconvert
{
    // ---------------- WinUI3 设置页（可折叠 SettingsExpander） ----------------
    internal sealed class SettingsForm : Form
    {
        public string Trigger;
        public string ImeToggle;
        public bool AutoCommit;
        public bool Beep;
        public bool AutoStart;

        private readonly FluentTextBox _txtTrigger;
        private readonly FluentButton _btnRec;
        private readonly FluentComboBox _cbToggle;
        private readonly FluentToggleSwitch _swAuto, _swBeep, _swAutoStart;
        private readonly SettingsCard _cardA, _cardB;
        private readonly FluentButton _cancel, _ok;
        private readonly Font _titleFont;
        private readonly System.Windows.Forms.Timer _fadeTimer;
        private readonly Stopwatch _fadeSw = new Stopwatch();
        private bool _capturing;
        private string _prevTriggerText = "";

        private readonly float _s;
        private int S(int v) => (int)Math.Round(v * _s);

        private const int Pad = 24;
        private const int CardW = 640;
        private const int Gap = 8;
        private const float FadeInMs = 150f;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

        public SettingsForm(string trigger, string imeToggle, bool autoCommit, bool beep, bool autoStart = false)
        {
            Trigger = trigger; ImeToggle = imeToggle; AutoCommit = autoCommit; Beep = beep; AutoStart = autoStart;

            bool dark = UiTheme.Dark();
            Color fg = dark ? UiTheme.DarkFg : UiTheme.LightFg;
            Color bg = dark ? UiTheme.DarkBg : UiTheme.LightBg;
            _s = DeviceDpi / 96f;
            _titleFont = TitleFont();

            Text = "ImeReconvert 设置";
            Font = UiTheme.Font(10.5f);
            AutoScaleMode = AutoScaleMode.None;
            BackColor = bg;
            ForeColor = fg;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            DoubleBuffered = true;
            Opacity = 0;

            // 页面标题
            var title = new Label
            {
                Text = "常规",
                AutoSize = false,
                ForeColor = fg,
                BackColor = Color.Transparent,
                Font = _titleFont,
                TextAlign = ContentAlignment.MiddleLeft
            };
            title.SetBounds(S(Pad), S(20), S(CardW), S(32));
            Controls.Add(title);

            // 卡片一：输入（可折叠）
            _cardA = new SettingsCard(dark);
            _cardA.EnableExpander("输入", "快捷键与输入法切换键");

            _txtTrigger = new FluentTextBox(dark, true) { Value = trigger };
            _btnRec = new FluentButton(dark) { Text = "录入", Surface = dark ? UiTheme.CardBgDark : UiTheme.CardBgLight };
            _btnRec.BackColor = _btnRec.Surface;
            _btnRec.Click += (s, e) =>
            {
                if (_capturing) StopCapture(true);
                else StartCapture();
            };
            var row1 = MakeRow(266, 34);
            _txtTrigger.SetBounds(0, 0, S(170), S(34));
            _btnRec.SetBounds(S(178), 0, S(88), S(34));
            row1.Controls.Add(_txtTrigger);
            row1.Controls.Add(_btnRec);
            _cardA.AddRow("触发快捷键", "按下它把误打的拼音交给输入法", 266, row1);

            _cbToggle = new FluentComboBox(dark);
            _cbToggle.Items = new[] { "Shift", "Ctrl", "Alt", "Ctrl+Space", "Shift+Space", "CapsLock" };
            _cbToggle.Select(imeToggle);
            if (_cbToggle.SelectedIndex < 0)
            {
                if (!string.IsNullOrWhiteSpace(imeToggle) && !imeToggle.Equals("Auto", StringComparison.OrdinalIgnoreCase))
                {
                    var list = new System.Collections.Generic.List<string>(_cbToggle.Items) { imeToggle };
                    _cbToggle.Items = list.ToArray();
                    _cbToggle.Select(imeToggle);
                }
                else
                {
                    _cbToggle.Select("Shift");
                }
            }
            _cbToggle.DropDownOpening += (s, e) => StopCapture(true);

            var btnDetect = new FluentButton(dark) { Text = "自动检测", Surface = dark ? UiTheme.CardBgDark : UiTheme.CardBgLight };
            btnDetect.BackColor = btnDetect.Surface;
            btnDetect.Click += (s, e) =>
            {
                StopCapture(true);
                btnDetect.Enabled = false;
                _ok.Enabled = false;
                _cancel.Enabled = false;
                _btnRec.Enabled = false;
                try
                {
                    string k = ToggleDetector.Detect();
                    if (!string.IsNullOrEmpty(k))
                    {
                        var list = new System.Collections.Generic.List<string>(_cbToggle.Items);
                        if (!list.Contains(k)) { list.Add(k); _cbToggle.Items = list.ToArray(); }
                        _cbToggle.Select(k);
                        MessageBox.Show(this, "已识别输入法切换键：" + k, "自动检测", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    else
                    {
                        MessageBox.Show(this, "未能自动识别，请手动选择切换键。", "自动检测", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
                finally
                {
                    btnDetect.Enabled = true;
                    _ok.Enabled = true;
                    _cancel.Enabled = true;
                    _btnRec.Enabled = true;
                }
            };
            var row2 = MakeRow(246, 34);
            _cbToggle.SetBounds(0, 0, S(150), S(34));
            btnDetect.SetBounds(S(158), 0, S(88), S(34));
            row2.Controls.Add(_cbToggle);
            row2.Controls.Add(btnDetect);
            _cardA.AddRow("中/英切换键", "需与输入法实际切换键一致，可用自动检测", 246, row2);
            _cardA.HeightChanged += (s, e) => LayoutAll();

            // 卡片二：行为（可折叠）
            _cardB = new SettingsCard(dark);
            _cardB.EnableExpander("行为", "回灌结果、提示音与开机自启");
            _swAuto = MakeSwitch(autoCommit, dark);
            _swBeep = MakeSwitch(beep, dark);
            _swAutoStart = MakeSwitch(autoStart, dark);
            _cardB.AddRow("回灌后自动选第一个候选", "直接上屏第一个词，可能选错词", 40, _swAuto);
            _cardB.AddRow("操作时发出提示音", "触发成功时响一声", 40, _swBeep);
            _cardB.AddRow("开机自启（管理员）", "登录 Windows 时以管理员身份自动启动（免 UAC 弹窗）", 40, _swAutoStart);
            _cardB.HeightChanged += (s, e) => LayoutAll();

            Controls.Add(_cardA);
            Controls.Add(_cardB);

            // 底部按钮（与窗体背景同色，无色差接缝）
            _cancel = new FluentButton(dark) { Text = "取消", Surface = bg, BackColor = bg };
            _cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            _ok = new FluentButton(dark) { Text = "保存", Primary = true, Surface = bg, BackColor = bg };
            _ok.Click += (s, e) =>
            {
                StopCapture(true);
                Trigger = _txtTrigger.Value;
                if (!Hotkey.TryParse(Trigger, out _))
                {
                    MessageBox.Show(this, "触发快捷键无法识别，请重新录入。", "ImeReconvert", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                ImeToggle = _cbToggle.SelectedItem;
                AutoCommit = _swAuto.Checked;
                Beep = _swBeep.Checked;
                AutoStart = _swAutoStart.Checked;
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(_cancel);
            Controls.Add(_ok);
            AcceptButton = _ok;
            CancelButton = _cancel;

            _txtTrigger.AccessibleName = "触发快捷键";
            _btnRec.AccessibleName = "录入触发快捷键";
            _cbToggle.AccessibleName = "中/英切换键";
            btnDetect.AccessibleName = "自动检测切换键";
            _swAuto.AccessibleName = "回灌后自动选第一个候选";
            _swBeep.AccessibleName = "操作时发出提示音";
            _swAutoStart.AccessibleName = "开机自启（管理员）";

            LayoutAll();

            _fadeTimer = new System.Windows.Forms.Timer { Interval = 15 };
            _fadeTimer.Tick += (s, e) =>
            {
                float t = (float)_fadeSw.Elapsed.TotalMilliseconds / FadeInMs;
                if (t >= 1f)
                {
                    Opacity = 1;
                    _fadeTimer.Stop();
                }
                else
                {
                    Opacity = UiTheme.EaseOutCubic(t);
                }
            };

            Shown += (s, e) =>
            {
                if (Opacity < 1)
                {
                    _fadeSw.Restart();
                    _fadeTimer.Start();
                }
            };
            Deactivate += (s, e) => StopCapture(true);
        }

        private void StartCapture()
        {
            _prevTriggerText = _txtTrigger.Value;
            _capturing = true;
            _txtTrigger.HighlightAccent = true;
            _txtTrigger.Value = "请按键… (Esc 取消)";
            _btnRec.Text = "取消";
            Activate();
        }

        private void StopCapture(bool restorePrevious)
        {
            if (!_capturing) return;
            _capturing = false;
            _txtTrigger.HighlightAccent = false;
            if (restorePrevious) _txtTrigger.Value = _prevTriggerText;
            _btnRec.Text = "录入";
        }

        public void DebugCollapseAll()
        {
            _cardA.SetExpanded(false);
            _cardB.SetExpanded(false);
        }

        public FluentListPopup DebugOpenDropdown() => _cbToggle.OpenPopupForTest();

        private void LayoutAll()
        {
            SuspendLayout();
            try
            {
                int y = S(20 + 32 + 8);
                _cardA.SetBounds(S(Pad), y, S(CardW), Math.Max(1, _cardA.Height));
                y += _cardA.Height + S(Gap);
                _cardB.SetBounds(S(Pad), y, S(CardW), Math.Max(1, _cardB.Height));
                y += _cardB.Height + S(Gap);
                y += S(8);
                _cancel.SetBounds(S(Pad + CardW - 88), y, S(88), S(34));
                _ok.SetBounds(S(Pad + CardW - 88 - 8 - 88), y, S(88), S(34));
                y += S(34) + S(Pad);
                if (ClientSize.Width != S(Pad * 2 + CardW) || ClientSize.Height != y)
                    ClientSize = new Size(S(Pad * 2 + CardW), y);
            }
            finally
            {
                ResumeLayout(false);
            }
        }

        private static Font TitleFont()
        {
            return UiTheme.CreateFont(new[] { "Segoe UI Variable Display", "Segoe UI" }, 15f, FontStyle.Bold);
        }

        private Panel MakeRow(int rightW, int h)
        {
            return new Panel
            {
                Height = S(h),
                Width = S(rightW),
                BackColor = Color.Transparent,
                Margin = new Padding(0)
            };
        }

        private FluentToggleSwitch MakeSwitch(bool value, bool dark)
        {
            var sw = new FluentToggleSwitch(dark, value);
            sw.Width = S(40);
            sw.Height = S(20);
            return sw;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int backdrop = 2; // 标题栏 Mica
                DwmSetWindowAttribute(Handle, 38, ref backdrop, sizeof(int));
                int round = 2;
                DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
                int dark = UiTheme.Dark() ? 1 : 0;
                if (DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int)) != 0)
                    DwmSetWindowAttribute(Handle, 19, ref dark, sizeof(int));
            }
            catch { }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_capturing)
            {
                Keys code = keyData & Keys.KeyCode;
                Keys mods = keyData & Keys.Modifiers;
                if (code == Keys.Escape)
                {
                    StopCapture(true);
                    return true;
                }
                if (Hotkey.IsModifierKey(code) || code == Keys.None || code == Keys.CapsLock)
                    return true;
                if (mods == Keys.None && (code == Keys.Enter || code == Keys.Return || code == Keys.Space || code == Keys.Tab || code == Keys.Back))
                    return true;

                Trigger = Hotkey.Build(mods, code);
                _txtTrigger.Value = Trigger;
                StopCapture(false);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _fadeTimer.Stop();
                _fadeTimer.Dispose();
                _titleFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
