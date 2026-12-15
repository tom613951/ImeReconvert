using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ImeReconvert
{
    // Windows 11 SettingsExpander：卡片头部可折叠，展开后显示多行（行间 1px 分隔线）
    internal sealed class SettingsCard : Panel
    {
        internal sealed class Row
        {
            public string Title = "";
            public string Description = "";
            public Control Right;
            public int RightW;
            public float Hover;
            public float HoverFrom;
            public float HoverTarget;
            public readonly Stopwatch HoverSw = new Stopwatch();
        }

        private const int HeaderLogical = 64;
        private const int RowLogical = 72;
        private const float ExpandAnimMs = 220f;
        private const float HoverAnimMs = 110f;

        private readonly bool _dark;
        private readonly List<Row> _rows = new List<Row>();
        private readonly Font _titleFont, _descFont;
        private readonly Color _fg, _desc, _bg, _bgHover, _border;
        private readonly System.Windows.Forms.Timer _hoverTimer;
        private readonly System.Windows.Forms.Timer _heightTimer;
        private int _hoverRow = -1;

        // Expander
        private bool _expander;
        private string _hdrTitle = "";
        private string _hdrDesc = "";
        private bool _expanded = true;
        private bool _hdrPressed;
        private float _hdrHoverVal, _hdrHoverFrom, _hdrHoverTarget;
        private readonly Stopwatch _hdrHoverSw = new Stopwatch();

        private float _expandProgress = 1f;
        private float _expandFrom = 1f;
        private float _expandTarget = 1f;
        private readonly Stopwatch _expandSw = new Stopwatch();

        public event EventHandler HeightChanged;

        public SettingsCard(bool dark)
        {
            _dark = dark;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            _titleFont = UiTheme.Font(10.5f, FontStyle.Bold);
            _descFont = UiTheme.Font(9f);
            _fg = dark ? UiTheme.DarkFg : UiTheme.LightFg;
            _desc = dark ? UiTheme.DarkHint : UiTheme.LightHint;
            _bg = dark ? UiTheme.CardBgDark : UiTheme.CardBgLight;
            _bgHover = dark ? UiTheme.CardHoverDark : UiTheme.CardHoverLight;
            _border = dark ? UiTheme.CardBorderDark : UiTheme.CardBorderLight;

            _hoverTimer = new System.Windows.Forms.Timer { Interval = 15 };
            _hoverTimer.Tick += (s, e) => TickHover();
            _heightTimer = new System.Windows.Forms.Timer { Interval = 15 };
            _heightTimer.Tick += (s, e) => TickHeight();
        }

        private int S(int v) => (int)Math.Round(v * (DeviceDpi / 96f));
        private int HeaderH => _expander ? S(HeaderLogical) : 0;

        public bool Expanded => _expanded;
        public int ExpectedHeaderHeight => HeaderH;
        public int ExpectedExpandedHeight => HeaderH + _rows.Count * S(RowLogical);

        public void EnableExpander(string title, string desc)
        {
            _expander = true;
            _hdrTitle = title;
            _hdrDesc = desc;
            _expandProgress = _expandFrom = _expandTarget = _expanded ? 1f : 0f;
            Height = ComputeHeight();
        }

        private int ComputeHeight()
        {
            return Math.Max(1, HeaderH + (int)Math.Round(_rows.Count * S(RowLogical) * _expandProgress));
        }

        public void AddRow(string title, string desc, int rightW, Control right)
        {
            var row = new Row { Title = title, Description = desc, Right = right, RightW = rightW };
            _rows.Add(row);
            if (right != null)
            {
                Controls.Add(right);
                HookChildMouseLeave(right);
            }
            if (!_heightTimer.Enabled)
            {
                _expandProgress = _expandFrom = _expandTarget = _expanded ? 1f : 0f;
                Height = ComputeHeight();
            }
            LayoutRows();
            UpdateRowVisibility();
            Invalidate();
        }

        private void HookChildMouseLeave(Control c)
        {
            c.MouseLeave += (s, e) =>
            {
                if (IsDisposed || !IsHandleCreated) return;
                if (!ClientRectangle.Contains(PointToClient(Cursor.Position)))
                    ClearAllHover();
            };
            foreach (Control child in c.Controls)
                HookChildMouseLeave(child);
        }

        public void ToggleExpanded() => SetExpanded(!_expanded);

        public void SetExpanded(bool value)
        {
            if (!_expander || _expanded == value) return;
            _expanded = value;
            _expandFrom = _expandProgress;
            _expandTarget = value ? 1f : 0f;
            _expandSw.Restart();
            foreach (var r in _rows)
            {
                if (r.Right == null) continue;
                r.Right.Enabled = _expanded;
            }
            UpdateRowVisibility();
            if (!_heightTimer.Enabled) _heightTimer.Start();
        }

        private void TickHeight()
        {
            float t = (float)_expandSw.Elapsed.TotalMilliseconds / ExpandAnimMs;
            if (t >= 1f)
            {
                _expandProgress = _expandTarget;
                _heightTimer.Stop();
            }
            else
            {
                _expandProgress = _expandFrom + (_expandTarget - _expandFrom) * UiTheme.EaseOutCubic(t);
            }

            Height = ComputeHeight();
            LayoutRows();
            UpdateRowVisibility();
            HeightChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }

        private void LayoutRows()
        {
            int rowH = S(RowLogical);
            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                if (r.Right == null) continue;
                int w = S(r.RightW);
                int h = r.Right.Height;
                int x = Width - S(16) - w;
                int y = HeaderH + i * rowH + (rowH - h) / 2;
                r.Right.SetBounds(x, y, w, h);
            }
        }

        private void UpdateRowVisibility()
        {
            foreach (var r in _rows)
            {
                if (r.Right == null) continue;
                bool vis = _expandProgress > 0.01f && (r.Right.Top + r.Right.Height <= Height - S(2));
                if (r.Right.Visible != vis) r.Right.Visible = vis;
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutRows();
            UpdateRowVisibility();
            Invalidate();
        }

        private int RowAt(int y)
        {
            if (!_expanded && _expandProgress < 0.05f) return -1;
            if (!_expander) return Math.Min(_rows.Count - 1, Math.Max(0, y / S(RowLogical)));
            if (y < HeaderH || y >= Height) return -1;
            int i = (y - HeaderH) / S(RowLogical);
            return (i >= 0 && i < _rows.Count) ? i : -1;
        }

        private void StartHeaderHover(float target)
        {
            if (_hdrHoverTarget == target) return;
            _hdrHoverFrom = _hdrHoverVal;
            _hdrHoverTarget = target;
            _hdrHoverSw.Restart();
            if (!_hoverTimer.Enabled) _hoverTimer.Start();
        }

        private void SetRowHover(int idx)
        {
            if (idx == _hoverRow) return;
            _hoverRow = idx;
            for (int i = 0; i < _rows.Count; i++)
            {
                float target = (i == idx) ? 1f : 0f;
                if (_rows[i].HoverTarget != target)
                {
                    _rows[i].HoverFrom = _rows[i].Hover;
                    _rows[i].HoverTarget = target;
                    _rows[i].HoverSw.Restart();
                }
            }
            if (!_hoverTimer.Enabled) _hoverTimer.Start();
        }

        private void ClearAllHover()
        {
            _hdrPressed = false;
            Cursor = Cursors.Default;
            StartHeaderHover(0f);
            SetRowHover(-1);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_expander && e.Y < HeaderH)
            {
                Cursor = Cursors.Hand;
                StartHeaderHover(1f);
                SetRowHover(-1);
            }
            else
            {
                Cursor = Cursors.Default;
                StartHeaderHover(0f);
                SetRowHover(RowAt(e.Y));
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (ClientRectangle.Contains(PointToClient(Cursor.Position)))
            {
                base.OnMouseLeave(e);
                return;
            }
            ClearAllHover();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (_expander && e.Button == MouseButtons.Left && e.Y < HeaderH)
                _hdrPressed = true;
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_hdrPressed && e.Button == MouseButtons.Left)
            {
                _hdrPressed = false;
                if (_expander && e.Y >= 0 && e.Y < HeaderH && e.X >= 0 && e.X < Width)
                    ToggleExpanded();
            }
            base.OnMouseUp(e);
        }

        private void TickHover()
        {
            bool active = false;

            if (_hdrHoverVal != _hdrHoverTarget)
            {
                float t = (float)_hdrHoverSw.Elapsed.TotalMilliseconds / HoverAnimMs;
                if (t >= 1f) _hdrHoverVal = _hdrHoverTarget;
                else { _hdrHoverVal = _hdrHoverFrom + (_hdrHoverTarget - _hdrHoverFrom) * UiTheme.EaseOutCubic(t); active = true; }
            }

            foreach (var r in _rows)
            {
                if (r.Hover != r.HoverTarget)
                {
                    float t = (float)r.HoverSw.Elapsed.TotalMilliseconds / HoverAnimMs;
                    if (t >= 1f) r.Hover = r.HoverTarget;
                    else { r.Hover = r.HoverFrom + (r.HoverTarget - r.HoverFrom) * UiTheme.EaseOutCubic(t); active = true; }
                }
            }

            if (!active) _hoverTimer.Stop();
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            var r = ClientRectangle;
            r.Width -= 1;
            r.Height -= 1;
            if (r.Width <= 1 || r.Height <= 1) return;

            using (var path = UiTheme.Round(r, S(4)))
            using (var b = new SolidBrush(_bg))
                g.FillPath(b, path);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            int headerH = HeaderH;

            if (_expander)
            {
                if (_hdrHoverVal > 0.01f)
                {
                    var hr = new Rectangle(S(4), S(4), Math.Max(1, Width - S(8)), Math.Max(1, headerH - S(8)));
                    using (var hp = UiTheme.Round(hr, S(4)))
                    using (var hb = new SolidBrush(Color.FromArgb((int)Math.Round(255 * _hdrHoverVal), _bgHover)))
                        g.FillPath(hb, hp);
                }

                TextRenderer.DrawText(g, _hdrTitle, _titleFont,
                    new Rectangle(S(16), S(12), Math.Max(10, Width - S(72)), S(20)), _fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(g, _hdrDesc, _descFont,
                    new Rectangle(S(16), S(36), Math.Max(10, Width - S(72)), S(20)), _desc,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

                float cx = Width - S(28);
                float cy = headerH / 2f;
                float angle = _expandProgress * 180f; // 180° = up (expanded), 0° = down (collapsed)
                UiTheme.DrawChevron(g, cx, cy, S(9), angle, _desc, 1.5f * (DeviceDpi / 96f));
            }

            if (Height > headerH + 2 && _rows.Count > 0)
            {
                var clipState = g.Save();
                try
                {
                    g.SetClip(new Rectangle(1, headerH, Math.Max(0, Width - 2), Math.Max(0, Height - headerH - 1)));

                    if (_expander)
                    {
                        using (var pen = new Pen(_border))
                            g.DrawLine(pen, S(16), headerH, Width - S(16), headerH);
                    }

                    int rowH = S(RowLogical);
                    for (int i = 0; i < _rows.Count; i++)
                    {
                        int y = headerH + i * rowH;
                        if (y >= Height) break;
                        var row = _rows[i];

                        if (row.Hover > 0.01f)
                        {
                            var hr = new Rectangle(S(4), y + S(4), Math.Max(1, Width - S(8)), Math.Max(1, rowH - S(8)));
                            using (var hp = UiTheme.Round(hr, S(4)))
                            using (var hb = new SolidBrush(Color.FromArgb((int)Math.Round(255 * row.Hover), _bgHover)))
                                g.FillPath(hb, hp);
                        }

                        int left = S(16);
                        int rightW = row.Right != null ? row.Right.Width + S(12) : 0;
                        int textW = Math.Max(10, Width - left * 2 - rightW);

                        TextRenderer.DrawText(g, row.Title, _titleFont,
                            new Rectangle(left, y + S(12), textW, S(20)), _fg,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                        TextRenderer.DrawText(g, row.Description, _descFont,
                            new Rectangle(left, y + S(36), textW, S(22)), _desc,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

                        if (i > 0)
                        {
                            using (var pen = new Pen(_border))
                                g.DrawLine(pen, S(16), y, Width - S(16), y);
                        }
                    }
                }
                finally
                {
                    g.Restore(clipState);
                }
            }

            var outer = ClientRectangle;
            outer.Width -= 1;
            outer.Height -= 1;
            if (outer.Width > 1 && outer.Height > 1)
            {
                using (var path = UiTheme.Round(outer, S(4)))
                using (var pen = new Pen(_border))
                    g.DrawPath(pen, path);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _hoverTimer.Stop();
                _hoverTimer.Dispose();
                _heightTimer.Stop();
                _heightTimer.Dispose();
                _titleFont.Dispose();
                _descFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // WinUI 3 ToggleSwitch：40×20，点击/拖动区分，EaseOutCubic 滑动与按压椭圆拉伸
    internal sealed class FluentToggleSwitch : Control
    {
        private readonly bool _dark;
        private bool _checked, _pressed, _dragging;
        private Point _downPt;
        private float _downX;

        private float _x, _fromX, _targetX;
        private float _hoverAmt, _hoverFrom, _hoverTarget;
        private float _pressAmt, _pressFrom, _pressTarget;

        private readonly Stopwatch _slideSw = new Stopwatch();
        private readonly Stopwatch _hoverSw = new Stopwatch();
        private readonly Stopwatch _pressSw = new Stopwatch();
        private readonly System.Windows.Forms.Timer _anim;

        private const float SlideMs = 160f;
        private const float HoverMs = 100f;
        private const float PressMs = 90f;

        public event EventHandler CheckedChanged;

        public FluentToggleSwitch(bool dark, bool initialChecked = false)
        {
            _dark = dark;
            _checked = initialChecked;
            _x = _fromX = _targetX = initialChecked ? 1f : 0f;

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.CheckButton;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;

            _anim = new System.Windows.Forms.Timer { Interval = 15 };
            _anim.Tick += (s, e) => TickAnim();
        }

        private float DpiScale => DeviceDpi / 96f;
        private float Pad => 4f * DpiScale;
        private float ThumbRestSize => Math.Max(6f, 12f * DpiScale);

        public float Position => _x;
        public bool IsAnimating => _anim.Enabled;

        public void SetCheckedImmediate(bool value)
        {
            _checked = value;
            _x = _fromX = _targetX = value ? 1f : 0f;
            _dragging = false;
            _pressed = false;
            Invalidate();
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Checked
        {
            get => _checked;
            set
            {
                if (_checked == value) return;
                _checked = value;
                StartSlide(value ? 1f : 0f);
                CheckedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private void StartSlide(float target)
        {
            _fromX = _x;
            _targetX = target;
            _slideSw.Restart();
            if (!_anim.Enabled) _anim.Start();
        }

        private void StartHover(float target)
        {
            if (_hoverTarget == target) return;
            _hoverFrom = _hoverAmt;
            _hoverTarget = target;
            _hoverSw.Restart();
            if (!_anim.Enabled) _anim.Start();
        }

        private void StartPress(float target)
        {
            if (_pressTarget == target) return;
            _pressFrom = _pressAmt;
            _pressTarget = target;
            _pressSw.Restart();
            if (!_anim.Enabled) _anim.Start();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            if (Enabled) StartHover(1f);
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            StartHover(0f);
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                _downPt = e.Location;
                _downX = _x;
                _pressed = true;
                _dragging = false;
                Capture = true;
                StartPress(1f);
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_pressed && Capture && Enabled)
            {
                int dx = e.X - _downPt.X;
                if (!_dragging && Math.Abs(dx) >= 4f * DpiScale)
                    _dragging = true;

                if (_dragging)
                {
                    float span = Math.Max(1f, (Width - 1) - ThumbRestSize - Pad * 2f);
                    _x = Math.Clamp(_downX + dx / span, 0f, 1f);
                    _fromX = _targetX = _x;
                    Invalidate();
                }
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_pressed && e.Button == MouseButtons.Left)
            {
                _pressed = false;
                Capture = false;
                StartPress(0f);

                bool newVal;
                if (_dragging)
                    newVal = _x >= 0.5f;
                else
                    newVal = ClientRectangle.Contains(e.Location) ? !_checked : _checked;

                _dragging = false;
                bool changed = newVal != _checked;
                _checked = newVal;
                StartSlide(newVal ? 1f : 0f);
                if (changed) CheckedChanged?.Invoke(this, EventArgs.Empty);
                Invalidate();
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            if (!Capture && _pressed)
            {
                _pressed = false;
                _dragging = false;
                StartPress(0f);
                Invalidate();
            }
            base.OnMouseCaptureChanged(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            if (!Enabled)
            {
                _pressed = false;
                _dragging = false;
                Capture = false;
                _hoverAmt = _hoverTarget = 0f;
                _pressAmt = _pressTarget = 0f;
            }
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Space || keyData == Keys.Enter) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
            {
                Checked = !Checked;
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        private void TickAnim()
        {
            bool active = false;

            if (!_dragging && _x != _targetX)
            {
                float t = (float)_slideSw.Elapsed.TotalMilliseconds / SlideMs;
                if (t >= 1f) _x = _targetX;
                else { _x = _fromX + (_targetX - _fromX) * UiTheme.EaseOutCubic(t); active = true; }
            }

            if (_hoverAmt != _hoverTarget)
            {
                float t = (float)_hoverSw.Elapsed.TotalMilliseconds / HoverMs;
                if (t >= 1f) _hoverAmt = _hoverTarget;
                else { _hoverAmt = _hoverFrom + (_hoverTarget - _hoverFrom) * UiTheme.EaseOutCubic(t); active = true; }
            }

            if (_pressAmt != _pressTarget)
            {
                float t = (float)_pressSw.Elapsed.TotalMilliseconds / PressMs;
                if (t >= 1f) _pressAmt = _pressTarget;
                else { _pressAmt = _pressFrom + (_pressTarget - _pressFrom) * UiTheme.EaseOutCubic(t); active = true; }
            }

            if (!active) _anim.Stop();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float p = Math.Clamp(_x, 0f, 1f);
            float h = Math.Max(8f, Height - 1f);
            float w = Math.Max(12f, Width - 1f);
            var trackR = new RectangleF(0f, 0f, w, h);

            if (!Enabled)
            {
                Color offBg = _dark ? Color.FromArgb(18, 255, 255, 255) : Color.FromArgb(12, 0, 0, 0);
                Color offStroke = _dark ? Color.FromArgb(85, 85, 85) : Color.FromArgb(185, 185, 185);
                Color onBg = _dark ? Color.FromArgb(72, 72, 72) : Color.FromArgb(195, 195, 195);
                Color fill = UiTheme.Lerp(offBg, onBg, p);

                using (var path = UiTheme.RoundF(trackR, h / 2f))
                {
                    using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                    if (p < 0.99f)
                    {
                        using (var pen = new Pen(Color.FromArgb((int)Math.Round(255 * (1f - p)), offStroke), 1f))
                            g.DrawPath(pen, path);
                    }
                }

                float thumbSize = ThumbRestSize;
                float span = Math.Max(1f, w - Pad * 2f - thumbSize);
                float kx = Pad + span * p;
                float ky = (h - thumbSize) / 2f;
                Color disThumb = _dark ? Color.FromArgb(125, 125, 125) : Color.FromArgb(160, 160, 160);
                using (var b = new SolidBrush(disThumb))
                    g.FillEllipse(b, kx, ky, thumbSize, thumbSize);
                return;
            }

            Color offIdle = _dark ? Color.FromArgb(18, 255, 255, 255) : Color.FromArgb(12, 0, 0, 0);
            Color offHov = _dark ? Color.FromArgb(28, 255, 255, 255) : Color.FromArgb(22, 0, 0, 0);
            Color offPress = _dark ? Color.FromArgb(38, 255, 255, 255) : Color.FromArgb(32, 0, 0, 0);
            Color offFill = UiTheme.Lerp(UiTheme.Lerp(offIdle, offHov, _hoverAmt), offPress, _pressAmt);

            Color onIdle = _dark ? UiTheme.AccentDark : UiTheme.Accent;
            Color onHov = _dark ? UiTheme.AccentDarkHover : UiTheme.AccentHover;
            Color onPress = _dark ? UiTheme.AccentDarkPress : UiTheme.AccentPress;
            Color onFill = UiTheme.Lerp(UiTheme.Lerp(onIdle, onHov, _hoverAmt), onPress, _pressAmt);

            Color trackFill = UiTheme.Lerp(offFill, onFill, p);

            Color strokeIdle = _dark ? Color.FromArgb(158, 158, 158) : Color.FromArgb(95, 95, 95);
            Color strokeHov = _dark ? Color.FromArgb(184, 184, 184) : Color.FromArgb(69, 69, 69);
            Color strokeColor = UiTheme.Lerp(strokeIdle, strokeHov, _hoverAmt);
            int strokeAlpha = (int)Math.Round(255 * (1f - p));

            using (var path = UiTheme.RoundF(trackR, h / 2f))
            {
                using (var b = new SolidBrush(trackFill)) g.FillPath(b, path);
                if (strokeAlpha > 2)
                {
                    using (var pen = new Pen(Color.FromArgb(strokeAlpha, strokeColor), Math.Max(1f, DpiScale)))
                        g.DrawPath(pen, path);
                }
            }

            // WinUI 3 滑块：静息 12px → 悬停/按压 14px → 按压横向微拉伸至 17px
            float grow = Math.Max(_hoverAmt, _pressAmt);
            float thumbH = ThumbRestSize + (2f * DpiScale) * grow;
            float thumbW = thumbH + (3f * DpiScale) * _pressAmt;
            float pad = Math.Max(2f * DpiScale, (h - thumbH) / 2f);
            // 保持静息 pad 与对齐一致：在静息态 pad=(h-thumbRest)/2≈4px，悬停略向边界靠拢 1px
            float activeSpan = Math.Max(1f, w - pad * 2f - thumbW);
            float thumbX = pad + activeSpan * p;
            float thumbY = (h - thumbH) / 2f;

            Color offThumb = _dark ? Color.FromArgb(208, 208, 208) : Color.FromArgb(92, 92, 92);
            Color onThumb = _dark ? Color.Black : Color.White;
            Color thumbColor = UiTheme.Lerp(offThumb, onThumb, p);

            using (var thumbPath = UiTheme.RoundF(new RectangleF(thumbX, thumbY, thumbW, thumbH), thumbH / 2f))
            using (var b = new SolidBrush(thumbColor))
                g.FillPath(b, thumbPath);

            if (Focused)
            {
                Color focusColor = p >= 0.5f ? (_dark ? Color.Black : Color.White) : (_dark ? UiTheme.AccentDark : UiTheme.Accent);
                using (var fp = new Pen(focusColor, Math.Max(1f, DpiScale)))
                using (var freq = UiTheme.RoundF(RectangleF.Inflate(trackR, -1.5f, -1.5f), Math.Max(1f, (h - 3f) / 2f)))
                    g.DrawPath(fp, freq);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _anim.Stop();
                _anim.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
