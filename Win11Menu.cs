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
    internal enum IconKind { None, Settings, Info, Log, Config, Exit }

    // ---------------- Win11 风格托盘菜单（无弹出展开动画，瞬时呈现） ----------------
    internal sealed class Win11MenuItem
    {
        public string Text = "";
        public string Hint = "";
        public bool Checked;
        public bool IsSep;
        public bool IsToggle;
        public IconKind Icon = IconKind.None;
        public Action Act;

        public static Win11MenuItem Sep() => new Win11MenuItem { IsSep = true };
    }

    internal sealed class Win11MenuForm : Form
    {
        private readonly List<Win11MenuItem> _items;
        private readonly bool _dark;
        private readonly float _s;
        private readonly int _padX, _itemH, _sepGap, _radius, _iconSlot;
        private readonly Font _font, _hintFont, _iconFont;
        private readonly bool _iconFontOk;
        private readonly Color _bg, _fg, _hint, _hoverColor, _sep, _border;
        private readonly Color _accent, _accentDark;

        private readonly float[] _hv;
        private readonly float[] _hvFrom;
        private readonly float[] _hvTarget;
        private readonly Stopwatch[] _hvSw;

        private readonly float[] _togglePos;
        private readonly float[] _toggleFrom;
        private readonly float[] _toggleTarget;
        private readonly Stopwatch[] _toggleSw;

        private readonly System.Windows.Forms.Timer _anim;
        private int _hover = -1;
        private int _shownAt;
        private bool _dwmChrome;

        private const float HoverAnimMs = 100f;
        private const float ToggleAnimMs = 150f;

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        public Win11MenuForm(List<Win11MenuItem> items)
        {
            _items = items;
            _dark = UiTheme.Dark();
            _s = DeviceDpi / 96f;

            _padX = S(10);
            _itemH = S(32);
            _sepGap = S(9);
            _radius = S(6);
            _iconSlot = S(36);

            _bg = _dark ? UiTheme.CardBgDark : Color.FromArgb(249, 249, 249);
            _fg = _dark ? Color.FromArgb(245, 245, 245) : Color.FromArgb(26, 26, 26);
            _hint = _dark ? Color.FromArgb(160, 160, 160) : Color.FromArgb(110, 110, 110);
            _hoverColor = _dark ? UiTheme.CardHoverDark : Color.FromArgb(236, 236, 236);
            _sep = _dark ? Color.FromArgb(72, 72, 72) : Color.FromArgb(226, 226, 226);
            _border = _dark ? UiTheme.CardBorderDark : UiTheme.CardBorderLight;
            _accent = UiTheme.Accent;
            _accentDark = UiTheme.AccentDark;

            _font = UiTheme.Font(10.5f);
            _hintFont = UiTheme.Font(9f);
            _iconFont = MakeIconFont(11f, out _iconFontOk);

            int n = items.Count;
            _hv = new float[n];
            _hvFrom = new float[n];
            _hvTarget = new float[n];
            _hvSw = new Stopwatch[n];

            _togglePos = new float[n];
            _toggleFrom = new float[n];
            _toggleTarget = new float[n];
            _toggleSw = new Stopwatch[n];

            for (int i = 0; i < n; i++)
            {
                _hvSw[i] = new Stopwatch();
                _toggleSw[i] = new Stopwatch();
                float tv = items[i].Checked ? 1f : 0f;
                _togglePos[i] = _toggleFrom[i] = _toggleTarget[i] = tv;
            }

            _anim = new System.Windows.Forms.Timer { Interval = 15 };
            _anim.Tick += (s, e) => TickAnim();

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = _bg;
            DoubleBuffered = true;
            KeyPreview = true;
            Opacity = 1.0;

            int w = S(160);
            foreach (var it in _items)
            {
                if (it.IsSep) continue;
                int tw = _iconSlot + _padX * 2
                       + TextRenderer.MeasureText(it.Text, _font).Width
                       + (string.IsNullOrEmpty(it.Hint) ? 0 : TextRenderer.MeasureText(it.Hint, _hintFont).Width + S(24));
                if (tw > w) w = tw;
            }
            Width = w;
            int h = _padX * 2;
            foreach (var it in _items) h += it.IsSep ? _sepGap : _itemH;
            Height = h;

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        }

        private int S(int v) => (int)Math.Round(v * _s);

        private static Font MakeIconFont(float size, out bool ok)
        {
            foreach (var name in new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" })
            {
                try
                {
                    var f = new Font(name, size, FontStyle.Regular);
                    if (f.Name == name) { ok = true; return f; }
                    f.Dispose();
                }
                catch { }
            }
            ok = false;
            return new Font("Segoe UI", size);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return cp;
            }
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
            using (var path = UiTheme.Round(new Rectangle(0, 0, Width, Height), _radius))
            {
                var old = Region;
                Region = new Region(path);
                old?.Dispose();
            }
        }

        public void ShowAt(Point p)
        {
            var wa = Screen.FromPoint(p).WorkingArea;
            int gap = S(4);
            int x = p.X;
            if (x + Width > wa.Right - gap) x = wa.Right - Width - gap;
            if (x < wa.Left + gap) x = wa.Left + gap;

            int y = (p.Y + Height <= wa.Bottom - gap)
                ? Math.Max(wa.Top + gap, p.Y)
                : Math.Max(wa.Top + gap, p.Y - Height - S(2));

            Location = new Point(x, y);
            _shownAt = Environment.TickCount;
            Show();
            SetForegroundWindow(Handle);
            Activate();
        }

        private int ItemAt(int y)
        {
            int cur = _padX;
            for (int i = 0; i < _items.Count; i++)
            {
                int h = _items[i].IsSep ? _sepGap : _itemH;
                if (y >= cur && y < cur + h) return _items[i].IsSep ? -1 : i;
                cur += h;
            }
            return -1;
        }

        private void SetHover(int idx)
        {
            if (idx == _hover) return;
            _hover = idx;
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].IsSep) continue;
                float target = (i == _hover) ? 1f : 0f;
                if (_hvTarget[i] != target)
                {
                    _hvFrom[i] = _hv[i];
                    _hvTarget[i] = target;
                    _hvSw[i].Restart();
                }
            }
            if (!_anim.Enabled) _anim.Start();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            SetHover(ItemAt(e.Y));
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            SetHover(-1);
            base.OnMouseLeave(e);
        }

        private void TickAnim()
        {
            bool active = false;
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].IsSep) continue;

                if (_hv[i] != _hvTarget[i])
                {
                    float t = (float)_hvSw[i].Elapsed.TotalMilliseconds / HoverAnimMs;
                    if (t >= 1f) _hv[i] = _hvTarget[i];
                    else { _hv[i] = _hvFrom[i] + (_hvTarget[i] - _hvFrom[i]) * UiTheme.EaseOutCubic(t); active = true; }
                }

                if (_items[i].IsToggle && _togglePos[i] != _toggleTarget[i])
                {
                    float t = (float)_toggleSw[i].Elapsed.TotalMilliseconds / ToggleAnimMs;
                    if (t >= 1f) _togglePos[i] = _toggleTarget[i];
                    else { _togglePos[i] = _toggleFrom[i] + (_toggleTarget[i] - _toggleFrom[i]) * UiTheme.EaseOutCubic(t); active = true; }
                }
            }
            if (!active) _anim.Stop();
            Invalidate();
        }

        private void ActivateItem(int idx)
        {
            if (idx < 0 || idx >= _items.Count || _items[idx].IsSep) return;
            var it = _items[idx];
            if (it.IsToggle)
            {
                it.Checked = !it.Checked;
                _toggleFrom[idx] = _togglePos[idx];
                _toggleTarget[idx] = it.Checked ? 1f : 0f;
                _toggleSw[idx].Restart();
                if (!_anim.Enabled) _anim.Start();
                try { it.Act?.Invoke(); } catch { }
                Invalidate();
                return;
            }
            var act = it.Act;
            Close();
            if (act != null)
            {
                try { act.Invoke(); } catch { }
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                int idx = ItemAt(e.Y);
                if (idx >= 0) { ActivateItem(idx); return; }
            }
            base.OnMouseUp(e);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            if (unchecked(Environment.TickCount - _shownAt) > 150)
                Close();
            base.OnDeactivate(e);
        }

        private int NextNonSep(int start, int dir)
        {
            int n = _items.Count;
            if (n == 0) return -1;
            int idx = start;
            for (int step = 0; step < n; step++)
            {
                idx = (idx + dir + n) % n;
                if (!_items[idx].IsSep) return idx;
            }
            return -1;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Close(); return true; }
            if (keyData == Keys.Down)
            {
                int next = _hover < 0 ? NextNonSep(-1, 1) : NextNonSep(_hover, 1);
                SetHover(next);
                return true;
            }
            if (keyData == Keys.Up)
            {
                int prev = _hover < 0 ? NextNonSep(0, -1) : NextNonSep(_hover, -1);
                SetHover(prev);
                return true;
            }
            if ((keyData == Keys.Enter || keyData == Keys.Space) && _hover >= 0)
            {
                ActivateItem(_hover);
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

            int y = _padX;
            for (int i = 0; i < _items.Count; i++)
            {
                var it = _items[i];
                if (it.IsSep)
                {
                    int ly = y + _sepGap / 2;
                    using (var pen = new Pen(_sep))
                        g.DrawLine(pen, _padX + S(6), ly, Width - _padX - S(6), ly);
                    y += _sepGap;
                    continue;
                }

                if (_hv[i] > 0.01f)
                {
                    var rc = new Rectangle(_padX, y + S(1), Width - _padX * 2, _itemH - S(2));
                    using (var path = UiTheme.Round(rc, _radius))
                    using (var b = new SolidBrush(Color.FromArgb((int)Math.Round(255 * _hv[i]), _hoverColor)))
                        g.FillPath(b, path);
                }

                int slotX = _padX + S(3);
                DrawLead(g, it, i, slotX, y);

                int tx = _padX + _iconSlot;
                int tw = Width - tx - _padX;
                TextRenderer.DrawText(g, it.Text, _font,
                    new Rectangle(tx, y, tw, _itemH),
                    _fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);

                if (!string.IsNullOrEmpty(it.Hint))
                {
                    TextRenderer.DrawText(g, it.Hint, _hintFont,
                        new Rectangle(tx, y, tw, _itemH),
                        _hint, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix);
                }
                y += _itemH;
            }

            if (!_dwmChrome)
            {
                using (var pen = new Pen(_border))
                using (var borderPath = UiTheme.Round(new Rectangle(0, 0, Width - 1, Height - 1), _radius))
                    g.DrawPath(pen, borderPath);
            }
        }

        // 左侧：WinUI 3 胶囊开关 或 Fluent 图标
        private void DrawLead(Graphics g, Win11MenuItem it, int index, int slotX, int itemY)
        {
            if (it.IsToggle)
            {
                float p = Math.Clamp(_togglePos[index], 0f, 1f);
                float sw = 30f * _s;
                float sh = 16f * _s;
                float x = slotX + 1f * _s;
                float yy = itemY + (_itemH - sh) / 2f;
                var trackR = new RectangleF(x, yy, sw, sh);

                Color offFill = _dark ? Color.FromArgb(18, 255, 255, 255) : Color.FromArgb(12, 0, 0, 0);
                Color onFill = _dark ? _accentDark : _accent;
                Color fill = UiTheme.Lerp(offFill, onFill, p);
                Color offStroke = _dark ? Color.FromArgb(158, 158, 158) : Color.FromArgb(95, 95, 95);
                int strokeAlpha = (int)Math.Round(255 * (1f - p));

                using (var path = UiTheme.RoundF(trackR, sh / 2f))
                {
                    using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                    if (strokeAlpha > 2)
                    {
                        using (var pen = new Pen(Color.FromArgb(strokeAlpha, offStroke), Math.Max(1f, _s)))
                            g.DrawPath(pen, path);
                    }
                }

                float kr = 10f * _s;
                float pad = 3f * _s;
                float span = Math.Max(1f, sw - pad * 2f - kr);
                float kx = x + pad + span * p;
                float ky = yy + (sh - kr) / 2f;
                Color offThumb = _dark ? Color.FromArgb(208, 208, 208) : Color.FromArgb(92, 92, 92);
                Color onThumb = _dark ? Color.Black : Color.White;
                using (var b = new SolidBrush(UiTheme.Lerp(offThumb, onThumb, p)))
                    g.FillEllipse(b, kx, ky, kr, kr);
                return;
            }

            if (!_iconFontOk || it.Icon == IconKind.None) return;

            string glyph;
            switch (it.Icon)
            {
                case IconKind.Settings: glyph = "\uE713"; break;
                case IconKind.Info: glyph = "\uE946"; break;
                case IconKind.Log: glyph = "\uE8A5"; break;
                case IconKind.Config: glyph = "\uE8E5"; break;
                case IconKind.Exit: glyph = "\uE7E8"; break;
                default: return;
            }
            var rc = new Rectangle(slotX, itemY, S(16), _itemH);
            TextRenderer.DrawText(g, glyph, _iconFont, rc, _fg,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _anim.Stop();
                _anim.Dispose();
                _font.Dispose();
                _hintFont.Dispose();
                _iconFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
