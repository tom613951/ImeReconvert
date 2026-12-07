using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ImeReconvert
{
    internal static class UiTheme
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

        public static bool Dark()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (k?.GetValue("AppsUseLightTheme") is int i) return i == 0;
                }
            }
            catch { }
            return false;
        }

        public static Font Font(float size, FontStyle style = FontStyle.Regular)
        {
            try { return new Font("Segoe UI Variable Text", size, style); }
            catch { return new Font("Segoe UI", size, style); }
        }

        public static Font IconFont(float size)
        {
            foreach (var name in new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" })
            {
                try
                {
                    var f = new Font(name, size, FontStyle.Regular);
                    if (f.Name == name) return f;
                    f.Dispose();
                }
                catch { }
            }
            return new Font("Segoe UI", size);
        }

        public static readonly Color LightBg = Color.FromArgb(243, 243, 243);
        public static readonly Color DarkBg = Color.FromArgb(32, 32, 32);
        public static readonly Color LightFg = Color.FromArgb(27, 27, 27);
        public static readonly Color DarkFg = Color.FromArgb(255, 255, 255);
        public static readonly Color LightHint = Color.FromArgb(93, 93, 93);
        public static readonly Color DarkHint = Color.FromArgb(179, 179, 179);
        public static readonly Color LightDisabledFg = Color.FromArgb(158, 158, 158);
        public static readonly Color DarkDisabledFg = Color.FromArgb(113, 113, 113);
        public static readonly Color LightField = Color.FromArgb(255, 255, 255);
        public static readonly Color DarkField = Color.FromArgb(45, 45, 45);
        public static readonly Color LightFieldHover = Color.FromArgb(251, 251, 251);
        public static readonly Color DarkFieldHover = Color.FromArgb(52, 52, 52);
        public static readonly Color LightBorder = Color.FromArgb(229, 229, 229);
        public static readonly Color DarkBorder = Color.FromArgb(58, 58, 58);
        public static readonly Color LightBorderHover = Color.FromArgb(150, 150, 150);
        public static readonly Color DarkBorderHover = Color.FromArgb(120, 120, 120);
        public static readonly Color Accent = Color.FromArgb(0, 95, 184);        // WinUI light accent
        public static readonly Color AccentHover = Color.FromArgb(25, 118, 210);
        public static readonly Color AccentPress = Color.FromArgb(0, 76, 147);
        public static readonly Color AccentDark = Color.FromArgb(96, 205, 255);  // WinUI dark accent
        public static readonly Color AccentDarkHover = Color.FromArgb(122, 212, 255);
        public static readonly Color AccentDarkPress = Color.FromArgb(76, 194, 255);
        public static readonly Color CardBgLight = Color.FromArgb(255, 255, 255);
        public static readonly Color CardBgDark = Color.FromArgb(43, 43, 43);
        public static readonly Color CardBorderLight = Color.FromArgb(229, 229, 229);
        public static readonly Color CardBorderDark = Color.FromArgb(58, 58, 58);
        public static readonly Color CardHoverLight = Color.FromArgb(245, 245, 245);
        public static readonly Color CardHoverDark = Color.FromArgb(54, 54, 54);

        public static float EaseOutCubic(float t)
        {
            t = Math.Clamp(t, 0f, 1f);
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        public static Color Lerp(Color a, Color b, float t)
        {
            t = Math.Clamp(t, 0f, 1f);
            return Color.FromArgb(
                (int)Math.Round(a.A + (b.A - a.A) * t),
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        public static int ToColorRef(Color c) => c.R | (c.G << 8) | (c.B << 16);

        public static void DrawChevron(Graphics g, float cx, float cy, float size, float angleDeg, Color color, float strokeWidth)
        {
            var state = g.Save();
            try
            {
                g.TranslateTransform(cx, cy);
                if (Math.Abs(angleDeg) > 0.01f) g.RotateTransform(angleDeg);
                float hw = size * 0.45f;
                float hh = size * 0.22f;
                using (var pen = new Pen(color, strokeWidth))
                {
                    pen.LineJoin = LineJoin.Round;
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawLines(pen, new[]
                    {
                        new PointF(-hw, -hh),
                        new PointF(0f, hh),
                        new PointF(hw, -hh)
                    });
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

        public static bool TryEnableWin11PopupChrome(IntPtr hwnd, Color borderColor)
        {
            try
            {
                int roundPref = 2; // DWMWCP_ROUND
                if (DwmSetWindowAttribute(hwnd, 33, ref roundPref, sizeof(int)) != 0)
                    return false;
                int colorRef = ToColorRef(borderColor);
                DwmSetWindowAttribute(hwnd, 34, ref colorRef, sizeof(int)); // DWMWA_BORDER_COLOR
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static GraphicsPath Round(Rectangle r, int rad)
        {
            var p = new GraphicsPath();
            int d = Math.Max(2, rad * 2);
            if (d > r.Width) d = Math.Max(2, r.Width);
            if (d > r.Height) d = Math.Max(2, r.Height);
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static GraphicsPath RoundF(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Max(1f, rad * 2f);
            if (d > r.Width) d = Math.Max(1f, r.Width);
            if (d > r.Height) d = Math.Max(1f, r.Height);
            p.AddArc(r.X, r.Y, d, d, 180f, 90f);
            p.AddArc(r.Right - d, r.Y, d, d, 270f, 90f);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0f, 90f);
            p.AddArc(r.X, r.Bottom - d, d, d, 90f, 90f);
            p.CloseFigure();
            return p;
        }
    }

    // ---------------- Fluent 按钮 ----------------
    internal sealed class FluentButton : Button
    {
        public bool Primary;
        public Color Surface = Color.White;   // 背景底色，用于圆角外区域，避免黑边
        private float _hv, _hvFrom, _hvTarget;
        private float _pv, _pvFrom, _pvTarget;
        private readonly Stopwatch _hvSw = new Stopwatch();
        private readonly Stopwatch _pvSw = new Stopwatch();
        private readonly System.Windows.Forms.Timer _fade;
        private readonly bool _dark;

        private const float HoverMs = 120f;
        private const float PressMs = 90f;

        public FluentButton(bool dark)
        {
            _dark = dark;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Height = 34;
            Font = UiTheme.Font(10.5f);
            Cursor = Cursors.Hand;
            BackColor = Surface;
            _fade = new System.Windows.Forms.Timer { Interval = 15 };
            _fade.Tick += (s, e) => TickFade();
        }

        private int S(int v) => (int)Math.Round(v * (DeviceDpi / 96f));

        private void AnimateHover(float target)
        {
            _hvFrom = _hv;
            _hvTarget = target;
            _hvSw.Restart();
            if (!_fade.Enabled) _fade.Start();
        }

        private void AnimatePress(float target)
        {
            _pvFrom = _pv;
            _pvTarget = target;
            _pvSw.Restart();
            if (!_fade.Enabled) _fade.Start();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            AnimateHover(1f);
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            AnimateHover(0f);
            AnimatePress(0f);
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled)
                AnimatePress(1f);
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
                AnimatePress(0f);
            base.OnMouseUp(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            if (!Enabled)
            {
                _hv = _hvTarget = 0f;
                _pv = _pvTarget = 0f;
                _fade.Stop();
            }
            Invalidate();
        }

        private void TickFade()
        {
            bool active = false;
            if (_hv != _hvTarget)
            {
                float t = (float)_hvSw.Elapsed.TotalMilliseconds / HoverMs;
                if (t >= 1f) _hv = _hvTarget;
                else { _hv = _hvFrom + (_hvTarget - _hvFrom) * UiTheme.EaseOutCubic(t); active = true; }
            }
            if (_pv != _pvTarget)
            {
                float t = (float)_pvSw.Elapsed.TotalMilliseconds / PressMs;
                if (t >= 1f) _pv = _pvTarget;
                else { _pv = _pvFrom + (_pvTarget - _pvFrom) * UiTheme.EaseOutCubic(t); active = true; }
            }
            if (!active) _fade.Stop();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            // 先铺满底色：圆角路径外四角干净过渡，避免黑边/锯齿
            using (var bgAll = new SolidBrush(Surface))
                g.FillRectangle(bgAll, ClientRectangle);

            Color bg, fg, border;
            if (!Enabled)
            {
                if (Primary)
                {
                    bg = _dark ? Color.FromArgb(67, 67, 67) : Color.FromArgb(205, 205, 205);
                    fg = _dark ? Color.FromArgb(145, 145, 145) : Color.FromArgb(255, 255, 255);
                    border = Color.Transparent;
                }
                else
                {
                    bg = _dark ? Color.FromArgb(39, 39, 39) : Color.FromArgb(245, 245, 245);
                    fg = _dark ? UiTheme.DarkDisabledFg : UiTheme.LightDisabledFg;
                    border = _dark ? Color.FromArgb(52, 52, 52) : Color.FromArgb(232, 232, 232);
                }
            }
            else
            {
                Color baseBg, hoverBg, pressBg;
                if (Primary)
                {
                    if (_dark)
                    {
                        baseBg = UiTheme.AccentDark; hoverBg = UiTheme.AccentDarkHover; pressBg = UiTheme.AccentDarkPress;
                        fg = Color.Black;
                    }
                    else
                    {
                        baseBg = UiTheme.Accent; hoverBg = UiTheme.AccentHover; pressBg = UiTheme.AccentPress;
                        fg = Color.White;
                    }
                    border = Color.Transparent;
                }
                else
                {
                    if (_dark)
                    {
                        baseBg = Color.FromArgb(45, 45, 45);
                        hoverBg = Color.FromArgb(56, 56, 56);
                        pressBg = Color.FromArgb(66, 66, 66);
                        fg = UiTheme.DarkFg;
                        border = UiTheme.DarkBorder;
                    }
                    else
                    {
                        baseBg = Color.FromArgb(251, 251, 251);
                        hoverBg = Color.FromArgb(244, 244, 244);
                        pressBg = Color.FromArgb(235, 235, 235);
                        fg = UiTheme.LightFg;
                        border = UiTheme.LightBorder;
                    }
                }
                Color hovered = UiTheme.Lerp(baseBg, hoverBg, _hv);
                bg = UiTheme.Lerp(hovered, pressBg, _pv);
            }

            var r = ClientRectangle;
            r.Inflate(-1, -1);
            int rad = S(4);
            using (var path = UiTheme.Round(r, rad))
            {
                using (var b = new SolidBrush(bg)) g.FillPath(b, path);
                if (border.A > 0)
                    using (var pen = new Pen(border)) g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _fade.Stop();
                _fade.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // ---------------- Fluent 输入框 ----------------
    internal sealed class FluentTextBox : Panel
    {
        private readonly TextBox _inner;
        private readonly bool _dark;
        private bool _hover, _focus, _highlightAccent;

        public FluentTextBox(bool dark, bool readOnly)
        {
            _dark = dark;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = 34;
            _inner = new TextBox
            {
                BorderStyle = BorderStyle.None,
                ReadOnly = readOnly,
                Font = UiTheme.Font(10.5f),
                BackColor = dark ? UiTheme.DarkField : UiTheme.LightField,
                ForeColor = dark ? UiTheme.DarkFg : UiTheme.LightFg,
                TabStop = true
            };
            _inner.GotFocus += (s, e) => { _focus = true; Invalidate(); };
            _inner.LostFocus += (s, e) => { _focus = false; Invalidate(); };
            _inner.MouseEnter += (s, e) => { _hover = true; Invalidate(); };
            _inner.MouseLeave += (s, e) => { _hover = false; Invalidate(); };
            Controls.Add(_inner);
        }

        private int S(int v) => (int)Math.Round(v * (DeviceDpi / 96f));

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool HighlightAccent
        {
            get => _highlightAccent;
            set { if (_highlightAccent != value) { _highlightAccent = value; Invalidate(); } }
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string Value { get => _inner.Text; set => _inner.Text = value ?? ""; }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            _inner.Enabled = Enabled;
            _inner.BackColor = Enabled
                ? (_dark ? UiTheme.DarkField : UiTheme.LightField)
                : (_dark ? Color.FromArgb(39, 39, 39) : Color.FromArgb(245, 245, 245));
            _inner.ForeColor = Enabled
                ? (_dark ? UiTheme.DarkFg : UiTheme.LightFg)
                : (_dark ? UiTheme.DarkDisabledFg : UiTheme.LightDisabledFg);
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_inner == null) return;
            int padX = S(11);
            int h = _inner.PreferredHeight;
            _inner.SetBounds(padX, Math.Max(0, (Height - h) / 2), Math.Max(10, Width - padX * 2), h);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = ClientRectangle;
            r.Inflate(-1, -1);
            int rad = S(4);

            bool active = Enabled && (_focus || _highlightAccent);
            var bg = !Enabled
                ? (_dark ? Color.FromArgb(39, 39, 39) : Color.FromArgb(245, 245, 245))
                : (_hover && !active ? (_dark ? UiTheme.DarkFieldHover : UiTheme.LightFieldHover)
                                     : (_dark ? UiTheme.DarkField : UiTheme.LightField));

            var border = !Enabled
                ? (_dark ? Color.FromArgb(52, 52, 52) : Color.FromArgb(232, 232, 232))
                : (_hover && !active ? (_dark ? UiTheme.DarkBorderHover : UiTheme.LightBorderHover)
                                     : (_dark ? UiTheme.DarkBorder : UiTheme.LightBorder));

            using (var path = UiTheme.Round(r, rad))
            {
                using (var b = new SolidBrush(bg)) g.FillPath(b, path);
                using (var pen = new Pen(border, 1f)) g.DrawPath(pen, path);

                if (Enabled)
                {
                    var state = g.Save();
                    g.SetClip(path);
                    float lineH = active ? Math.Max(2f, S(2)) : 1f;
                    Color underline = active
                        ? (_dark ? UiTheme.AccentDark : UiTheme.Accent)
                        : (_dark ? Color.FromArgb(140, 140, 140) : Color.FromArgb(134, 134, 134));
                    using (var ub = new SolidBrush(underline))
                        g.FillRectangle(ub, r.X, r.Bottom - lineH + 1f, r.Width, lineH);
                    g.Restore(state);
                }
            }
        }
    }

    // ---------------- Fluent 复选（圆角勾选） ----------------
    internal sealed class FluentCheckBox : Control
    {
        private readonly bool _dark;
        private bool _checked, _hover;
        public event EventHandler CheckedChanged;

        public FluentCheckBox(bool dark)
        {
            _dark = dark;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = UiTheme.Font(10.5f);
            Height = 26;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.Selectable, true);
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Checked
        {
            get => _checked;
            set { if (_checked != value) { _checked = value; Invalidate(); CheckedChanged?.Invoke(this, EventArgs.Empty); } }
        }

        public int PreferredWidth => (int)(18 * (DeviceDpi / 96f)) + 10 + TextRenderer.MeasureText(Text, Font).Width + 4;

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled) Checked = !Checked;
            base.OnMouseUp(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Space) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space && Enabled) { Checked = !Checked; e.Handled = true; }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            float s = DeviceDpi / 96f;
            int box = (int)(18 * s);
            int by = (Height - box) / 2;
            var boxR = new Rectangle(0, by, box, box);

            if (_checked)
            {
                using (var path = UiTheme.Round(boxR, (int)(4 * s)))
                using (var b = new SolidBrush(_dark ? UiTheme.AccentDark : UiTheme.Accent))
                    g.FillPath(b, path);
                using (var pen = new Pen(_dark ? Color.Black : Color.White, 1.7f * s))
                {
                    var pts = new[]
                    {
                        new PointF(boxR.X + box * 0.24f, boxR.Y + box * 0.52f),
                        new PointF(boxR.X + box * 0.43f, boxR.Y + box * 0.70f),
                        new PointF(boxR.X + box * 0.76f, boxR.Y + box * 0.31f)
                    };
                    g.DrawLines(pen, pts);
                }
            }
            else
            {
                var border = _hover ? (_dark ? UiTheme.AccentDark : UiTheme.Accent)
                    : (_dark ? Color.FromArgb(130, 130, 130) : Color.FromArgb(120, 120, 120));
                using (var path = UiTheme.Round(boxR, (int)(4 * s)))
                using (var pen = new Pen(border, 1.4f * s))
                    g.DrawPath(pen, path);
            }

            var fg = _dark ? UiTheme.DarkFg : UiTheme.LightFg;
            TextRenderer.DrawText(g, Text, Font,
                new Rectangle(box + (int)(10 * s), 0, Width - box - (int)(10 * s), Height),
                fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
        }
    }

    // ---------------- Fluent 下拉（自绘 + WinUI 3 动效弹层） ----------------
    internal sealed class FluentComboBox : Control
    {
        private readonly bool _dark;
        private readonly List<string> _items = new List<string>();
        private int _sel = -1;
        private bool _isOpen;
        private float _hv, _hvFrom, _hvTarget;
        private float _openAnim, _openFrom, _openTarget;
        private readonly Stopwatch _hvSw = new Stopwatch();
        private readonly Stopwatch _openSw = new Stopwatch();
        private readonly System.Windows.Forms.Timer _anim;
        private FluentListPopup _activePopup;
        private int _popupClosedTick;

        public event EventHandler SelectionChanged;
        public event EventHandler DropDownOpening;

        public FluentComboBox(bool dark)
        {
            _dark = dark;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = UiTheme.Font(10.5f);
            Height = 34;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.Selectable, true);
            _anim = new System.Windows.Forms.Timer { Interval = 15 };
            _anim.Tick += (s, e) => TickAnim();
        }

        private int S(int v) => (int)Math.Round(v * (DeviceDpi / 96f));

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string[] Items
        {
            get => _items.ToArray();
            set
            {
                _items.Clear();
                if (value != null) _items.AddRange(value);
                if (_sel >= _items.Count) _sel = _items.Count - 1;
                Invalidate();
            }
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public int SelectedIndex
        {
            get => _sel;
            set
            {
                if (_sel == value) return;
                _sel = value;
                Invalidate();
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public string SelectedItem => (_sel >= 0 && _sel < _items.Count) ? _items[_sel] : null;

        public void Select(string item)
        {
            int i = _items.FindIndex(x => string.Equals(x, item, StringComparison.OrdinalIgnoreCase));
            if (i >= 0) SelectedIndex = i;
        }

        private void AnimateHover(float target)
        {
            _hvFrom = _hv;
            _hvTarget = target;
            _hvSw.Restart();
            if (!_anim.Enabled) _anim.Start();
        }

        private void AnimateOpen(float target)
        {
            _openFrom = _openAnim;
            _openTarget = target;
            _openSw.Restart();
            if (!_anim.Enabled) _anim.Start();
        }

        private void TickAnim()
        {
            bool active = false;
            if (_hv != _hvTarget)
            {
                float t = (float)_hvSw.Elapsed.TotalMilliseconds / 120f;
                if (t >= 1f) _hv = _hvTarget;
                else { _hv = _hvFrom + (_hvTarget - _hvFrom) * UiTheme.EaseOutCubic(t); active = true; }
            }
            if (_openAnim != _openTarget)
            {
                float t = (float)_openSw.Elapsed.TotalMilliseconds / 160f;
                if (t >= 1f) _openAnim = _openTarget;
                else { _openAnim = _openFrom + (_openTarget - _openFrom) * UiTheme.EaseOutCubic(t); active = true; }
            }
            if (!active) _anim.Stop();
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            AnimateHover(1f);
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            AnimateHover(0f);
            base.OnMouseLeave(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            if (!Enabled)
            {
                _hv = _hvTarget = 0f;
                _activePopup?.BeginClose(null);
            }
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                if (_activePopup != null)
                {
                    _activePopup.BeginClose(null);
                }
                else if (unchecked(Environment.TickCount - _popupClosedTick) >= 220)
                {
                    OpenPopup();
                }
            }
            base.OnMouseUp(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys code = keyData & Keys.KeyCode;
            if (code == Keys.Up || code == Keys.Down || code == Keys.Space || code == Keys.Enter)
                return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Enabled && (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up || e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
            {
                if (_activePopup == null) OpenPopup();
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        public FluentListPopup OpenPopupForTest() => OpenPopup();

        private FluentListPopup OpenPopup()
        {
            if (_items.Count == 0 || !Enabled) return null;
            if (_activePopup != null) return _activePopup;

            DropDownOpening?.Invoke(this, EventArgs.Empty);

            var anchorRect = RectangleToScreen(ClientRectangle);
            var pop = new FluentListPopup(_items, _sel, _dark, Width);
            _activePopup = pop;
            _isOpen = true;
            AnimateOpen(1f);

            pop.Selected += idx => SelectedIndex = idx;
            pop.PopupClosing += (s, e) =>
            {
                _popupClosedTick = Environment.TickCount;
                _isOpen = false;
                _activePopup = null;
                AnimateOpen(0f);
            };
            pop.FormClosed += (s, e) =>
            {
                if (_activePopup == pop)
                {
                    _popupClosedTick = Environment.TickCount;
                    _isOpen = false;
                    _activePopup = null;
                    AnimateOpen(0f);
                }
            };

            pop.ShowFor(anchorRect, FindForm());
            return pop;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var r = ClientRectangle;
            r.Inflate(-1, -1);
            int rad = S(4);

            Color bg, border, fg, hint;
            if (!Enabled)
            {
                bg = _dark ? Color.FromArgb(39, 39, 39) : Color.FromArgb(245, 245, 245);
                border = _dark ? Color.FromArgb(52, 52, 52) : Color.FromArgb(232, 232, 232);
                fg = _dark ? UiTheme.DarkDisabledFg : UiTheme.LightDisabledFg;
                hint = fg;
            }
            else
            {
                float visHover = _isOpen ? 1f : _hv;
                Color baseBg = _dark ? UiTheme.DarkField : UiTheme.LightField;
                Color hovBg = _dark ? UiTheme.DarkFieldHover : UiTheme.LightFieldHover;
                bg = UiTheme.Lerp(baseBg, hovBg, visHover);

                Color baseBdr = _dark ? UiTheme.DarkBorder : UiTheme.LightBorder;
                Color hovBdr = _dark ? UiTheme.DarkBorderHover : UiTheme.LightBorderHover;
                border = UiTheme.Lerp(baseBdr, hovBdr, visHover);

                fg = _dark ? UiTheme.DarkFg : UiTheme.LightFg;
                hint = _dark ? UiTheme.DarkHint : UiTheme.LightHint;
            }

            using (var path = UiTheme.Round(r, rad))
            {
                using (var b = new SolidBrush(bg)) g.FillPath(b, path);
                using (var pen = new Pen(border, 1f)) g.DrawPath(pen, path);
            }

            int padX = S(11);
            int chevronSlot = S(28);
            string text = SelectedItem ?? "";
            TextRenderer.DrawText(g, text, Font,
                new Rectangle(padX, 0, Math.Max(10, Width - padX - chevronSlot - S(4)), Height), fg,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

            float cx = Width - chevronSlot / 2f - S(2);
            float cy = Height / 2f + _openAnim * (1f * (DeviceDpi / 96f));
            float angle = _openAnim * 180f;
            UiTheme.DrawChevron(g, cx, cy, S(9), angle, hint, 1.4f * (DeviceDpi / 96f));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _anim.Stop();
                _anim.Dispose();
                if (_activePopup != null && !_activePopup.IsDisposed)
                {
                    _activePopup.Close();
                    _activePopup.Dispose();
                }
            }
            base.Dispose(disposing);
        }
    }

    // WinUI 3 下拉弹层（展开/淡入动效、向上/向下锚定、左侧强调条、DWM 圆角）
    internal sealed class FluentListPopup : Form
    {
        private readonly List<string> _items;
        private readonly bool _dark;
        private readonly int _sel;
        private readonly float _s;
        private readonly int _pad, _itemH;
        private readonly Font _font;
        private readonly Color _bg, _fg, _hover, _border, _accent;
        private readonly float[] _hv;
        private readonly float[] _hvFrom;
        private readonly float[] _hvTarget;
        private readonly Stopwatch[] _hvSw;
        private readonly System.Windows.Forms.Timer _anim;

        private int _hi;
        private int _shownAt;
        private bool _dwmChrome;
        private bool _openUp;
        private int _targetY, _startH, _targetH;
        private bool _opening, _closing;
        private double _closeStartOpacity = 1.0;
        private float _slideOffset;
        private readonly Stopwatch _winSw = new Stopwatch();

        private const float OpenAnimMs = 160f;
        private const float CloseAnimMs = 90f;
        private const float HoverAnimMs = 100f;

        public event Action<int> Selected;
        public event EventHandler PopupClosing;

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        public FluentListPopup(List<string> items, int sel, bool dark, int width)
        {
            _items = items;
            _sel = sel;
            _dark = dark;
            _s = DeviceDpi / 96f;
            _pad = (int)Math.Round(5 * _s);
            _itemH = (int)Math.Round(32 * _s);
            _font = UiTheme.Font(10.5f);

            _bg = dark ? UiTheme.CardBgDark : UiTheme.CardBgLight;
            _fg = dark ? UiTheme.DarkFg : UiTheme.LightFg;
            _hover = dark ? UiTheme.CardHoverDark : UiTheme.CardHoverLight;
            _border = dark ? UiTheme.CardBorderDark : UiTheme.CardBorderLight;
            _accent = dark ? UiTheme.AccentDark : UiTheme.Accent;

            int n = items.Count;
            _hv = new float[n];
            _hvFrom = new float[n];
            _hvTarget = new float[n];
            _hvSw = new Stopwatch[n];
            for (int i = 0; i < n; i++) _hvSw[i] = new Stopwatch();

            _anim = new System.Windows.Forms.Timer { Interval = 15 };
            _anim.Tick += (s, e) => TickAnim();

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = _bg;
            DoubleBuffered = true;
            Opacity = 0;

            Width = Math.Max(width, (int)Math.Round(160 * _s));
            _targetH = _pad * 2 + n * _itemH;
            _startH = Math.Min(_targetH, Math.Max(_itemH + _pad * 2, (int)Math.Round(_targetH * 0.55f)));
            Height = _targetH;

            _hi = (sel >= 0 && sel < n) ? sel : (n > 0 ? 0 : -1);
            if (_hi >= 0) _hv[_hi] = _hvFrom[_hi] = _hvTarget[_hi] = 1f;

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        }

        private int S(int v) => (int)Math.Round(v * _s);

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ClassStyle |= 0x00020000; return cp; }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            _dwmChrome = UiTheme.TryEnableWin11PopupChrome(Handle, _border);
            if (_dwmChrome)
            {
                if (Region != null) { var old = Region; Region = null; old.Dispose(); }
            }
            else
            {
                UpdateFallbackRegion();
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (IsHandleCreated && !_dwmChrome)
                UpdateFallbackRegion();
        }

        private void UpdateFallbackRegion()
        {
            if (Width <= 0 || Height <= 0) return;
            using (var path = UiTheme.Round(new Rectangle(0, 0, Width, Height), S(6)))
            {
                var old = Region;
                Region = new Region(path);
                old?.Dispose();
            }
        }

        public void ShowAt(Point p)
        {
            ShowFor(new Rectangle(p.X, p.Y - 2, Width, 2), null);
        }

        public void ShowFor(Rectangle anchorRect, Form owner)
        {
            var wa = Screen.FromRectangle(anchorRect).WorkingArea;
            int gap = S(4);
            int x = anchorRect.Left;
            if (x + Width > wa.Right - gap) x = wa.Right - Width - gap;
            if (x < wa.Left + gap) x = wa.Left + gap;

            if (anchorRect.Bottom + gap + _targetH <= wa.Bottom - gap)
            {
                _openUp = false;
                _targetY = anchorRect.Bottom + gap;
            }
            else if (anchorRect.Top - gap - _targetH >= wa.Top + gap)
            {
                _openUp = true;
                _targetY = anchorRect.Top - _targetH - gap;
            }
            else
            {
                _openUp = false;
                _targetY = Math.Max(wa.Top + gap, wa.Bottom - _targetH - gap);
            }

            int initY = _openUp ? (_targetY + (_targetH - _startH)) : _targetY;
            _slideOffset = _openUp ? S(6) : -S(6);
            Bounds = new Rectangle(x, initY, Width, _startH);
            Opacity = 0;
            _opening = true;
            _closing = false;
            _shownAt = Environment.TickCount;
            _winSw.Restart();
            if (!_anim.Enabled) _anim.Start();

            if (owner != null) Show(owner);
            else Show();

            SetForegroundWindow(Handle);
            Activate();
        }

        public void BeginClose(int? selectIndex)
        {
            if (_closing) return;
            _closing = true;
            _opening = false;
            PopupClosing?.Invoke(this, EventArgs.Empty);

            if (selectIndex.HasValue)
            {
                try { Selected?.Invoke(selectIndex.Value); } catch { }
            }

            _closeStartOpacity = Math.Max(0.05, Opacity);
            _winSw.Restart();
            if (!_anim.Enabled) _anim.Start();
        }

        private void SetHighlight(int idx)
        {
            if (idx == _hi) return;
            _hi = idx;
            for (int i = 0; i < _items.Count; i++)
            {
                float target = (i == _hi) ? 1f : 0f;
                if (_hvTarget[i] != target)
                {
                    _hvFrom[i] = _hv[i];
                    _hvTarget[i] = target;
                    _hvSw[i].Restart();
                }
            }
            if (!_anim.Enabled) _anim.Start();
        }

        private int ItemAt(int y)
        {
            int i = (y - _pad) / _itemH;
            return (i >= 0 && i < _items.Count) ? i : -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!_closing) SetHighlight(ItemAt(e.Y));
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (!_closing) SetHighlight(-1);
            base.OnMouseLeave(e);
        }

        private void TickAnim()
        {
            bool active = false;

            if (_opening)
            {
                float t = (float)_winSw.Elapsed.TotalMilliseconds / OpenAnimMs;
                if (t >= 1f)
                {
                    _opening = false;
                    _slideOffset = 0f;
                    Opacity = 1.0;
                    if (Top != _targetY || Height != _targetH)
                        Bounds = new Rectangle(Left, _targetY, Width, _targetH);
                }
                else
                {
                    float e = UiTheme.EaseOutCubic(t);
                    int curH = _startH + (int)Math.Round((_targetH - _startH) * e);
                    int curY = _openUp ? (_targetY + (_targetH - curH)) : _targetY;
                    _slideOffset = (1f - e) * (_openUp ? S(6) : -S(6));
                    Opacity = Math.Min(1.0, t / 0.55);
                    if (Top != curY || Height != curH)
                        Bounds = new Rectangle(Left, curY, Width, curH);
                    active = true;
                }
            }
            else if (_closing)
            {
                float t = (float)_winSw.Elapsed.TotalMilliseconds / CloseAnimMs;
                if (t >= 1f)
                {
                    _anim.Stop();
                    Opacity = 0;
                    Close();
                    return;
                }
                Opacity = _closeStartOpacity * (1.0 - UiTheme.EaseOutCubic(t));
                active = true;
            }

            for (int i = 0; i < _items.Count; i++)
            {
                if (_hv[i] != _hvTarget[i])
                {
                    float t = (float)_hvSw[i].Elapsed.TotalMilliseconds / HoverAnimMs;
                    if (t >= 1f) _hv[i] = _hvTarget[i];
                    else { _hv[i] = _hvFrom[i] + (_hvTarget[i] - _hvFrom[i]) * UiTheme.EaseOutCubic(t); active = true; }
                }
            }

            if (!active) _anim.Stop();
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && !_closing)
            {
                int i = ItemAt(e.Y);
                if (i >= 0) { BeginClose(i); return; }
            }
            base.OnMouseUp(e);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            if (!_closing && unchecked(Environment.TickCount - _shownAt) > 120)
                BeginClose(null);
            base.OnDeactivate(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_closing) return true;
            if (keyData == Keys.Escape) { BeginClose(null); return true; }
            if (keyData == Keys.Down)
            {
                int next = (_hi < 0) ? 0 : Math.Min(_items.Count - 1, _hi + 1);
                SetHighlight(next);
                return true;
            }
            if (keyData == Keys.Up)
            {
                int prev = (_hi < 0) ? _items.Count - 1 : Math.Max(0, _hi - 1);
                SetHighlight(prev);
                return true;
            }
            if ((keyData == Keys.Enter || keyData == Keys.Space) && _hi >= 0)
            {
                BeginClose(_hi);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            using (var b = new SolidBrush(_bg))
                g.FillRectangle(b, ClientRectangle);

            var state = g.Save();
            if (Math.Abs(_slideOffset) > 0.1f)
                g.TranslateTransform(0f, _slideOffset);

            int y = _pad;
            int pillRad = S(4);
            int textX = _pad + S(16);
            int textW = Math.Max(10, Width - textX - _pad - S(4));

            for (int i = 0; i < _items.Count; i++)
            {
                var rc = new Rectangle(_pad, y + S(1), Width - _pad * 2, _itemH - S(2));

                if (i == _sel)
                {
                    Color selFill = _dark ? Color.FromArgb(18, 255, 255, 255) : Color.FromArgb(12, 0, 0, 0);
                    using (var path = UiTheme.Round(rc, pillRad))
                    using (var b = new SolidBrush(selFill))
                        g.FillPath(b, path);
                }

                if (_hv[i] > 0.01f)
                {
                    using (var path = UiTheme.Round(rc, pillRad))
                    using (var b = new SolidBrush(Color.FromArgb((int)Math.Round(255 * _hv[i]), _hover)))
                        g.FillPath(b, path);
                }

                if (i == _sel)
                {
                    float barW = Math.Max(3f, 3f * _s);
                    float barH = Math.Max(12f, 16f * _s);
                    var barR = new RectangleF(_pad + S(2), y + (_itemH - barH) / 2f, barW, barH);
                    using (var barPath = UiTheme.RoundF(barR, barW / 2f))
                    using (var b = new SolidBrush(_accent))
                        g.FillPath(b, barPath);
                }

                TextRenderer.DrawText(g, _items[i], _font,
                    new Rectangle(textX, y, textW, _itemH),
                    _fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

                y += _itemH;
            }

            g.Restore(state);

            if (!_dwmChrome)
            {
                using (var pen = new Pen(_border))
                using (var borderPath = UiTheme.Round(new Rectangle(0, 0, Width - 1, Height - 1), S(5)))
                    g.DrawPath(pen, borderPath);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _anim.Stop();
                _anim.Dispose();
                _font.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
