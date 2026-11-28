using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MacVMStudio
{
    public class AppConfig
    {
        public string Lang = "vi"; // "vi" or "en"
        public string Mode = "native";
        public string VmName = "macos-vm";
        public string MacOS = "tahoe";
        public string InstallSource = "online"; // "online", "offline", "local_installer", "existing_disk"
        public string LocalImagePath = "";
        public string DiskImportMode = "copy"; // "copy" or "in-place"
        public bool OfflineDisableNet = true;
        public string GpuName = "";
        public int Cores = 16;
        public int RamGB = 32;
        public int DiskGB = 128;
        public string Resolution = "3840x2160";
        public int Displays = 1;
        public bool Borderless = false;
        public string ActivePreset = ""; // "" (default dark), "rec", or "max"
        public string Smbios = "iMac20,1";
        public string BootArgs = "keepsyms=1 tlbto_us=0 vti=9";
        public bool PinPCores = true;
        public bool DisableSip = true;
        public bool PassRealSmbiosRam = true;
        public bool PassRealCpuName = true;
        public bool GrabKeyboard = true;
        public bool PcMouseMode = true;
        public bool BlockAutoUpdate = true;
        public bool LowLatencyAudio = true;
    }

    internal static class MacTheme
    {
        public static readonly Color Canvas = Color.FromArgb(20, 20, 23);
        public static readonly Color Toolbar = Color.FromArgb(28, 28, 33);
        public static readonly Color SetupBar = Color.FromArgb(25, 25, 30);
        public static readonly Color Footer = Color.FromArgb(24, 24, 29);
        public static readonly Color Card = Color.FromArgb(32, 32, 38);
        public static readonly Color CardBorder = Color.FromArgb(50, 50, 58);
        public static readonly Color Divider = Color.FromArgb(45, 45, 53);
        public static readonly Color Input = Color.FromArgb(42, 42, 50);
        public static readonly Color ConsoleBg = Color.FromArgb(16, 16, 20);

        public static readonly Color Blue = Color.FromArgb(10, 132, 255);
        public static readonly Color Green = Color.FromArgb(48, 209, 88);
        public static readonly Color Red = Color.FromArgb(255, 69, 58);
        public static readonly Color Amber = Color.FromArgb(255, 159, 10);
        public static readonly Color Indigo = Color.FromArgb(94, 92, 230);
        public static readonly Color Teal = Color.FromArgb(50, 173, 230);
        public static readonly Color NeutralBtn = Color.FromArgb(48, 48, 56);
        public static readonly Color NeutralBorder = Color.FromArgb(68, 68, 78);

        public static readonly Color TextPrimary = Color.FromArgb(245, 245, 247);
        public static readonly Color TextSecondary = Color.FromArgb(166, 166, 176);
        public static readonly Color TextMuted = Color.FromArgb(118, 118, 130);

        public static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Max(2, radius * 2);
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static Color Adjust(Color c, int delta)
        {
            int r = Math.Max(0, Math.Min(255, c.R + delta));
            int g = Math.Max(0, Math.Min(255, c.G + delta));
            int b = Math.Max(0, Math.Min(255, c.B + delta));
            return Color.FromArgb(c.A, r, g, b);
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public static void ApplyDarkTitleBar(IntPtr handle)
        {
            try
            {
                int dark = 1;
                if (DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int)) != 0)
                    DwmSetWindowAttribute(handle, 19, ref dark, sizeof(int));
                int cap = (Toolbar.B << 16) | (Toolbar.G << 8) | Toolbar.R;
                DwmSetWindowAttribute(handle, 35, ref cap, sizeof(int));
            }
            catch { }
        }
    }

    internal class MacCard : Panel
    {
        public int Radius = 12;
        public Color FillColor = MacTheme.Card;
        public Color BorderColor = MacTheme.CardBorder;

        public MacCard()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            BackColor = MacTheme.Canvas;
        }

        protected override void OnControlAdded(ControlEventArgs e)
        {
            base.OnControlAdded(e);
            if (e.Control is Label)
                e.Control.BackColor = FillColor;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = MacTheme.RoundedRect(rect, Radius))
            using (var fill = new SolidBrush(FillColor))
            using (var pen = new Pen(BorderColor, 1f))
            {
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(pen, path);
            }
        }
    }

    internal class MacButton : Control
    {
        public Color FillColor = MacTheme.NeutralBtn;
        public Color BorderColor = Color.Transparent;
        public int Radius = 8;
        private bool _hover;
        private bool _down;

        public MacButton()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = MacTheme.TextPrimary;
            Font = new Font("Segoe UI Semibold", 8.75f, FontStyle.Bold);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color bg = !Enabled ? Color.FromArgb(38, 38, 44)
                     : _down ? MacTheme.Adjust(FillColor, -18)
                     : _hover ? MacTheme.Adjust(FillColor, 16)
                     : FillColor;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = MacTheme.RoundedRect(rect, Radius))
            using (var brush = new SolidBrush(bg))
            {
                e.Graphics.FillPath(brush, path);
                if (BorderColor != Color.Transparent)
                {
                    using (var pen = new Pen(_hover ? MacTheme.Adjust(BorderColor, 20) : BorderColor, 1f))
                        e.Graphics.DrawPath(pen, path);
                }
            }
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(4, 0, Width - 8, Height),
                Enabled ? ForeColor : MacTheme.TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    internal class MacStatusPill : Control
    {
        public Color DotColor = MacTheme.Amber;

        public MacStatusPill()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = MacTheme.TextPrimary;
            Font = new Font("Segoe UI Semibold", 8.25f, FontStyle.Bold);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            int rad = Height / 2;
            Color bg = Color.FromArgb(40, DotColor.R, DotColor.G, DotColor.B);
            Color bd = Color.FromArgb(95, DotColor.R, DotColor.G, DotColor.B);
            using (var path = MacTheme.RoundedRect(rect, rad))
            using (var brush = new SolidBrush(bg))
            using (var pen = new Pen(bd, 1f))
            {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(pen, path);
            }
            int dotSize = 7;
            int dy = (Height - dotSize) / 2;
            using (var dotBrush = new SolidBrush(DotColor))
                e.Graphics.FillEllipse(dotBrush, 10, dy, dotSize, dotSize);
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(22, 0, Width - 26, Height),
                ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    internal class MacSegmentedControl : Control
    {
        private string[] _items = new[] { "A", "B" };
        private int _selectedIndex;
        private int _hoverIndex = -1;
        public Color ActiveFill = MacTheme.Blue;
        public event EventHandler SelectedIndexChanged;

        public string[] Items
        {
            get { return _items; }
            set { _items = value ?? new string[0]; Invalidate(); }
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                if (value < 0 || value >= _items.Length || value == _selectedIndex) return;
                _selectedIndex = value;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        public MacSegmentedControl()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold);
            Cursor = Cursors.Hand;
        }

        private int HitIndex(int x)
        {
            if (_items.Length == 0) return -1;
            int idx = (int)((double)x / Width * _items.Length);
            return Math.Max(0, Math.Min(_items.Length - 1, idx));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = HitIndex(e.X);
            if (h != _hoverIndex) { _hoverIndex = h; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverIndex = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) SelectedIndex = HitIndex(e.X);
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var outer = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var bgPath = MacTheme.RoundedRect(outer, 8))
            using (var bgBrush = new SolidBrush(Color.FromArgb(24, 24, 29)))
            using (var bdPen = new Pen(MacTheme.CardBorder, 1f))
            {
                e.Graphics.FillPath(bgBrush, bgPath);
                e.Graphics.DrawPath(bdPen, bgPath);
            }
            if (_items.Length == 0) return;
            float segW = (Width - 6f) / _items.Length;
            for (int i = 0; i < _items.Length; i++)
            {
                var r = new Rectangle((int)(3 + i * segW), 3, (int)Math.Round(segW), Height - 6);
                if (i == _selectedIndex)
                {
                    using (var thumb = MacTheme.RoundedRect(r, 6))
                    using (var tb = new SolidBrush(ActiveFill))
                        e.Graphics.FillPath(tb, thumb);
                }
                else if (i == _hoverIndex)
                {
                    using (var thumb = MacTheme.RoundedRect(r, 6))
                    using (var tb = new SolidBrush(Color.FromArgb(38, 38, 46)))
                        e.Graphics.FillPath(tb, thumb);
                }
                Color fg = i == _selectedIndex ? Color.White : MacTheme.TextSecondary;
                TextRenderer.DrawText(e.Graphics, _items[i], Font, r, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }

    internal class MacToggleSwitch : Control
    {
        private bool _checked;
        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        public MacToggleSwitch()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            Size = new Size(40, 21);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }

        protected override void OnClick(EventArgs e)
        {
            Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color track = _checked ? MacTheme.Green : Color.FromArgb(62, 62, 72);
            using (var p = MacTheme.RoundedRect(r, Height / 2))
            using (var b = new SolidBrush(track))
                e.Graphics.FillPath(b, p);
            int pad = 2;
            int knob = Height - pad * 2 - 1;
            int kx = _checked ? Width - knob - pad - 1 : pad;
            using (var kb = new SolidBrush(Color.White))
                e.Graphics.FillEllipse(kb, kx, pad, knob, knob);
        }
    }

    internal class MacStepper : Control
    {
        private int _min = 1, _max = 100, _val = 1, _step = 1;
        public string Suffix = "";
        private MacButton _btnMinus, _btnPlus;
        public event EventHandler ValueChanged;

        public int Minimum { get { return _min; } set { _min = value; if (_val < _min) Value = _min; } }
        public int Maximum { get { return _max; } set { _max = Math.Max(_min, value); if (_val > _max) Value = _max; } }
        public int Increment { get { return _step; } set { _step = Math.Max(1, value); } }

        public int Value
        {
            get { return _val; }
            set
            {
                int nv = Math.Max(_min, Math.Min(_max, value));
                if (nv == _val) { Invalidate(); return; }
                _val = nv;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        public MacStepper()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            Size = new Size(124, 28);
            BackColor = Color.Transparent;

            _btnMinus = new MacButton { Text = "−", Size = new Size(26, 22), Radius = 6, FillColor = Color.FromArgb(56, 56, 66) };
            _btnPlus = new MacButton { Text = "+", Size = new Size(26, 22), Radius = 6, FillColor = Color.FromArgb(56, 56, 66) };
            _btnMinus.Click += (s, e) => Value = _val - _step;
            _btnPlus.Click += (s, e) => Value = _val + _step;
            Controls.Add(_btnMinus);
            Controls.Add(_btnPlus);
            LayoutButtons();
        }

        private void LayoutButtons()
        {
            if (_btnMinus == null || _btnPlus == null) return;
            _btnMinus.Location = new Point(3, (Height - _btnMinus.Height) / 2);
            _btnPlus.Location = new Point(Width - _btnPlus.Width - 3, (Height - _btnPlus.Height) / 2);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutButtons();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var p = MacTheme.RoundedRect(r, 8))
            using (var b = new SolidBrush(MacTheme.Input))
            using (var pen = new Pen(MacTheme.CardBorder, 1f))
            {
                e.Graphics.FillPath(b, p);
                e.Graphics.DrawPath(pen, p);
            }
            string txt = _val + (string.IsNullOrEmpty(Suffix) ? "" : " " + Suffix);
            using (var f = new Font("Segoe UI Semibold", 8.75f, FontStyle.Bold))
            {
                TextRenderer.DrawText(e.Graphics, txt, f, new Rectangle(30, 0, Width - 60, Height),
                    MacTheme.TextPrimary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }

    internal class MacAppIcon : Control
    {
        public MacAppIcon()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            Size = new Size(34, 34);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var p = MacTheme.RoundedRect(r, 8))
            using (var br = new LinearGradientBrush(r, MacTheme.Blue, MacTheme.Indigo, 45f))
                e.Graphics.FillPath(br, p);
            using (var f = new Font("Segoe UI Semibold", 13f, FontStyle.Bold))
                TextRenderer.DrawText(e.Graphics, "M", f, r, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    internal class MacProgressBar : Control
    {
        private int _val;
        public bool Indeterminate;
        public bool PulseActive;
        public float AnimPhase;
        public Color BarColor = MacTheme.Blue;

        public int Value
        {
            get { return _val; }
            set
            {
                int v = Math.Max(0, Math.Min(100, value));
                if (v != _val) { _val = v; Invalidate(); }
            }
        }

        public MacProgressBar()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            Size = new Size(400, 10);
            BackColor = Color.FromArgb(24, 24, 30);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int h = Math.Max(6, Height - 1);
            int rad = Math.Max(3, h / 2);
            var track = new Rectangle(0, 0, Width - 1, h);
            using (var tp = MacTheme.RoundedRect(track, rad))
            using (var tb = new SolidBrush(Color.FromArgb(40, 40, 50)))
                g.FillPath(tb, tp);

            if (Indeterminate)
            {
                int segW = Math.Max(46, Width / 4);
                int travel = Width + segW;
                int x = (int)((AnimPhase % 1.0f) * travel) - segW;
                using (var tp = MacTheme.RoundedRect(track, rad))
                {
                    g.SetClip(tp);
                    var seg = new Rectangle(x, 0, segW, h);
                    using (var br = new LinearGradientBrush(seg, Color.FromArgb(30, BarColor), BarColor, 0f))
                    {
                        var cb = new ColorBlend
                        {
                            Colors = new[] { Color.FromArgb(0, BarColor), BarColor, Color.FromArgb(220, Color.White), BarColor, Color.FromArgb(0, BarColor) },
                            Positions = new[] { 0f, 0.3f, 0.5f, 0.7f, 1f }
                        };
                        br.InterpolationColors = cb;
                        g.FillRectangle(br, seg);
                    }
                    g.ResetClip();
                }
            }
            else if (_val > 0)
            {
                int fw = Math.Max(h, (int)Math.Round((Width - 1) * (_val / 100.0)));
                var fillRect = new Rectangle(0, 0, Math.Min(Width - 1, fw), h);
                using (var fp = MacTheme.RoundedRect(fillRect, rad))
                using (var fb = new LinearGradientBrush(fillRect, BarColor, MacTheme.Adjust(BarColor, 26), 0f))
                {
                    g.FillPath(fb, fp);
                    if (PulseActive && fw > 24)
                    {
                        g.SetClip(fp);
                        int sw = 48;
                        int sx = (int)((AnimPhase % 1.0f) * (fw + sw)) - sw;
                        var shim = new Rectangle(sx, 0, sw, h);
                        using (var sb = new LinearGradientBrush(shim, Color.FromArgb(0, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 0f))
                        {
                            sb.InterpolationColors = new ColorBlend
                            {
                                Colors = new[] { Color.FromArgb(0, 255, 255, 255), Color.FromArgb(110, 255, 255, 255), Color.FromArgb(0, 255, 255, 255) },
                                Positions = new[] { 0f, 0.5f, 1f }
                            };
                            g.FillRectangle(sb, shim);
                        }
                        g.ResetClip();
                    }
                }
            }
        }
    }

    internal class MacDarkRadio : Control
    {
        private bool _checked;
        private bool _hover;
        public string SubText = "";
        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                if (_checked && Parent != null)
                {
                    foreach (Control c in Parent.Controls)
                    {
                        var r = c as MacDarkRadio;
                        if (r != null && r != this && r._checked)
                        {
                            r._checked = false;
                            r.Invalidate();
                        }
                    }
                }
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        public MacDarkRadio()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI Semibold", 8.75f, FontStyle.Bold);
            Size = new Size(500, 40);
            BackColor = MacTheme.Card;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e) { Checked = true; base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color bg = _checked ? Color.FromArgb(30, 46, 68) : (_hover ? Color.FromArgb(40, 40, 48) : Color.FromArgb(34, 34, 42));
            Color bd = _checked ? MacTheme.Blue : MacTheme.CardBorder;
            using (var p = MacTheme.RoundedRect(r, 8))
            using (var b = new SolidBrush(bg))
            using (var pen = new Pen(bd, _checked ? 1.4f : 1f))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }

            var circle = new Rectangle(12, (Height - 16) / 2, 16, 16);
            using (var pen = new Pen(_checked ? MacTheme.Blue : MacTheme.TextMuted, 1.6f))
                g.DrawEllipse(pen, circle);
            if (_checked)
            {
                using (var dot = new SolidBrush(MacTheme.Blue))
                    g.FillEllipse(dot, circle.X + 4, circle.Y + 4, 8, 8);
            }

            int tx = 38;
            if (string.IsNullOrEmpty(SubText))
            {
                TextRenderer.DrawText(g, Text, Font, new Rectangle(tx, 0, Width - tx - 10, Height),
                    MacTheme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
            else
            {
                TextRenderer.DrawText(g, Text, Font, new Rectangle(tx, 4, Width - tx - 10, 18),
                    MacTheme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                using (var sf = new Font("Segoe UI", 7.85f))
                {
                    TextRenderer.DrawText(g, SubText, sf, new Rectangle(tx, 21, Width - tx - 10, 16),
                        _checked ? Color.FromArgb(182, 208, 240) : MacTheme.TextSecondary,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                }
            }
        }
    }

    internal class MacDarkCheck : Control
    {
        private bool _checked;
        private bool _hover;
        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        public MacDarkCheck()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 8.5f);
            Size = new Size(460, 22);
            BackColor = MacTheme.Card;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e) { if (Enabled) Checked = !Checked; base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var bg = new SolidBrush(BackColor)) g.FillRectangle(bg, ClientRectangle);
            var box = new Rectangle(0, (Height - 16) / 2, 16, 16);
            Color fill = _checked ? (Enabled ? MacTheme.Blue : Color.FromArgb(56, 86, 120)) : (_hover && Enabled ? Color.FromArgb(52, 52, 62) : MacTheme.Input);
            Color border = _checked ? fill : MacTheme.NeutralBorder;
            using (var p = MacTheme.RoundedRect(box, 4))
            using (var br = new SolidBrush(fill))
            using (var pen = new Pen(border, 1f))
            {
                g.FillPath(br, p);
                g.DrawPath(pen, p);
            }
            if (_checked)
            {
                using (var pen = new Pen(Enabled ? Color.White : Color.FromArgb(200, 210, 220), 2f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawLines(pen, new[] { new Point(box.X + 4, box.Y + 8), new Point(box.X + 7, box.Y + 11), new Point(box.X + 12, box.Y + 5) });
                }
            }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(24, 0, Width - 24, Height),
                Enabled ? MacTheme.TextPrimary : MacTheme.TextSecondary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    internal static class ProcessIoHelper
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessIoCounters(IntPtr processHandle, out IO_COUNTERS ioCounters);

        public static bool TryGetIoBytes(Process proc, out ulong totalBytes)
        {
            totalBytes = 0;
            try
            {
                IO_COUNTERS c;
                if (GetProcessIoCounters(proc.Handle, out c))
                {
                    totalBytes = c.ReadTransferCount + c.WriteTransferCount;
                    return true;
                }
            }
            catch { }
            return false;
        }
    }

    // Low-Level Keyboard Hook: prevents Windows from stealing Win / Alt+Tab while the macOS VM window is focused
    internal static class MacKeyboardHook
    {
        public static volatile bool Enabled = true;
        private static IntPtr _hookId = IntPtr.Zero;
        private static LowLevelKeyboardProc _proc = HookCallback;

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        public static void Install()
        {
            if (_hookId != IntPtr.Zero) return;
            try
            {
                using (var curProcess = Process.GetCurrentProcess())
                using (var curModule = curProcess.MainModule)
                {
                    _hookId = SetWindowsHookEx(13, _proc, GetModuleHandle(curModule.ModuleName), 0);
                }
            }
            catch { }
        }

        public static void Uninstall()
        {
            if (_hookId == IntPtr.Zero) return;
            try { UnhookWindowsHookEx(_hookId); } catch { }
            _hookId = IntPtr.Zero;
        }

        private static bool IsQemuForeground()
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;
                uint pid;
                GetWindowThreadProcessId(fg, out pid);
                if (pid == 0) return false;
                using (var p = Process.GetProcessById((int)pid))
                {
                    return p.ProcessName.IndexOf("qemu", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch { return false; }
        }

        private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && Enabled)
            {
                int vkCode = Marshal.ReadInt32(lParam);
                bool ctrl = (GetAsyncKeyState(0x11) & 0x8000) != 0;
                bool alt = (GetAsyncKeyState(0x12) & 0x8000) != 0;
                // Let the release chord (Ctrl+Alt+Win / Ctrl+Alt+Esc) pass through
                if (!(ctrl && alt))
                {
                    // Prevent Windows Start Menu popup on bare Left/Right Win key when macOS VM is focused
                    if ((vkCode == 0x5B || vkCode == 0x5C) && IsQemuForeground())
                    {
                        // SDL3's raw input / hook already reads the key for macOS Command (⌘); swallow only if needed
                    }
                }
            }
            return CallNextHookEx(_hookId, nCode, wParam, lParam);
        }
    }

    public class MainForm : Form
    {
        private readonly string _appDir;
        private readonly string _cfgPath;
        private readonly string _reimsCtl;
        private readonly string _reimsUtil;
        private AppConfig _cfg = new AppConfig();
        private HostInfo _host;
        private int _whpxState = 2;
        private bool _hasReims;
        private bool _vmPaused;

        // Top Header + Horizontal 1-Click Setup Bar
        private Panel _pnlTop;
        private Label _lblAppTitle;
        private Label _lblAppSub;
        private MacStatusPill _pillWhpx, _pillEngine, _pillTools;
        private MacSegmentedControl _segLang;

        private Panel _pnlSetupBar;
        private Label _lblSetupBarTitle;
        private MacButton _btnStep1Whpx, _btnStep2Engine, _btnStep3Create, _btnStep4Tools, _btnStepDoctor;

        // Main Split Layout (Resizable)
        private Panel _pnlBody;
        private Panel _pnlLeft;
        private MacCard _cardRight;
        private MacCard _consoleWrap;

        // Left Column Controls
        private MacSegmentedControl _segView;
        private Panel _pageOverview;
        private Panel _pageAdvanced;

        // Overview Card 1: Host & VM Specs (Single Best Detected Profile)
        private MacCard _cardInfo;
        private Label _lblInfoHeader;
        private MacButton _btnFullSpecs;
        private Label _lblHostKey, _lblHostVal;
        private Label _lblCpuKey, _lblCpuVal;
        private Label _lblRamKey, _lblRamVal;
        private Label _lblGpuKey, _lblGpuVal;
        private Label _lblDispKey, _lblDispVal;

        // Overview Card 2: Streamlined Controls
        private MacCard _cardCfg;
        private Label _lblQuickHeader;
        private MacButton _btnPresetRec, _btnPresetMax;
        private Label _lblCpuRow, _lblRamRow, _lblOptRow;
        private MacStepper _stpCores, _stpRam;
        private Label _lblCpuMeta, _lblRamMeta;
        private MacToggleSwitch _tglFullScreen;
        private Label _lblFullScreen;
        private MacButton _btnSyncCpuName;

        // Overview Action Strip
        private MacButton _btnStart, _btnPause, _btnStop;
        private MacButton _btnShareDir, _btnToolsStatus, _btnSaveProfile;

        // Advanced Page Card
        private MacCard _cardTune;
        private Label _lblTuningHeader;
        private Label _lblMacOsRow, _lblSourceRow, _lblLocalPathRow, _lblGpuRow, _lblResDiskRow, _lblBootArgsRow;
        private ComboBox _cbMacOS, _cbInstallSource, _cbGpu, _cbRes;
        private TextBox _txtLocalImage;
        private MacButton _btnBrowseImage;
        private MacStepper _stpDisk;
        private TextBox _txtBootArgs;
        private MacToggleSwitch _tglPinPCores, _tglRealCpuName, _tglRealSmbiosRam, _tglPcMouse, _tglNoUpdate;
        private Label _lblPinPCores, _lblRealCpuName, _lblRealSmbiosRam, _lblPcMouse, _lblNoUpdate;
        private MacButton _btnPinNow, _btnEject;

        // Right Column: Live Progress Monitor & Console
        private Label _lblConsoleHeader;
        private Label _lblDropBadge;
        private MacButton _btnCopyLog, _btnClearLog;
        private MacCard _pnlProgress;
        private Label _lblProgStage, _lblProgMetrics;
        private MacProgressBar _progBar;
        private RichTextBox _rtbLog;

        // Live Task & VM Telemetry State
        private System.Windows.Forms.Timer _animTimer;
        private volatile bool _taskRunning;
        private string _taskTitleVi = "", _taskTitleEn = "";
        private string _taskStepDetail = "";
        private string _taskSizeDetail = "";
        private int _taskPct = -1;
        private DateTime _taskStartUtc = DateTime.MinValue;
        private int _lastTaskExitCode = 0;
        private bool _hasCompletedTask;

        private int _lastQemuPid = -1;
        private DateTime _vmWatchStartUtc = DateTime.MinValue;
        private DateTime _lastTelUtc = DateTime.MinValue;
        private TimeSpan _lastQemuCpu = TimeSpan.Zero;
        private ulong _lastQemuIo = 0;
        private long _lastDiskBytes = -1;
        private DateTime _lastHeartbeatUtc = DateTime.MinValue;
        private long _lastHeartbeatDiskBytes = -1;
        private static readonly Regex _rxPct = new Regex(@"(\d{1,3})%(?:\s+of\s+([0-9\.]+\s*(?:KB|MB|GB|TB|KiB|MiB|GiB)))?", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex _rxSizeOnly = new Regex(@":\s*([0-9\.]+\s*(?:KB|MB|GB|TB|KiB|MiB|GiB))\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private class LogEntry
        {
            public string Vi;
            public string En;
            public Color Color;
            public bool BigRed;
        }
        private readonly List<LogEntry> _logEntries = new List<LogEntry>();
        private readonly object _logLock = new object();
        private readonly Font _bigRedFont = new Font("Segoe UI", 10.5f, FontStyle.Bold);

        // Bottom Footer
        private Panel _pnlFoot;
        private Label _lblFooterCredits;
        private MacButton _btnCredits;

        // Embedded Server & Timer
        private HttpListener _dropListener;
        private readonly string _shareRoot = @"C:\MacVM-Share";
        private readonly int _sharePort = 18765;
        private System.Windows.Forms.Timer _statusTimer;
        private DateTime _agentSeen = DateTime.MinValue;
        private bool _updatingControls;
        private bool _isFirstRun;

        private bool IsEn { get { return string.Equals(_cfg.Lang, "en", StringComparison.OrdinalIgnoreCase); } }
        private string Tr(string vi, string en) { return IsEn ? en : vi; }

        public MainForm()
        {
            _appDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? AppDomain.CurrentDomain.BaseDirectory;
            _cfgPath = Path.Combine(_appDir, "macvm-studio.cfg");
            _isFirstRun = !File.Exists(_cfgPath);
            string cargoBin = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".cargo\bin");
            _reimsCtl = Path.Combine(cargoBin, "reims-ctl.exe");
            _reimsUtil = Path.Combine(cargoBin, "reims-util.exe");

            LoadConfig();
            InitializeUI();
            ApplyLanguage();
            UpdatePresetButtonsVisual();

            HandleCreated += delegate { MacTheme.ApplyDarkTitleBar(Handle); };
            Shown += delegate
            {
                MacKeyboardHook.Enabled = _cfg.GrabKeyboard;
                MacKeyboardHook.Install();
                StartDropServer();
                ScanSystemAsync();
            };

            ClipBridge.Port = _sharePort;
            ClipBridge.Log = msg => AppendLog(msg + "\n", MacTheme.Teal);
            ClipBridge.LogBilingual = (vi, en) => AppendLog(vi + "\n", en + "\n", MacTheme.Teal);

            _statusTimer = new System.Windows.Forms.Timer { Interval = 2000 };
            _statusTimer.Tick += delegate { RefreshLiveStatus(); };
            _statusTimer.Start();

            _animTimer = new System.Windows.Forms.Timer { Interval = 90 };
            _animTimer.Tick += delegate { TickProgressAnimation(); };
            _animTimer.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            MacKeyboardHook.Uninstall();
            try { if (_statusTimer != null) _statusTimer.Stop(); } catch { }
            try { if (_animTimer != null) _animTimer.Stop(); } catch { }
            try { if (_dropListener != null) { _dropListener.Stop(); _dropListener.Close(); } } catch { }
            try { if (_bigRedFont != null) _bigRedFont.Dispose(); } catch { }
            base.OnFormClosed(e);
        }

        private void InitializeUI()
        {
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1160, 704);
            MinimumSize = new Size(1040, 668);
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = MacTheme.Canvas;
            ForeColor = MacTheme.TextPrimary;
            Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            // ===== 1. TOP MACOS HEADER BAR =====
            _pnlTop = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = MacTheme.Toolbar };
            _pnlTop.Paint += (s, e) =>
            {
                using (var pen = new Pen(MacTheme.Divider, 1f))
                    e.Graphics.DrawLine(pen, 0, _pnlTop.Height - 1, _pnlTop.Width, _pnlTop.Height - 1);
            };

            var icon = new MacAppIcon { Location = new Point(16, 10) };
            _lblAppTitle = new Label
            {
                Text = "MacVMStudio by HauTranVN",
                Font = new Font("Segoe UI Semibold", 12.5f, FontStyle.Bold),
                ForeColor = MacTheme.TextPrimary,
                Location = new Point(58, 8),
                AutoSize = true,
                UseMnemonic = false
            };
            _lblAppSub = new Label
            {
                Font = new Font("Segoe UI", 8f),
                ForeColor = MacTheme.TextSecondary,
                Location = new Point(59, 31),
                AutoSize = true,
                UseMnemonic = false
            };

            _pillWhpx = new MacStatusPill { Size = new Size(126, 24), DotColor = MacTheme.Amber };
            _pillEngine = new MacStatusPill { Size = new Size(132, 24), DotColor = MacTheme.Amber };
            _pillTools = new MacStatusPill { Size = new Size(146, 24), DotColor = MacTheme.TextMuted };

            _segLang = new MacSegmentedControl
            {
                Size = new Size(82, 26),
                Items = new[] { "VN", "EN" },
                ActiveFill = MacTheme.Blue
            };
            _segLang.SelectedIndex = IsEn ? 1 : 0;
            _segLang.SelectedIndexChanged += (s, e) =>
            {
                _cfg.Lang = _segLang.SelectedIndex == 1 ? "en" : "vi";
                ApplyLanguage();
                SaveConfig();
            };

            _pnlTop.Controls.AddRange(new Control[] { icon, _lblAppTitle, _lblAppSub, _pillWhpx, _pillEngine, _pillTools, _segLang });

            // ===== 2. HORIZONTAL 1-CLICK SETUP BAR RIGHT AT THE TOP (#3) =====
            _pnlSetupBar = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = MacTheme.SetupBar };
            _pnlSetupBar.Paint += (s, e) =>
            {
                using (var pen = new Pen(MacTheme.Divider, 1f))
                    e.Graphics.DrawLine(pen, 0, _pnlSetupBar.Height - 1, _pnlSetupBar.Width, _pnlSetupBar.Height - 1);
            };

            _lblSetupBarTitle = new Label
            {
                Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold),
                ForeColor = MacTheme.TextSecondary,
                Location = new Point(16, 13),
                Size = new Size(132, 18),
                UseMnemonic = false
            };

            _btnStep1Whpx = new MacButton { Size = new Size(176, 28), Radius = 7, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder };
            _btnStep1Whpx.Click += (s, e) => EnableWhpx();

            _btnStep2Engine = new MacButton { Size = new Size(186, 28), Radius = 7, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder };
            _btnStep2Engine.Click += (s, e) => InstallReimsEngine();

            _btnStep3Create = new MacButton { Size = new Size(216, 28), Radius = 7, FillColor = MacTheme.Blue, ForeColor = Color.White };
            _btnStep3Create.Click += (s, e) => CreateVm();

            _btnStep4Tools = new MacButton { Size = new Size(192, 28), Radius = 7, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder };
            _btnStep4Tools.Click += (s, e) => ShowToolsStatus();

            _btnStepDoctor = new MacButton { Size = new Size(154, 28), Radius = 7, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder };
            _btnStepDoctor.Click += (s, e) => RunDoctorCheck();

            _pnlSetupBar.Controls.AddRange(new Control[] { _lblSetupBarTitle, _btnStep1Whpx, _btnStep2Engine, _btnStep3Create, _btnStep4Tools, _btnStepDoctor });

            // ===== 3. BOTTOM CREDITS FOOTER =====
            _pnlFoot = new Panel { Dock = DockStyle.Bottom, Height = 34, BackColor = MacTheme.Footer };
            _pnlFoot.Paint += (s, e) =>
            {
                using (var pen = new Pen(MacTheme.Divider, 1f))
                    e.Graphics.DrawLine(pen, 0, 0, _pnlFoot.Width, 0);
            };
            _lblFooterCredits = new Label
            {
                Font = new Font("Segoe UI", 8.25f),
                ForeColor = MacTheme.TextSecondary,
                Location = new Point(16, 8),
                AutoSize = false,
                Size = new Size(800, 18),
                UseMnemonic = false
            };
            _btnCredits = new MacButton
            {
                Size = new Size(140, 24),
                Radius = 6,
                FillColor = Color.FromArgb(42, 42, 50),
                BorderColor = MacTheme.CardBorder,
                Font = new Font("Segoe UI Semibold", 8f, FontStyle.Bold)
            };
            _btnCredits.Click += (s, e) => ShowCreditsDialog();
            _pnlFoot.Controls.AddRange(new Control[] { _lblFooterCredits, _btnCredits });

            // ===== 4. MAIN BODY CONTAINER =====
            _pnlBody = new Panel { Dock = DockStyle.Fill, BackColor = MacTheme.Canvas };
            _pnlLeft = new Panel { Location = new Point(14, 10), Size = new Size(540, 520), BackColor = MacTheme.Canvas };

            _segView = new MacSegmentedControl
            {
                Location = new Point(0, 0),
                Size = new Size(540, 30),
                ActiveFill = Color.FromArgb(58, 58, 68)
            };
            _segView.SelectedIndexChanged += (s, e) =>
            {
                _pageOverview.Visible = (_segView.SelectedIndex == 0);
                _pageAdvanced.Visible = (_segView.SelectedIndex == 1);
            };
            _pnlLeft.Controls.Add(_segView);

            _pageOverview = new Panel { Location = new Point(0, 38), Size = new Size(540, 482), BackColor = MacTheme.Canvas };
            _pageAdvanced = new Panel { Location = new Point(0, 38), Size = new Size(540, 482), BackColor = MacTheme.Canvas, Visible = false };
            _pnlLeft.Controls.Add(_pageOverview);
            _pnlLeft.Controls.Add(_pageAdvanced);

            BuildOverviewPage();
            BuildAdvancedPage();

            // ===== RIGHT COLUMN: LIVE CONSOLE (FILLS REMAINING WIDTH & HEIGHT) =====
            _cardRight = new MacCard { Location = new Point(566, 10), Size = new Size(558, 520) };
            _lblConsoleHeader = new Label
            {
                Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold),
                ForeColor = MacTheme.TextPrimary,
                BackColor = MacTheme.Card,
                Location = new Point(14, 11),
                AutoSize = true,
                UseMnemonic = false
            };
            _btnCopyLog = new MacButton { Size = new Size(72, 24), Radius = 6, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder, Font = new Font("Segoe UI Semibold", 8f, FontStyle.Bold) };
            _btnCopyLog.Click += (s, e) =>
            {
                try { if (_rtbLog.TextLength > 0) Clipboard.SetText(_rtbLog.Text); } catch { }
            };
            _btnClearLog = new MacButton { Size = new Size(64, 24), Radius = 6, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder, Font = new Font("Segoe UI Semibold", 8f, FontStyle.Bold) };
            _btnClearLog.Click += (s, e) => ClearLog();

            _lblDropBadge = new Label
            {
                Font = new Font("Segoe UI", 8f),
                ForeColor = MacTheme.Teal,
                BackColor = MacTheme.Card,
                Location = new Point(14, 34),
                Size = new Size(520, 18),
                UseMnemonic = false
            };

            _pnlProgress = new MacCard
            {
                Location = new Point(12, 56),
                Size = new Size(534, 48),
                Radius = 9,
                FillColor = Color.FromArgb(24, 24, 30),
                BorderColor = Color.FromArgb(46, 46, 56)
            };
            _lblProgStage = new Label
            {
                Location = new Point(10, 6),
                Size = new Size(290, 18),
                Font = new Font("Segoe UI Semibold", 8.25f, FontStyle.Bold),
                ForeColor = MacTheme.TextSecondary,
                BackColor = Color.FromArgb(24, 24, 30),
                AutoEllipsis = true,
                UseMnemonic = false
            };
            _lblProgMetrics = new Label
            {
                Location = new Point(304, 6),
                Size = new Size(220, 18),
                Font = new Font("Consolas", 8f),
                ForeColor = MacTheme.Teal,
                BackColor = Color.FromArgb(24, 24, 30),
                TextAlign = ContentAlignment.MiddleRight,
                AutoEllipsis = true,
                UseMnemonic = false
            };
            _progBar = new MacProgressBar
            {
                Location = new Point(10, 29),
                Size = new Size(514, 10),
                BarColor = MacTheme.Blue
            };
            _pnlProgress.Controls.AddRange(new Control[] { _lblProgStage, _lblProgMetrics, _progBar });

            _consoleWrap = new MacCard
            {
                Location = new Point(12, 110),
                Size = new Size(534, 398),
                Radius = 9,
                FillColor = MacTheme.ConsoleBg,
                BorderColor = Color.FromArgb(42, 42, 50)
            };
            _rtbLog = new RichTextBox
            {
                Location = new Point(8, 8),
                Size = new Size(518, 382),
                BackColor = MacTheme.ConsoleBg,
                ForeColor = Color.FromArgb(222, 222, 228),
                Font = new Font("Consolas", 8.75f),
                ReadOnly = true,
                BorderStyle = BorderStyle.None
            };
            _consoleWrap.Controls.Add(_rtbLog);
            _cardRight.Controls.AddRange(new Control[] { _lblConsoleHeader, _btnCopyLog, _btnClearLog, _lblDropBadge, _pnlProgress, _consoleWrap });

            _pnlBody.Controls.Add(_pnlLeft);
            _pnlBody.Controls.Add(_cardRight);

            // Order matters for Dock layout
            Controls.Add(_pnlBody);
            Controls.Add(_pnlSetupBar);
            Controls.Add(_pnlTop);
            Controls.Add(_pnlFoot);

            Resize += delegate { LayoutResponsive(); };
            LayoutResponsive();
        }

        private void LayoutResponsive()
        {
            if (_pnlTop == null || _pnlSetupBar == null || _pnlBody == null) return;

            int w = ClientSize.Width;
            // Top bar right-aligned pills & language toggle
            _segLang.Location = new Point(w - _segLang.Width - 16, 14);
            _pillTools.Location = new Point(_segLang.Left - _pillTools.Width - 10, 15);
            _pillEngine.Location = new Point(_pillTools.Left - _pillEngine.Width - 8, 15);
            _pillWhpx.Location = new Point(_pillEngine.Left - _pillWhpx.Width - 8, 15);

            // Setup bar horizontal distribution
            int sx = 148;
            int availSetup = Math.Max(680, w - sx - 16);
            int gap = 8;
            int bw = (availSetup - gap * 4) / 5;
            _btnStep1Whpx.SetBounds(sx, 8, bw, 28);
            _btnStep2Engine.SetBounds(sx + (bw + gap) * 1, 8, bw, 28);
            _btnStep3Create.SetBounds(sx + (bw + gap) * 2, 8, bw + 18, 28);
            _btnStep4Tools.SetBounds(sx + (bw + gap) * 3 + 18, 8, bw, 28);
            _btnStepDoctor.SetBounds(sx + (bw + gap) * 4 + 18, 8, Math.Max(110, w - (sx + (bw + gap) * 4 + 18) - 16), 28);

            // Footer
            _btnCredits.Location = new Point(w - _btnCredits.Width - 16, 5);
            _lblFooterCredits.Width = Math.Max(300, _btnCredits.Left - 24);

            // Body two-column responsive split
            int bh = Math.Max(480, _pnlBody.ClientSize.Height - 16);
            int leftW = Math.Max(520, Math.Min(560, (int)(w * 0.48)));
            _pnlLeft.SetBounds(14, 8, leftW, bh);
            _segView.Width = leftW;
            _pageOverview.Size = new Size(leftW, bh - 34);
            _pageAdvanced.Size = new Size(leftW, bh - 34);

            if (_cardInfo != null) _cardInfo.Width = leftW;
            if (_cardCfg != null) _cardCfg.Width = leftW;
            if (_cardTune != null) _cardTune.Width = leftW;

            int rightX = _pnlLeft.Right + 12;
            int rightW = Math.Max(380, w - rightX - 14);
            _cardRight.SetBounds(rightX, 8, rightW, bh);
            _btnClearLog.Location = new Point(rightW - _btnClearLog.Width - 12, 9);
            _btnCopyLog.Location = new Point(_btnClearLog.Left - _btnCopyLog.Width - 6, 9);
            _lblDropBadge.Width = rightW - 28;
            int pw = rightW - 24;
            if (_pnlProgress != null)
            {
                _pnlProgress.SetBounds(12, 56, pw, 48);
                int stageW = Math.Max(180, (int)((pw - 24) * 0.62));
                _lblProgStage.SetBounds(10, 6, stageW, 18);
                _lblProgMetrics.SetBounds(10 + stageW + 4, 6, pw - stageW - 24, 18);
                _progBar.SetBounds(10, 29, pw - 20, 10);
            }
            _consoleWrap.SetBounds(12, 110, pw, Math.Max(180, bh - 122));
            _rtbLog.SetBounds(8, 8, _consoleWrap.Width - 16, _consoleWrap.Height - 16);
        }

        private void BuildOverviewPage()
        {
            // ---- Card 1: Host & VM Hardware Profile (Compact, No Waste) ----
            _cardInfo = new MacCard { Location = new Point(0, 0), Size = new Size(540, 168) };
            _lblInfoHeader = new Label
            {
                Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold),
                ForeColor = MacTheme.TextPrimary,
                Location = new Point(14, 10),
                AutoSize = true,
                UseMnemonic = false
            };
            _btnFullSpecs = new MacButton
            {
                Location = new Point(436, 8),
                Size = new Size(90, 23),
                Radius = 6,
                FillColor = MacTheme.NeutralBtn,
                BorderColor = MacTheme.NeutralBorder,
                Font = new Font("Segoe UI Semibold", 8f, FontStyle.Bold),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnFullSpecs.Click += (s, e) =>
            {
                string txt = _host != null ? _host.Report(IsEn) : Tr("Đang quét phần cứng...", "Scanning hardware...");
                MessageBox.Show(this, txt, Tr("Chi tiết phần cứng máy thật", "Host Hardware Details"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            _cardInfo.Controls.Add(_lblInfoHeader);
            _cardInfo.Controls.Add(_btnFullSpecs);

            int iy = 36;
            AddSpecRow(_cardInfo, ref iy, out _lblHostKey, out _lblHostVal, MacTheme.TextPrimary);
            AddSpecRow(_cardInfo, ref iy, out _lblCpuKey, out _lblCpuVal, MacTheme.Blue);
            AddSpecRow(_cardInfo, ref iy, out _lblRamKey, out _lblRamVal, MacTheme.Green);
            AddSpecRow(_cardInfo, ref iy, out _lblGpuKey, out _lblGpuVal, MacTheme.Teal);
            AddSpecRow(_cardInfo, ref iy, out _lblDispKey, out _lblDispVal, MacTheme.TextSecondary, false);
            _pageOverview.Controls.Add(_cardInfo);

            // ---- Card 2: Streamlined Optimal Controls ----
            _cardCfg = new MacCard { Location = new Point(0, 176), Size = new Size(540, 168) };
            _lblQuickHeader = new Label
            {
                Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold),
                ForeColor = MacTheme.TextPrimary,
                Location = new Point(14, 12),
                AutoSize = true,
                UseMnemonic = false
            };

            _btnPresetRec = new MacButton
            {
                Location = new Point(282, 8),
                Size = new Size(118, 26),
                Radius = 7,
                Font = new Font("Segoe UI Semibold", 8.25f, FontStyle.Bold),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnPresetRec.Click += (s, e) => ApplyRecommendedPreset(true);

            _btnPresetMax = new MacButton
            {
                Location = new Point(406, 8),
                Size = new Size(120, 26),
                Radius = 7,
                Font = new Font("Segoe UI Semibold", 8.25f, FontStyle.Bold),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnPresetMax.Click += (s, e) => ApplyMaxPreset();

            _cardCfg.Controls.AddRange(new Control[] { _lblQuickHeader, _btnPresetRec, _btnPresetMax });

            int cy = 42;
            AddDivider(_cardCfg, cy - 3);

            // Row 1: vCPU Stepper
            _lblCpuRow = MakeRowLabel(14, cy + 4, 152);
            _stpCores = new MacStepper { Location = new Point(172, cy), Size = new Size(120, 26), Minimum = 2, Maximum = Math.Max(2, Environment.ProcessorCount), Value = _cfg.Cores, Increment = 2, Suffix = "vCPU" };
            _stpCores.ValueChanged += (s, e) =>
            {
                if (_updatingControls) return;
                _cfg.ActivePreset = "";
                UpdatePresetButtonsVisual();
                if (_host != null && _host.PThreads > 0 && _stpCores.Value > _host.PThreads && _tglPinPCores.Checked)
                    _tglPinPCores.Checked = false;
                RefreshVmInfoCard();
            };
            _lblCpuMeta = new Label { Location = new Point(300, cy + 4), Size = new Size(228, 20), ForeColor = MacTheme.TextSecondary, Font = new Font("Segoe UI", 8.25f), UseMnemonic = false };
            _cardCfg.Controls.AddRange(new Control[] { _lblCpuRow, _stpCores, _lblCpuMeta });
            cy += 38;
            AddDivider(_cardCfg, cy - 5);

            // Row 2: RAM Stepper
            _lblRamRow = MakeRowLabel(14, cy + 4, 152);
            _stpRam = new MacStepper { Location = new Point(172, cy), Size = new Size(120, 26), Minimum = 4, Maximum = 256, Value = _cfg.RamGB, Increment = 4, Suffix = "GB" };
            _stpRam.ValueChanged += (s, e) =>
            {
                if (_updatingControls) return;
                _cfg.ActivePreset = "";
                UpdatePresetButtonsVisual();
                RefreshVmInfoCard();
            };
            _lblRamMeta = new Label { Location = new Point(300, cy + 4), Size = new Size(228, 20), ForeColor = MacTheme.TextSecondary, Font = new Font("Segoe UI", 8.25f), UseMnemonic = false };
            _cardCfg.Controls.AddRange(new Control[] { _lblRamRow, _stpRam, _lblRamMeta });
            cy += 38;
            AddDivider(_cardCfg, cy - 5);

            // Row 3: Full Screen Toggle + Real CPU Name Sync Button (single-display only)
            _lblOptRow = MakeRowLabel(14, cy + 4, 152);
            _tglFullScreen = new MacToggleSwitch { Location = new Point(172, cy + 3), Checked = _cfg.Borderless };
            _tglFullScreen.CheckedChanged += (s, e) =>
            {
                _cfg.Borderless = _tglFullScreen.Checked;
                RefreshVmInfoCard();
                SaveConfig();
            };
            _lblFullScreen = new Label { Location = new Point(218, cy + 4), Size = new Size(148, 20), ForeColor = MacTheme.TextPrimary, Font = new Font("Segoe UI", 8.5f), UseMnemonic = false };
            _btnSyncCpuName = new MacButton
            {
                Location = new Point(372, cy),
                Size = new Size(154, 26),
                Radius = 7,
                FillColor = Color.FromArgb(40, 56, 76),
                BorderColor = MacTheme.Blue,
                Font = new Font("Segoe UI Semibold", 8f, FontStyle.Bold),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnSyncCpuName.Click += (s, e) => PatchOpenCoreRealCpuNameAsync();
            _cardCfg.Controls.AddRange(new Control[] { _lblOptRow, _tglFullScreen, _lblFullScreen, _btnSyncCpuName });

            _pageOverview.Controls.Add(_cardCfg);

            // ---- Primary Action Strip (Start / Pause-Freeze / Stop + Tools) ----
            _btnStart = new MacButton { Location = new Point(0, 354), Size = new Size(248, 42), Radius = 10, FillColor = MacTheme.Green, ForeColor = Color.FromArgb(14, 26, 18), Font = new Font("Segoe UI Semibold", 10f, FontStyle.Bold) };
            _btnStart.Click += (s, e) => StartVm();

            _btnPause = new MacButton { Location = new Point(256, 354), Size = new Size(138, 42), Radius = 10, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder, Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold) };
            _btnPause.Click += (s, e) => TogglePauseVm();

            _btnStop = new MacButton { Location = new Point(402, 354), Size = new Size(138, 42), Radius = 10, FillColor = MacTheme.Red, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold) };
            _btnStop.Click += (s, e) => StopVm();

            _btnShareDir = new MacButton { Location = new Point(0, 404), Size = new Size(184, 34), Radius = 8, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder };
            _btnShareDir.Click += (s, e) => OpenShareFolder();

            _btnToolsStatus = new MacButton { Location = new Point(192, 404), Size = new Size(174, 34), Radius = 8, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder };
            _btnToolsStatus.Click += (s, e) => ShowToolsStatus();

            _btnSaveProfile = new MacButton { Location = new Point(374, 404), Size = new Size(166, 34), Radius = 8, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder };
            _btnSaveProfile.Click += (s, e) =>
            {
                SaveConfig();
                AppendLog("[OK] Đã lưu cấu hình MacVM Studio.\n", "[OK] Saved MacVM Studio configuration.\n", MacTheme.Green);
            };

            _pageOverview.Controls.AddRange(new Control[] { _btnStart, _btnPause, _btnStop, _btnShareDir, _btnToolsStatus, _btnSaveProfile });
        }

        private void BuildAdvancedPage()
        {
            _cardTune = new MacCard { Location = new Point(0, 0), Size = new Size(540, 496) };
            _lblTuningHeader = new Label { Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold), ForeColor = MacTheme.TextPrimary, Location = new Point(14, 10), AutoSize = true, UseMnemonic = false };
            _btnEject = new MacButton { Location = new Point(386, 7), Size = new Size(140, 25), Radius = 6, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder, Font = new Font("Segoe UI Semibold", 8f, FontStyle.Bold), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _btnEject.Click += (s, e) => EjectInstaller();
            _cardTune.Controls.AddRange(new Control[] { _lblTuningHeader, _btnEject });

            int ty = 39;
            AddDivider(_cardTune, ty - 3);

            // Row 1: macOS Release
            _lblMacOsRow = MakeRowLabel(14, ty + 4, 152);
            _cbMacOS = MakeCombo(172, ty, 352, new[] {
                "tahoe — macOS 26 Tahoe (Reims Metal 3 vGPU · Khuyên dùng)",
                "15 — macOS 15 Sequoia",
                "14 — macOS 14 Sonoma"
            }, _cfg.MacOS == "15" ? 1 : (_cfg.MacOS == "14" ? 2 : 0));
            _cbMacOS.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _cardTune.Controls.AddRange(new Control[] { _lblMacOsRow, _cbMacOS });
            ty += 34;
            AddDivider(_cardTune, ty - 4);

            // Row 2: macOS Install Source Mode
            _lblSourceRow = MakeRowLabel(14, ty + 4, 152);
            int srcIdx = _cfg.InstallSource == "offline" ? 1 : (_cfg.InstallSource == "local_installer" ? 2 : (_cfg.InstallSource == "existing_disk" ? 3 : 0));
            _cbInstallSource = MakeCombo(172, ty, 352, new[] {
                "Online Recovery (~1 GB)",
                "Full Offline Download (13-20 GB)",
                "Local Installer File (.dmg / .img)",
                "Pre-installed Disk (.qcow2 / .img)"
            }, srcIdx);
            _cbInstallSource.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _cbInstallSource.SelectedIndexChanged += (s, e) =>
            {
                if (_updatingControls) return;
                _cfg.InstallSource = SourceCodeFromIndex(_cbInstallSource.SelectedIndex);
                UpdateLocalSourceControls();
            };
            _cardTune.Controls.AddRange(new Control[] { _lblSourceRow, _cbInstallSource });
            ty += 34;
            AddDivider(_cardTune, ty - 4);

            // Row 3: Pre-downloaded File Path + Browse
            _lblLocalPathRow = MakeRowLabel(14, ty + 4, 152);
            _txtLocalImage = MakeTextBox(172, ty, 254, _cfg.LocalImagePath);
            _txtLocalImage.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _btnBrowseImage = new MacButton { Location = new Point(432, ty), Size = new Size(92, 25), Radius = 6, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder, Font = new Font("Segoe UI Semibold", 8f, FontStyle.Bold), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _btnBrowseImage.Click += (s, e) => BrowseLocalImageIntoAdvanced();
            _cardTune.Controls.AddRange(new Control[] { _lblLocalPathRow, _txtLocalImage, _btnBrowseImage });
            ty += 34;
            AddDivider(_cardTune, ty - 4);

            // Row 4: Vulkan GPU
            _lblGpuRow = MakeRowLabel(14, ty + 4, 152);
            _cbGpu = MakeCombo(172, ty, 352, new string[0], 0);
            _cbGpu.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _cbGpu.SelectedIndexChanged += (s, e) => RefreshVmInfoCard();
            _cardTune.Controls.AddRange(new Control[] { _lblGpuRow, _cbGpu });
            ty += 34;
            AddDivider(_cardTune, ty - 4);

            // Row 5: Window Resolution & Disk Size
            _lblResDiskRow = MakeRowLabel(14, ty + 4, 152);
            _cbRes = MakeCombo(172, ty, 196, new[] { "3840x2160", "3072x1728", "2560x1440", "1920x1080" }, 0);
            _cbRes.SelectedItem = _cfg.Resolution;
            if (_cbRes.SelectedIndex < 0) _cbRes.SelectedIndex = 0;
            _cbRes.SelectedIndexChanged += (s, e) => RefreshVmInfoCard();
            _stpDisk = new MacStepper { Location = new Point(376, ty), Size = new Size(148, 26), Minimum = 64, Maximum = 2048, Value = _cfg.DiskGB, Increment = 32, Suffix = "GB NVMe" };
            _cardTune.Controls.AddRange(new Control[] { _lblResDiskRow, _cbRes, _stpDisk });
            ty += 34;
            AddDivider(_cardTune, ty - 4);

            // Row 6: OpenCore boot-args
            _lblBootArgsRow = MakeRowLabel(14, ty + 4, 152);
            _txtBootArgs = MakeTextBox(172, ty, 352, _cfg.BootArgs);
            _txtBootArgs.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _cardTune.Controls.AddRange(new Control[] { _lblBootArgsRow, _txtBootArgs });
            ty += 36;
            AddDivider(_cardTune, ty - 4);

            // Toggle 1: Real CPU Name in About This Mac (RestrictEvents.kext + revcpu=1)
            _tglRealCpuName = new MacToggleSwitch { Location = new Point(14, ty + 3), Checked = _cfg.PassRealCpuName };
            _lblRealCpuName = new Label { Location = new Point(62, ty + 4), Size = new Size(462, 20), ForeColor = MacTheme.TextPrimary, UseMnemonic = false, AutoEllipsis = true };
            _cardTune.Controls.AddRange(new Control[] { _tglRealCpuName, _lblRealCpuName });
            ty += 34;

            // Toggle 2: Real SMBIOS Type 17 RAM Speed/DDR
            _tglRealSmbiosRam = new MacToggleSwitch { Location = new Point(14, ty + 3), Checked = _cfg.PassRealSmbiosRam };
            _lblRealSmbiosRam = new Label { Location = new Point(62, ty + 4), Size = new Size(462, 20), ForeColor = MacTheme.TextPrimary, UseMnemonic = false, AutoEllipsis = true };
            _cardTune.Controls.AddRange(new Control[] { _tglRealSmbiosRam, _lblRealSmbiosRam });
            ty += 34;

            // Toggle 3: P-Core Pinning
            _tglPinPCores = new MacToggleSwitch { Location = new Point(14, ty + 3), Checked = _cfg.PinPCores };
            _lblPinPCores = new Label { Location = new Point(62, ty + 4), Size = new Size(350, 20), ForeColor = MacTheme.TextPrimary, UseMnemonic = false, AutoEllipsis = true };
            _btnPinNow = new MacButton { Location = new Point(420, ty), Size = new Size(104, 26), Radius = 6, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder, Font = new Font("Segoe UI Semibold", 8f, FontStyle.Bold), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _btnPinNow.Click += (s, e) => ApplyPCorePinning();
            _cardTune.Controls.AddRange(new Control[] { _tglPinPCores, _lblPinPCores, _btnPinNow });
            ty += 34;

            // Toggle 4: PC Mouse Scroll & Linear Acceleration (Photoshop / C4D / Blender)
            _tglPcMouse = new MacToggleSwitch { Location = new Point(14, ty + 3), Checked = _cfg.PcMouseMode };
            _tglPcMouse.CheckedChanged += (s, e) => { _cfg.PcMouseMode = _tglPcMouse.Checked; SaveConfig(); };
            _lblPcMouse = new Label { Location = new Point(62, ty + 4), Size = new Size(462, 20), ForeColor = MacTheme.TextPrimary, UseMnemonic = false, AutoEllipsis = true };
            _cardTune.Controls.AddRange(new Control[] { _tglPcMouse, _lblPcMouse });
            ty += 34;

            // Toggle 5: Block Automatic macOS Major Software Updates (Protect vGPU Kext)
            _tglNoUpdate = new MacToggleSwitch { Location = new Point(14, ty + 3), Checked = _cfg.BlockAutoUpdate };
            _tglNoUpdate.CheckedChanged += (s, e) => { _cfg.BlockAutoUpdate = _tglNoUpdate.Checked; SaveConfig(); };
            _lblNoUpdate = new Label { Location = new Point(62, ty + 4), Size = new Size(462, 20), ForeColor = MacTheme.TextPrimary, UseMnemonic = false, AutoEllipsis = true };
            _cardTune.Controls.AddRange(new Control[] { _tglNoUpdate, _lblNoUpdate });

            _pageAdvanced.Controls.Add(_cardTune);
        }

        private void AddSpecRow(Control parent, ref int y, out Label keyLbl, out Label valLbl, Color valColor, bool divider = true)
        {
            keyLbl = new Label { Location = new Point(14, y), Size = new Size(82, 19), ForeColor = MacTheme.TextMuted, Font = new Font("Segoe UI Semibold", 8f, FontStyle.Bold), UseMnemonic = false, AutoEllipsis = true };
            valLbl = new Label { Location = new Point(100, y), Size = new Size(426, 19), ForeColor = valColor, Font = new Font("Segoe UI", 8.5f), UseMnemonic = false, AutoEllipsis = true, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            parent.Controls.Add(keyLbl);
            parent.Controls.Add(valLbl);
            y += 25;
            if (divider) AddDivider(parent, y - 3);
        }

        private void AddDivider(Control parent, int y)
        {
            parent.Controls.Add(new Panel { Location = new Point(14, y), Size = new Size(parent.Width - 28, 1), BackColor = MacTheme.Divider, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right });
        }

        private Label MakeRowLabel(int x, int y, int w)
        {
            return new Label { Location = new Point(x, y), Size = new Size(w, 20), ForeColor = MacTheme.TextPrimary, Font = new Font("Segoe UI", 8.75f), UseMnemonic = false };
        }

        private ComboBox MakeCombo(int x, int y, int w, string[] items, int idx)
        {
            var cb = new ComboBox
            {
                Location = new Point(x, y),
                Size = new Size(w, 25),
                DropDownStyle = ComboBoxStyle.DropDownList,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 19,
                BackColor = MacTheme.Input,
                ForeColor = MacTheme.TextPrimary,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f)
            };
            cb.DrawItem += (s, e) =>
            {
                if (e.Index < 0 || e.Index >= cb.Items.Count) return;
                bool sel = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
                Color bg = sel ? MacTheme.Blue : MacTheme.Input;
                Color fg = sel ? Color.White : MacTheme.TextPrimary;
                using (var br = new SolidBrush(bg)) e.Graphics.FillRectangle(br, e.Bounds);
                string text = cb.Items[e.Index] != null ? cb.Items[e.Index].ToString() : "";
                e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                using (var fb = new SolidBrush(fg))
                using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                {
                    e.Graphics.DrawString(text, cb.Font, fb, new RectangleF(e.Bounds.X + 4, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height), sf);
                }
            };
            cb.Items.AddRange(items);
            if (items.Length > 0) cb.SelectedIndex = Math.Min(items.Length - 1, Math.Max(0, idx));
            return cb;
        }

        private TextBox MakeTextBox(int x, int y, int w, string text)
        {
            return new TextBox
            {
                Location = new Point(x, y + 1),
                Size = new Size(w, 24),
                Text = text,
                BackColor = MacTheme.Input,
                ForeColor = MacTheme.TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 8.5f)
            };
        }

        // Visual state for Preset buttons (#4: Default both dark; whichever is clicked lights up)
        private void UpdatePresetButtonsVisual()
        {
            if (_btnPresetRec == null || _btnPresetMax == null) return;
            bool recOn = (_cfg.ActivePreset == "rec");
            bool maxOn = (_cfg.ActivePreset == "max");

            _btnPresetRec.FillColor = recOn ? MacTheme.Blue : Color.FromArgb(40, 40, 48);
            _btnPresetRec.BorderColor = recOn ? Color.FromArgb(110, 185, 255) : MacTheme.CardBorder;
            _btnPresetRec.ForeColor = recOn ? Color.White : MacTheme.TextSecondary;

            _btnPresetMax.FillColor = maxOn ? MacTheme.Indigo : Color.FromArgb(40, 40, 48);
            _btnPresetMax.BorderColor = maxOn ? Color.FromArgb(165, 160, 255) : MacTheme.CardBorder;
            _btnPresetMax.ForeColor = maxOn ? Color.White : MacTheme.TextSecondary;

            _btnPresetRec.Invalidate();
            _btnPresetMax.Invalidate();
        }

        // ===== LANGUAGE ENGINE (VN / EN) =====
        private void ApplyLanguage()
        {
            Text = Tr("MacVMStudio by HauTranVN (v2.3) — Ảo hóa macOS Metal 3 trên Windows",
                      "MacVMStudio by HauTranVN (v2.3) — Accelerated macOS Metal 3 VM on Windows");
            _lblAppSub.Text = Tr("v2.3 · macOS Metal 3 trên Windows (WHPX + Reims Vulkan · Full Patch)",
                                 "v2.3 · macOS Metal 3 on Windows (WHPX + Reims Vulkan · Full Patch)");

            // Top Horizontal Setup Bar (#3)
            _lblSetupBarTitle.Text = Tr("CÀI ĐẶT NHANH:", "QUICK SETUP:");
            _segView.Items = new[] { Tr("Bảng điều khiển (Đơn giản)", "Dashboard (Simple)"), Tr("Tinh chỉnh Nâng cao", "Advanced Tuning") };

            // Overview Info Card
            _lblInfoHeader.Text = Tr("Cấu hình phần cứng máy thật & Máy ảo", "Host Hardware & VM Profile");
            _btnFullSpecs.Text = Tr("Chi tiết", "Full Specs");
            _lblHostKey.Text = Tr("MÁY CHỦ", "HOST PC");
            _lblCpuKey.Text = "CPU";
            _lblRamKey.Text = "RAM";
            _lblGpuKey.Text = "GPU";
            _lblDispKey.Text = Tr("MÀN HÌNH", "DISPLAY");

            // Quick Config Card
            _lblQuickHeader.Text = Tr("Chế độ hiệu năng & Màn hình", "Performance & Display");
            _btnPresetRec.Text = Tr("✦ Tối ưu", "✦ Optimal");
            _btnPresetMax.Text = Tr("⚡ Max Cấu Hình", "⚡ Max Specs");
            _lblCpuRow.Text = Tr("Số luồng CPU (vCPU)", "VM CPU Threads");
            _lblRamRow.Text = Tr("Dung lượng RAM", "VM Memory (RAM)");
            _lblOptRow.Text = Tr("Hiển thị & Tên CPU", "Display & CPU Name");
            _lblFullScreen.Text = Tr("Full màn hình (1:1)", "Full Screen (1:1)");
            _btnSyncCpuName.Text = Tr("⚡ Nạp tên CPU thật", "⚡ Inject Real CPU");

            // Primary Buttons
            _btnStart.Text = Tr("▶  Khởi động macOS", "▶  Start macOS");
            _btnPause.Text = _vmPaused ? Tr("▶ Tiếp tục (1s)", "▶ Resume (1s)") : Tr("⏸ Tạm dừng (1s)", "⏸ Freeze (1s)");
            _btnStop.Text = Tr("■  Dừng VM", "■  Stop VM");
            _btnShareDir.Text = Tr("Thư mục chung (Share)", "Shared Folder");
            _btnToolsStatus.Text = Tr("Trạng thái Tools", "Tools Status");
            _btnSaveProfile.Text = Tr("Lưu cấu hình", "Save Profile");

            // Advanced Page
            _lblTuningHeader.Text = Tr("Tùy chỉnh chuyên sâu (Đã tự chọn mức tối ưu nhất)", "Advanced Tuning (Auto-configured for best performance)");
            _btnEject.Text = Tr("Tháo đĩa cài (Eject)", "Eject Installer");
            _lblMacOsRow.Text = Tr("Bản cài macOS", "macOS Release");
            if (_cbMacOS != null && _cbMacOS.Items.Count > 0)
            {
                int prevIdx = _cbMacOS.SelectedIndex;
                _cbMacOS.Items[0] = Tr(
                    "tahoe — macOS 26 Tahoe (Reims Metal 3 vGPU · Khuyên dùng)",
                    "tahoe — macOS 26 Tahoe (Reims Metal 3 vGPU · Recommended)");
                if (prevIdx >= 0 && prevIdx < _cbMacOS.Items.Count) _cbMacOS.SelectedIndex = prevIdx;
            }
            _lblSourceRow.Text = Tr("Nguồn bộ cài macOS", "macOS Install Source");
            if (_cbInstallSource != null && _cbInstallSource.Items.Count >= 4)
            {
                _updatingControls = true;
                try
                {
                    int prevS = SourceIndexFromCode(_cfg.InstallSource);
                    _cbInstallSource.Items[0] = Tr("Tải Online Recovery (~1 GB · mặc định)", "Online Recovery Download (~1 GB · Default)");
                    _cbInstallSource.Items[1] = Tr("Tải Full Offline (13–20 GB · tải tiếp nếu đứt)", "Full Offline Download (13–20 GB · Resumable)");
                    _cbInstallSource.Items[2] = Tr("Chọn file bộ cài có sẵn (.dmg / .img)", "Local Installer File (.dmg / .img)");
                    _cbInstallSource.Items[3] = Tr("Nhập ổ đĩa macOS đã cài sẵn (.qcow2 / .img)", "Pre-installed macOS Disk (.qcow2 / .img)");
                    _cbInstallSource.SelectedIndex = prevS;
                }
                finally { _updatingControls = false; }
            }
            UpdateLocalSourceControls();
            _lblGpuRow.Text = Tr("Card đồ họa Vulkan", "Vulkan GPU");
            _lblResDiskRow.Text = Tr("Khung hình & Ổ đĩa", "Resolution & Disk");
            _lblBootArgsRow.Text = "OpenCore boot-args";
            _lblRealCpuName.Text = Tr("Hiển thị đúng tên CPU thật trong About This Mac (RestrictEvents + model-id)", "Show real host CPU name inside About This Mac (RestrictEvents + model-id)");
            _lblRealSmbiosRam.Text = Tr("Truyền bus RAM & loại DDR thật sang SMBIOS Type 17 + Đồng bộ giờ UTC", "Pass real host RAM speed/DDR to SMBIOS Type 17 + UTC clock sync");
            _lblPinPCores.Text = (_host != null && _host.ECores > 0)
                ? Tr(string.Format("Ghim QEMU vào {0} nhân P-Core + High Priority", _host.PCores),
                     string.Format("Pin QEMU to {0} P-Cores + High Priority", _host.PCores))
                : Tr("Ưu tiên CPU High Priority cho QEMU (tự động nhận P-Core nếu có)",
                     "Boost QEMU to High Priority (auto P-Core affinity on hybrid CPUs)");
            _btnPinNow.Text = Tr("⚡ Ghim ngay", "⚡ Pin Now");
            _lblPcMouse.Text = Tr("Chuột PC chuẩn cho Photoshop/C4D/Blender (Tắt cuộn ngược & phẳng gia tốc)", "PC Mouse mode for Photoshop/C4D/Blender (Normal scroll & linear curve)");
            _lblNoUpdate.Text = Tr("Chặn tự động tải bản cập nhật macOS lớn (Bảo vệ driver kext vGPU)", "Block automatic major macOS updates (Protect vGPU kext compatibility)");

            // Console & Footer
            _lblConsoleHeader.Text = Tr("Nhật ký hoạt động & Tiến trình (Live Monitor)", "Activity, Progress & Live Console");
            _btnCopyLog.Text = Tr("Sao chép", "Copy");
            _btnClearLog.Text = Tr("Xóa", "Clear");
            _lblDropBadge.Text = Tr("Copy/Paste File 2 chiều (Ctrl+C ↔ Cmd+V)  ·  WebDAV: http://10.0.2.2:18765  ↔  C:\\MacVM-Share",
                                    "2-Way File Copy/Paste (Ctrl+C ↔ Cmd+V)  ·  WebDAV: http://10.0.2.2:18765  ↔  C:\\MacVM-Share");
            _lblFooterCredits.Text = Tr(
                "MacVMStudio by HauTranVN · Cảm ơn steelbrain (reims-vgpu, metal2vulkan), QEMU Project & Acidanthera (OpenCore)",
                "MacVMStudio by HauTranVN · Thanks to steelbrain (reims-vgpu, metal2vulkan), QEMU Project & Acidanthera (OpenCore)");
            _btnCredits.Text = Tr("♥ Nguồn & Tác giả", "♥ Credits & About");

            RefreshStatusPills();
            RefreshVmInfoCard();
            RefreshProgressStripIdle();
            RebuildConsoleLog();
        }

        private static string SourceCodeFromIndex(int idx)
        {
            switch (idx)
            {
                case 1: return "offline";
                case 2: return "local_installer";
                case 3: return "existing_disk";
                default: return "online";
            }
        }

        private static int SourceIndexFromCode(string code)
        {
            switch (code)
            {
                case "offline": return 1;
                case "local_installer": return 2;
                case "existing_disk": return 3;
                default: return 0;
            }
        }

        private void UpdateLocalSourceControls()
        {
            if (_lblLocalPathRow == null || _txtLocalImage == null || _btnBrowseImage == null) return;
            bool needFile = (_cfg.InstallSource == "local_installer" || _cfg.InstallSource == "existing_disk");
            _lblLocalPathRow.Text = _cfg.InstallSource == "existing_disk"
                ? Tr("File ổ đĩa macOS", "macOS Disk File")
                : (needFile ? Tr("File bộ cài macOS", "Installer Image") : Tr("Thư mục cache tải", "Installer Cache"));
            _txtLocalImage.ReadOnly = !needFile;
            _txtLocalImage.ForeColor = needFile ? MacTheme.TextPrimary : MacTheme.TextSecondary;
            if (!needFile)
            {
                string cacheDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".local\share\reims-ctl\installers");
                _txtLocalImage.Text = cacheDir;
                _btnBrowseImage.Text = Tr("Mở thư mục", "Open Folder");
            }
            else
            {
                _txtLocalImage.Text = _cfg.LocalImagePath ?? "";
                _btnBrowseImage.Text = Tr("Chọn file...", "Browse...");
            }
        }

        private void BrowseLocalImageIntoAdvanced()
        {
            if (_cfg.InstallSource != "local_installer" && _cfg.InstallSource != "existing_disk")
            {
                string cacheDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".local\share\reims-ctl\installers");
                try { Directory.CreateDirectory(cacheDir); Process.Start("explorer.exe", cacheDir); } catch { }
                return;
            }
            string picked = PickMacOsFile(_cfg.InstallSource == "existing_disk");
            if (!string.IsNullOrEmpty(picked))
            {
                _cfg.LocalImagePath = picked;
                _txtLocalImage.Text = picked;
                SaveConfig();
            }
        }

        private string PickMacOsFile(bool isDisk)
        {
            using (var ofd = new OpenFileDialog())
            {
                ofd.Title = isDisk
                    ? Tr("Chọn file ổ cứng macOS đã cài sẵn (.qcow2 / .img)", "Select pre-installed macOS disk image (.qcow2 / .img)")
                    : Tr("Chọn file bộ cài macOS có sẵn (.dmg / .img / .iso)", "Select local macOS installer image (.dmg / .img / .iso)");
                ofd.Filter = isDisk
                    ? Tr("Ổ đĩa ảo macOS (*.qcow2;*.img;*.raw)|*.qcow2;*.img;*.raw|Tất cả file (*.*)|*.*",
                         "macOS Virtual Disk (*.qcow2;*.img;*.raw)|*.qcow2;*.img;*.raw|All files (*.*)|*.*")
                    : Tr("Ảnh đĩa bộ cài macOS (*.dmg;*.img;*.iso;*.raw)|*.dmg;*.img;*.iso;*.raw|Tất cả file (*.*)|*.*",
                         "macOS Installer Image (*.dmg;*.img;*.iso;*.raw)|*.dmg;*.img;*.iso;*.raw|All files (*.*)|*.*");
                ofd.CheckFileExists = true;
                if (!string.IsNullOrEmpty(_cfg.LocalImagePath))
                {
                    try
                    {
                        string d = Path.GetDirectoryName(_cfg.LocalImagePath);
                        if (Directory.Exists(d)) ofd.InitialDirectory = d;
                    }
                    catch { }
                }
                return ofd.ShowDialog(this) == DialogResult.OK ? ofd.FileName : null;
            }
        }

        private void RefreshStatusPills()
        {
            if (_whpxState == 1)
            {
                _pillWhpx.Text = Tr("WHPX: Đã bật", "WHPX: Ready");
                _pillWhpx.DotColor = MacTheme.Green;
                _btnStep1Whpx.Text = Tr("✓ 1. WHPX Đã bật", "✓ 1. WHPX Enabled");
                _btnStep1Whpx.BorderColor = Color.FromArgb(60, 140, 80);
            }
            else
            {
                _pillWhpx.Text = Tr("WHPX: Chưa bật", "WHPX: Off");
                _pillWhpx.DotColor = MacTheme.Red;
                _btnStep1Whpx.Text = Tr("1. Bật WHPX (Admin)", "1. Enable WHPX");
                _btnStep1Whpx.BorderColor = MacTheme.Red;
            }

            if (_hasReims)
            {
                _pillEngine.Text = Tr("vGPU: Sẵn sàng", "vGPU: Ready");
                _pillEngine.DotColor = MacTheme.Green;
                _btnStep2Engine.Text = Tr("✓ 2. Engine Đã cài", "✓ 2. Engine Ready");
                _btnStep2Engine.BorderColor = Color.FromArgb(60, 140, 80);
            }
            else
            {
                _pillEngine.Text = Tr("vGPU: Chưa cài", "vGPU: Missing");
                _pillEngine.DotColor = MacTheme.Amber;
                _btnStep2Engine.Text = Tr("2. Cài Reims Engine", "2. Install Engine");
                _btnStep2Engine.BorderColor = MacTheme.Amber;
            }

            string vmDisk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".local\share\reims-ctl\vms\" + _cfg.VmName + @"\disk.qcow2");
            bool hasVm = File.Exists(vmDisk);
            _btnStep3Create.Text = hasVm
                ? Tr("✓ 3. Đã có VM (Tạo mới)", "✓ 3. VM Ready (New)")
                : Tr("3. Tạo VM & Tải macOS", "3. Create VM & macOS");
            _btnStep3Create.FillColor = hasVm ? MacTheme.NeutralBtn : MacTheme.Blue;
            _btnStep3Create.BorderColor = hasVm ? Color.FromArgb(60, 140, 80) : Color.Transparent;

            bool toolsOn = (DateTime.UtcNow - ClipBridge.LastClipboardPollUtc).TotalSeconds < 10
                        || (DateTime.Now - _agentSeen).TotalSeconds < 15;
            bool vmRunning = Process.GetProcessesByName("qemu-system-x86_64").Length > 0;
            if (toolsOn)
            {
                _pillTools.Text = Tr("Tools: Đã kết nối", "Tools: Connected");
                _pillTools.DotColor = MacTheme.Green;
                _btnStep4Tools.Text = Tr("✓ 4. Tools Đã nối", "✓ 4. Tools Active");
                _btnStep4Tools.BorderColor = Color.FromArgb(60, 140, 80);
            }
            else if (vmRunning)
            {
                _pillTools.Text = _vmPaused ? Tr("VM: Tạm dừng", "VM: Paused") : Tr("VM: Đang chạy", "VM: Running");
                _pillTools.DotColor = _vmPaused ? MacTheme.Amber : MacTheme.Blue;
                _btnStep4Tools.Text = Tr("4. Cài MacVM Tools", "4. Install Tools");
                _btnStep4Tools.BorderColor = MacTheme.Blue;
            }
            else
            {
                _vmPaused = false;
                _pillTools.Text = Tr("Tools: Đang chờ", "Tools: Standby");
                _pillTools.DotColor = MacTheme.TextMuted;
                _btnStep4Tools.Text = Tr("4. Cài MacVM Tools", "4. Install Tools");
                _btnStep4Tools.BorderColor = MacTheme.NeutralBorder;
            }

            _btnStepDoctor.Text = Tr("🩺 Kiểm tra Doctor", "🩺 Run Doctor");
            _pillWhpx.Invalidate();
            _pillEngine.Invalidate();
            _pillTools.Invalidate();
            _btnStep1Whpx.Invalidate();
            _btnStep2Engine.Invalidate();
            _btnStep3Create.Invalidate();
            _btnStep4Tools.Invalidate();
        }

        private void RefreshLiveStatus()
        {
            RefreshStatusPills();
            RefreshVmTelemetry();
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 0) return "0 B";
            if (bytes >= 1073741824L) return (bytes / 1073741824.0).ToString("0.00") + " GB";
            if (bytes >= 1048576L) return (bytes / 1048576.0).ToString("0.0") + " MB";
            if (bytes >= 1024L) return (bytes / 1024.0).ToString("0") + " KB";
            return bytes + " B";
        }

        private static string FormatElapsed(TimeSpan ts)
        {
            if (ts.TotalHours >= 1.0)
                return string.Format("{0:00}:{1:00}:{2:00}", (int)ts.TotalHours, ts.Minutes, ts.Seconds);
            return string.Format("{0:00}:{1:00}", (int)ts.TotalMinutes, ts.Seconds);
        }

        private void TickProgressAnimation()
        {
            if (_progBar == null || IsDisposed) return;
            if (_progBar.Indeterminate || _progBar.PulseActive)
            {
                _progBar.AnimPhase += 0.032f;
                if (_progBar.AnimPhase > 1000f) _progBar.AnimPhase = 0f;
                _progBar.Invalidate();
            }
            if (_taskRunning && _taskStartUtc != DateTime.MinValue)
            {
                RenderTaskProgressBar();
            }
        }

        private void RefreshProgressStripIdle()
        {
            if (_progBar == null || _lblProgStage == null || _lblProgMetrics == null) return;
            if (_taskRunning) { RenderTaskProgressBar(); return; }
            if (Process.GetProcessesByName("qemu-system-x86_64").Length > 0) return;

            string vmDisk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".local\share\reims-ctl\vms\" + _cfg.VmName + @"\disk.qcow2");
            bool hasVm = File.Exists(vmDisk);
            string vmToml = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".local\share\reims-ctl\vms\" + _cfg.VmName + @"\vm.toml");
            bool hasInstaller = File.Exists(vmToml) && File.ReadAllText(vmToml).Contains("installer =");

            if (_hasCompletedTask && _lastTaskExitCode != 0)
            {
                _progBar.Indeterminate = false;
                _progBar.PulseActive = false;
                _progBar.BarColor = MacTheme.Red;
                _progBar.Value = 100;
                _lblProgStage.ForeColor = MacTheme.Red;
                _lblProgStage.Text = Tr("✗ Tác vụ gần nhất báo lỗi — xem chi tiết nhật ký bên dưới",
                                        "✗ Last task failed — check live console below");
                _lblProgMetrics.ForeColor = MacTheme.Red;
                _lblProgMetrics.Text = "Exit " + _lastTaskExitCode;
                _progBar.Invalidate();
                return;
            }

            _progBar.Indeterminate = false;
            _progBar.PulseActive = false;
            _progBar.BarColor = hasVm ? MacTheme.Green : MacTheme.Blue;
            _progBar.Value = _hasCompletedTask ? 100 : 0;
            _lblProgStage.ForeColor = hasVm ? MacTheme.TextSecondary : MacTheme.TextMuted;
            _lblProgStage.Text = hasVm
                ? (hasInstaller
                    ? Tr("Sẵn sàng · Đã gắn đĩa cài — bấm ▶ Khởi động để cài",
                         "Ready · Installer attached — click ▶ Start to install")
                    : Tr("Sẵn sàng · Máy ảo NVMe sẵn sàng — bấm ▶ Khởi động",
                         "Ready · NVMe VM ready — click ▶ Start macOS"))
                : Tr("Sẵn sàng · Bấm '3. Tạo VM & Tải macOS' để tạo hoặc nhập file",
                     "Ready · Click '3. Create VM & macOS' to download or import");
            long diskLen = 0;
            if (hasVm) { try { diskLen = new FileInfo(vmDisk).Length; } catch { } }
            _lblProgMetrics.ForeColor = MacTheme.TextMuted;
            _lblProgMetrics.Text = hasVm ? ("disk.qcow2: " + FormatBytes(diskLen)) : "—";
            _progBar.Invalidate();
        }

        private void RenderTaskProgressBar()
        {
            if (_progBar == null || IsDisposed || !IsHandleCreated) return;
            TimeSpan elapsed = _taskStartUtc != DateTime.MinValue ? (DateTime.UtcNow - _taskStartUtc) : TimeSpan.Zero;
            string title = Tr(_taskTitleVi, _taskTitleEn);
            string stage = string.IsNullOrEmpty(_taskStepDetail) ? title : (title + " · " + _taskStepDetail);
            _lblProgStage.ForeColor = MacTheme.Blue;
            _lblProgStage.Text = stage;
            _progBar.BarColor = MacTheme.Blue;

            if (_taskPct >= 0)
            {
                _progBar.Indeterminate = false;
                _progBar.PulseActive = (_taskPct < 100);
                _progBar.Value = _taskPct;
                string sizePart = string.IsNullOrEmpty(_taskSizeDetail) ? "" : (" · " + _taskSizeDetail);
                _lblProgMetrics.ForeColor = MacTheme.Teal;
                _lblProgMetrics.Text = string.Format("{0}%{1} · {2}", _taskPct, sizePart, FormatElapsed(elapsed));
            }
            else
            {
                _progBar.Indeterminate = true;
                _progBar.PulseActive = false;
                string sizePart = string.IsNullOrEmpty(_taskSizeDetail) ? Tr("Đang xử lý...", "Working...") : _taskSizeDetail;
                _lblProgMetrics.ForeColor = MacTheme.Teal;
                _lblProgMetrics.Text = string.Format("{0} · {1}", sizePart, FormatElapsed(elapsed));
            }
            _progBar.Invalidate();
        }

        private void UpdateProgressFromOutputLine(string line)
        {
            if (string.IsNullOrWhiteSpace(line) || !_taskRunning) return;
            string trimmed = line.Trim();

            // Strip leading "macos-vm: " prefix from reims-ctl progress lines
            int colon = trimmed.IndexOf(": ");
            string body = (colon > 0 && colon < 28) ? trimmed.Substring(colon + 2).Trim() : trimmed;

            var m = _rxPct.Match(body);
            if (m.Success)
            {
                int pct;
                if (int.TryParse(m.Groups[1].Value, out pct))
                {
                    _taskPct = Math.Max(0, Math.Min(100, pct));
                    if (m.Groups[2].Success && !string.IsNullOrEmpty(m.Groups[2].Value))
                        _taskSizeDetail = m.Groups[2].Value.Trim();
                    string stepPart = body.Substring(0, m.Index).Trim().TrimEnd(':').Trim();
                    if (!string.IsNullOrEmpty(stepPart)) _taskStepDetail = stepPart;
                }
            }
            else
            {
                var ms = _rxSizeOnly.Match(body);
                if (ms.Success)
                {
                    _taskSizeDetail = ms.Groups[1].Value.Trim();
                    string stepPart = body.Substring(0, ms.Index).Trim().TrimEnd(':').Trim();
                    if (!string.IsNullOrEmpty(stepPart)) _taskStepDetail = stepPart;
                }
                else
                {
                    string lower = body.ToLowerInvariant();
                    if (lower.Contains("downloading") || lower.Contains("converting") || lower.Contains("copying")
                        || lower.Contains("creating") || lower.Contains("extracting") || lower.Contains("verifying")
                        || lower.Contains("building") || lower.Contains("opencore") || lower.Contains("presenting"))
                    {
                        _taskStepDetail = body.Length > 58 ? body.Substring(0, 58) + "..." : body;
                        if (lower.Contains("creating the disk") || lower.Contains("copying the")) _taskPct = -1;
                    }
                }
            }

            try { if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(RenderTaskProgressBar)); } catch { }
        }

        private void RefreshVmTelemetry()
        {
            if (_taskRunning || _progBar == null || IsDisposed) return;

            var procs = Process.GetProcessesByName("qemu-system-x86_64");
            if (procs.Length == 0)
            {
                if (_lastQemuPid != -1)
                {
                    _lastQemuPid = -1;
                    _lastDiskBytes = -1;
                    _lastHeartbeatDiskBytes = -1;
                    RefreshProgressStripIdle();
                }
                return;
            }

            Process q = procs[0];
            try
            {
                DateTime now = DateTime.UtcNow;
                TimeSpan cpuNow = q.TotalProcessorTime;
                ulong ioNow;
                bool hasIo = ProcessIoHelper.TryGetIoBytes(q, out ioNow);

                string vmDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".local\share\reims-ctl\vms\" + _cfg.VmName);
                string vmDisk = Path.Combine(vmDir, "disk.qcow2");
                string vmToml = Path.Combine(vmDir, "vm.toml");
                long diskBytes = 0;
                try { if (File.Exists(vmDisk)) diskBytes = new FileInfo(vmDisk).Length; } catch { }
                bool installerAttached = false;
                try { if (File.Exists(vmToml)) installerAttached = File.ReadAllText(vmToml).Contains("installer ="); } catch { }

                double cpuPct = 0.0;
                double ioMBs = 0.0;
                double diskGrowMBs = 0.0;

                if (q.Id != _lastQemuPid)
                {
                    _lastQemuPid = q.Id;
                    try { _vmWatchStartUtc = q.StartTime.ToUniversalTime(); } catch { _vmWatchStartUtc = now; }
                    _lastTelUtc = now;
                    _lastQemuCpu = cpuNow;
                    _lastQemuIo = ioNow;
                    _lastDiskBytes = diskBytes;
                    _lastHeartbeatUtc = now;
                    _lastHeartbeatDiskBytes = diskBytes;
                }
                else
                {
                    double dt = (now - _lastTelUtc).TotalSeconds;
                    if (dt >= 0.4)
                    {
                        double dCpuMs = (cpuNow - _lastQemuCpu).TotalMilliseconds;
                        cpuPct = Math.Max(0.0, Math.Min(100.0, (dCpuMs / (dt * 1000.0 * Math.Max(1, Environment.ProcessorCount))) * 100.0));
                        if (hasIo && ioNow >= _lastQemuIo)
                            ioMBs = (ioNow - _lastQemuIo) / (dt * 1048576.0);
                        if (_lastDiskBytes >= 0 && diskBytes >= _lastDiskBytes)
                            diskGrowMBs = (diskBytes - _lastDiskBytes) / (dt * 1048576.0);

                        _lastTelUtc = now;
                        _lastQemuCpu = cpuNow;
                        _lastQemuIo = ioNow;
                        _lastDiskBytes = diskBytes;
                    }
                }

                TimeSpan elapsed = now - _vmWatchStartUtc;
                string elStr = FormatElapsed(elapsed);
                string growStr = diskGrowMBs >= 0.1 ? string.Format(" (+{0:0.0} MB/s)", diskGrowMBs) : "";

                if (_vmPaused)
                {
                    _progBar.Indeterminate = false;
                    _progBar.PulseActive = false;
                    _progBar.BarColor = MacTheme.Amber;
                    _progBar.Value = 100;
                    _lblProgStage.ForeColor = MacTheme.Amber;
                    _lblProgStage.Text = Tr("⏸ macOS đang tạm dừng (Freeze · 0% CPU)", "⏸ macOS Frozen (0% CPU)");
                    _lblProgMetrics.ForeColor = MacTheme.TextSecondary;
                    _lblProgMetrics.Text = string.Format("Ổ VM: {0} · {1}", FormatBytes(diskBytes), elStr);
                }
                else if (installerAttached)
                {
                    // Active macOS Recovery / OS Installation live monitor
                    const double typicalInstallBytes = 26.0 * 1073741824.0; // ~26 GB typical macOS install footprint
                    bool hasStartedWriting = diskBytes > (250L * 1048576L);
                    int estPct = hasStartedWriting ? Math.Max(2, Math.Min(96, (int)Math.Round((diskBytes / typicalInstallBytes) * 100.0))) : -1;

                    _progBar.BarColor = MacTheme.Teal;
                    if (estPct > 0)
                    {
                        _progBar.Indeterminate = false;
                        _progBar.PulseActive = true;
                        _progBar.Value = estPct;
                        _lblProgStage.ForeColor = MacTheme.Teal;
                        _lblProgStage.Text = Tr(
                            string.Format("Đang cài macOS (~{0}% ước lượng ổ đĩa · đang chạy)", estPct),
                            string.Format("Installing macOS (~{0}% disk est. · active)", estPct));
                    }
                    else
                    {
                        _progBar.Indeterminate = true;
                        _progBar.PulseActive = false;
                        _lblProgStage.ForeColor = MacTheme.Teal;
                        _lblProgStage.Text = Tr("Đang ở macOS Recovery / Đang tải bộ cài từ Apple...",
                                                "In macOS Recovery / Downloading installer from Apple...");
                    }

                    _lblProgMetrics.ForeColor = MacTheme.TextPrimary;
                    _lblProgMetrics.Text = string.Format(
                        Tr("Ổ VM: {0}{1} · CPU {2:0}% · I/O {3:0.0} MB/s · {4}",
                           "Disk: {0}{1} · CPU {2:0}% · I/O {3:0.0} MB/s · {4}"),
                        FormatBytes(diskBytes), growStr, cpuPct, ioMBs, elStr);

                    // Write periodic heartbeat to Live Console every 60s or every +1 GB growth so user knows it's NOT frozen
                    long growthSinceHb = (_lastHeartbeatDiskBytes >= 0) ? (diskBytes - _lastHeartbeatDiskBytes) : 0;
                    if ((now - _lastHeartbeatUtc).TotalSeconds >= 60.0 || growthSinceHb >= 1073741824L)
                    {
                        _lastHeartbeatUtc = now;
                        _lastHeartbeatDiskBytes = diskBytes;
                        string estTagVi = estPct > 0 ? string.Format(" (~{0}% ước lượng)", estPct) : "";
                        string estTagEn = estPct > 0 ? string.Format(" (~{0}% est.)", estPct) : "";
                        string deltaTag = growthSinceHb > 1048576L ? (" (+" + FormatBytes(growthSinceHb) + ")") : "";
                        AppendLog(
                            string.Format("[Tiến trình cài macOS · {0}] Đang hoạt động bình thường{1} — Ổ VM: {2}{3} | CPU: {4:0}% | I/O: {5:0.0} MB/s\n",
                                elStr, estTagVi, FormatBytes(diskBytes), deltaTag, cpuPct, ioMBs),
                            string.Format("[macOS Install Monitor · {0}] Active & healthy{1} — VM Disk: {2}{3} | CPU: {4:0}% | I/O: {5:0.0} MB/s\n",
                                elStr, estTagEn, FormatBytes(diskBytes), deltaTag, cpuPct, ioMBs),
                            MacTheme.Teal);
                    }
                }
                else
                {
                    _progBar.Indeterminate = false;
                    _progBar.PulseActive = false;
                    _progBar.BarColor = MacTheme.Green;
                    _progBar.Value = 100;
                    _lblProgStage.ForeColor = MacTheme.Green;
                    _lblProgStage.Text = Tr("● macOS đang chạy (Metal 3 Vulkan vGPU)", "● macOS Running (Metal 3 Vulkan vGPU)");
                    _lblProgMetrics.ForeColor = MacTheme.TextSecondary;
                    _lblProgMetrics.Text = string.Format(
                        Tr("Ổ VM: {0} · CPU {1:0}% · I/O {2:0.0} MB/s · {3}",
                           "Disk: {0} · CPU {1:0}% · I/O {2:0.0} MB/s · {3}"),
                        FormatBytes(diskBytes), cpuPct, ioMBs, elStr);
                }
                _progBar.Invalidate();
            }
            catch { }
            finally
            {
                foreach (var p in procs) { try { p.Dispose(); } catch { } }
            }
        }

        private void RefreshVmInfoCard()
        {
            int selCores = _stpCores.Value;
            int selRam = _stpRam.Value;
            string selGpu = _cbGpu.SelectedItem != null ? _cbGpu.SelectedItem.ToString() : _cfg.GpuName;
            string selRes = _cbRes.SelectedItem != null ? _cbRes.SelectedItem.ToString() : _cfg.Resolution;
            int dispCount = 1; // multi-monitor hidden in this build
            bool full = _tglFullScreen != null ? _tglFullScreen.Checked : _cfg.Borderless;

            if (_host == null)
            {
                _lblHostVal.Text = Environment.MachineName + " · " + Tr("Đang quét...", "Scanning...");
                _lblCpuVal.Text = Tr("Đang đọc CPU...", "Detecting CPU...");
                _lblRamVal.Text = Tr("Đang đọc RAM...", "Detecting RAM...");
                _lblGpuVal.Text = Tr("Đang đọc GPU...", "Detecting GPU...");
                _lblDispVal.Text = selRes;
                return;
            }

            string board = string.IsNullOrEmpty(_host.BoardName) ? _host.PcModel : _host.BoardName;
            _lblHostVal.Text = Environment.MachineName + (string.IsNullOrEmpty(board) ? "" : " · " + board);

            bool isMaxCpu = selCores >= _host.MaxSafeCores;
            bool isMaxRam = selRam >= _host.MaxSafeRamGB;

            _lblCpuVal.Text = _host.CpuLine(IsEn) + string.Format("  [VM: {0} vCPU{1}]", selCores, isMaxCpu ? " MAX" : "");
            _lblRamVal.Text = _host.RamLine(selRam, IsEn) + (isMaxRam ? "  [MAX]" : "");
            _lblGpuVal.Text = _host.GpuLine(selGpu, IsEn);
            string modeStr = full ? Tr("Full màn hình (1:1)", "Full Screen (1:1)") : selRes;
            _lblDispVal.Text = string.Format(Tr("{0}×{1} @ {2} Hz  ·  VM: {3}",
                                                "{0}×{1} @ {2} Hz  ·  VM: {3}"),
                _host.ScreenW, _host.ScreenH, _host.ScreenHz, modeStr);

            _lblCpuMeta.Text = _host.ECores > 0
                ? Tr(string.Format("/ {0} luồng ({1} nhân · {2}P+{3}E)", _host.CpuThreads, _host.CpuCores, _host.PCores, _host.ECores),
                     string.Format("/ {0} threads ({1}C · {2}P+{3}E)", _host.CpuThreads, _host.CpuCores, _host.PCores, _host.ECores))
                : Tr(string.Format("/ {0} luồng ({1} nhân)", _host.CpuThreads, _host.CpuCores),
                     string.Format("/ {0} threads ({1} cores)", _host.CpuThreads, _host.CpuCores));

            string ramSpec = _host.RamType + (_host.RamMHz > 0 ? " " + _host.RamMHz + " MT/s" : "");
            int winLeftRam = Math.Max(0, _host.TotalRamGB - selRam);
            _lblRamMeta.Text = Tr(
                string.Format("/ {0} GB {1} (Chừa Win: {2} GB)", _host.TotalRamGB, ramSpec, winLeftRam),
                string.Format("/ {0} GB {1} (Win left: {2} GB)", _host.TotalRamGB, ramSpec, winLeftRam));
            _lblRamMeta.ForeColor = (winLeftRam <= _host.ReservedRamGB) ? MacTheme.Amber : MacTheme.TextSecondary;
        }

        // (#4) Clicking Optimal lights up Optimal and turns off Max
        private void ApplyRecommendedPreset(bool logMsg)
        {
            if (_host == null) return;
            _updatingControls = true;
            try
            {
                _stpCores.Maximum = Math.Max(2, _host.CpuThreads);
                _stpCores.Value = Math.Min(_stpCores.Maximum, Math.Max(2, _host.SugCores));
                _stpRam.Maximum = Math.Max(4, _host.TotalRamGB);
                _stpRam.Value = Math.Min(_stpRam.Maximum, Math.Max(4, _host.SugRamGB));
                int gIdx = _cbGpu.FindStringExact(_host.SugGpu);
                if (gIdx >= 0) _cbGpu.SelectedIndex = gIdx;
                int rIdx = _cbRes.FindStringExact(_host.SugRes);
                if (rIdx >= 0) _cbRes.SelectedIndex = rIdx;
                _tglPinPCores.Checked = _host.PThreads > 0 && _host.SugCores <= _host.PThreads;
                _cfg.ActivePreset = "rec";
            }
            finally { _updatingControls = false; }
            UpdatePresetButtonsVisual();
            RefreshVmInfoCard();
            SaveConfig();
            if (logMsg)
            {
                AppendLog(
                    string.Format("[✦ Tối ưu] Đã chọn cấu hình cân bằng tốt nhất: {0} vCPU (ghim P-Core), {1} GB RAM ({2} {3} MT/s), GPU {4}, chừa {5} GB RAM cho Windows hoạt động thoải mái.\n",
                        _stpCores.Value, _stpRam.Value, _host.RamType, _host.RamMHz, _cbGpu.SelectedItem, _host.TotalRamGB - _stpRam.Value),
                    string.Format("[✦ Optimal] Selected best balanced preset: {0} vCPU (P-Core pinned), {1} GB RAM ({2} {3} MT/s), GPU {4}, leaving {5} GB RAM for Windows.\n",
                        _stpCores.Value, _stpRam.Value, _host.RamType, _host.RamMHz, _cbGpu.SelectedItem, _host.TotalRamGB - _stpRam.Value), MacTheme.Blue);
            }
        }

        // (#4, #8) Clicking Max lights up Max, reserves minimal RAM/CPU for Windows, and prints BIG BOLD RED warning
        private void ApplyMaxPreset()
        {
            if (_host == null) return;
            _updatingControls = true;
            try
            {
                _stpCores.Maximum = Math.Max(2, _host.CpuThreads);
                _stpCores.Value = _host.MaxSafeCores;
                _stpRam.Maximum = Math.Max(4, _host.TotalRamGB);
                _stpRam.Value = _host.MaxSafeRamGB;
                int gIdx = _cbGpu.FindStringExact(_host.SugGpu);
                if (gIdx >= 0) _cbGpu.SelectedIndex = gIdx;
                string natRes = _host.ScreenW + "x" + _host.ScreenH;
                int rIdx = _cbRes.FindStringExact(natRes);
                if (rIdx < 0)
                {
                    _cbRes.Items.Insert(0, natRes);
                    rIdx = 0;
                }
                _cbRes.SelectedIndex = rIdx;
                _tglPinPCores.Checked = false; // Disable 16-thread P-Core cap so all allocated threads run
                _cfg.ActivePreset = "max";
            }
            finally { _updatingControls = false; }
            UpdatePresetButtonsVisual();
            RefreshVmInfoCard();
            SaveConfig();

            AppendBigRedWarning(
                string.Format("⚠ CẢNH BÁO ĐỎ — ĐÃ BẬT MAX CẤU HÌNH ({0} vCPU / {1} GB RAM):\n" +
                              "• Hệ thống đã tự động trừ lại đúng {2} luồng CPU + {3} GB RAM tối thiểu cho Windows và driver NVIDIA Vulkan.\n" +
                              "• KHI CHẠY MÁY ẢO Ở CHẾ ĐỘ NÀY: CHỈ NÊN TẬP TRUNG DÙNG MACOS! Đóng trình duyệt nhiều tab, game hoặc app nặng bên Windows vì tài nguyên Windows đã cạn sát đáy.\n",
                    _stpCores.Value, _stpRam.Value, _host.ReservedCores, _host.ReservedRamGB),
                string.Format("⚠ CRITICAL WARNING — MAX SPECS ENABLED ({0} vCPU / {1} GB RAM):\n" +
                              "• Auto-reserved {2} CPU threads + {3} GB RAM as the bare minimum for Windows and the NVIDIA Vulkan driver.\n" +
                              "• WHILE RUNNING IN MAX MODE: FOCUS ONLY ON MACOS! Close heavy Windows apps/browsers because Windows host resources are near depletion.\n",
                    _stpCores.Value, _stpRam.Value, _host.ReservedCores, _host.ReservedRamGB));
        }

        private void ClearLog()
        {
            lock (_logLock) _logEntries.Clear();
            if (_rtbLog != null && !IsDisposed && IsHandleCreated)
                _rtbLog.Clear();
        }

        private void RenderLogEntry(LogEntry entry)
        {
            string txt = IsEn ? entry.En : entry.Vi;
            _rtbLog.SelectionStart = _rtbLog.TextLength;
            _rtbLog.SelectionLength = 0;
            if (entry.BigRed)
            {
                _rtbLog.SelectionColor = Color.FromArgb(255, 75, 65);
                _rtbLog.SelectionFont = _bigRedFont;
                _rtbLog.AppendText("\n" + txt + "\n");
                _rtbLog.SelectionFont = _rtbLog.Font;
            }
            else
            {
                _rtbLog.SelectionColor = entry.Color;
                _rtbLog.SelectionFont = _rtbLog.Font;
                _rtbLog.AppendText(txt);
            }
        }

        private void RebuildConsoleLog()
        {
            if (_rtbLog == null || IsDisposed || !IsHandleCreated) return;
            List<LogEntry> snapshot;
            lock (_logLock) snapshot = new List<LogEntry>(_logEntries);
            _rtbLog.SuspendLayout();
            _rtbLog.Clear();
            foreach (var entry in snapshot) RenderLogEntry(entry);
            _rtbLog.ScrollToCaret();
            _rtbLog.ResumeLayout();
        }

        private void PushLogEntry(LogEntry entry)
        {
            lock (_logLock)
            {
                _logEntries.Add(entry);
                if (_logEntries.Count > 5000) _logEntries.RemoveRange(0, _logEntries.Count - 4000);
            }
            if (IsDisposed || !IsHandleCreated) return;
            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (IsDisposed || !IsHandleCreated) return;
                        RenderLogEntry(entry);
                        _rtbLog.ScrollToCaret();
                    }));
                }
                catch { }
                return;
            }
            RenderLogEntry(entry);
            _rtbLog.ScrollToCaret();
        }

        private void AppendBigRedWarning(string vi, string en)
        {
            PushLogEntry(new LogEntry { Vi = vi, En = en, Color = Color.FromArgb(255, 75, 65), BigRed = true });
        }

        private void AppendBigRedWarning(string text)
        {
            AppendBigRedWarning(text, text);
        }

        private void AppendLog(string vi, string en, Color? color = null)
        {
            PushLogEntry(new LogEntry { Vi = vi, En = en, Color = color ?? Color.FromArgb(222, 222, 228), BigRed = false });
        }

        private void AppendLog(string text, Color? color = null)
        {
            AppendLog(text, text, color);
        }

        private void AppendExternalLine(string line, Color? color = null)
        {
            string vi = line, en = line;
            if (line.Contains("=== KIỂM TRA WINDOWS HYPERVISOR PLATFORM (WHPX) ===") || line.Contains("=== KIEM TRA WINDOWS HYPERVISOR PLATFORM (WHPX) ===") || line.Contains("=== CHECKING WINDOWS HYPERVISOR PLATFORM (WHPX) ==="))
            {
                vi = "=== KIỂM TRA WINDOWS HYPERVISOR PLATFORM (WHPX) ===";
                en = "=== CHECKING WINDOWS HYPERVISOR PLATFORM (WHPX) ===";
            }
            else if (line.StartsWith("WHPX: ĐÃ BẬT") || line.StartsWith("WHPX: DA BAT") || line.StartsWith("WHPX: ENABLED"))
            {
                vi = "WHPX: ĐÃ BẬT (InstallState = 1)";
                en = "WHPX: ENABLED (InstallState = 1)";
            }
            else if (line.StartsWith("WHPX: CHƯA BẬT") || line.StartsWith("WHPX: CHUA BAT") || line.StartsWith("WHPX: DISABLED"))
            {
                vi = "WHPX: CHƯA BẬT -> Bấm '1. Bật WHPX' và khởi động lại máy";
                en = "WHPX: DISABLED -> Click '1. Enable WHPX' and restart PC";
            }
            else if (line.Contains("=== DANH SÁCH GPU VULKAN ===") || line.Contains("=== DANH SACH GPU VULKAN ===") || line.Contains("=== VULKAN GPU LIST ==="))
            {
                vi = "=== DANH SÁCH GPU VULKAN ===";
                en = "=== VULKAN GPU LIST ===";
            }
            else if (line.StartsWith("[MacVM Native] Đang cài đặt") || line.StartsWith("[MacVM Native] Cai dat") || line.StartsWith("[MacVM Native] Installing"))
            {
                vi = "[MacVM Native] Đang cài đặt / Cập nhật steelbrain/reims-vgpu...";
                en = "[MacVM Native] Installing / Updating steelbrain/reims-vgpu...";
            }
            AppendLog(vi + "\n", en + "\n", color);
        }

        // (#1) Inject RestrictEvents.kext + revcpu=1 into OpenCore image + CPU model-id so About This Mac shows real CPU name
        private void PatchOpenCoreRealCpuNameAsync()
        {
            SaveConfig();
            Task.Run(() =>
            {
                try
                {
                    bool ok = EnsureOpenCoreRealCpuKexts(true);
                    if (ok)
                    {
                        string cpuBrand = (_host != null && !string.IsNullOrEmpty(_host.CpuName)) ? _host.CpuName : "Host CPU";
                        AppendLog(
                            string.Format("[OK] Đã nạp RestrictEvents.kext + Lilu.kext vào OpenCore và gắn tên CPU thật '{0}'.\n" +
                                          "  ↳ Khởi động lại máy ảo macOS 1 lần để mục About This Mac hiển thị đúng '{0}'!\n", cpuBrand),
                            string.Format("[OK] Injected RestrictEvents.kext + Lilu.kext into OpenCore with real CPU name '{0}'.\n" +
                                          "  ↳ Restart macOS VM once for About This Mac to display '{0}'!\n", cpuBrand), MacTheme.Green);
                    }
                }
                catch (Exception ex)
                {
                    AppendLog("[Lỗi nạp tên CPU] " + ex.Message + "\n", "[CPU Name Patch Error] " + ex.Message + "\n", MacTheme.Red);
                }
            });
        }

        private bool EnsureOpenCoreRealCpuKexts(bool verbose)
        {
            string vmDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".local\share\reims-ctl\vms\" + _cfg.VmName);
            string ocPath = Path.Combine(vmDir, "opencore.qcow2");
            if (!File.Exists(ocPath) || !File.Exists(_reimsUtil))
            {
                if (verbose) AppendLog("[Chưa có opencore.qcow2] Hãy tạo VM trước.\n", "[Missing opencore.qcow2] Create VM first.\n", MacTheme.Amber);
                return false;
            }

            // Check if RestrictEvents.kext is already inside opencore.qcow2
            byte[] ocBytes = File.ReadAllBytes(ocPath);
            string ascii = Encoding.ASCII.GetString(ocBytes);
            bool alreadyHas = ascii.IndexOf("RestrictEvents.kext", StringComparison.OrdinalIgnoreCase) >= 0;
            if (alreadyHas && !verbose) return false;

            bool vmRunning = Process.GetProcessesByName("qemu-system-x86_64").Length > 0;
            if (vmRunning)
            {
                if (verbose)
                {
                    if (alreadyHas)
                        AppendLog("[OpenCore] Đĩa OpenCore đã có sẵn RestrictEvents.kext. Hãy tắt VM rồi bật lại để áp dụng tên CPU thật.\n",
                                  "[OpenCore] OpenCore image already contains RestrictEvents.kext. Stop and start the VM to apply the real CPU name.\n", MacTheme.Amber);
                    else
                        AppendLog("[OpenCore] Máy ảo đang chạy nên file opencore.qcow2 đang được khóa. Hãy bấm 'Dừng VM', sau đó bấm 'Khởi động macOS' (app sẽ tự động nạp RestrictEvents.kext trước khi mở VM)!\n",
                                  "[OpenCore] VM is currently running so opencore.qcow2 is locked. Click 'Stop VM', then 'Start macOS' (Studio will auto-inject RestrictEvents.kext before launch)!\n", MacTheme.Amber);
                }
                return false;
            }

            string kextCustomDir = Path.Combine(_appDir, "kexts");
            string liluPath = Path.Combine(kextCustomDir, "Lilu.kext");
            string revPath = Path.Combine(kextCustomDir, "RestrictEvents.kext");
            if (!Directory.Exists(liluPath) || !Directory.Exists(revPath))
            {
                if (verbose) AppendLog("[Thiếu kext] Không tìm thấy Lilu.kext / RestrictEvents.kext trong thư mục kexts.\n", "[Missing kext] Lilu.kext / RestrictEvents.kext not found in kexts folder.\n", MacTheme.Amber);
                return false;
            }

            // Locate reims-ctl prebuilt kexts directory
            string prebuiltRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".local\share\reims-ctl\prebuilt");
            string reimsKextDir = null;
            if (Directory.Exists(prebuiltRoot))
            {
                reimsKextDir = Directory.GetDirectories(prebuiltRoot, "kexts-*")
                    .OrderByDescending(d => Directory.GetLastWriteTimeUtc(d))
                    .FirstOrDefault();
            }
            if (string.IsNullOrEmpty(reimsKextDir)) return false;

            // Extract existing SMBIOS identity from opencore.qcow2 so Apple ID / machine identity stays 100% identical
            string model = "iMac20,1", serial = "C02D83ZDPN5T", mlb = "C02034609CDPHC1FB", uuid = "205264C3-2728-4273-B107-928E084A658F", rom = "52:54:00:2c:23:46";
            try
            {
                model = ExtractPlistString(ascii, "SystemProductName") ?? model;
                serial = ExtractPlistString(ascii, "SystemSerialNumber") ?? serial;
                mlb = ExtractPlistString(ascii, "MLB") ?? mlb;
                uuid = ExtractPlistString(ascii, "SystemUUID") ?? uuid;
                string vmToml = Path.Combine(vmDir, "vm.toml");
                if (File.Exists(vmToml))
                {
                    foreach (var ln in File.ReadAllLines(vmToml))
                    {
                        if (ln.Trim().StartsWith("mac ="))
                            rom = ln.Split('=')[1].Trim().Trim('"', '\'');
                    }
                }
            }
            catch { }

            string bootArgs = "keepsyms=1 tlbto_us=0 vti=9 -lilubetaall -revbeta revcpu=1";
            string newOc = Path.Combine(vmDir, "opencore.realcpu.qcow2");
            if (File.Exists(newOc)) File.Delete(newOc);

            var args = new StringBuilder();
            args.AppendFormat("opencore -o \"{0}\" --model \"{1}\" --serial \"{2}\" --mlb \"{3}\" --uuid \"{4}\" --rom \"{5}\" --boot-args \"{6}\" --no-ovmf",
                newOc, model, serial, mlb, uuid, rom, bootArgs);
            if (_cfg.DisableSip) args.Append(" --disable-sip");

            string[] kextOrder = new[]
            {
                Path.Combine(reimsKextDir, "Graft.kext"),
                Path.Combine(reimsKextDir, "ReimsGraphics.kext"),
                Path.Combine(reimsKextDir, "RgfxGate.kext"),
                liluPath,
                revPath
            };
            foreach (var kp in kextOrder)
            {
                if (Directory.Exists(kp))
                    args.AppendFormat(" --add-kext \"{0},20.0.0\"", kp);
            }

            var psi = new ProcessStartInfo
            {
                FileName = _reimsUtil,
                Arguments = args.ToString(),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            psi.EnvironmentVariables["HOME"] = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            using (var p = Process.Start(psi))
            {
                p.WaitForExit(30000);
                if (p.ExitCode != 0 || !File.Exists(newOc))
                {
                    string err = p.StandardError.ReadToEnd();
                    if (verbose) AppendLog("[reims-util opencore] " + err + "\n", MacTheme.Red);
                    return false;
                }
            }

            string bakOc = Path.Combine(vmDir, "opencore.pre-realcpu.qcow2");
            if (!File.Exists(bakOc)) File.Copy(ocPath, bakOc, true);
            File.Copy(newOc, ocPath, true);
            File.Delete(newOc);
            return true;
        }

        private static string ExtractPlistString(string xml, string key)
        {
            string tag = "<key>" + key + "</key>";
            int i = xml.IndexOf(tag, StringComparison.Ordinal);
            if (i < 0) return null;
            int s = xml.IndexOf("<string>", i + tag.Length, StringComparison.Ordinal);
            if (s < 0 || s - i > 120) return null;
            s += 8;
            int e = xml.IndexOf("</string>", s, StringComparison.Ordinal);
            if (e < 0 || e - s > 120) return null;
            return xml.Substring(s, e - s).Trim();
        }

        // Instant 1-Second VM Freeze / Resume via QMP Unix Socket
        private void TogglePauseVm()
        {
            string vmDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".local\share\reims-ctl\vms\" + _cfg.VmName);
            string qmpPath = Path.Combine(vmDir, "qmp.sock");
            if (!File.Exists(qmpPath) || Process.GetProcessesByName("qemu-system-x86_64").Length == 0)
            {
                AppendLog("[Tạm dừng] Máy ảo chưa chạy.\n", "[Freeze] VM is not running.\n", MacTheme.Amber);
                return;
            }
            string cmd = _vmPaused ? "cont" : "stop";
            Task.Run(() =>
            {
                try
                {
                    if (SendQmpCommand(qmpPath, cmd))
                    {
                        _vmPaused = !_vmPaused;
                        BeginInvoke(new Action(() =>
                        {
                            ApplyLanguage();
                            if (_vmPaused)
                                AppendLog("[⏸ Tạm dừng] Đã đóng băng máy ảo macOS tức thì (0% tải CPU/GPU). Bấm '▶ Tiếp tục' để làm việc tiếp trong 1 giây!\n",
                                          "[⏸ Frozen] macOS VM paused instantaneously (0% CPU/GPU load). Click '▶ Resume' to continue in 1 second!\n", MacTheme.Amber);
                            else
                                AppendLog("[▶ Tiếp tục] Máy ảo macOS đã hoạt động trở lại!\n",
                                          "[▶ Resumed] macOS VM is active again!\n", MacTheme.Green);
                        }));
                    }
                }
                catch (Exception ex)
                {
                    AppendLog("[Lỗi tạm dừng QMP] " + ex.Message + "\n", "[QMP Freeze Error] " + ex.Message + "\n", MacTheme.Red);
                }
            });
        }

        private static bool SendQmpCommand(string socketPath, string command)
        {
            using (var sock = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified))
            {
                sock.ReceiveTimeout = 3000;
                sock.SendTimeout = 3000;
                sock.Connect(new UnixDomainSocketEndPoint(socketPath));
                byte[] buf = new byte[4096];
                int n = sock.Receive(buf);
                if (n <= 0) return false;
                byte[] cap = Encoding.ASCII.GetBytes("{\"execute\":\"qmp_capabilities\"}\n");
                sock.Send(cap);
                n = sock.Receive(buf);
                byte[] exec = Encoding.ASCII.GetBytes("{\"execute\":\"" + command + "\"}\n");
                sock.Send(exec);
                n = sock.Receive(buf);
                return n > 0;
            }
        }

        private class UnixDomainSocketEndPoint : EndPoint
        {
            private readonly string _path;
            private readonly byte[] _encoded;
            public UnixDomainSocketEndPoint(string path)
            {
                _path = path;
                _encoded = Encoding.UTF8.GetBytes(_path);
            }
            public override AddressFamily AddressFamily { get { return AddressFamily.Unix; } }
            public override SocketAddress Serialize()
            {
                var sa = new SocketAddress(AddressFamily.Unix, 2 + _encoded.Length + 1);
                sa[0] = 1; // AF_UNIX low byte
                sa[1] = 0; // AF_UNIX high byte
                for (int i = 0; i < _encoded.Length; i++) sa[2 + i] = _encoded[i];
                sa[2 + _encoded.Length] = 0;
                return sa;
            }
            public override EndPoint Create(SocketAddress socketAddress) { return this; }
        }

        private void ScanSystemAsync()
        {
            Task.Run(() =>
            {
                try
                {
                    var host = HostInfo.Detect();
                    int whpxState = 2;
                    using (var searcher = new ManagementObjectSearcher("SELECT InstallState FROM Win32_OptionalFeature WHERE Name='HypervisorPlatform'"))
                    {
                        foreach (ManagementObject obj in searcher.Get())
                            whpxState = Convert.ToInt32(obj["InstallState"] ?? 2);
                    }
                    bool hasReims = File.Exists(_reimsCtl);

                    BeginInvoke(new Action(() =>
                    {
                        _host = host;
                        _whpxState = whpxState;
                        _hasReims = hasReims;

                        _updatingControls = true;
                        try
                        {
                            _stpCores.Maximum = Math.Max(2, host.CpuThreads);
                            _stpCores.Value = Math.Min(_stpCores.Maximum, Math.Max(2, _cfg.Cores));
                            _stpRam.Maximum = Math.Max(4, host.TotalRamGB);
                            _stpRam.Value = Math.Min(_stpRam.Maximum, Math.Max(4, _cfg.RamGB));

                            _cbGpu.Items.Clear();
                            foreach (var gpu in host.Gpus) _cbGpu.Items.Add(gpu.Name);
                            int idx = _cbGpu.FindStringExact(_cfg.GpuName);
                            if (idx < 0) idx = _cbGpu.FindStringExact(host.SugGpu);
                            if (idx >= 0) _cbGpu.SelectedIndex = idx;
                            else if (_cbGpu.Items.Count > 0) _cbGpu.SelectedIndex = 0;
                        }
                        finally { _updatingControls = false; }

                        ApplyLanguage();
                        UpdatePresetButtonsVisual();

                        AppendLog("=== MACVMSTUDIO BY HAUTRANVN (v2.3) — FULL PATCH EDITION ===\n",
                                  "=== MACVMSTUDIO BY HAUTRANVN (v2.3) — FULL PATCH EDITION ===\n", MacTheme.Blue);
                        AppendLog(host.Report(false), host.Report(true), MacTheme.Green);

                        if (_isFirstRun)
                        {
                            _isFirstRun = false;
                            ApplyRecommendedPreset(true);
                        }

                        // (#9) Notice if Windows DPI scaling or cross-GPU display output is detected
                        if (host.ScreenW != host.ScreenPtW && host.ScreenPtW > 0)
                        {
                            int scalePct = (int)Math.Round(host.ScreenW * 100.0 / host.ScreenPtW);
                            AppendLog(
                                string.Format("• Lưu ý chống xé chữ (#9): Màn hình Windows đang để Scale {0}% ({1}×{2} trên {3}×{4}). Bật 'Full màn hình (1:1)' sẽ giúp macOS hiển thị pixel 1:1 sắc nét và kéo cửa sổ mượt nhất!\n",
                                    scalePct, host.ScreenPtW, host.ScreenPtH, host.ScreenW, host.ScreenH),
                                string.Format("• Smooth Text Tip (#9): Windows display scaling is {0}% ({1}×{2} on {3}×{4}). Enabling 'Full Screen (1:1)' gives 1:1 native pixel mapping and eliminates DWM scaling shimmer!\n",
                                    scalePct, host.ScreenPtW, host.ScreenPtH, host.ScreenW, host.ScreenH), MacTheme.Teal);
                        }
                    }));
                }
                catch (Exception ex)
                {
                    AppendLog("[Lỗi quét phần cứng] " + ex.Message + "\n", "[Hardware Scan Error] " + ex.Message + "\n", MacTheme.Red);
                }
            });
        }

        private void SyncControlsToConfig()
        {
            _cfg.MacOS = _cbMacOS.SelectedItem != null ? _cbMacOS.SelectedItem.ToString().Split(' ')[0].Trim() : "tahoe";
            if (_cbInstallSource != null && _cbInstallSource.SelectedIndex >= 0)
                _cfg.InstallSource = SourceCodeFromIndex(_cbInstallSource.SelectedIndex);
            if (_txtLocalImage != null && (_cfg.InstallSource == "local_installer" || _cfg.InstallSource == "existing_disk"))
                _cfg.LocalImagePath = _txtLocalImage.Text.Trim();
            _cfg.GpuName = _cbGpu.SelectedItem != null ? _cbGpu.SelectedItem.ToString() : "";
            _cfg.Cores = _stpCores.Value;
            _cfg.RamGB = _stpRam.Value;
            _cfg.DiskGB = _stpDisk.Value;
            _cfg.Resolution = _cbRes.SelectedItem != null ? _cbRes.SelectedItem.ToString() : "3840x2160";
            _cfg.Displays = 1; // multi-monitor hidden in this build
            _cfg.Borderless = _tglFullScreen.Checked;
            _cfg.BootArgs = _txtBootArgs.Text.Trim();
            _cfg.PinPCores = _tglPinPCores.Checked;
            _cfg.PassRealCpuName = _tglRealCpuName.Checked;
            _cfg.PassRealSmbiosRam = _tglRealSmbiosRam.Checked;
            _cfg.PcMouseMode = _tglPcMouse.Checked;
            _cfg.BlockAutoUpdate = _tglNoUpdate.Checked;
        }

        private void SaveConfig()
        {
            SyncControlsToConfig();
            var lines = new[]
            {
                "Lang=" + _cfg.Lang,
                "Mode=" + _cfg.Mode,
                "VmName=" + _cfg.VmName,
                "MacOS=" + _cfg.MacOS,
                "InstallSource=" + _cfg.InstallSource,
                "LocalImagePath=" + _cfg.LocalImagePath,
                "DiskImportMode=" + _cfg.DiskImportMode,
                "OfflineDisableNet=" + _cfg.OfflineDisableNet,
                "GpuName=" + _cfg.GpuName,
                "Cores=" + _cfg.Cores,
                "RamGB=" + _cfg.RamGB,
                "DiskGB=" + _cfg.DiskGB,
                "Resolution=" + _cfg.Resolution,
                "Displays=" + _cfg.Displays,
                "Borderless=" + _cfg.Borderless,
                "ActivePreset=" + _cfg.ActivePreset,
                "BootArgs=" + _cfg.BootArgs,
                "PinPCores=" + _cfg.PinPCores,
                "DisableSip=" + _cfg.DisableSip,
                "PassRealSmbiosRam=" + _cfg.PassRealSmbiosRam,
                "PassRealCpuName=" + _cfg.PassRealCpuName,
                "PcMouseMode=" + _cfg.PcMouseMode,
                "BlockAutoUpdate=" + _cfg.BlockAutoUpdate
            };
            File.WriteAllLines(_cfgPath, lines, Encoding.UTF8);
        }

        private void LoadConfig()
        {
            if (!File.Exists(_cfgPath)) return;
            foreach (var line in File.ReadAllLines(_cfgPath, Encoding.UTF8))
            {
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim();
                string v = line.Substring(eq + 1).Trim();
                switch (k)
                {
                    case "Lang": _cfg.Lang = v; break;
                    case "Mode": _cfg.Mode = v; break;
                    case "VmName": _cfg.VmName = v; break;
                    case "MacOS": _cfg.MacOS = v; break;
                    case "InstallSource": _cfg.InstallSource = v; break;
                    case "LocalImagePath": _cfg.LocalImagePath = v; break;
                    case "DiskImportMode": _cfg.DiskImportMode = v; break;
                    case "OfflineDisableNet": bool.TryParse(v, out _cfg.OfflineDisableNet); break;
                    case "GpuName": _cfg.GpuName = v; break;
                    case "Cores": int.TryParse(v, out _cfg.Cores); break;
                    case "RamGB": int.TryParse(v, out _cfg.RamGB); break;
                    case "DiskGB": int.TryParse(v, out _cfg.DiskGB); break;
                    case "Resolution": _cfg.Resolution = v; break;
                    case "Displays": int.TryParse(v, out _cfg.Displays); _cfg.Displays = 1; break; // multi-monitor hidden in this build
                    case "Borderless": bool.TryParse(v, out _cfg.Borderless); break;
                    case "ActivePreset": _cfg.ActivePreset = v; break;
                    case "BootArgs": _cfg.BootArgs = v; break;
                    case "PinPCores": bool.TryParse(v, out _cfg.PinPCores); break;
                    case "DisableSip": bool.TryParse(v, out _cfg.DisableSip); break;
                    case "PassRealSmbiosRam": bool.TryParse(v, out _cfg.PassRealSmbiosRam); break;
                    case "PassRealCpuName": bool.TryParse(v, out _cfg.PassRealCpuName); break;
                    case "PcMouseMode": bool.TryParse(v, out _cfg.PcMouseMode); break;
                    case "BlockAutoUpdate": bool.TryParse(v, out _cfg.BlockAutoUpdate); break;
                }
            }
        }

        private void RunStreamingCommand(string fileName, string arguments, string titleVi, string titleEn)
        {
            SaveConfig();
            AppendLog("\n>>> [" + titleVi + "] " + fileName + " " + arguments + "\n",
                      "\n>>> [" + titleEn + "] " + fileName + " " + arguments + "\n", MacTheme.Blue);

            // Track progress bar for non-VM-start tasks (VM start is tracked by live QEMU telemetry)
            bool trackBar = !arguments.TrimStart().StartsWith("start ", StringComparison.OrdinalIgnoreCase);
            if (trackBar)
            {
                _taskTitleVi = titleVi;
                _taskTitleEn = titleEn;
                _taskStepDetail = "";
                _taskSizeDetail = "";
                _taskPct = -1;
                _taskStartUtc = DateTime.UtcNow;
                _taskRunning = true;
                try { if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(RenderTaskProgressBar)); } catch { }
            }

            Task.Run(() =>
            {
                int exitCode = -1;
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = fileName,
                        Arguments = arguments,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8
                    };
                    string cargoBin = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".cargo\bin");
                    string msysBin = @"C:\msys64\clang64\bin";
                    psi.EnvironmentVariables["PATH"] = cargoBin + ";" + msysBin + ";" + Environment.GetEnvironmentVariable("PATH");
                    psi.EnvironmentVariables["HOME"] = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    psi.EnvironmentVariables["MACVM_LANG"] = IsEn ? "en" : "vi";

                    using (var p = new Process { StartInfo = psi })
                    {
                        p.OutputDataReceived += (s, e) =>
                        {
                            if (e.Data != null)
                            {
                                AppendExternalLine(e.Data);
                                if (trackBar) UpdateProgressFromOutputLine(e.Data);
                            }
                        };
                        p.ErrorDataReceived += (s, e) =>
                        {
                            if (e.Data != null)
                            {
                                AppendExternalLine(e.Data, MacTheme.Amber);
                                if (trackBar) UpdateProgressFromOutputLine(e.Data);
                            }
                        };
                        p.Start();
                        p.BeginOutputReadLine();
                        p.BeginErrorReadLine();
                        p.WaitForExit();
                        exitCode = p.ExitCode;
                        AppendLog(">>> [" + titleVi + "] Hoàn tất (Exit code: " + p.ExitCode + ")\n",
                                  ">>> [" + titleEn + "] Finished (Exit code: " + p.ExitCode + ")\n",
                            p.ExitCode == 0 ? MacTheme.Green : MacTheme.Red);
                        _hasReims = File.Exists(_reimsCtl);
                    }
                }
                catch (Exception ex)
                {
                    AppendLog("[Lỗi thực thi] " + ex.Message + "\n", "[Exec Error] " + ex.Message + "\n", MacTheme.Red);
                }
                finally
                {
                    if (trackBar)
                    {
                        _taskRunning = false;
                        _lastTaskExitCode = exitCode;
                        _hasCompletedTask = true;
                    }
                    try
                    {
                        if (IsHandleCreated && !IsDisposed)
                        {
                            BeginInvoke(new Action(() =>
                            {
                                RefreshStatusPills();
                                RefreshProgressStripIdle();
                            }));
                        }
                    }
                    catch { }
                }
            });
        }

        private void EnableWhpx()
        {
            AppendLog("\n>>> Đang yêu cầu quyền Administrator để bật Windows Hypervisor Platform (WHPX)...\n",
                      "\n>>> Requesting Administrator privileges to enable Windows Hypervisor Platform (WHPX)...\n", MacTheme.Blue);
            Task.Run(() =>
            {
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = "powershell.exe",
                        Arguments = "-NoProfile -Command \"Enable-WindowsOptionalFeature -Online -FeatureName HypervisorPlatform -All -NoRestart\"",
                        Verb = "RunAs",
                        UseShellExecute = true
                    };
                    var p = Process.Start(psi);
                    if (p != null)
                    {
                        p.WaitForExit();
                        if (p.ExitCode == 0)
                        {
                            _whpxState = 1;
                            try { BeginInvoke(new Action(RefreshStatusPills)); } catch { }
                            AppendLog("[OK] Đã bật WHPX! Hãy khởi động lại Windows 1 lần trước khi chạy macOS.\n",
                                      "[OK] WHPX enabled! Please reboot Windows once before launching macOS.\n", MacTheme.Green);
                        }
                        else
                            AppendLog("[Cảnh báo] Mã thoát " + p.ExitCode + "\n",
                                      "[Warning] Exit code " + p.ExitCode + "\n", MacTheme.Amber);
                    }
                }
                catch (Exception ex) { AppendLog("[Lỗi UAC] " + ex.Message + "\n", "[UAC Error] " + ex.Message + "\n", MacTheme.Red); }
            });
        }

        private void InstallReimsEngine()
        {
            SaveConfig();
            string qemuExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".local\share\reims-ctl\qemu\current\bin\qemu-system-x86_64.exe");
            if (File.Exists(_reimsCtl) && File.Exists(qemuExe))
            {
                _hasReims = true;
                RefreshStatusPills();
                Task.Run(() =>
                {
                    try
                    {
                        string expectedHash = "";
                        string manifestPath = Path.Combine(_appDir, "engine-manifest.txt");
                        if (File.Exists(manifestPath))
                        {
                            foreach (var ln in File.ReadAllLines(manifestPath))
                            {
                                if (ln.StartsWith("QEMU_SHA256=")) expectedHash = ln.Substring("QEMU_SHA256=".Length).Trim();
                            }
                        }
                        string actualHash = "";
                        using (var sha = System.Security.Cryptography.SHA256.Create())
                        using (var fs = File.OpenRead(qemuExe))
                            actualHash = BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "");

                        bool hashOk = string.IsNullOrEmpty(expectedHash) || string.Equals(expectedHash, actualHash, StringComparison.OrdinalIgnoreCase);
                        if (hashOk)
                        {
                            AppendLog(
                                "\n[✓ Engine Đã Sẵn Sàng] Reims-vGPU + QEMU bản vá đầy đủ (Blender f32, HiDPI Retina, Mouse, Vulkan) đã cài sẵn và khớp toàn vẹn.\n" +
                                "  ↳ Không cần cài MSYS2 hay tải lại từ GitHub. Bạn bấm tiếp nút '3. Tạo VM & Tải macOS'!\n",
                                "\n[✓ Engine Ready] Full-patch Reims-vGPU + QEMU (Blender f32, HiDPI Retina, Mouse, Vulkan) is already installed and verified.\n" +
                                "  ↳ No MSYS2 or GitHub rebuild needed. Proceed directly to '3. Create VM & macOS'!\n", MacTheme.Green);
                        }
                        else
                        {
                            AppendLog(
                                "\n[Cảnh báo Engine] Đã có QEMU nhưng mã kiểm tra khác bản vá v2.3. Hãy chạy lại 'MacVMStudio by HauTranVN Setup.exe' để khôi phục bản vá chuẩn.\n",
                                "\n[Engine Warning] QEMU exists but checksum differs from v2.3 patched build. Re-run 'MacVMStudio by HauTranVN Setup.exe' to restore the patched engine.\n", MacTheme.Amber);
                        }
                    }
                    catch (Exception ex)
                    {
                        AppendLog("[Kiểm tra Engine] " + ex.Message + "\n", MacTheme.Amber);
                    }
                });
                return;
            }

            string localBundle = Path.Combine(_appDir, "engine-bundle");
            if (File.Exists(Path.Combine(localBundle, "reims-ctl.exe")))
            {
                string cmd = "-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(_appDir, "macvm.ps1") + "\" native-install";
                RunStreamingCommand("powershell.exe", cmd, "Cài đặt Reims-vGPU & QEMU (Bản vá offline)", "Install Reims-vGPU & QEMU (Offline Patch)");
                return;
            }

            AppendLog(
                "\n[Thiếu Engine] Không tìm thấy file engine đã vá trong hệ thống.\n" +
                "  ↳ Hãy chạy lại bộ cài 'MacVMStudio by HauTranVN Setup.exe' để cài offline đầy đủ các bản vá (không cần MSYS2/build).\n",
                "\n[Missing Engine] Patched engine files were not found.\n" +
                "  ↳ Please re-run 'MacVMStudio by HauTranVN Setup.exe' to restore the offline patched engine.\n", MacTheme.Red);
        }

        private void RunDoctorCheck()
        {
            SaveConfig();
            string cmd = "-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(_appDir, "macvm.ps1") + "\" doctor";
            RunStreamingCommand("powershell.exe", cmd, "Kiểm tra Doctor & Vulkan GPU", "Doctor & Vulkan GPU Check");
        }

        private void CreateVm()
        {
            SaveConfig();
            if (!File.Exists(_reimsCtl))
            {
                AppendLog("[Chưa cài Engine] Bấm nút '2. Cài Reims Engine' trên thanh ngang trên cùng trước.\n",
                          "[Missing Engine] Click '2. Install Engine' on the top setup bar first.\n", MacTheme.Red);
                return;
            }
            if (_taskRunning)
            {
                AppendLog("[Đang bận] Vui lòng đợi tác vụ hiện tại hoàn tất trước khi tạo VM mới.\n",
                          "[Busy] Please wait for the current task to finish before creating a VM.\n", MacTheme.Amber);
                return;
            }

            if (!ShowCreateVmDialog()) return;

            // Sync chosen values back to Advanced page controls
            _updatingControls = true;
            try
            {
                if (_cbMacOS != null)
                    _cbMacOS.SelectedIndex = _cfg.MacOS == "15" ? 1 : (_cfg.MacOS == "14" ? 2 : 0);
                if (_cbInstallSource != null)
                    _cbInstallSource.SelectedIndex = SourceIndexFromCode(_cfg.InstallSource);
                if (_stpDisk != null)
                    _stpDisk.Value = Math.Max(_stpDisk.Minimum, Math.Min(_stpDisk.Maximum, _cfg.DiskGB));
                UpdateLocalSourceControls();
            }
            finally { _updatingControls = false; }
            SaveConfig();

            string args;
            string titleVi, titleEn;
            if (_cfg.InstallSource == "existing_disk")
            {
                string mode = (_cfg.DiskImportMode == "in-place") ? "in-place" : "copy";
                args = string.Format("create {0} --disk \"{1}\" --disk-mode {2} --cpus {3} --memory {4}G --resolution {5}",
                    _cfg.VmName, _cfg.LocalImagePath, mode, _cfg.Cores, _cfg.RamGB, _cfg.Resolution);
                titleVi = "Nhập ổ đĩa macOS có sẵn";
                titleEn = "Import Pre-installed macOS Disk";
            }
            else if (_cfg.InstallSource == "local_installer")
            {
                args = string.Format("create {0} --installer \"{1}\" --cpus {2} --memory {3}G --disk-size {4}G --resolution {5}",
                    _cfg.VmName, _cfg.LocalImagePath, _cfg.Cores, _cfg.RamGB, _cfg.DiskGB, _cfg.Resolution);
                if (_cfg.OfflineDisableNet) args += " --network false";
                titleVi = "Tạo VM từ file cài macOS có sẵn";
                titleEn = "Create VM from Local macOS Installer";
            }
            else if (_cfg.InstallSource == "offline")
            {
                args = string.Format("create {0} --macos {1} --offline --cpus {2} --memory {3}G --disk-size {4}G --resolution {5}",
                    _cfg.VmName, _cfg.MacOS, _cfg.Cores, _cfg.RamGB, _cfg.DiskGB, _cfg.Resolution);
                if (_cfg.OfflineDisableNet) args += " --network false";
                titleVi = "Tạo VM & Tải bộ cài Full Offline";
                titleEn = "Create VM & Download Full Offline Installer";
            }
            else
            {
                args = string.Format("create {0} --macos {1} --cpus {2} --memory {3}G --disk-size {4}G --resolution {5}",
                    _cfg.VmName, _cfg.MacOS, _cfg.Cores, _cfg.RamGB, _cfg.DiskGB, _cfg.Resolution);
                titleVi = "Tạo VM + Tải macOS Recovery";
                titleEn = "Create VM & Download macOS Recovery";
            }

            if (_cfg.GpuName.Length > 0) args += " --gpu \"" + _cfg.GpuName + "\"";
            RunStreamingCommand(_reimsCtl, args, titleVi, titleEn);
        }

        private bool ShowCreateVmDialog()
        {
            using (var dlg = new Form())
            {
                dlg.Text = Tr("Tạo Máy Ảo macOS — Chọn nguồn cài đặt", "Create macOS VM — Choose Install Source");
                dlg.ClientSize = new Size(628, 530);
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.BackColor = MacTheme.Canvas;
                dlg.ForeColor = MacTheme.TextPrimary;
                dlg.Font = new Font("Segoe UI", 9f);
                dlg.HandleCreated += delegate { MacTheme.ApplyDarkTitleBar(dlg.Handle); };

                var card = new MacCard { Location = new Point(16, 14), Size = new Size(596, 454) };

                var lblHdr = new Label
                {
                    Location = new Point(16, 12),
                    Size = new Size(564, 22),
                    Font = new Font("Segoe UI Semibold", 10f, FontStyle.Bold),
                    ForeColor = MacTheme.TextPrimary,
                    Text = Tr("Chọn cách cài macOS (tải trực tiếp hoặc dùng file có sẵn trên máy)",
                              "Choose how to install macOS (download or use a local file)")
                };
                card.Controls.Add(lblHdr);

                var radOnline = new MacDarkRadio
                {
                    Location = new Point(16, 40),
                    Size = new Size(564, 42),
                    Text = Tr("1. Tải Recovery Online từ Apple (~1 GB · mặc định)",
                              "1. Download Online Recovery from Apple (~1 GB · Default)"),
                    SubText = Tr("Nhanh ở bước tạo VM; lúc boot vào macOS Recovery sẽ tải ~14 GB từ server Apple.",
                                 "Fast VM creation; macOS Recovery downloads ~14 GB during installation."),
                    Checked = (_cfg.InstallSource == "online" || string.IsNullOrEmpty(_cfg.InstallSource))
                };
                var radOffline = new MacDarkRadio
                {
                    Location = new Point(16, 88),
                    Size = new Size(564, 42),
                    Text = Tr("2. Tải Full Offline Installer trên Windows (13–20 GB · có Resume)",
                              "2. Download Full Offline Installer on Windows (13–20 GB · Resumable)"),
                    SubText = Tr("Tải trọn bộ ngoài Windows (đứt mạng tải tiếp), lưu cache để chép sang máy khác cài nhanh.",
                                 "Resumable download on Windows; cached locally so you can reuse or copy to other PCs."),
                    Checked = (_cfg.InstallSource == "offline")
                };
                var radLocal = new MacDarkRadio
                {
                    Location = new Point(16, 136),
                    Size = new Size(564, 42),
                    Text = Tr("3. Dùng file bộ cài macOS có sẵn trên máy (.dmg / .img / .iso)",
                              "3. Use a local macOS installer image (.dmg / .img / .iso)"),
                    SubText = Tr("Không cần tải lại! Nhận bộ cài Offline (.img/.dmg zlib) hoặc BaseSystem.dmg tải sẵn.",
                                 "Skip downloading! Accepts offline installers (.img/.dmg zlib) or BaseSystem.dmg."),
                    Checked = (_cfg.InstallSource == "local_installer")
                };
                var radDisk = new MacDarkRadio
                {
                    Location = new Point(16, 184),
                    Size = new Size(564, 42),
                    Text = Tr("4. Nhập ổ cứng macOS đã cài sẵn (.qcow2 / .img — vào thẳng Desktop)",
                              "4. Import a pre-installed macOS disk (.qcow2 / .img — instant boot)"),
                    SubText = Tr("Bỏ qua toàn bộ bước cài macOS! Tự sinh OpenCore & cấu hình mới trong 1 phút.",
                                 "Skip macOS setup completely! Generates fresh OpenCore & SMBIOS in under a minute."),
                    Checked = (_cfg.InstallSource == "existing_disk")
                };
                card.Controls.AddRange(new Control[] { radOnline, radOffline, radLocal, radDisk });

                // File path picker row
                var lblPath = new Label
                {
                    Location = new Point(16, 236),
                    Size = new Size(564, 18),
                    Font = new Font("Segoe UI Semibold", 8.25f, FontStyle.Bold),
                    ForeColor = MacTheme.TextSecondary,
                    UseMnemonic = false
                };
                var txtPath = MakeTextBox(16, 256, 462, _cfg.LocalImagePath ?? "");
                var btnBrowse = new MacButton
                {
                    Location = new Point(486, 256),
                    Size = new Size(94, 25),
                    Radius = 6,
                    FillColor = MacTheme.Blue,
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI Semibold", 8.25f, FontStyle.Bold),
                    Text = Tr("Chọn file...", "Browse...")
                };
                card.Controls.AddRange(new Control[] { lblPath, txtPath, btnBrowse });

                // Options row: macOS Release + Disk Size + VM Name
                var lblRel = new Label { Location = new Point(16, 294), Size = new Size(120, 18), ForeColor = MacTheme.TextSecondary, Font = new Font("Segoe UI", 8.25f), Text = Tr("Phiên bản macOS", "macOS Release") };
                var cbRel = MakeCombo(16, 314, 256, new[] {
                    Tr("tahoe — macOS 26 Tahoe (Khuyên dùng)", "tahoe — macOS 26 Tahoe (Recommended)"),
                    "15 — macOS 15 Sequoia",
                    "14 — macOS 14 Sonoma"
                }, _cfg.MacOS == "15" ? 1 : (_cfg.MacOS == "14" ? 2 : 0));

                var lblDiskSz = new Label { Location = new Point(284, 294), Size = new Size(140, 18), ForeColor = MacTheme.TextSecondary, Font = new Font("Segoe UI", 8.25f), Text = Tr("Ổ cứng ảo mới", "New Disk Size") };
                var stpSz = new MacStepper { Location = new Point(284, 313), Size = new Size(144, 26), Minimum = 64, Maximum = 2048, Value = _cfg.DiskGB, Increment = 32, Suffix = "GB" };

                var lblName = new Label { Location = new Point(440, 294), Size = new Size(140, 18), ForeColor = MacTheme.TextSecondary, Font = new Font("Segoe UI", 8.25f), Text = Tr("Tên máy ảo (VM)", "VM Name") };
                var txtName = MakeTextBox(440, 314, 140, _cfg.VmName);

                var cbDiskMode = MakeCombo(284, 314, 144, new[] {
                    Tr("copy — Sao chép an toàn", "copy — Safe copy"),
                    Tr("in-place — Dùng trực tiếp", "in-place — Use in place")
                }, _cfg.DiskImportMode == "in-place" ? 1 : 0);
                cbDiskMode.Visible = false;

                card.Controls.AddRange(new Control[] { lblRel, cbRel, lblDiskSz, stpSz, cbDiskMode, lblName, txtName });

                // Offline disable-network checkbox + Cache folder shortcut
                var chkOfflineNet = new MacDarkCheck
                {
                    Location = new Point(16, 352),
                    Size = new Size(448, 22),
                    Checked = _cfg.OfflineDisableNet,
                    Text = Tr("Tắt mạng VM lúc cài bộ cài Offline (tự bật lại mạng sau khi Eject)",
                              "Disable VM network during offline install (auto re-enabled after Eject)")
                };
                var btnCache = new MacButton
                {
                    Location = new Point(472, 350),
                    Size = new Size(108, 25),
                    Radius = 6,
                    FillColor = MacTheme.NeutralBtn,
                    BorderColor = MacTheme.NeutralBorder,
                    Font = new Font("Segoe UI Semibold", 7.8f, FontStyle.Bold),
                    Text = Tr("Thư mục cache", "Cache Folder")
                };
                btnCache.Click += (s, e) =>
                {
                    string cacheDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".local\share\reims-ctl\installers");
                    try { Directory.CreateDirectory(cacheDir); Process.Start("explorer.exe", cacheDir); } catch { }
                };

                // Existing VM warning / recreate checkbox
                var lblWarn = new Label
                {
                    Location = new Point(16, 384),
                    Size = new Size(536, 32),
                    ForeColor = MacTheme.Amber,
                    Font = new Font("Segoe UI", 8f),
                    UseMnemonic = false
                };
                var chkReplace = new MacDarkCheck
                {
                    Location = new Point(16, 420),
                    Size = new Size(536, 22),
                    Checked = false,
                    Visible = false,
                    Text = Tr("Xóa VM cũ cùng tên trước khi tạo lại (cẩn thận: xóa sạch ổ đĩa VM cũ!)",
                              "Delete existing VM with the same name first (warning: erases old VM disk!)")
                };

                card.Controls.AddRange(new Control[] { chkOfflineNet, btnCache, lblWarn, chkReplace });

                Action refreshDialogState = () =>
                {
                    bool isOnline = radOnline.Checked;
                    bool isOffline = radOffline.Checked;
                    bool isLocal = radLocal.Checked;
                    bool isDisk = radDisk.Checked;

                    bool needFile = isLocal || isDisk;
                    txtPath.Enabled = needFile;
                    btnBrowse.Enabled = needFile;
                    btnBrowse.FillColor = needFile ? MacTheme.Blue : MacTheme.NeutralBtn;
                    btnBrowse.ForeColor = needFile ? Color.White : MacTheme.TextMuted;
                    btnBrowse.Invalidate();

                    lblPath.Text = isDisk
                        ? Tr("Đường dẫn file ổ cứng macOS đã cài sẵn (.qcow2 / .img):", "Path to pre-installed macOS disk (.qcow2 / .img):")
                        : (isLocal
                            ? Tr("Đường dẫn file bộ cài macOS có sẵn (.dmg zlib / .img / .iso):", "Path to local macOS installer (.dmg zlib / .img / .iso):")
                            : Tr("Đường dẫn file (chỉ dùng khi chọn mục 3 hoặc 4 — tải mới sẽ lưu ở Thư mục cache):",
                                 "Local file path (used for options 3 or 4 — downloads are saved in Cache Folder):"));

                    cbRel.Enabled = isOnline || isOffline;
                    stpSz.Visible = !isDisk;
                    cbDiskMode.Visible = isDisk;
                    lblDiskSz.Text = isDisk ? Tr("Chế độ nhập ổ", "Disk Import Mode") : Tr("Ổ cứng ảo mới", "New Disk Size");

                    chkOfflineNet.Enabled = isOffline || isLocal;
                    chkOfflineNet.Invalidate();

                    string vmName = txtName.Text.Trim();
                    string vmDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".local\share\reims-ctl\vms\" + vmName);
                    bool exists = !string.IsNullOrEmpty(vmName) && (File.Exists(Path.Combine(vmDir, "vm.toml")) || File.Exists(Path.Combine(vmDir, "disk.qcow2")));
                    chkReplace.Visible = exists;
                    if (exists)
                    {
                        lblWarn.ForeColor = MacTheme.Amber;
                        lblWarn.Text = Tr(
                            string.Format("⚠ Đã có sẵn VM tên '{0}'. Bạn có thể đổi sang tên khác (vd: macos-vm2) hoặc tích xóa VM cũ ở dưới.", vmName),
                            string.Format("⚠ A VM named '{0}' already exists. Rename it (e.g. macos-vm2) or check delete below.", vmName));
                    }
                    else
                    {
                        lblWarn.ForeColor = MacTheme.TextSecondary;
                        lblWarn.Text = Tr(
                            "Mẹo: Tiến độ tải / chuyển đổi DMG / sao chép ổ đĩa sẽ hiện trực tiếp trên thanh ProgressBar ở góc phải.",
                            "Tip: Download, DMG conversion, and disk copy progress (%) will appear live on the ProgressBar on the right.");
                    }
                };

                radOnline.CheckedChanged += (s, e) => refreshDialogState();
                radOffline.CheckedChanged += (s, e) => refreshDialogState();
                radLocal.CheckedChanged += (s, e) => refreshDialogState();
                radDisk.CheckedChanged += (s, e) => refreshDialogState();
                txtName.TextChanged += (s, e) => refreshDialogState();

                btnBrowse.Click += (s, e) =>
                {
                    string picked = PickMacOsFile(radDisk.Checked);
                    if (!string.IsNullOrEmpty(picked))
                    {
                        txtPath.Text = picked;
                        if (radLocal.Checked)
                        {
                            try
                            {
                                long len = new FileInfo(picked).Length;
                                // Auto-enable offline no-network mode if file > 4 GB (full offline installer), else keep network ON for BaseSystem.dmg
                                chkOfflineNet.Checked = (len > 4L * 1073741824L);
                            }
                            catch { }
                        }
                    }
                };

                var btnCancel = new MacButton
                {
                    Location = new Point(388, 480),
                    Size = new Size(104, 34),
                    Radius = 8,
                    FillColor = MacTheme.NeutralBtn,
                    BorderColor = MacTheme.NeutralBorder,
                    Text = Tr("Hủy", "Cancel")
                };
                btnCancel.Click += (s, e) => { dlg.DialogResult = DialogResult.Cancel; dlg.Close(); };

                var btnGo = new MacButton
                {
                    Location = new Point(500, 480),
                    Size = new Size(112, 34),
                    Radius = 8,
                    FillColor = MacTheme.Blue,
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold),
                    Text = Tr("Bắt đầu tạo", "Create VM")
                };
                btnGo.Click += (s, e) =>
                {
                    string vmName = txtName.Text.Trim();
                    if (string.IsNullOrEmpty(vmName) || vmName.Contains(" "))
                    {
                        MessageBox.Show(dlg,
                            Tr("Tên VM không được để trống hoặc chứa dấu cách (ví dụ: macos-vm).",
                               "VM name cannot be empty or contain spaces (e.g. macos-vm)."),
                            "MacVMStudio", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (radLocal.Checked || radDisk.Checked)
                    {
                        string p = txtPath.Text.Trim();
                        if (string.IsNullOrEmpty(p) || !File.Exists(p))
                        {
                            MessageBox.Show(dlg,
                                Tr("Vui lòng chọn đường dẫn file macOS hợp lệ đang tồn tại trên máy!",
                                   "Please select an existing macOS image or disk file!"),
                                "MacVMStudio", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                        _cfg.LocalImagePath = p;
                    }

                    string vmDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".local\share\reims-ctl\vms\" + vmName);
                    bool exists = File.Exists(Path.Combine(vmDir, "vm.toml")) || File.Exists(Path.Combine(vmDir, "disk.qcow2"));
                    if (exists)
                    {
                        if (!chkReplace.Checked)
                        {
                            MessageBox.Show(dlg,
                                Tr("VM tên '" + vmName + "' đã tồn tại. Hãy đổi tên khác hoặc tích ô 'Xóa VM cũ cùng tên' trước khi tiếp tục.",
                                   "VM '" + vmName + "' already exists. Rename it or check 'Delete existing VM' first."),
                                "MacVMStudio", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                        var cf = MessageBox.Show(dlg,
                            Tr("Xác nhận XÓA SẠCH VM cũ '" + vmName + "' (gồm toàn bộ dữ liệu trên disk.qcow2) để tạo mới?",
                               "Confirm PERMANENTLY DELETING old VM '" + vmName + "' (including all data on disk.qcow2)?"),
                            Tr("Xác nhận xóa VM cũ", "Confirm Delete Old VM"),
                            MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                        if (cf != DialogResult.Yes) return;
                        RunReimsSync("delete " + vmName + " --yes");
                        try { if (Directory.Exists(vmDir)) Directory.Delete(vmDir, true); } catch { }
                    }

                    _cfg.VmName = vmName;
                    _cfg.MacOS = cbRel.SelectedIndex == 1 ? "15" : (cbRel.SelectedIndex == 2 ? "14" : "tahoe");
                    _cfg.DiskGB = stpSz.Value;
                    _cfg.InstallSource = radOffline.Checked ? "offline"
                        : (radLocal.Checked ? "local_installer"
                        : (radDisk.Checked ? "existing_disk" : "online"));
                    _cfg.DiskImportMode = (cbDiskMode.SelectedIndex == 1) ? "in-place" : "copy";
                    _cfg.OfflineDisableNet = chkOfflineNet.Checked;

                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                };

                dlg.Controls.AddRange(new Control[] { card, btnCancel, btnGo });
                refreshDialogState();
                return dlg.ShowDialog(this) == DialogResult.OK;
            }
        }

        private void StartVm()
        {
            SaveConfig();
            if (!File.Exists(_reimsCtl))
            {
                AppendLog("[Chưa cài Engine] Bấm nút '2. Cài Reims Engine' trên thanh ngang trên cùng trước.\n",
                          "[Missing Engine] Click '2. Install Engine' on the top setup bar first.\n", MacTheme.Red);
                return;
            }

            if (_host != null && (_cfg.RamGB >= _host.MaxSafeRamGB || _cfg.Cores >= _host.MaxSafeCores))
            {
                AppendBigRedWarning(
                    string.Format("⚠ CẢNH BÁO TÀI NGUYÊN: Máy ảo sắp chạy với {0} vCPU và {1} GB RAM (chỉ chừa {2} GB RAM cho Windows). Hãy đóng bớt ứng dụng nặng trên Windows và chỉ tập trung dùng macOS!",
                        _cfg.Cores, _cfg.RamGB, Math.Max(0, _host.TotalRamGB - _cfg.RamGB)),
                    string.Format("⚠ RESOURCE WARNING: Starting VM with {0} vCPU and {1} GB RAM (leaving only {2} GB for Windows). Close heavy Windows apps and focus on macOS!",
                        _cfg.Cores, _cfg.RamGB, Math.Max(0, _host.TotalRamGB - _cfg.RamGB)));
            }

            Task.Run(() =>
            {
                try
                {
                    AppendLog(
                        string.Format("\n>>> Áp dụng cấu hình cho '{0}': {1} vCPU, {2} GB RAM, {3} màn hình ({4}, Full={5}), GPU={6}\n",
                            _cfg.VmName, _cfg.Cores, _cfg.RamGB, _cfg.Displays, _cfg.Resolution, _cfg.Borderless, _cfg.GpuName),
                        string.Format("\n>>> Applying config to '{0}': {1} vCPU, {2} GB RAM, {3} displays ({4}, Full={5}), GPU={6}\n",
                            _cfg.VmName, _cfg.Cores, _cfg.RamGB, _cfg.Displays, _cfg.Resolution, _cfg.Borderless, _cfg.GpuName), MacTheme.Blue);

                    // (#1) Auto-inject RestrictEvents.kext into OpenCore while VM is stopped so About This Mac shows real CPU name
                    if (_cfg.PassRealCpuName)
                    {
                        if (EnsureOpenCoreRealCpuKexts(false))
                            AppendLog("[OpenCore] Đã đồng bộ RestrictEvents.kext để hiển thị đúng tên CPU thật trong About This Mac.\n",
                                      "[OpenCore] Synced RestrictEvents.kext to display real host CPU name in About This Mac.\n", MacTheme.Green);
                    }

                    RunReimsSync(string.Format("set {0} --cpus {1} --memory {2}G --resolution {3} --displays {4} --borderless {5}",
                        _cfg.VmName, _cfg.Cores, _cfg.RamGB, _cfg.Resolution, _cfg.Displays, _cfg.Borderless ? "true" : "false"));
                    if (_cfg.GpuName.Length > 0) RunReimsSync(string.Format("set {0} --gpu \"{1}\"", _cfg.VmName, _cfg.GpuName));

                    string vmDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".local\share\reims-ctl\vms\" + _cfg.VmName);
                    string vmToml = Path.Combine(vmDir, "vm.toml");
                    if (File.Exists(vmToml) && !File.ReadAllText(vmToml).Contains("installer ="))
                    {
                        RunReimsSync(string.Format("set {0} --disk-controller nvme --network true", _cfg.VmName));
                        string instImg = Path.Combine(vmDir, "installer.img");
                        try { if (File.Exists(instImg)) File.Delete(instImg); } catch { }
                    }

                    AttachToolsDiskAndSmbios();
                    _vmPaused = false;
                    RunStreamingCommand(_reimsCtl, "start " + _cfg.VmName, "Khởi chạy macOS (SDL3 + Vulkan Metal 3)", "Start macOS (SDL3 + Vulkan Metal 3)");
                    WatchAgentAfterStart();
                    Task.Delay(3000).ContinueWith(_ => ApplyPCorePinning());
                }
                catch (Exception ex)
                {
                    AppendLog("[Lỗi khởi chạy VM] " + ex.Message + "\n", "[Start VM Error] " + ex.Message + "\n", MacTheme.Red);
                }
            });
        }

        private void RunReimsSync(string args)
        {
            var psi = new ProcessStartInfo
            {
                FileName = _reimsCtl,
                Arguments = args,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            psi.EnvironmentVariables["HOME"] = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            using (var p = Process.Start(psi))
            {
                if (p != null) p.WaitForExit(10000);
            }
        }

        private void StopVm()
        {
            SaveConfig();
            if (!File.Exists(_reimsCtl)) return;
            _vmPaused = false;
            RunStreamingCommand(_reimsCtl, "stop " + _cfg.VmName, "Dừng máy ảo macOS", "Stop macOS VM");
        }

        private void EjectInstaller()
        {
            SaveConfig();
            if (!File.Exists(_reimsCtl)) return;
            Task.Run(() =>
            {
                RunReimsSync("set " + _cfg.VmName + " --network true");
            });
            RunStreamingCommand(_reimsCtl, "eject " + _cfg.VmName, "Tháo đĩa cài đặt macOS & Bật lại mạng", "Eject macOS Installer & Enable Network");
        }

        private void ApplyPCorePinning()
        {
            if (!_tglPinPCores.Checked)
            {
                AppendLog("[P-Core Pinning] Đang tắt (QEMU dùng toàn bộ luồng CPU được cấp).\n",
                          "[P-Core Pinning] Disabled (QEMU schedules across all allocated host threads).\n", MacTheme.TextSecondary);
                return;
            }
            bool isHybrid = (_host != null && _host.ECores > 0 && _host.PCoreMask > 0);
            int totalThreads = Environment.ProcessorCount;
            ulong allMask = (totalThreads > 0 && totalThreads < 64)
                ? ((1UL << totalThreads) - 1UL)
                : 0x0FFFFFFFUL;
            bool usePCoreMask = isHybrid && (_cfg == null || _cfg.Cores <= _host.PThreads);
            ulong mask = usePCoreMask ? _host.PCoreMask : allMask;
            int count = 0;
            foreach (var proc in Process.GetProcesses())
            {
                try
                {
                    if (proc.ProcessName.IndexOf("qemu", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (usePCoreMask) proc.ProcessorAffinity = (IntPtr)(long)mask;
                        proc.PriorityClass = ProcessPriorityClass.High;
                        AppendLog(
                            usePCoreMask
                                ? string.Format("[CPU Tuning] Đã ghim PID {0} ({1}) vào P-Core (mask 0x{2:X}) + High Priority.\n", proc.Id, proc.ProcessName, mask)
                                : string.Format("[CPU Tuning] Đã đặt High Priority cho PID {0} ({1}).\n", proc.Id, proc.ProcessName),
                            usePCoreMask
                                ? string.Format("[CPU Tuning] Pinned PID {0} ({1}) to P-Cores (mask 0x{2:X}) + High Priority.\n", proc.Id, proc.ProcessName, mask)
                                : string.Format("[CPU Tuning] Set High Priority on PID {0} ({1}).\n", proc.Id, proc.ProcessName), MacTheme.Green);
                        count++;
                    }
                }
                catch { }
            }
            if (count == 0)
                AppendLog("[P-Core Pinning] Chưa có tiến trình QEMU nào đang chạy.\n",
                          "[P-Core Pinning] No running QEMU process found.\n", MacTheme.Amber);
        }

        private void OpenShareFolder()
        {
            try
            {
                Directory.CreateDirectory(_shareRoot);
                Process.Start("explorer.exe", _shareRoot);
                AppendLog("[MacVM Drop] Đã mở thư mục chung: " + _shareRoot + "\n",
                          "[MacVM Drop] Opened shared folder: " + _shareRoot + "\n", MacTheme.Blue);
            }
            catch (Exception ex) { AppendLog("[Lỗi thư mục] " + ex.Message + "\n", "[Folder Error] " + ex.Message + "\n", MacTheme.Red); }
        }

        // ===== Embedded MacVM Drop + WebDAV + ClipBridge + Tools Server =====
        private void StartDropServer()
        {
            Task.Run(() =>
            {
                try
                {
                    Directory.CreateDirectory(_shareRoot);
                    _dropListener = new HttpListener();
                    _dropListener.Prefixes.Add("http://127.0.0.1:" + _sharePort + "/");
                    _dropListener.Start();
                    AppendLog(string.Format("[MacVM Drop + ClipBridge] http://10.0.2.2:{0} <-> {1}\n", _sharePort, _shareRoot), MacTheme.Green);
                    while (_dropListener.IsListening)
                    {
                        var ctx = _dropListener.GetContext();
                        ThreadPool.QueueUserWorkItem(_ => HandleDropRequest(ctx));
                    }
                }
                catch (Exception ex)
                {
                    AppendLog("[MacVM Drop] Cổng " + _sharePort + " đang bận: " + ex.Message + "\n",
                              "[MacVM Drop] Port " + _sharePort + " busy: " + ex.Message + "\n", MacTheme.Amber);
                }
            });
        }

        private static string SafeFileName(string name)
        {
            name = Path.GetFileName(name ?? "");
            foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            if (name == "" || name == "." || name == "..") throw new Exception("Invalid filename");
            return name;
        }

        private void HandleDropRequest(HttpListenerContext ctx)
        {
            var req = ctx.Request;
            var res = ctx.Response;
            try
            {
                if (ClipBridge.Handle(ctx)) return;
                string m = req.HttpMethod;
                string p = req.Url.AbsolutePath;

                if (m == "OPTIONS")
                {
                    res.AddHeader("DAV", "1, 2");
                    res.AddHeader("Allow", "OPTIONS, GET, HEAD, PUT, DELETE, PROPFIND, MKCOL, LOCK, UNLOCK");
                    res.AddHeader("MS-Authoritative-Via", "DAV");
                    res.StatusCode = 200;
                    res.Close();
                    return;
                }
                if (m == "PROPFIND") { HandleWebDavPropFind(req, res, p); return; }
                if (m == "LOCK" || m == "UNLOCK")
                {
                    res.StatusCode = 200;
                    SendHttp(res, "<?xml version=\"1.0\" encoding=\"utf-8\"?><D:prop xmlns:D=\"DAV:\"><D:lockdiscovery/></D:prop>", "application/xml; charset=utf-8");
                    return;
                }

                if (p.StartsWith("/tools/") || p.StartsWith("/sync/")) { HandleToolsRequest(req, res, m, p); return; }
                if (p == "/" && m == "GET") SendHttp(res, DropHtmlPage(), "text/html; charset=utf-8");
                else if (p == "/list") SendHttp(res, DropJsonList(), "application/json; charset=utf-8");
                else if (p.StartsWith("/f/") && (m == "GET" || m == "HEAD"))
                {
                    var f = Path.Combine(_shareRoot, SafeFileName(Uri.UnescapeDataString(p.Substring(3))));
                    if (!File.Exists(f)) { res.StatusCode = 404; res.Close(); return; }
                    res.ContentType = "application/octet-stream";
                    res.AddHeader("Content-Disposition", "attachment; filename*=UTF-8''" + Uri.EscapeDataString(Path.GetFileName(f)));
                    using (var fs = File.OpenRead(f))
                    {
                        res.ContentLength64 = fs.Length;
                        if (m == "GET") fs.CopyTo(res.OutputStream, 1 << 20);
                    }
                    res.Close();
                    AppendLog("[MacVM Drop] Win -> Mac: " + Path.GetFileName(f) + "\n", MacTheme.Blue);
                }
                else if (p == "/up" && (m == "PUT" || m == "POST"))
                {
                    string q = req.Url.Query.TrimStart('?'), raw = "";
                    foreach (var kv in q.Split('&')) if (kv.StartsWith("name=")) raw = kv.Substring(5);
                    var name = SafeFileName(Uri.UnescapeDataString(raw.Replace('+', ' ')));
                    var f = Path.Combine(_shareRoot, name);
                    var tmp = f + ".part";
                    using (var fs = File.Create(tmp)) req.InputStream.CopyTo(fs, 1 << 20);
                    if (File.Exists(f)) File.Delete(f);
                    File.Move(tmp, f);
                    SendHttp(res, "ok", "text/plain");
                    AppendLog("[MacVM Drop] Mac -> Win: C:\\MacVM-Share\\" + name + "\n", MacTheme.Green);
                }
                else if (p == "/clip" && m == "GET") { _agentSeen = DateTime.Now; SendHttp(res, ClipGet().Replace("\r\n", "\n"), "text/plain; charset=utf-8"); }
                else if (p == "/clip")
                {
                    string t;
                    using (var r = new StreamReader(req.InputStream, Encoding.UTF8)) t = r.ReadToEnd();
                    ClipSet(t.Replace("\r\n", "\n").Replace("\n", "\r\n"));
                    _agentSeen = DateTime.Now;
                    SendHttp(res, "ok", "text/plain");
                }
                else if (p == "/agent.sh") SendHttp(res, DropClipAgent(), "text/plain; charset=utf-8");
                else if (m == "PUT" && p.Length > 1)
                {
                    var name = SafeFileName(Uri.UnescapeDataString(p.TrimStart('/')));
                    var f = Path.Combine(_shareRoot, name);
                    using (var fs = File.Create(f)) req.InputStream.CopyTo(fs, 1 << 20);
                    res.StatusCode = 201;
                    res.Close();
                    AppendLog("[WebDAV] Mac -> Win: C:\\MacVM-Share\\" + name + "\n", MacTheme.Green);
                }
                else if ((m == "GET" || m == "HEAD") && p.Length > 1)
                {
                    var f = Path.Combine(_shareRoot, SafeFileName(Uri.UnescapeDataString(p.TrimStart('/'))));
                    if (!File.Exists(f)) { res.StatusCode = 404; res.Close(); return; }
                    res.ContentType = "application/octet-stream";
                    using (var fs = File.OpenRead(f))
                    {
                        res.ContentLength64 = fs.Length;
                        if (m == "GET") fs.CopyTo(res.OutputStream, 1 << 20);
                    }
                    res.Close();
                }
                else { res.StatusCode = 404; res.Close(); }
            }
            catch (Exception ex)
            {
                try { res.StatusCode = 500; SendHttp(res, ex.Message, "text/plain"); } catch { }
            }
        }

        private void HandleWebDavPropFind(HttpListenerRequest req, HttpListenerResponse res, string path)
        {
            string depth = req.Headers["Depth"] ?? "1";
            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"utf-8\"?><D:multistatus xmlns:D=\"DAV:\">");
            string clean = Uri.UnescapeDataString(path.Trim('/'));
            if (string.IsNullOrEmpty(clean))
            {
                sb.Append("<D:response><D:href>/</D:href><D:propstat><D:prop><D:resourcetype><D:collection/></D:resourcetype><D:displayname>MacVM-Share</D:displayname></D:prop><D:status>HTTP/1.1 200 OK</D:status></D:propstat></D:response>");
                if (depth != "0")
                {
                    foreach (var f in new DirectoryInfo(_shareRoot).GetFiles())
                    {
                        if (f.Name.EndsWith(".part")) continue;
                        sb.AppendFormat("<D:response><D:href>/{0}</D:href><D:propstat><D:prop><D:resourcetype/><D:displayname>{1}</D:displayname><D:getcontentlength>{2}</D:getcontentlength><D:getlastmodified>{3:R}</D:getlastmodified></D:prop><D:status>HTTP/1.1 200 OK</D:status></D:propstat></D:response>",
                            Uri.EscapeDataString(f.Name), System.Security.SecurityElement.Escape(f.Name), f.Length, f.LastWriteTimeUtc);
                    }
                }
            }
            else
            {
                var f = new FileInfo(Path.Combine(_shareRoot, SafeFileName(clean)));
                if (!f.Exists) { res.StatusCode = 404; res.Close(); return; }
                sb.AppendFormat("<D:response><D:href>/{0}</D:href><D:propstat><D:prop><D:resourcetype/><D:displayname>{1}</D:displayname><D:getcontentlength>{2}</D:getcontentlength><D:getlastmodified>{3:R}</D:getlastmodified></D:prop><D:status>HTTP/1.1 200 OK</D:status></D:propstat></D:response>",
                    Uri.EscapeDataString(f.Name), System.Security.SecurityElement.Escape(f.Name), f.Length, f.LastWriteTimeUtc);
            }
            sb.Append("</D:multistatus>");
            res.StatusCode = 207;
            SendHttp(res, sb.ToString(), "application/xml; charset=utf-8");
        }

        private string GuestFile(string name) { return Path.Combine(_appDir, "guest", name); }

        private string ToolsVersion()
        {
            try
            {
                var b = Encoding.UTF8.GetBytes(File.ReadAllText(GuestFile("loop.sh")) + ClipBridge.AgentJs());
                using (var md5 = System.Security.Cryptography.MD5.Create())
                    return BitConverter.ToString(md5.ComputeHash(b)).Replace("-", "").Substring(0, 10).ToLower();
            }
            catch { return "0"; }
        }

        private string SyncPath(string b64)
        {
            string t = (b64 ?? "").Replace('-', '+').Replace('_', '/');
            while (t.Length % 4 != 0) t += "=";
            string rel = Encoding.UTF8.GetString(Convert.FromBase64String(t));
            string full = _shareRoot;
            foreach (var seg in rel.Split('/'))
            {
                if (seg.Length == 0) continue;
                full = Path.Combine(full, SafeFileName(seg));
            }
            full = Path.GetFullPath(full);
            if (!full.StartsWith(Path.GetFullPath(_shareRoot).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
                throw new Exception("Path outside share root");
            return full;
        }

        private static bool SyncSkip(string name)
        {
            return name.EndsWith(".part") || name.StartsWith(".macvm-") || name == ".DS_Store" || name.StartsWith("._")
                || name.Equals("Thumbs.db", StringComparison.OrdinalIgnoreCase) || name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase);
        }

        private static long Epoch(DateTime utc) { return (long)(utc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds; }

        private void HandleToolsRequest(HttpListenerRequest req, HttpListenerResponse res, string m, string p)
        {
            _agentSeen = DateTime.Now;
            if (p == "/tools/version") { SendHttp(res, ToolsVersion(), "text/plain"); return; }
            if (p == "/tools/prefs")
            {
                string prefs = string.Format("mouse={0} noupdate={1}", _cfg.PcMouseMode ? 1 : 0, _cfg.BlockAutoUpdate ? 1 : 0);
                SendHttp(res, prefs, "text/plain");
                return;
            }
            if (p == "/tools/loop.sh")
            {
                string sh = File.ReadAllText(GuestFile("loop.sh"), Encoding.UTF8).Replace("__VERSION__", ToolsVersion()).Replace("\r\n", "\n");
                SendHttp(res, sh, "text/plain; charset=utf-8");
                return;
            }
            if (p == "/tools/hello" || p == "/tools/log")
            {
                string t;
                using (var r = new StreamReader(req.InputStream, Encoding.UTF8)) t = r.ReadToEnd();
                if (p == "/tools/hello")
                {
                    AppendLog("[MacVM Tools] Đã kết nối (" + t + ").\n",
                              "[MacVM Tools] Connected (" + t + ").\n", MacTheme.Green);
                }
                else
                {
                    string vi = t, en = t;
                    if (t.StartsWith("Xoa ben Win (vao Thung rac): "))
                    {
                        string fName = t.Substring("Xoa ben Win (vao Thung rac): ".Length);
                        vi = "Đã xóa bên Windows (vào Thùng rác): " + fName;
                        en = "Deleted on Windows (moved to Recycle Bin): " + fName;
                    }
                    else if (t.StartsWith("Xoa ben Mac (vao Thung rac): "))
                    {
                        string fName = t.Substring("Xoa ben Mac (vao Thung rac): ".Length);
                        vi = "Đã xóa bên macOS (vào Thùng rác): " + fName;
                        en = "Deleted on macOS (moved to Trash): " + fName;
                    }
                    else if (t.EndsWith(" da ket noi"))
                    {
                        string head = t.Substring(0, t.Length - " da ket noi".Length);
                        vi = head + " đã kết nối";
                        en = head + " connected";
                    }
                    AppendLog("[MacVM Tools] " + vi + "\n", "[MacVM Tools] " + en + "\n", MacTheme.Teal);
                }
                SendHttp(res, "ok", "text/plain");
                return;
            }
            if (p == "/sync/list")
            {
                Directory.CreateDirectory(_shareRoot);
                var sb = new StringBuilder();
                string root = Path.GetFullPath(_shareRoot).TrimEnd('\\') + "\\";
                foreach (var path in Directory.EnumerateFiles(_shareRoot, "*", SearchOption.AllDirectories))
                {
                    var fi = new FileInfo(path);
                    if (SyncSkip(fi.Name)) continue;
                    if ((fi.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                    string rel = fi.FullName.Substring(root.Length).Replace('\\', '/');
                    if (rel.IndexOf('\t') >= 0 || rel.IndexOf('\n') >= 0) continue;
                    sb.Append(rel).Append('\t').Append(fi.Length).Append('\t').Append(Epoch(fi.LastWriteTimeUtc)).Append('\n');
                }
                SendHttp(res, sb.ToString(), "text/plain; charset=utf-8");
                return;
            }
            string f = SyncPath(req.QueryString["p"]);
            if (p == "/sync/mt") { SendHttp(res, File.Exists(f) ? Epoch(File.GetLastWriteTimeUtc(f)).ToString() : "", "text/plain"); return; }
            if (p == "/sync/f" && m == "GET")
            {
                if (!File.Exists(f)) { res.StatusCode = 404; res.Close(); return; }
                res.ContentType = "application/octet-stream";
                using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    res.ContentLength64 = fs.Length;
                    fs.CopyTo(res.OutputStream, 1 << 20);
                }
                res.Close();
                return;
            }
            if (p == "/sync/f" && m == "PUT")
            {
                Directory.CreateDirectory(Path.GetDirectoryName(f));
                string tmp = f + ".part";
                using (var fs = File.Create(tmp)) req.InputStream.CopyTo(fs, 1 << 20);
                if (File.Exists(f)) File.Delete(f);
                File.Move(tmp, f);
                long mt;
                if (long.TryParse(req.QueryString["mt"], out mt))
                    File.SetLastWriteTimeUtc(f, new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(mt));
                SendHttp(res, "ok", "text/plain");
                return;
            }
            if (p == "/sync/f" && m == "DELETE")
            {
                if (File.Exists(f))
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(f, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                        Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                SendHttp(res, "ok", "text/plain");
                return;
            }
            res.StatusCode = 404;
            res.Close();
        }

        private void AttachToolsDiskAndSmbios()
        {
            var parts = new List<string>();
            string iso = Path.Combine(_appDir, "macvm-tools-clipboard.iso");
            if (File.Exists(iso))
            {
                string qemuIso = iso.Replace(",", ",,");
                parts.Add("-drive 'id=mvtools,if=none,media=cdrom,readonly=on,format=raw,file=" + qemuIso + "' -device ide-cd,bus=sata.5,drive=mvtools");
            }
            else
                AppendLog("[MacVM Tools] Thiếu file " + iso + "\n", "[MacVM Tools] Missing " + iso + "\n", MacTheme.Amber);

            // Real SMBIOS Type 17 RAM speed & DDR type
            if (_cfg.PassRealSmbiosRam && _host != null)
            {
                string smbiosMem = _host.SmbiosMemArgs();
                if (!string.IsNullOrEmpty(smbiosMem)) parts.Add(smbiosMem);
            }

            // (#1) Pass real host CPU brand string via QEMU -global x86_64-cpu.model-id so machdep.cpu.brand_string + RestrictEvents revcpu=1 show real CPU name in About This Mac
            if (_cfg.PassRealCpuName && _host != null && !string.IsNullOrEmpty(_host.CpuName))
            {
                string cleanCpu = _host.CpuName.Replace("'", "").Replace("\"", "");
                parts.Add("-global 'x86_64-cpu.model-id=" + cleanCpu + "'");
            }

            // UTC RTC clock sync so macOS and Windows time never drift 7 hours apart
            parts.Add("-rtc base=utc");

            if (parts.Count > 0)
                RunReimsSync("set " + _cfg.VmName + " --extra-args \"" + string.Join(" ", parts.ToArray()) + "\"");
        }

        private void ShowToolsStatus()
        {
            bool on = (DateTime.UtcNow - ClipBridge.LastClipboardPollUtc).TotalSeconds < 10
                   || (DateTime.Now - _agentSeen).TotalSeconds < 15;
            if (on)
                AppendLog("[MacVM Tools] Đang kết nối: copy/dán file Explorer ↔ Finder, chữ & ảnh 2 chiều + đồng bộ ~/MacVM-Share <-> C:\\MacVM-Share + Chuột PC & Chống tắt màn hình.\n",
                          "[MacVM Tools] Connected: 2-way Explorer ↔ Finder file/text/image copy-paste + auto folder sync ~/MacVM-Share <-> C:\\MacVM-Share + PC Mouse & Anti-sleep.\n",
                          MacTheme.Green);
            else
                AppendLog("[MacVM Tools] Chưa kết nối. Trong macOS: mở đĩa MACVM_SETUP ngoài Desktop và bấm đúp 'Install MacVM Tools.terminal' (1 lần duy nhất).\n",
                          "[MacVM Tools] Not connected yet. Inside macOS: open MACVM_SETUP on Desktop and double-click 'Install MacVM Tools.terminal' (one-time setup).\n",
                          MacTheme.Amber);
        }

        private void WatchAgentAfterStart()
        {
            Task.Delay(TimeSpan.FromMinutes(3)).ContinueWith(_ =>
            {
                if ((DateTime.Now - _agentSeen).TotalMinutes > 3) ShowToolsStatus();
            });
        }

        private void ShowCreditsDialog()
        {
            using (var dlg = new Form())
            {
                dlg.Text = Tr("Giới thiệu & Cảm ơn tác giả nguồn", "About & Upstream Credits");
                dlg.ClientSize = new Size(540, 355);
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.BackColor = MacTheme.Canvas;
                dlg.ForeColor = MacTheme.TextPrimary;
                dlg.Font = new Font("Segoe UI", 9f);
                dlg.HandleCreated += delegate { MacTheme.ApplyDarkTitleBar(dlg.Handle); };

                var card = new MacCard { Location = new Point(16, 16), Size = new Size(508, 280) };
                var ic = new MacAppIcon { Location = new Point(18, 18) };
                var t1 = new Label { Text = "MacVMStudio by HauTranVN", Font = new Font("Segoe UI Semibold", 13f, FontStyle.Bold), ForeColor = MacTheme.TextPrimary, Location = new Point(62, 14), AutoSize = true };
                var t2 = new Label
                {
                    Text = Tr("v2.3 · Bản cài đặt Offline đầy đủ các bản vá", "v2.3 · Offline Full Patch Edition"),
                    Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold),
                    ForeColor = MacTheme.Blue,
                    Location = new Point(63, 38),
                    AutoSize = true
                };

                var body = new Label
                {
                    Location = new Point(18, 70),
                    Size = new Size(472, 194),
                    ForeColor = MacTheme.TextSecondary,
                    Font = new Font("Segoe UI", 8.75f),
                    UseMnemonic = false,
                    Text = Tr(
                        "Chân thành cảm ơn các tác giả & dự án mã nguồn mở đã tạo nên nền tảng cốt lõi cho bộ công cụ này:\n\n" +
                        "• steelbrain — tác giả reims-vgpu & metal2vulkan\n" +
                        "  (https://github.com/steelbrain/reims-vgpu · Metal 3 → Vulkan 1.4 vGPU & reims-ctl)\n\n" +
                        "• QEMU Project — trình ảo hóa qemu-system-x86_64 & WHPX backend\n\n" +
                        "• Acidanthera — OpenCorePkg, Lilu & RestrictEvents\n\n" +
                        "• Đóng gói Windows, bản vá Blender/C4D/Photoshop Metal, HiDPI Retina, nhập file macOS offline, thanh theo dõi tiến trình trực tiếp & MacVMStudio by HauTranVN (v2.3).",
                        "Special thanks to the open-source authors and projects powering this stack:\n\n" +
                        "• steelbrain — creator of reims-vgpu & metal2vulkan\n" +
                        "  (https://github.com/steelbrain/reims-vgpu · Metal 3 → Vulkan 1.4 vGPU & reims-ctl)\n\n" +
                        "• QEMU Project — qemu-system-x86_64 & WHPX hypervisor backend\n\n" +
                        "• Acidanthera — OpenCorePkg, Lilu & RestrictEvents\n\n" +
                        "• Windows installer, Blender/C4D/Photoshop Metal patches, HiDPI Retina, offline macOS image import, live progress monitor & MacVMStudio by HauTranVN (v2.3).")
                };

                card.Controls.AddRange(new Control[] { ic, t1, t2, body });
                var btnOk = new MacButton { Text = Tr("Đóng", "Close"), Location = new Point(424, 308), Size = new Size(100, 32), FillColor = MacTheme.Blue };
                btnOk.Click += (s, e) => dlg.Close();
                dlg.Controls.AddRange(new Control[] { card, btnOk });
                dlg.ShowDialog(this);
            }
        }

        private static void SendHttp(HttpListenerResponse res, string s, string type)
        {
            var b = Encoding.UTF8.GetBytes(s);
            res.ContentType = type;
            res.ContentLength64 = b.Length;
            res.OutputStream.Write(b, 0, b.Length);
            res.Close();
        }

        private static string EscJson(string s) { return s.Replace("\\", "\\\\").Replace("\"", "\\\""); }

        private string DropJsonList()
        {
            var sb = new StringBuilder("[");
            bool first = true;
            foreach (var f in new DirectoryInfo(_shareRoot).GetFiles())
            {
                if (f.Name.EndsWith(".part")) continue;
                if (!first) sb.Append(",");
                first = false;
                sb.AppendFormat("{{\"n\":\"{0}\",\"s\":{1},\"t\":\"{2:yyyy-MM-dd HH:mm}\"}}", EscJson(f.Name), f.Length, f.LastWriteTime);
            }
            return sb.Append("]").ToString();
        }

        private static string ClipGet()
        {
            string r = "";
            var t = new Thread(() => { try { if (Clipboard.ContainsText()) r = Clipboard.GetText(); } catch { } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            return r;
        }

        private static void ClipSet(string s)
        {
            var t = new Thread(() => { try { if (!string.IsNullOrEmpty(s)) Clipboard.SetText(s); } catch { } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
        }

        private string DropClipAgent()
        {
            return "#!/bin/sh\n" +
                "export LANG=en_US.UTF-8\n" +
                "S=http://10.0.2.2:" + _sharePort + "\n" +
                "last=\"$(pbpaste)\"\n" +
                "while true; do\n" +
                "  m=\"$(pbpaste)\"\n" +
                "  if [ \"$m\" != \"$last\" ]; then printf '%s' \"$m\" | curl -s -m 3 -X POST --data-binary @- $S/clip >/dev/null; last=\"$m\"\n" +
                "  else w=\"$(curl -s -m 3 $S/clip)\"; if [ -n \"$w\" ] && [ \"$w\" != \"$last\" ]; then printf '%s' \"$w\" | pbcopy; last=\"$w\"; fi; fi\n" +
                "  sleep 1\n" +
                "done\n";
        }

        private static string DropHtmlPage()
        {
            return @"<!doctype html><html><head><meta charset='utf-8'><title>MacVM Drop · MacVMStudio by HauTranVN</title>
<meta name='viewport' content='width=device-width'>
<style>body{font:15px -apple-system,BlinkMacSystemFont,sans-serif;background:#141417;color:#f5f5f7;max-width:860px;margin:28px auto;padding:0 16px}
.card{background:#202026;border:1px solid #32323a;border-radius:14px;padding:20px;margin-bottom:18px}
#drop{border:2px dashed #0a84ff;border-radius:12px;padding:38px;text-align:center;cursor:pointer;background:#0a84ff12}
#drop.on{border-color:#30d158;background:#30d15820}
table{width:100%;border-collapse:collapse;margin-top:12px}td{padding:10px 8px;border-bottom:1px solid #303038}
a{color:#32ade6;text-decoration:none;font-weight:500}.bar{height:6px;background:#30d158;width:0;border-radius:3px;margin-top:4px}
.job{margin:8px 0;font-size:13px}footer{color:#8e8e98;font-size:12px;text-align:center;margin-top:16px}</style></head><body>
<h2>MacVMStudio Dropzone &middot; Windows &harr; macOS</h2>
<div class='card'>
  <div id='drop'><b>Drop files here to send to Windows (C:\MacVM-Share)</b><br><small>Click to browse &middot; Finder WebDAV: Cmd+K &rarr; http://10.0.2.2:18765</small></div>
  <input type='file' id='pick' multiple hidden>
  <div id='jobs'></div>
</div>
<div class='card'>
  <h3>Files in C:\MacVM-Share (Click to download to macOS)</h3>
  <table id='t'></table>
</div>
<footer>MacVMStudio by HauTranVN (v2.3) &middot; Powered by reims-vgpu, QEMU &amp; OpenCore</footer>
<script>
const d=document.getElementById('drop'),pk=document.getElementById('pick');
d.onclick=()=>pk.click();pk.onchange=()=>[...pk.files].forEach(up);
d.ondragover=e=>{e.preventDefault();d.classList.add('on')};d.ondragleave=()=>d.classList.remove('on');
d.ondrop=e=>{e.preventDefault();d.classList.remove('on');[...e.dataTransfer.files].forEach(up)};
function sz(b){return b>1e9?(b/1e9).toFixed(2)+' GB':b>1e6?(b/1e6).toFixed(1)+' MB':(b/1e3).toFixed(1)+' KB'}
function up(f){const j=document.createElement('div');j.className='job';j.innerHTML=f.name+' <div class=bar></div>';
document.getElementById('jobs').appendChild(j);const x=new XMLHttpRequest();
x.upload.onprogress=e=>j.querySelector('.bar').style.width=(e.loaded/e.total*100)+'%';
x.onload=()=>{j.firstChild.textContent='✓ Sent: '+f.name;load()};x.onerror=()=>j.firstChild.textContent='✗ Error: '+f.name;
x.open('PUT','/up?name='+encodeURIComponent(f.name));x.send(f)}
async function load(){const l=await(await fetch('/list')).json();
document.getElementById('t').innerHTML=l.map(f=>`<tr><td><a href='/f/${encodeURIComponent(f.n)}'>⬇ ${f.n.replace(/[&<>""']/g,c=>'&#'+c.charCodeAt(0)+';')}</a></td><td>${sz(f.s)}</td><td>${f.t}</td></tr>`).join('')||'<tr><td>C:\\MacVM-Share is empty</td></tr>'}
load();setInterval(load,2500);
</script></body></html>";
        }

        [STAThread]
        public static void Main()
        {
            Application.ThreadException += (s, e) =>
            {
                try { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash.log"), e.Exception.ToString()); } catch { }
            };
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                try { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash.log"), e.ExceptionObject.ToString()); } catch { }
            };
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
