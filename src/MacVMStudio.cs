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
        public string GpuKey = ""; // v2.3.1: "name|pci|occurrence" from `reims-ctl gpus` — resolved to a NUMBER at start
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
        public bool DisableSip = false; // v2.3.1: keep SIP enabled by default (cleaner & safer for iCloud/iMessage; Reims-vGPU does not require SIP off)
        public bool PassRealSmbiosRam = true;
        public bool PassRealCpuName = true;
        public bool GrabKeyboard = true;
        public bool PcMouseMode = true;
        public bool BlockAutoUpdate = true;
        public bool LowLatencyAudio = true;
    }

    internal static class MacTheme
    {
        // v2.3.1 Modern Ultra-Dark macOS palette
        public static readonly Color Canvas = Color.FromArgb(16, 17, 21);
        public static readonly Color Toolbar = Color.FromArgb(21, 22, 27);
        public static readonly Color SetupBar = Color.FromArgb(18, 19, 24);
        public static readonly Color Footer = Color.FromArgb(18, 19, 24);
        public static readonly Color Card = Color.FromArgb(24, 26, 32);
        public static readonly Color CardBorder = Color.FromArgb(40, 44, 56);
        public static readonly Color Divider = Color.FromArgb(34, 37, 47);
        public static readonly Color Input = Color.FromArgb(29, 32, 40);
        public static readonly Color ConsoleBg = Color.FromArgb(12, 13, 17);

        public static readonly Color Blue = Color.FromArgb(28, 126, 255);
        public static readonly Color Green = Color.FromArgb(46, 209, 102);
        public static readonly Color Red = Color.FromArgb(245, 76, 70);
        public static readonly Color Amber = Color.FromArgb(255, 169, 36);
        public static readonly Color Indigo = Color.FromArgb(98, 96, 234);
        public static readonly Color Teal = Color.FromArgb(66, 178, 242);
        public static readonly Color NeutralBtn = Color.FromArgb(32, 35, 44);
        public static readonly Color NeutralBorder = Color.FromArgb(49, 53, 66);

        public static readonly Color TextPrimary = Color.FromArgb(238, 241, 248);
        public static readonly Color TextSecondary = Color.FromArgb(146, 154, 172);
        public static readonly Color TextMuted = Color.FromArgb(105, 113, 132);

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
            {
                bool isAccent = (FillColor == MacTheme.Blue || FillColor == MacTheme.Indigo) && Enabled;
                if (isAccent)
                {
                    using (var br = new LinearGradientBrush(rect, MacTheme.Adjust(bg, 14), MacTheme.Adjust(bg, -12), 90f))
                        e.Graphics.FillPath(br, path);
                    using (var pen = new Pen(Color.FromArgb(90, 255, 255, 255), 1f))
                        e.Graphics.DrawPath(pen, path);
                }
                else
                {
                    using (var brush = new SolidBrush(bg))
                        e.Graphics.FillPath(brush, path);
                    if (BorderColor != Color.Transparent)
                    {
                        using (var pen = new Pen(_hover ? MacTheme.Adjust(BorderColor, 20) : BorderColor, 1f))
                            e.Graphics.DrawPath(pen, path);
                    }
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
            bool warn = (DotColor == MacTheme.Red || DotColor == MacTheme.Amber);
            Color bg = warn ? Color.FromArgb(36, DotColor.R, DotColor.G, DotColor.B) : Color.FromArgb(27, 30, 38);
            Color bd = warn ? Color.FromArgb(115, DotColor.R, DotColor.G, DotColor.B) : Color.FromArgb(46, 51, 64);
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
                e.Graphics.FillEllipse(dotBrush, 11, dy, dotSize, dotSize);
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(23, 0, Width - 28, Height),
                ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    internal class MacSegmentedControl : Control
    {
        private string[] _items = new[] { "A", "B" };
        private int _selectedIndex;
        private int _hoverIndex = -1;
        public Color ActiveFill = MacTheme.Blue;
        public bool UnderlineMode = false;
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
            if (UnderlineMode)
            {
                using (var bg = new SolidBrush(MacTheme.Canvas))
                    e.Graphics.FillRectangle(bg, ClientRectangle);
                using (var basePen = new Pen(MacTheme.Divider, 1f))
                    e.Graphics.DrawLine(basePen, 0, Height - 1, Width, Height - 1);
                if (_items.Length == 0) return;
                float tabW = (float)Width / _items.Length;
                for (int i = 0; i < _items.Length; i++)
                {
                    var r = new Rectangle((int)(i * tabW), 0, (int)Math.Round(tabW), Height - 3);
                    if (i == _hoverIndex && i != _selectedIndex)
                    {
                        using (var hr = MacTheme.RoundedRect(new Rectangle(r.X + 4, 2, r.Width - 8, Height - 6), 6))
                        using (var hb = new SolidBrush(Color.FromArgb(26, 29, 37)))
                            e.Graphics.FillPath(hb, hr);
                    }
                    if (i == _selectedIndex)
                    {
                        using (var lineBr = new SolidBrush(ActiveFill))
                            e.Graphics.FillRectangle(lineBr, r.X + 2, Height - 3, Math.Max(10, r.Width - 4), 2.5f);
                    }
                    Color fg = i == _selectedIndex ? MacTheme.TextPrimary : MacTheme.TextSecondary;
                    TextRenderer.DrawText(e.Graphics, _items[i], Font, r, fg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
                return;
            }
            var outer = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var bgPath = MacTheme.RoundedRect(outer, Height / 2))
            using (var bgBrush = new SolidBrush(Color.FromArgb(26, 28, 35)))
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
                    using (var thumb = MacTheme.RoundedRect(r, (Height - 6) / 2))
                    using (var tb = new SolidBrush(ActiveFill))
                        e.Graphics.FillPath(tb, thumb);
                }
                else if (i == _hoverIndex)
                {
                    using (var thumb = MacTheme.RoundedRect(r, (Height - 6) / 2))
                    using (var tb = new SolidBrush(Color.FromArgb(38, 41, 52)))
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

            _btnMinus = new MacButton { Text = "−", Size = new Size(26, 22), Radius = 11, FillColor = Color.FromArgb(36, 40, 50) };
            _btnPlus = new MacButton { Text = "+", Size = new Size(26, 22), Radius = 11, FillColor = Color.FromArgb(36, 40, 50) };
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
            using (var p = MacTheme.RoundedRect(r, Height / 2))
            using (var b = new SolidBrush(Color.FromArgb(20, 22, 28)))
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
        private WhpxReport _whpx;                 // v2.3.1: real WHPX state (API), null = not probed yet
        private List<VkGpu> _vkGpus = new List<VkGpu>();
        private readonly List<VkGpu> _gpuItems = new List<VkGpu>(); // parallel to _cbGpu.Items; null = auto
        private bool _gpuFromReims;
        private int _vmOp;                        // 1 while a VM operation (start/create/delete/eject) runs
        private string _vmOpVi = "", _vmOpEn = "";
        private DateTime _lastGrowthUtc = DateTime.MinValue;
        private long _lastGrowthBytes = -1;
        private bool _stallWarned, _nearDoneHinted;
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
        private MacToggleSwitch _tglPinPCores, _tglRealCpuName, _tglRealSmbiosRam, _tglPcMouse, _tglNoUpdate, _tglDisableSip;
        private Label _lblPinPCores, _lblRealCpuName, _lblRealSmbiosRam, _lblPcMouse, _lblNoUpdate, _lblDisableSip;
        private MacButton _btnPinNow, _btnEject;
        private MacButton _btnRepairToml, _btnReinstall, _btnDeleteVm;
        private Label _lblVmMgmt;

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
        // v2.3.1: every reims-ctl command that rewrites vm.toml goes through this lock, so two of them
        // can never rewrite the file at once (that is what left junk at the end of vm.toml in v2.3).
        private static readonly object _reimsCfgLock = new object();
        private int _autoEjectBusy = 0;
        private DateTime _autoEjectLastFailUtc = DateTime.MinValue;
        // Online Recovery installs grow past 22 GB only once macOS is written;
        // Full Offline copies the ~18 GB InstallAssistant.pkg onto disk.qcow2 BEFORE startosinstall runs,
        // so offline installs require >= 38 GB (or MacVM Tools confirmation) before auto-ejecting.
        private const long AutoEjectMinDiskBytes = 22L * 1073741824L;
        private const long AutoEjectMinOfflineDiskBytes = 38L * 1073741824L;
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
                // v2.3.1: the global keyboard hook did nothing but made every key press system-wide wait
                // for this UI thread, so it is no longer installed.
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
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            ClientSize = new Size(1140, 638);
            MinimumSize = new Size(1040, 678);
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = MacTheme.Canvas;
            ForeColor = MacTheme.TextPrimary;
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

            _pillWhpx = new MacStatusPill { Size = new Size(176, 24), DotColor = MacTheme.Amber, Cursor = Cursors.Hand };
            _pillWhpx.Click += (s, e) => ShowWhpxReport(true);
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
            _btnStep4Tools.Click += (s, e) => { if (OfflineTypeMode()) TypeOfflineInstallCommand(); else ShowToolsStatus(); };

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
                Size = new Size(540, 32),
                ActiveFill = MacTheme.Blue,
                UnderlineMode = true
            };
            _segView.SelectedIndexChanged += (s, e) =>
            {
                _pageOverview.Visible = (_segView.SelectedIndex == 0);
                _pageAdvanced.Visible = (_segView.SelectedIndex == 1);
            };
            _pnlLeft.Controls.Add(_segView);

            _pageOverview = new Panel { Location = new Point(0, 40), Size = new Size(540, 480), BackColor = MacTheme.Canvas };
            _pageAdvanced = new Panel { Location = new Point(0, 40), Size = new Size(540, 480), BackColor = MacTheme.Canvas, Visible = false };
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
            _btnCopyLog = new MacButton { Size = new Size(84, 25), Radius = 6, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder, Font = new Font("Segoe UI Semibold", 8f, FontStyle.Bold) };
            _btnCopyLog.Click += (s, e) =>
            {
                try { if (_rtbLog.TextLength > 0) Clipboard.SetText(_rtbLog.Text); } catch { }
            };
            _btnClearLog = new MacButton { Size = new Size(68, 25), Radius = 6, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder, Font = new Font("Segoe UI Semibold", 8f, FontStyle.Bold) };
            _btnClearLog.Click += (s, e) => ClearLog();

            _lblDropBadge = new Label
            {
                Font = new Font("Segoe UI", 8f),
                ForeColor = MacTheme.TextSecondary,
                BackColor = MacTheme.Card,
                Location = new Point(14, 34),
                Size = new Size(520, 18),
                UseMnemonic = false
            };

            _pnlProgress = new MacCard
            {
                Location = new Point(12, 56),
                Size = new Size(534, 46),
                Radius = 9,
                FillColor = Color.FromArgb(19, 21, 27),
                BorderColor = Color.FromArgb(37, 41, 54)
            };
            _lblProgStage = new Label
            {
                Location = new Point(10, 6),
                Size = new Size(290, 18),
                Font = new Font("Segoe UI Semibold", 8.25f, FontStyle.Bold),
                ForeColor = MacTheme.TextSecondary,
                BackColor = Color.FromArgb(19, 21, 27),
                AutoEllipsis = true,
                UseMnemonic = false
            };
            _lblProgMetrics = new Label
            {
                Location = new Point(304, 6),
                Size = new Size(220, 18),
                Font = new Font("Consolas", 8f),
                ForeColor = MacTheme.Teal,
                BackColor = Color.FromArgb(19, 21, 27),
                TextAlign = ContentAlignment.MiddleRight,
                AutoEllipsis = true,
                UseMnemonic = false
            };
            _progBar = new MacProgressBar
            {
                Location = new Point(10, 28),
                Size = new Size(514, 9),
                BackColor = Color.FromArgb(19, 21, 27),
                BarColor = MacTheme.Blue
            };
            _pnlProgress.Controls.AddRange(new Control[] { _lblProgStage, _lblProgMetrics, _progBar });

            _consoleWrap = new MacCard
            {
                Location = new Point(12, 108),
                Size = new Size(534, 400),
                Radius = 9,
                FillColor = MacTheme.ConsoleBg,
                BorderColor = Color.FromArgb(34, 37, 47)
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
            int bh = Math.Max(490, _pnlBody.ClientSize.Height - 16);
            int leftW = Math.Max(520, Math.Min(560, (int)(w * 0.48)));
            int pageH = Math.Max(450, bh - 40);
            _pnlLeft.SetBounds(14, 8, leftW, bh);
            _segView.Width = leftW;
            _pageOverview.SetBounds(0, 40, leftW, pageH);
            _pageAdvanced.SetBounds(0, 40, leftW, pageH);

            // Neo 2 hàng nút sát đáy trang (bằng mép đáy Console), phần dư chia cho 2 card
            int extra = Math.Max(0, pageH - 450);
            int gap1 = 10 + Math.Min(extra / 8, 8);
            int gap2 = 12 + Math.Min(extra / 6, 12);
            int gap3 = 10 + Math.Min(extra / 10, 6);
            int row2Y = pageH - 36;
            int row1Y = row2Y - gap3 - 42;
            int cardsH = Math.Max(340, row1Y - gap2 - gap1);
            int infoH = Math.Max(168, cardsH * 168 / 340);
            int cfgH = Math.Max(172, cardsH - infoH);

            if (_cardInfo != null) _cardInfo.SetBounds(0, 0, leftW, infoH);
            if (_cardCfg != null) _cardCfg.SetBounds(0, infoH + gap1, leftW, cfgH);
            if (_cardTune != null) _cardTune.SetBounds(0, 0, leftW, pageH);
            if (_btnStart != null && _btnPause != null && _btnStop != null)
            {
                int g1 = 10;
                int wStart = (int)(leftW * 0.44);
                int wHalf = (leftW - wStart - g1 * 2) / 2;
                int wStop = leftW - wStart - wHalf - g1 * 2;
                _btnStart.SetBounds(0, row1Y, wStart, 42);
                _btnPause.SetBounds(wStart + g1, row1Y, wHalf, 42);
                _btnStop.SetBounds(wStart + wHalf + g1 * 2, row1Y, wStop, 42);

                int wRow2 = (leftW - g1 * 2) / 3;
                int wRow2Last = leftW - wRow2 * 2 - g1 * 2;
                _btnShareDir.SetBounds(0, row2Y, wRow2, 36);
                _btnToolsStatus.SetBounds(wRow2 + g1, row2Y, wRow2, 36);
                _btnSaveProfile.SetBounds((wRow2 + g1) * 2, row2Y, wRow2Last, 36);
            }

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
                Location = new Point(438, 8),
                Size = new Size(88, 24),
                Radius = 12,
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

            int iy = 38;
            AddSpecRow(_cardInfo, ref iy, out _lblHostKey, out _lblHostVal, MacTheme.TextPrimary, false);
            AddSpecRow(_cardInfo, ref iy, out _lblCpuKey, out _lblCpuVal, MacTheme.TextPrimary, false);
            AddSpecRow(_cardInfo, ref iy, out _lblRamKey, out _lblRamVal, MacTheme.TextPrimary, false);
            AddSpecRow(_cardInfo, ref iy, out _lblGpuKey, out _lblGpuVal, MacTheme.TextPrimary, false);
            AddSpecRow(_cardInfo, ref iy, out _lblDispKey, out _lblDispVal, MacTheme.TextPrimary, false);
            _pageOverview.Controls.Add(_cardInfo);

            // ---- Card 2: Streamlined Optimal Controls ----
            _cardCfg = new MacCard { Location = new Point(0, 178), Size = new Size(540, 172) };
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
                Location = new Point(282, 9),
                Size = new Size(116, 26),
                Radius = 13,
                Font = new Font("Segoe UI Semibold", 8.25f, FontStyle.Bold),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnPresetRec.Click += (s, e) => ApplyRecommendedPreset(true);

            _btnPresetMax = new MacButton
            {
                Location = new Point(404, 9),
                Size = new Size(122, 26),
                Radius = 13,
                Font = new Font("Segoe UI Semibold", 8.25f, FontStyle.Bold),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnPresetMax.Click += (s, e) => ApplyMaxPreset();

            _cardCfg.Controls.AddRange(new Control[] { _lblQuickHeader, _btnPresetRec, _btnPresetMax });

            int cy = 44;
            AddDivider(_cardCfg, cy - 4);

            // Row 1: vCPU Stepper
            _lblCpuRow = MakeRowLabel(14, cy + 4, 152);
            _stpCores = new MacStepper { Location = new Point(172, cy), Size = new Size(124, 28), Minimum = 2, Maximum = Math.Max(2, Environment.ProcessorCount), Value = _cfg.Cores, Increment = 2, Suffix = "vCPU" };
            _stpCores.ValueChanged += (s, e) =>
            {
                if (_updatingControls) return;
                _cfg.ActivePreset = "";
                UpdatePresetButtonsVisual();
                if (_host != null && _host.PThreads > 0 && _stpCores.Value > _host.PThreads && _tglPinPCores.Checked)
                    _tglPinPCores.Checked = false;
                RefreshVmInfoCard();
            };
            _lblCpuMeta = new Label { Location = new Point(302, cy + 5), Size = new Size(230, 20), ForeColor = MacTheme.TextSecondary, Font = new Font("Segoe UI", 8f), AutoEllipsis = true, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, UseMnemonic = false };
            _cardCfg.Controls.AddRange(new Control[] { _lblCpuRow, _stpCores, _lblCpuMeta });
            cy += 40;
            AddDivider(_cardCfg, cy - 5);

            // Row 2: RAM Stepper
            _lblRamRow = MakeRowLabel(14, cy + 4, 152);
            _stpRam = new MacStepper { Location = new Point(172, cy), Size = new Size(124, 28), Minimum = 4, Maximum = 256, Value = _cfg.RamGB, Increment = 4, Suffix = "GB" };
            _stpRam.ValueChanged += (s, e) =>
            {
                if (_updatingControls) return;
                _cfg.ActivePreset = "";
                UpdatePresetButtonsVisual();
                RefreshVmInfoCard();
            };
            _lblRamMeta = new Label { Location = new Point(302, cy + 5), Size = new Size(230, 20), ForeColor = MacTheme.TextSecondary, Font = new Font("Segoe UI", 8f), AutoEllipsis = true, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, UseMnemonic = false };
            _cardCfg.Controls.AddRange(new Control[] { _lblRamRow, _stpRam, _lblRamMeta });
            cy += 40;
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
                Size = new Size(154, 27),
                Radius = 8,
                FillColor = MacTheme.NeutralBtn,
                BorderColor = MacTheme.NeutralBorder,
                Font = new Font("Segoe UI Semibold", 8f, FontStyle.Bold),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnSyncCpuName.Click += (s, e) => PatchOpenCoreRealCpuNameAsync();
            _cardCfg.Controls.AddRange(new Control[] { _lblOptRow, _tglFullScreen, _lblFullScreen, _btnSyncCpuName });

            _pageOverview.Controls.Add(_cardCfg);

            // ---- Primary Action Strip (Modern macOS Dark: Blue Start + Unified Dark Neutral Buttons) ----
            _btnStart = new MacButton { Location = new Point(0, 362), Size = new Size(242, 42), Radius = 10, FillColor = MacTheme.Blue, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 9.75f, FontStyle.Bold) };
            _btnStart.Click += (s, e) => StartVm();

            _btnPause = new MacButton { Location = new Point(252, 362), Size = new Size(140, 42), Radius = 10, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder, Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold) };
            _btnPause.Click += (s, e) => TogglePauseVm();

            _btnStop = new MacButton { Location = new Point(402, 362), Size = new Size(138, 42), Radius = 10, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder, ForeColor = MacTheme.TextPrimary, Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold) };
            _btnStop.Click += (s, e) => StopVm();

            _btnShareDir = new MacButton { Location = new Point(0, 414), Size = new Size(184, 36), Radius = 9, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder };
            _btnShareDir.Click += (s, e) => OpenShareFolder();

            _btnToolsStatus = new MacButton { Location = new Point(194, 414), Size = new Size(172, 36), Radius = 9, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder };
            _btnToolsStatus.Click += (s, e) => ShowToolsStatus();

            _btnSaveProfile = new MacButton { Location = new Point(376, 414), Size = new Size(164, 36), Radius = 9, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder };
            _btnSaveProfile.Click += (s, e) =>
            {
                SaveConfig();
                AppendLog("[OK] Đã lưu cấu hình MacVM Studio.\n", "[OK] Saved MacVM Studio configuration.\n", MacTheme.Green);
            };

            _pageOverview.Controls.AddRange(new Control[] { _btnStart, _btnPause, _btnStop, _btnShareDir, _btnToolsStatus, _btnSaveProfile });
        }

        private void BuildAdvancedPage()
        {
            _cardTune = new MacCard { Location = new Point(0, 0), Size = new Size(540, 450) };
            _lblTuningHeader = new Label { Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold), ForeColor = MacTheme.TextPrimary, Location = new Point(14, 10), AutoSize = true, UseMnemonic = false };
            _btnEject = new MacButton { Location = new Point(386, 7), Size = new Size(140, 25), Radius = 6, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder, Font = new Font("Segoe UI Semibold", 8f, FontStyle.Bold), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            // v2.3.1: the installer is ejected automatically once macOS is installed (TryAutoEjectInstaller),
            // so the manual button is no longer shown.
            _btnEject.Visible = false;
            // v2.3.1: in its place, a one-click repair for a vm.toml left corrupted by v2.3's Eject button.
            _btnRepairToml = new MacButton { Location = new Point(386, 7), Size = new Size(140, 25), Radius = 6, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder, Font = new Font("Segoe UI Semibold", 8f, FontStyle.Bold), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _btnRepairToml.Click += (s, e) => RepairVmTomlNow();
            _cardTune.Controls.AddRange(new Control[] { _lblTuningHeader, _btnRepairToml });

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
            ty += 33;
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
            ty += 33;
            AddDivider(_cardTune, ty - 4);

            // Row 3: Pre-downloaded File Path + Browse
            _lblLocalPathRow = MakeRowLabel(14, ty + 4, 152);
            _txtLocalImage = MakeTextBox(172, ty, 254, _cfg.LocalImagePath);
            _txtLocalImage.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _btnBrowseImage = new MacButton { Location = new Point(432, ty), Size = new Size(92, 25), Radius = 6, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder, Font = new Font("Segoe UI Semibold", 8f, FontStyle.Bold), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _btnBrowseImage.Click += (s, e) => BrowseLocalImageIntoAdvanced();
            _cardTune.Controls.AddRange(new Control[] { _lblLocalPathRow, _txtLocalImage, _btnBrowseImage });
            ty += 33;
            AddDivider(_cardTune, ty - 4);

            // Row 4: Vulkan GPU
            _lblGpuRow = MakeRowLabel(14, ty + 4, 152);
            _cbGpu = MakeCombo(172, ty, 352, new string[0], 0);
            _cbGpu.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _cbGpu.SelectedIndexChanged += (s, e) => RefreshVmInfoCard();
            _cardTune.Controls.AddRange(new Control[] { _lblGpuRow, _cbGpu });
            ty += 33;
            AddDivider(_cardTune, ty - 4);

            // Row 5: Window Resolution & Disk Size
            _lblResDiskRow = MakeRowLabel(14, ty + 4, 152);
            _cbRes = MakeCombo(172, ty, 196, new[] { "3840x2160", "3072x1728", "2560x1440", "1920x1080" }, 0);
            _cbRes.SelectedItem = _cfg.Resolution;
            if (_cbRes.SelectedIndex < 0) _cbRes.SelectedIndex = 0;
            _cbRes.SelectedIndexChanged += (s, e) => RefreshVmInfoCard();
            _stpDisk = new MacStepper { Location = new Point(376, ty), Size = new Size(148, 26), Minimum = 64, Maximum = 2048, Value = _cfg.DiskGB, Increment = 32, Suffix = "GB NVMe" };
            _cardTune.Controls.AddRange(new Control[] { _lblResDiskRow, _cbRes, _stpDisk });
            ty += 33;
            AddDivider(_cardTune, ty - 4);

            // Row 6: OpenCore boot-args
            _lblBootArgsRow = MakeRowLabel(14, ty + 4, 152);
            _txtBootArgs = MakeTextBox(172, ty, 352, _cfg.BootArgs);
            _txtBootArgs.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _cardTune.Controls.AddRange(new Control[] { _lblBootArgsRow, _txtBootArgs });
            ty += 34;
            AddDivider(_cardTune, ty - 4);

            // Toggle 1: Real CPU Name in About This Mac (RestrictEvents.kext + revcpu=1)
            _tglRealCpuName = new MacToggleSwitch { Location = new Point(14, ty + 2), Checked = _cfg.PassRealCpuName };
            _lblRealCpuName = new Label { Location = new Point(62, ty + 3), Size = new Size(462, 20), ForeColor = MacTheme.TextPrimary, UseMnemonic = false, AutoEllipsis = true };
            _cardTune.Controls.AddRange(new Control[] { _tglRealCpuName, _lblRealCpuName });
            ty += 28;

            // Toggle 2: Real SMBIOS Type 17 RAM Speed/DDR
            _tglRealSmbiosRam = new MacToggleSwitch { Location = new Point(14, ty + 2), Checked = _cfg.PassRealSmbiosRam };
            _lblRealSmbiosRam = new Label { Location = new Point(62, ty + 3), Size = new Size(462, 20), ForeColor = MacTheme.TextPrimary, UseMnemonic = false, AutoEllipsis = true };
            _cardTune.Controls.AddRange(new Control[] { _tglRealSmbiosRam, _lblRealSmbiosRam });
            ty += 28;

            // Toggle 3: P-Core Pinning
            _tglPinPCores = new MacToggleSwitch { Location = new Point(14, ty + 2), Checked = _cfg.PinPCores };
            _lblPinPCores = new Label { Location = new Point(62, ty + 3), Size = new Size(350, 20), ForeColor = MacTheme.TextPrimary, UseMnemonic = false, AutoEllipsis = true };
            _btnPinNow = new MacButton { Location = new Point(420, ty), Size = new Size(104, 24), Radius = 6, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder, Font = new Font("Segoe UI Semibold", 8f, FontStyle.Bold), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _btnPinNow.Click += (s, e) => { SaveConfig(); Task.Run(() => ApplyPCorePinning(-1)); };
            _cardTune.Controls.AddRange(new Control[] { _tglPinPCores, _lblPinPCores, _btnPinNow });
            ty += 28;

            // Toggle 4: PC Mouse Scroll & Linear Acceleration (Photoshop / C4D / Blender)
            _tglPcMouse = new MacToggleSwitch { Location = new Point(14, ty + 2), Checked = _cfg.PcMouseMode };
            _tglPcMouse.CheckedChanged += (s, e) => { _cfg.PcMouseMode = _tglPcMouse.Checked; SaveConfig(); };
            _lblPcMouse = new Label { Location = new Point(62, ty + 3), Size = new Size(462, 20), ForeColor = MacTheme.TextPrimary, UseMnemonic = false, AutoEllipsis = true };
            _cardTune.Controls.AddRange(new Control[] { _tglPcMouse, _lblPcMouse });
            ty += 28;

            // Toggle 5: Block Automatic macOS Major Software Updates (Protect vGPU Kext)
            _tglNoUpdate = new MacToggleSwitch { Location = new Point(14, ty + 2), Checked = _cfg.BlockAutoUpdate };
            _tglNoUpdate.CheckedChanged += (s, e) => { _cfg.BlockAutoUpdate = _tglNoUpdate.Checked; SaveConfig(); };
            _lblNoUpdate = new Label { Location = new Point(62, ty + 3), Size = new Size(462, 20), ForeColor = MacTheme.TextPrimary, UseMnemonic = false, AutoEllipsis = true };
            _cardTune.Controls.AddRange(new Control[] { _tglNoUpdate, _lblNoUpdate });
            ty += 28;

            // Toggle 6 (v2.3.1): Disable SIP (OFF by default so SIP stays enabled for iCloud/iMessage)
            _tglDisableSip = new MacToggleSwitch { Location = new Point(14, ty + 2), Checked = _cfg.DisableSip };
            _tglDisableSip.CheckedChanged += (s, e) => { _cfg.DisableSip = _tglDisableSip.Checked; SaveConfig(); };
            _lblDisableSip = new Label { Location = new Point(62, ty + 3), Size = new Size(462, 20), ForeColor = MacTheme.TextSecondary, UseMnemonic = false, AutoEllipsis = true };
            _cardTune.Controls.AddRange(new Control[] { _tglDisableSip, _lblDisableSip });
            ty += 31;
            AddDivider(_cardTune, ty - 4);

            // v2.3.1 Row: VM management — reinstall macOS (keeps the Mac identity) / delete the VM
            _lblVmMgmt = MakeRowLabel(14, ty + 4, 152);
            _btnReinstall = new MacButton { Location = new Point(172, ty), Size = new Size(172, 27), Radius = 7, FillColor = Color.FromArgb(26, 46, 74), BorderColor = MacTheme.Blue, Font = new Font("Segoe UI Semibold", 8f, FontStyle.Bold) };
            _btnReinstall.Click += (s, e) => CreateVm(true);
            _btnDeleteVm = new MacButton { Location = new Point(352, ty), Size = new Size(172, 27), Radius = 7, FillColor = Color.FromArgb(60, 26, 30), BorderColor = MacTheme.Red, Font = new Font("Segoe UI Semibold", 8f, FontStyle.Bold), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _btnDeleteVm.Click += (s, e) => DeleteVm();
            _cardTune.Controls.AddRange(new Control[] { _lblVmMgmt, _btnReinstall, _btnDeleteVm });

            _pageAdvanced.Controls.Add(_cardTune);
        }

        private void AddSpecRow(Control parent, ref int y, out Label keyLbl, out Label valLbl, Color valColor, bool divider = true)
        {
            keyLbl = new Label { Location = new Point(14, y), Size = new Size(84, 19), ForeColor = MacTheme.TextSecondary, Font = new Font("Segoe UI", 8.5f), UseMnemonic = false, AutoEllipsis = true };
            valLbl = new Label { Location = new Point(102, y), Size = new Size(424, 19), ForeColor = valColor, Font = new Font("Segoe UI", 8.5f), UseMnemonic = false, AutoEllipsis = true, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            parent.Controls.Add(keyLbl);
            parent.Controls.Add(valLbl);
            y += 24;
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

            _btnPresetRec.FillColor = recOn ? MacTheme.Blue : MacTheme.NeutralBtn;
            _btnPresetRec.BorderColor = recOn ? Color.FromArgb(95, 175, 255) : MacTheme.NeutralBorder;
            _btnPresetRec.ForeColor = recOn ? Color.White : MacTheme.TextPrimary;

            _btnPresetMax.FillColor = maxOn ? MacTheme.Indigo : MacTheme.NeutralBtn;
            _btnPresetMax.BorderColor = maxOn ? Color.FromArgb(160, 158, 255) : MacTheme.NeutralBorder;
            _btnPresetMax.ForeColor = maxOn ? Color.White : MacTheme.TextPrimary;

            _btnPresetRec.Invalidate();
            _btnPresetMax.Invalidate();
        }

        // ===== LANGUAGE ENGINE (VN / EN) =====
        private void ApplyLanguage()
        {
            Text = Tr("MacVMStudio by HauTranVN (v2.3.1) — Ảo hóa macOS Metal 3 trên Windows",
                      "MacVMStudio by HauTranVN (v2.3.1) — Accelerated macOS Metal 3 VM on Windows");
            _lblAppSub.Text = Tr("v2.3.1 · macOS Metal 3 trên Windows (WHPX + Reims Vulkan · Full Patch)",
                                 "v2.3.1 · macOS Metal 3 on Windows (WHPX + Reims Vulkan · Full Patch)");

            // Top Horizontal Setup Bar (#3)
            _lblSetupBarTitle.Text = Tr("CÀI ĐẶT NHANH:", "QUICK SETUP:");
            _segView.Items = new[] { Tr("Bảng điều khiển (Đơn giản)", "Dashboard (Simple)"), Tr("Tinh chỉnh Nâng cao", "Advanced Tuning") };

            // Overview Info Card
            _lblInfoHeader.Text = Tr("🖥  Cấu hình phần cứng máy thật & Máy ảo", "🖥  Host Hardware & VM Profile");
            _btnFullSpecs.Text = Tr("Chi tiết ⌄", "Specs ⌄");
            _lblHostKey.Text = Tr("Máy chủ", "Host PC");
            _lblCpuKey.Text = "CPU";
            _lblRamKey.Text = "RAM";
            _lblGpuKey.Text = "GPU";
            _lblDispKey.Text = Tr("Màn hình", "Display");

            // Quick Config Card
            _lblQuickHeader.Text = Tr("⚙  Chế độ hiệu năng & Màn hình", "⚙  Performance & Display");
            _btnPresetRec.Text = Tr("⚡ Tối ưu", "⚡ Optimal");
            _btnPresetMax.Text = Tr("🚀 Max Cấu Hình", "🚀 Max Specs");
            _lblCpuRow.Text = Tr("Số luồng CPU (vCPU)", "VM CPU Threads");
            _lblRamRow.Text = Tr("Dung lượng RAM", "VM Memory (RAM)");
            _lblOptRow.Text = Tr("Hiển thị & Tên CPU", "Display & CPU Name");
            _lblFullScreen.Text = Tr("Full màn hình (1:1)", "Full Screen (1:1)");
            _btnSyncCpuName.Text = Tr("↻ Nạp tên CPU thật", "↻ Sync CPU Name");

            // Primary Buttons
            _btnStart.Text = Tr("▶  Khởi động macOS", "▶  Start macOS");
            _btnPause.Text = _vmPaused ? Tr("▶  Tiếp tục (1s)", "▶  Resume (1s)") : Tr("■  Tạm dừng (1s)", "■  Freeze (1s)");
            _btnStop.Text = Tr("⏻  Dừng VM", "⏻  Stop VM");
            _btnShareDir.Text = Tr("📁  Thư mục chung (Share)", "📁  Shared Folder");
            _btnToolsStatus.Text = Tr("🔧  Trạng thái Tools", "🔧  Tools Status");
            _btnSaveProfile.Text = Tr("💾  Lưu cấu hình", "💾  Save Profile");

            // Advanced Page
            _lblTuningHeader.Text = Tr("Tùy chỉnh chuyên sâu (Đã tự chọn mức tối ưu nhất)", "Advanced Tuning (Auto-configured for best performance)");
            _btnEject.Text = Tr("Tháo đĩa cài (Eject)", "Eject Installer");
            _btnRepairToml.Text = Tr("🛠 Sửa vm.toml", "🛠 Repair vm.toml");
            _lblVmMgmt.Text = Tr("Quản lý máy ảo", "VM Management");
            _btnReinstall.Text = Tr("♻ Cài lại macOS", "♻ Reinstall macOS");
            _btnDeleteVm.Text = Tr("🗑 Xóa máy ảo", "🗑 Delete VM");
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
            if (_lblDisableSip != null)
                _lblDisableSip.Text = Tr("Tắt SIP trong OpenCore (nên để TẮT để giữ iCloud/iMessage ổn định)", "Disable SIP in OpenCore (keep OFF for cleaner iCloud/iMessage)");

            // Console & Footer
            _lblConsoleHeader.Text = Tr(">_  Nhật ký hoạt động (Live Console)", ">_  Activity Log (Live Console)");
            _btnCopyLog.Text = Tr("📋 Sao chép", "📋 Copy");
            _btnClearLog.Text = Tr("🗑 Xóa", "🗑 Clear");
            _lblDropBadge.Text = Tr("Copy/Paste File 2 chiều (Ctrl+C ↔ Cmd+V)  |  WebDAV: http://10.0.2.2:18765 ↔ C:\\MacVM-Share",
                                    "2-Way File Copy/Paste (Ctrl+C ↔ Cmd+V)  |  WebDAV: http://10.0.2.2:18765 ↔ C:\\MacVM-Share");
            _lblFooterCredits.Text = Tr(
                "ⓘ  MacVMStudio by HauTranVN · Cảm ơn steelbrain (reims-vgpu, metal2vulkan), QEMU Project & Acidanthera (OpenCore)",
                "ⓘ  MacVMStudio by HauTranVN · Thanks to steelbrain (reims-vgpu, metal2vulkan), QEMU Project & Acidanthera (OpenCore)");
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
                string cacheDir = VmPaths.InstallerDirFor(VmPaths.VmDir(_cfg.VmName));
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
                string cacheDir = VmPaths.InstallerDirFor(VmPaths.VmDir(_cfg.VmName));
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
            // v2.3.1: green ONLY when the WHPX API says the hypervisor is running (what QEMU needs);
            // "installed" alone is amber with the reason. Click the pill for the full report.
            if (_whpx == null)
            {
                _pillWhpx.Text = Tr("WHPX: Đang kiểm tra...", "WHPX: Checking...");
                _pillWhpx.DotColor = MacTheme.Amber;
                _btnStep1Whpx.Text = Tr("1. Bật WHPX (Admin)", "1. Enable WHPX");
                _btnStep1Whpx.BorderColor = MacTheme.NeutralBorder;
            }
            else if (_whpx.Ready)
            {
                _pillWhpx.Text = Tr("WHPX: Đang chạy ✓", "WHPX: Running ✓");
                _pillWhpx.DotColor = MacTheme.Green;
                _btnStep1Whpx.Text = Tr("✓ 1. WHPX đang chạy", "✓ 1. WHPX Running");
                _btnStep1Whpx.BorderColor = MacTheme.Blue;
            }
            else if (_whpx.Level == WhpxLevel.InstalledNotRunning)
            {
                bool vtxOff = _whpx.VtxFirmware == 0;
                bool launchOff = _whpx.LaunchType != null && _whpx.LaunchType.Equals("Off", StringComparison.OrdinalIgnoreCase);
                _pillWhpx.Text = vtxOff ? Tr("WHPX: Chưa bật VT-x/BIOS", "WHPX: VT-x off in BIOS")
                               : launchOff ? Tr("WHPX: bcdedit đang Off", "WHPX: bcdedit Off")
                               : _whpx.RebootPending ? Tr("WHPX: Cần khởi động lại", "WHPX: Restart needed")
                               : Tr("WHPX: Chưa chạy ⚠", "WHPX: Not running ⚠");
                _pillWhpx.DotColor = MacTheme.Amber;
                _btnStep1Whpx.Text = Tr("⚠ 1. WHPX chưa chạy", "⚠ 1. WHPX Not Running");
                _btnStep1Whpx.BorderColor = MacTheme.Amber;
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
                _btnStep2Engine.BorderColor = MacTheme.NeutralBorder;
            }
            else
            {
                _pillEngine.Text = Tr("vGPU: Chưa cài", "vGPU: Missing");
                _pillEngine.DotColor = MacTheme.Amber;
                _btnStep2Engine.Text = Tr("2. Cài Reims Engine", "2. Install Engine");
                _btnStep2Engine.BorderColor = MacTheme.Amber;
            }

            string vmDisk = Path.Combine(VmPaths.VmDir(_cfg.VmName), "disk.qcow2");
            bool hasVm = File.Exists(vmDisk);
            _btnStep3Create.Text = hasVm
                ? Tr("✓ 3. Đã có VM (Tạo mới)", "✓ 3. VM Ready (New)")
                : Tr("3. Tạo VM & Tải macOS", "3. Create VM & macOS");
            _btnStep3Create.FillColor = hasVm ? MacTheme.NeutralBtn : MacTheme.Blue;
            _btnStep3Create.BorderColor = hasVm ? MacTheme.NeutralBorder : Color.Transparent;

            bool toolsOn = (DateTime.UtcNow - ClipBridge.LastClipboardPollUtc).TotalSeconds < 10
                        || (DateTime.Now - _agentSeen).TotalSeconds < 15;
            bool vmRunning = IsQemuRunning();
            if (toolsOn)
            {
                _pillTools.Text = Tr("Tools: Đã kết nối", "Tools: Connected");
                _pillTools.DotColor = MacTheme.Green;
                if (!_typingOffline)
                {
                    _btnStep4Tools.Text = Tr("✓ 4. Tools Đã nối", "✓ 4. Tools Active");
                    _btnStep4Tools.BorderColor = MacTheme.NeutralBorder;
                }
            }
            else if (vmRunning)
            {
                _pillTools.Text = _vmPaused ? Tr("VM: Tạm dừng", "VM: Paused") : Tr("VM: Đang chạy", "VM: Running");
                _pillTools.DotColor = _vmPaused ? MacTheme.Amber : MacTheme.Blue;
                if (!_typingOffline)
                {
                    if (OfflineTypeMode())
                    {
                        // v2.3.1: đang cài bản Full Offline → nút 4 thành nút tự gõ lệnh cài ngắn (~4s) vào Terminal của VM.
                        _btnStep4Tools.Text = Tr("⌨ 4. Gõ lệnh cài Offline", "⌨ 4. Type offline install");
                        _btnStep4Tools.BorderColor = MacTheme.Amber;
                    }
                    else
                    {
                        _btnStep4Tools.Text = Tr("4. Cài MacVM Tools", "4. Install Tools");
                        _btnStep4Tools.BorderColor = MacTheme.NeutralBorder;
                    }
                }
            }
            else
            {
                _vmPaused = false;
                _pillTools.Text = Tr("Tools: Đang chờ", "Tools: Standby");
                _pillTools.DotColor = MacTheme.TextMuted;
                if (!_typingOffline)
                {
                    _btnStep4Tools.Text = Tr("4. Cài MacVM Tools", "4. Install Tools");
                    _btnStep4Tools.BorderColor = MacTheme.NeutralBorder;
                }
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
            if (IsQemuRunning()) return;

            string vmDisk = Path.Combine(VmPaths.VmDir(_cfg.VmName), "disk.qcow2");
            bool hasVm = File.Exists(vmDisk);
            string vmToml = Path.Combine(VmPaths.VmDir(_cfg.VmName), "vm.toml");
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
            bool hasOfflineInst = hasInstaller && (IsOfflineInstallerAttached() || _cfg.InstallSource == "offline" || (_cfg.InstallSource == "local_installer" && _cfg.OfflineDisableNet));
            _lblProgStage.ForeColor = hasVm ? MacTheme.TextSecondary : MacTheme.TextMuted;
            _lblProgStage.Text = hasVm
                ? (hasInstaller
                    ? (hasOfflineInst
                        ? Tr("Sẵn sàng · Đã gắn bộ cài Offline — bấm ▶ Khởi động để cài",
                             "Ready · Offline installer attached — click ▶ Start to install")
                        : Tr("Sẵn sàng · Đã gắn đĩa cài — bấm ▶ Khởi động để cài",
                             "Ready · Installer attached — click ▶ Start to install"))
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
                    // VM just shut down: if the install is finished, take the installer out now.
                    TryAutoEjectInstaller(false);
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

                string vmDir = VmPaths.VmDir(_cfg.VmName);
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
                    _lastGrowthBytes = diskBytes;
                    _lastGrowthUtc = now;
                    _stallWarned = false;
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
                    // MacVM Tools only runs inside an installed macOS: once it talks to us the install is done.
                    // reims-ctl drops the installer at the next start, the running VM is not touched.
                    if ((DateTime.Now - _agentSeen).TotalSeconds < 15
                        || (DateTime.UtcNow - ClipBridge.LastClipboardPollUtc).TotalSeconds < 10)
                        TryAutoEjectInstaller(true);

                    // Active macOS Recovery / OS Installation live monitor
                    bool offlineInst = IsOfflineInstallerAttached() || _cfg.InstallSource == "offline" || (_cfg.InstallSource == "local_installer" && _cfg.OfflineDisableNet);
                    double typicalInstallBytes = offlineInst ? (40.0 * 1073741824.0) : (26.0 * 1073741824.0);
                    bool hasStartedWriting = diskBytes > (250L * 1048576L);
                    int estPct = hasStartedWriting ? Math.Max(2, Math.Min(96, (int)Math.Round((diskBytes / typicalInstallBytes) * 100.0))) : -1;

                    _progBar.BarColor = MacTheme.Teal;
                    if (estPct > 0)
                    {
                        _progBar.Indeterminate = false;
                        _progBar.PulseActive = true;
                        _progBar.Value = estPct;
                        _lblProgStage.ForeColor = MacTheme.Teal;
                        _lblProgStage.Text = offlineInst
                            ? Tr(string.Format("Đang cài macOS Offline (~{0}% ước lượng ổ đĩa · đang chạy)", estPct),
                                 string.Format("Installing macOS Offline (~{0}% disk est. · active)", estPct))
                            : Tr(string.Format("Đang cài macOS (~{0}% ước lượng ổ đĩa · đang chạy)", estPct),
                                 string.Format("Installing macOS (~{0}% disk est. · active)", estPct));
                    }
                    else
                    {
                        _progBar.Indeterminate = true;
                        _progBar.PulseActive = false;
                        _lblProgStage.ForeColor = MacTheme.Teal;
                        _lblProgStage.Text = offlineInst
                            ? Tr("Đang ở macOS Recovery (Offline) — Mở Terminal → bấm '⌨ 4. Gõ lệnh cài Offline'",
                                 "In macOS Recovery (Offline) — Open Terminal → click '⌨ 4. Type offline install'")
                            : Tr("Đang ở macOS Recovery / Đang tải bộ cài từ Apple...",
                                 "In macOS Recovery / Downloading installer from Apple...");
                    }

                    _lblProgMetrics.ForeColor = MacTheme.TextPrimary;
                    _lblProgMetrics.Text = string.Format(
                        Tr("Ổ VM: {0}{1} · CPU {2:0}% · I/O {3:0.0} MB/s · {4}",
                           "Disk: {0}{1} · CPU {2:0}% · I/O {3:0.0} MB/s · {4}"),
                        FormatBytes(diskBytes), growStr, cpuPct, ioMBs, elStr);

                    // v2.3.1: track the last time the disk really grew, to tell "working" from "stuck"
                    if (_lastGrowthBytes < 0 || _lastGrowthUtc == DateTime.MinValue || diskBytes < _lastGrowthBytes)
                    { _lastGrowthBytes = diskBytes; _lastGrowthUtc = now; }
                    else if (diskBytes - _lastGrowthBytes >= 8L * 1048576L)
                    { _lastGrowthBytes = diskBytes; _lastGrowthUtc = now; _stallWarned = false; }
                    double idleMin = (now - _lastGrowthUtc).TotalMinutes;

                    // Heartbeat in the console every 60 s or every +1 GB, saying honestly whether the disk is moving
                    long growthSinceHb = (_lastHeartbeatDiskBytes >= 0) ? (diskBytes - _lastHeartbeatDiskBytes) : 0;
                    if ((now - _lastHeartbeatUtc).TotalSeconds >= 60.0 || growthSinceHb >= 1073741824L)
                    {
                        _lastHeartbeatUtc = now;
                        _lastHeartbeatDiskBytes = diskBytes;
                        string estTagVi = estPct > 0 ? string.Format(" (~{0}% ước lượng)", estPct) : "";
                        string estTagEn = estPct > 0 ? string.Format(" (~{0}% est.)", estPct) : "";
                        bool moving = growthSinceHb > 1048576L;
                        string deltaTag = moving ? (" (+" + FormatBytes(growthSinceHb) + "/phút)") : "";
                        string busyVi = offlineInst ? "Đang xử lý (ổ đĩa chưa tăng thêm — đang giải nén hoặc chạy bộ cài Offline)" : "Đang xử lý (ổ đĩa chưa tăng thêm — đang tải hoặc giải nén)";
                        string busyEn = offlineInst ? "Working (disk not growing — unpacking or running Offline installer)" : "Working (disk not growing — downloading or unpacking)";
                        string stateVi = moving ? "Đang cài, ổ đĩa đang tăng"
                            : (cpuPct >= 3 ? busyVi
                                           : string.Format("Ổ đĩa đứng yên {0:0} phút — có thể macOS đang chờ bạn bấm trong cửa sổ máy ảo", idleMin));
                        string stateEn = moving ? "Installing, disk growing"
                            : (cpuPct >= 3 ? busyEn
                                           : string.Format("Disk idle for {0:0} min — macOS may be waiting for you in the VM window", idleMin));
                        AppendLog(
                            string.Format("[Tiến trình cài macOS · {0}] {1}{2} — Ổ VM: {3}{4} | CPU: {5:0}% | I/O: {6:0.0} MB/s\n",
                                elStr, stateVi, estTagVi, FormatBytes(diskBytes), deltaTag, cpuPct, ioMBs),
                            string.Format("[macOS Install Monitor · {0}] {1}{2} — VM Disk: {3}{4} | CPU: {5:0}% | I/O: {6:0.0} MB/s\n",
                                elStr, stateEn, estTagEn, FormatBytes(diskBytes), deltaTag.Replace("/phút", "/min"), cpuPct, ioMBs),
                            moving ? MacTheme.Teal : MacTheme.Amber);
                    }

                    // Stuck install: 15 min with no disk growth and almost no CPU
                    if (!_stallWarned && idleMin >= 15 && cpuPct < 3 && elapsed.TotalMinutes > 15)
                    {
                        _stallWarned = true;
                        AppendBigRedWarning(
                            "⚠ CÀI macOS CÓ VẺ ĐANG BỊ TREO: 15 phút ổ đĩa không tăng, CPU gần 0%.\n" +
                            "Gợi ý xử lý:\n" +
                            "1) Nhìn cửa sổ máy ảo: có thể macOS đang chờ bạn bấm (chọn ổ, đồng ý điều khoản, chọn ngôn ngữ, đăng nhập). Nếu có thì bấm tiếp là được.\n" +
                            "2) Nếu đứng ở logo Apple / thanh tiến trình hơn 30 phút: bấm '■ Dừng VM' → '▶ Khởi động' lại 1 lần (bộ cài macOS tự chạy tiếp).\n" +
                            "3) Vẫn treo: vào 'Tinh chỉnh Nâng cao' → '♻ Cài lại macOS' (xóa ổ cài dở, giữ cấu hình & danh tính máy).\n" +
                            "4) Dùng 'Online Recovery' mà mạng chậm/đứt: chọn 'Tải Full Offline' khi cài lại.",
                            "⚠ macOS INSTALL LOOKS STUCK: no disk growth for 15 min, CPU near 0%.\n" +
                            "What to do:\n" +
                            "1) Look at the VM window: macOS may be waiting for a click (disk, license, language, sign-in).\n" +
                            "2) Stuck on the Apple logo / progress bar for 30+ min: '■ Stop VM' then '▶ Start' once (the installer resumes).\n" +
                            "3) Still stuck: Advanced Tuning → '♻ Reinstall macOS' (wipes the half-done disk, keeps settings & Mac identity).\n" +
                            "4) Online Recovery on a slow network: pick 'Full Offline' when reinstalling.");
                    }
                    long nearDoneBytes = offlineInst ? (34L * 1073741824L) : (18L * 1073741824L);
                    if (!_nearDoneHinted && diskBytes > nearDoneBytes)
                    {
                        _nearDoneHinted = true;
                        string gbTag = offlineInst ? "34" : "18";
                        AppendLog("[Tiến trình cài macOS] Ổ VM đã hơn " + gbTag + " GB — gần xong. Khi đã vào được Desktop macOS, cứ dùng bình thường: app sẽ tự tháo đĩa cài (không cần bấm Eject).\n",
                                  "[macOS Install Monitor] VM disk passed " + gbTag + " GB — nearly done. Once you reach the macOS Desktop just use it: the app ejects the installer by itself.\n", MacTheme.Green);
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
            string selGpu = SelectedGpuName();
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
                SelectGpuByName(_host.SugGpu);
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
                SelectGpuByName(_host.SugGpu);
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
            string vmDir = VmPaths.VmDir(_cfg.VmName);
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

            bool vmRunning = IsQemuRunning();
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
            string prebuiltRoot = Path.Combine(VmPaths.DataDir, "prebuilt");
            string reimsKextDir = null;
            if (Directory.Exists(prebuiltRoot))
            {
                reimsKextDir = Directory.GetDirectories(prebuiltRoot, "kexts-*")
                    .OrderByDescending(d => Directory.GetLastWriteTimeUtc(d))
                    .FirstOrDefault();
            }
            if (string.IsNullOrEmpty(reimsKextDir)) return false;

            // Extract the existing SMBIOS identity from opencore.qcow2 so the Apple ID / machine identity stays identical.
            // v2.3.1: no hard-coded fallback any more — v2.3 gave every VM it could not read the SAME serial/MLB/UUID,
            // which gets Apple IDs locked and iMessage refused. If any field is missing, the patch is skipped.
            string model = ExtractPlistString(ascii, "SystemProductName");
            string serial = ExtractPlistString(ascii, "SystemSerialNumber");
            string mlb = ExtractPlistString(ascii, "MLB");
            string uuid = ExtractPlistString(ascii, "SystemUUID");
            string rom = null;
            try
            {
                string vmToml = Path.Combine(vmDir, "vm.toml");
                if (File.Exists(vmToml))
                {
                    var mm = Regex.Match(File.ReadAllText(vmToml), @"(?m)^\s*mac\s*=\s*[""']([0-9A-Fa-f]{2}(?::[0-9A-Fa-f]{2}){5})[""']");
                    if (mm.Success) rom = mm.Groups[1].Value;
                }
            }
            catch { }
            if (string.IsNullOrEmpty(model) || string.IsNullOrEmpty(serial) || string.IsNullOrEmpty(mlb) || string.IsNullOrEmpty(uuid) || string.IsNullOrEmpty(rom))
            {
                AppendLog("[OpenCore] Không đọc được đủ danh tính máy (serial/MLB/UUID/MAC) từ OpenCore hiện tại → BỎ QUA nạp tên CPU thật để không làm đổi danh tính (tránh khóa Apple ID / lỗi iMessage). Máy ảo vẫn chạy bình thường.\n",
                          "[OpenCore] Could not read the full Mac identity (serial/MLB/UUID/MAC) from the current OpenCore → SKIPPING the real CPU name patch so the identity never changes (avoids Apple ID locks / iMessage errors). The VM still runs normally.\n", MacTheme.Amber);
                return false;
            }

            // v2.3.1: honor the user's OpenCore boot-args input (falling back to defaults if empty)
            string baseBootArgs = string.IsNullOrWhiteSpace(_cfg.BootArgs) ? "keepsyms=1 tlbto_us=0 vti=9" : _cfg.BootArgs.Trim().Replace("\"", "");
            var bootTokens = new List<string>(baseBootArgs.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));
            foreach (var req in new[] { "-lilubetaall", "-revbeta", "revcpu=1" })
            {
                if (!bootTokens.Any(t => string.Equals(t, req, StringComparison.OrdinalIgnoreCase)))
                    bootTokens.Add(req);
            }
            string bootArgs = string.Join(" ", bootTokens.ToArray());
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
                // v2.3.1: read both pipes while waiting (a full pipe used to hang reims-util) and kill on timeout
                var outTask = p.StandardOutput.ReadToEndAsync();
                var errTask = p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(60000))
                {
                    try { p.Kill(); } catch { }
                    AppendLog("[reims-util opencore] Quá 60 giây không xong → bỏ qua bước nạp tên CPU thật.\n",
                              "[reims-util opencore] No result after 60 s → skipping the real CPU name step.\n", MacTheme.Amber);
                    return false;
                }
                p.WaitForExit();
                if (p.ExitCode != 0 || !File.Exists(newOc))
                {
                    string err = "";
                    try { err = (errTask.Result + "\n" + outTask.Result).Trim(); } catch { }
                    AppendLog("[reims-util opencore] Lỗi (mã " + p.ExitCode + "): " + err + "\n", "[reims-util opencore] Error (exit " + p.ExitCode + "): " + err + "\n", MacTheme.Red);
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
            string vmDir = VmPaths.VmDir(_cfg.VmName);
            string qmpPath = VmPaths.QmpSocketPath(vmDir, _cfg.VmName);
            if (!File.Exists(qmpPath) || !IsQemuRunning())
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
                // v2.3.1: only a {"return": ...} reply means it worked ({"error": ...} must not flip the paused state)
                var sb = new StringBuilder();
                DateTime until = DateTime.UtcNow.AddSeconds(3);
                while (DateTime.UtcNow < until)
                {
                    n = sock.Receive(buf);
                    if (n <= 0) break;
                    sb.Append(Encoding.ASCII.GetString(buf, 0, n));
                    string t = sb.ToString();
                    if (t.Contains("\"return\"")) return true;
                    if (t.Contains("\"error\"")) return false;
                }
                return false;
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
                    // v2.3.1: real WHPX state through the WHPX API (what QEMU uses), not just "feature installed"
                    var whpx = WhpxProbe.Check(false);
                    bool hasReims = File.Exists(_reimsCtl);
                    // v2.3.1: GPUs come from `reims-ctl gpus` (Vulkan, numbered) — WMI names may differ or repeat
                    var vk = new List<VkGpu>();
                    if (hasReims)
                    {
                        var gr = RunReims("gpus", 30000, false);
                        if (gr.Exit == 0) vk = VkGpuList.Parse(gr.Text);
                    }

                    BeginInvoke(new Action(() =>
                    {
                        _host = host;
                        _whpx = whpx;
                        _hasReims = hasReims;
                        _vkGpus = vk;

                        _updatingControls = true;
                        try
                        {
                            _stpCores.Maximum = Math.Max(2, host.CpuThreads);
                            _stpCores.Value = Math.Min(_stpCores.Maximum, Math.Max(2, _cfg.Cores));
                            _stpRam.Maximum = Math.Max(4, host.TotalRamGB);
                            _stpRam.Value = Math.Min(_stpRam.Maximum, Math.Max(4, _cfg.RamGB));
                            FillGpuCombo(host);
                        }
                        finally { _updatingControls = false; }

                        ApplyLanguage();
                        UpdatePresetButtonsVisual();

                        AppendLog("=== MACVMSTUDIO BY HAUTRANVN (v2.3.1) — FULL PATCH EDITION ===\n",
                                  "=== MACVMSTUDIO BY HAUTRANVN (v2.3.1) — FULL PATCH EDITION ===\n", MacTheme.Blue);
                        AppendLog(host.Report(false), host.Report(true), MacTheme.Green);
                        if (whpx.Ready)
                            AppendLog("[WHPX] ✓ Đang chạy — QEMU dùng được bộ tăng tốc phần cứng.\n",
                                      "[WHPX] ✓ Running — QEMU can use hardware acceleration.\n", MacTheme.Green);
                        else
                            AppendBigRedWarning(
                                "⚠ " + whpx.ShortVi + "\nNguyên nhân: " + whpx.ReasonVi + "\nCách sửa: " + whpx.FixVi + "\n(Bấm vào ô 'WHPX' trên cùng để xem chi tiết.)",
                                "⚠ " + whpx.ShortEn + "\nCause: " + whpx.ReasonEn + "\nFix: " + whpx.FixEn + "\n(Click the 'WHPX' pill at the top for details.)");
                        if (hasReims && vk.Count == 0)
                            AppendLog("[GPU] Không đọc được danh sách GPU Vulkan từ reims-ctl — máy ảo sẽ dùng chế độ 'Tự động'. Nên cập nhật driver card đồ họa.\n",
                                      "[GPU] Could not read the Vulkan GPU list from reims-ctl — the VM will use 'Auto'. Consider updating the GPU driver.\n", MacTheme.Amber);
                        else if (vk.Any(g => g.Duplicate))
                            AppendLog("[GPU] Máy có GPU trùng tên (laptop). Bản 2.3.1 chọn GPU theo SỐ nên không còn lỗi 'matches several GPUs'.\n",
                                      "[GPU] Duplicate GPU names found (laptop). v2.3.1 selects the GPU by NUMBER, so 'matches several GPUs' no longer happens.\n", MacTheme.Teal);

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
            SyncGpuToConfig();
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
            if (_tglDisableSip != null) _cfg.DisableSip = _tglDisableSip.Checked;
        }

        private void SaveConfig()
        {
            // v2.3.1: may be called from background tasks; controls must only be read on the UI thread
            if (InvokeRequired)
            {
                try { Invoke(new Action(SaveConfig)); } catch { }
                return;
            }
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
                "GpuKey=" + _cfg.GpuKey,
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
            try { File.WriteAllLines(_cfgPath, lines, Encoding.UTF8); } catch { }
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
                    case "GpuKey": _cfg.GpuKey = v; break;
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

        // ===================================================================================
        // v2.3.1 — process helpers, step runner with Vietnamese error advice, VM op lock
        // ===================================================================================
        private static bool IsQemuRunning()
        {
            Process[] ps = null;
            try { ps = Process.GetProcessesByName("qemu-system-x86_64"); return ps.Length > 0; }
            catch { return false; }
            finally { if (ps != null) foreach (var p in ps) { try { p.Dispose(); } catch { } } }
        }

        private void ApplyEngineEnv(ProcessStartInfo psi)
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string cargoBin = Path.Combine(home, @".cargo\bin");
            psi.EnvironmentVariables["PATH"] = cargoBin + ";" + @"C:\msys64\clang64\bin" + ";" + Environment.GetEnvironmentVariable("PATH");
            psi.EnvironmentVariables["HOME"] = home;
            psi.EnvironmentVariables["MACVM_LANG"] = IsEn ? "en" : "vi";
        }

        private class ReimsResult
        {
            public int Exit = -1;
            public bool TimedOut;
            public readonly List<string> Lines = new List<string>();
            public string Text { get { lock (Lines) return string.Join("\n", Lines.ToArray()); } }
            public List<string> Snapshot() { lock (Lines) return new List<string>(Lines); }
        }

        // locked = true for commands that rewrite vm.toml (one at a time through _reimsCfgLock)
        private ReimsResult RunReims(string args, int timeoutMs, bool locked)
        {
            if (locked) { lock (_reimsCfgLock) return RunReimsCore(args, timeoutMs); }
            return RunReimsCore(args, timeoutMs);
        }

        private ReimsResult RunReimsCore(string args, int timeoutMs)
        {
            var r = new ReimsResult();
            if (!File.Exists(_reimsCtl))
            {
                r.Exit = -3;
                r.Lines.Add("reims-util is not installed: reims-ctl.exe not found at " + _reimsCtl);
                return r;
            }
            var psi = new ProcessStartInfo
            {
                FileName = _reimsCtl,
                Arguments = args,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            ApplyEngineEnv(psi);
            try
            {
                using (var p = new Process { StartInfo = psi })
                {
                    DataReceivedEventHandler h = (s, e) => { if (e.Data != null) lock (r.Lines) r.Lines.Add(e.Data); };
                    p.OutputDataReceived += h;
                    p.ErrorDataReceived += h;
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        r.TimedOut = true;
                        try { p.Kill(); } catch { }
                        r.Exit = -2;
                        return r;
                    }
                    p.WaitForExit(); // flush the async readers
                    r.Exit = p.ExitCode;
                }
            }
            catch (Exception ex)
            {
                lock (r.Lines) r.Lines.Add(ex.Message);
                r.Exit = -3;
            }
            return r;
        }

        // Kept for the auto-eject code: one command at a time, errors logged with advice, returns the exit code.
        private int RunReimsSync(string args)
        {
            var r = RunReims(args, 60000, true);
            if (r.Exit != 0) ReportReimsFailure("reims-ctl " + args, "reims-ctl " + args, args, r);
            return r.Exit;
        }

        private void ReportReimsFailure(string stepVi, string stepEn, string args, ReimsResult r)
        {
            var snap = r.Snapshot();
            string body = string.Join("\n", snap.Select(l => "    " + l).ToArray());
            AppendLog(string.Format("[✗ LỖI] {0} — lệnh: reims-ctl {1} ({2})\n{3}\n", stepVi, args,
                          r.TimedOut ? "quá thời gian chờ, lệnh không phản hồi" : "mã thoát " + r.Exit, body),
                      string.Format("[✗ ERROR] {0} — command: reims-ctl {1} ({2})\n{3}\n", stepEn, args,
                          r.TimedOut ? "timed out, no response" : "exit " + r.Exit, body), MacTheme.Red);
            ShowAdvice(ErrorAdvisor.MatchAll(snap), snap);
        }

        // Prints "LỖI: ... / CÁCH SỬA: ..." for each recognised error, or how to report an unknown one.
        private void ShowAdvice(List<ErrorAdvice> adv, List<string> lines)
        {
            if (adv != null && adv.Count > 0)
            {
                foreach (var a in adv)
                    AppendLog("  ➜ LỖI: " + a.TitleVi + "\n  ➜ CÁCH SỬA: " + a.FixVi + "\n",
                              "  ➜ ERROR: " + a.TitleEn + "\n  ➜ FIX: " + a.FixEn + "\n", Color.FromArgb(255, 140, 110));
                return;
            }
            string last = "";
            if (lines != null)
                for (int i = lines.Count - 1; i >= 0; i--)
                    if (!string.IsNullOrWhiteSpace(lines[i])) { last = lines[i].Trim(); break; }
            if (last.Length > 160) last = last.Substring(0, 160) + "...";
            AppendLog("  ➜ Chưa nhận ra loại lỗi này" + (last.Length > 0 ? " (dòng cuối: \"" + last + "\")" : "") + ".\n" +
                      "  ➜ Bấm 'Sao chép' phía trên khung nhật ký và gửi cho HauTranVN để được hỗ trợ.\n",
                      "  ➜ This error is not recognised yet" + (last.Length > 0 ? " (last line: \"" + last + "\")" : "") + ".\n" +
                      "  ➜ Click 'Copy' above the console and send it to HauTranVN for help.\n", MacTheme.Amber);
        }

        private bool RunStep(string stepVi, string stepEn, string args, int timeoutMs = 60000)
        {
            AppendLog("  • " + stepVi + "...\n", "  • " + stepEn + "...\n", MacTheme.TextSecondary);
            var r = RunReims(args, timeoutMs, true);
            if (r.Exit == 0) return true;
            ReportReimsFailure(stepVi, stepEn, args, r);
            return false;
        }

        private bool TryBeginVmOp(string vi, string en)
        {
            if (Interlocked.CompareExchange(ref _vmOp, 1, 0) != 0)
            {
                AppendLog(string.Format("[Đang bận] Đang chạy: {0}. Đợi xong rồi bấm lại (2 lệnh không được sửa máy ảo cùng lúc).\n", _vmOpVi),
                          string.Format("[Busy] Running: {0}. Wait for it to finish (two commands must not change the VM at once).\n", _vmOpEn), MacTheme.Amber);
                return false;
            }
            _vmOpVi = vi;
            _vmOpEn = en;
            return true;
        }

        private void EndVmOp()
        {
            _vmOpVi = "";
            _vmOpEn = "";
            Interlocked.Exchange(ref _vmOp, 0);
            try { if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(() => { RefreshStatusPills(); RefreshProgressStripIdle(); })); } catch { }
        }

        // State and PID of a VM from `reims-ctl list --json` (exact, not "any process named qemu")
        private bool GetVmRuntime(string name, out string state, out int pid)
        {
            state = ""; pid = -1;
            var r = RunReims("list --json", 20000, false);
            if (r.Exit != 0) return false;
            foreach (Match m in Regex.Matches(r.Text, @"\{[^{}]*\}"))
            {
                string b = m.Value;
                var nm = Regex.Match(b, "\"name\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
                if (!nm.Success || !string.Equals(Regex.Unescape(nm.Groups[1].Value), name, StringComparison.OrdinalIgnoreCase)) continue;
                var st = Regex.Match(b, "\"state\"\\s*:\\s*\"([^\"]*)\"");
                if (st.Success) state = st.Groups[1].Value;
                var pm = Regex.Match(b, "\"pid\"\\s*:\\s*(\\d+)");
                if (pm.Success) pid = int.Parse(pm.Groups[1].Value);
                return true;
            }
            state = "missing";
            return true;
        }

        private static bool IsRunningState(string state)
        {
            return !string.IsNullOrEmpty(state) && state.StartsWith("run", StringComparison.OrdinalIgnoreCase);
        }

        private void RunStreamingCommand(string fileName, string arguments, string titleVi, string titleEn, Action<int, List<string>> onDone = null)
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
                var captured = new List<string>();
                Action<string> keep = line =>
                {
                    lock (captured)
                    {
                        if (captured.Count >= 600) captured.RemoveAt(0);
                        captured.Add(line);
                    }
                };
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
                    ApplyEngineEnv(psi);

                    using (var p = new Process { StartInfo = psi })
                    {
                        p.OutputDataReceived += (s, e) =>
                        {
                            if (e.Data != null)
                            {
                                keep(e.Data);
                                AppendExternalLine(e.Data);
                                if (trackBar) UpdateProgressFromOutputLine(e.Data);
                            }
                        };
                        p.ErrorDataReceived += (s, e) =>
                        {
                            if (e.Data != null)
                            {
                                keep(e.Data);
                                AppendExternalLine(e.Data, MacTheme.Amber);
                                if (trackBar) UpdateProgressFromOutputLine(e.Data);
                            }
                        };
                        p.Start();
                        p.BeginOutputReadLine();
                        p.BeginErrorReadLine();
                        p.WaitForExit();
                        exitCode = p.ExitCode;
                        if (exitCode == 0)
                            AppendLog(">>> [" + titleVi + "] Hoàn tất (mã thoát 0)\n", ">>> [" + titleEn + "] Finished (exit code 0)\n", MacTheme.Green);
                        else
                            AppendLog(">>> [" + titleVi + "] ✗ THẤT BẠI (mã thoát " + exitCode + ") — xem dòng 'LỖI / CÁCH SỬA' bên dưới\n",
                                      ">>> [" + titleEn + "] ✗ FAILED (exit code " + exitCode + ") — see 'ERROR / FIX' below\n", MacTheme.Red);
                        _hasReims = File.Exists(_reimsCtl);
                    }
                }
                catch (Exception ex)
                {
                    keep(ex.Message);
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
                    List<string> snap;
                    lock (captured) snap = new List<string>(captured);
                    if (onDone != null)
                    {
                        try { onDone(exitCode, snap); }
                        catch (Exception ex) { AppendLog("[Lỗi] " + ex.Message + "\n", "[Error] " + ex.Message + "\n", MacTheme.Red); }
                    }
                    else if (exitCode != 0)
                        ShowAdvice(ErrorAdvisor.MatchAll(snap), snap);
                    try
                    {
                        if (IsHandleCreated && !IsDisposed)
                            BeginInvoke(new Action(() => { RefreshStatusPills(); RefreshProgressStripIdle(); }));
                    }
                    catch { }
                }
            });
        }

        // ===== WHPX (v2.3.1: the badge is green only when the hypervisor REALLY runs) =====
        private void ShowWhpxReport(bool readBcd)
        {
            Task.Run(() =>
            {
                var w = WhpxProbe.Check(readBcd);
                _whpx = w;
                try { BeginInvoke(new Action(RefreshStatusPills)); } catch { }
                AppendLog("\n" + w.Report(false), "\n" + w.Report(true), w.Ready ? MacTheme.Green : MacTheme.Amber);
                if (w.LaunchType == null)
                    AppendLog("  (Dòng bcdedit chỉ đọc được khi mở MacVMStudio bằng 'Run as administrator'.)\n",
                              "  (bcdedit can only be read when MacVMStudio runs as administrator.)\n", MacTheme.TextMuted);
            });
        }

        private void EnableWhpx()
        {
            if (_whpx != null && _whpx.Ready)
            {
                AppendLog("[WHPX] ✓ Đã bật và đang chạy, không cần làm gì thêm.\n", "[WHPX] ✓ Enabled and running, nothing to do.\n", MacTheme.Green);
                return;
            }
            if (_whpx != null && _whpx.Level == WhpxLevel.InstalledNotRunning && _whpx.VtxFirmware == 0 && !_whpx.RebootPending)
            {
                AppendBigRedWarning("⚠ Máy CHƯA BẬT ẢO HÓA trong BIOS/UEFI — bật WHPX hay khởi động lại cũng không chạy được.\nCách sửa: " + _whpx.FixVi,
                                    "⚠ Virtualization is DISABLED in BIOS/UEFI — enabling WHPX or restarting will not help.\nFix: " + _whpx.FixEn);
                return;
            }
            AppendLog("\n>>> Đang xin quyền Administrator để bật Windows Hypervisor Platform (WHPX) và đặt hypervisorlaunchtype = auto...\n",
                      "\n>>> Requesting Administrator rights to enable Windows Hypervisor Platform (WHPX) and set hypervisorlaunchtype = auto...\n", MacTheme.Blue);
            Task.Run(() =>
            {
                try
                {
                    string script = "$ErrorActionPreference='Stop'; try { $r = Enable-WindowsOptionalFeature -Online -FeatureName HypervisorPlatform -All -NoRestart; " +
                                    "bcdedit /set hypervisorlaunchtype auto | Out-Null; if ($r.RestartNeeded) { exit 3010 } else { exit 0 } } catch { exit 1 }";
                    string enc = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
                    var psi = new ProcessStartInfo
                    {
                        FileName = "powershell.exe",
                        Arguments = "-NoProfile -ExecutionPolicy Bypass -EncodedCommand " + enc,
                        Verb = "RunAs",
                        UseShellExecute = true,
                        WindowStyle = ProcessWindowStyle.Hidden
                    };
                    using (var p = Process.Start(psi))
                    {
                        if (p == null) return;
                        p.WaitForExit();
                        int code = p.ExitCode;
                        var w = WhpxProbe.Check(false);
                        _whpx = w;
                        try { BeginInvoke(new Action(RefreshStatusPills)); } catch { }
                        if (code == 1)
                        {
                            AppendBigRedWarning("✗ Windows không bật được WHPX. Thử bật tay: Control Panel → Programs → 'Turn Windows features on or off' → tích 'Windows Hypervisor Platform' → OK → khởi động lại. Cần Windows 10 bản 1803 trở lên hoặc Windows 11.",
                                                "✗ Windows could not enable WHPX. Enable it by hand: Control Panel → Programs → 'Turn Windows features on or off' → tick 'Windows Hypervisor Platform' → OK → restart. Needs Windows 10 1803+ or Windows 11.");
                            return;
                        }
                        if (w.Ready)
                        {
                            AppendLog("[✓] WHPX đã chạy ngay, không cần khởi động lại.\n", "[✓] WHPX runs right away, no restart needed.\n", MacTheme.Green);
                            return;
                        }
                        AppendLog("[OK] Đã bật WHPX. Đèn WHPX chỉ chuyển XANH sau khi KHỞI ĐỘNG LẠI máy (lúc đó hypervisor mới chạy thật; chưa khởi động lại thì QEMU sẽ crash).\n",
                                  "[OK] WHPX enabled. The WHPX badge turns GREEN only after a RESTART (that is when the hypervisor really runs; without it QEMU crashes).\n", MacTheme.Amber);
                        BeginInvoke(new Action(() =>
                        {
                            var ans = MessageBox.Show(this,
                                Tr("Đã bật WHPX. Cần KHỞI ĐỘNG LẠI Windows để hypervisor chạy (chưa khởi động lại thì macOS sẽ không chạy được).\n\nKhởi động lại ngay bây giờ? (Hãy lưu công việc đang làm trước.)",
                                   "WHPX is enabled. Windows must RESTART for the hypervisor to run (macOS cannot start before that).\n\nRestart now? (Save your work first.)"),
                                "MacVMStudio", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                            if (ans == DialogResult.Yes)
                            {
                                try { Process.Start(new ProcessStartInfo("shutdown.exe", "/r /t 5") { UseShellExecute = false, CreateNoWindow = true }); } catch { }
                            }
                        }));
                    }
                }
                catch (System.ComponentModel.Win32Exception wex)
                {
                    if (wex.NativeErrorCode == 1223)
                        AppendLog("[WHPX] Bạn đã bấm 'No' ở cửa sổ quyền Admin (UAC), nên chưa bật được.\n", "[WHPX] The Admin (UAC) prompt was declined, nothing was changed.\n", MacTheme.Amber);
                    else
                        AppendLog("[Lỗi UAC] " + wex.Message + "\n", "[UAC Error] " + wex.Message + "\n", MacTheme.Red);
                }
                catch (Exception ex) { AppendLog("[Lỗi UAC] " + ex.Message + "\n", "[UAC Error] " + ex.Message + "\n", MacTheme.Red); }
            });
        }

        // ===== Doctor (v2.3.1: in-app checks + reims-ctl doctor, with Vietnamese advice) =====
        private void RunDoctorCheck()
        {
            SaveConfig();
            string name = _cfg.VmName;
            Task.Run(() =>
            {
                try
                {
                    AppendLog("\n>>> [🩺 Kiểm tra Doctor] WHPX · Engine · GPU · Máy ảo\n", "\n>>> [🩺 Doctor] WHPX · Engine · GPU · VM\n", MacTheme.Blue);
                    var w = WhpxProbe.Check(true);
                    _whpx = w;
                    try { BeginInvoke(new Action(RefreshStatusPills)); } catch { }
                    AppendLog(w.Report(false), w.Report(true), w.Ready ? MacTheme.Green : MacTheme.Red);
                    if (w.LaunchType == null)
                        AppendLog("  (Dòng bcdedit chỉ đọc được khi mở MacVMStudio bằng 'Run as administrator'.)\n",
                                  "  (bcdedit can only be read when MacVMStudio runs as administrator.)\n", MacTheme.TextMuted);

                    if (!File.Exists(_reimsCtl))
                    {
                        AppendBigRedWarning("✗ Chưa cài Engine (reims-ctl). Cách sửa: bấm '2. Cài Reims Engine' hoặc chạy lại bộ cài.",
                                            "✗ The engine (reims-ctl) is not installed. Fix: click '2. Install Engine' or re-run the installer.");
                        return;
                    }
                    var d = RunReims("doctor", 120000, false);
                    AppendLog("=== reims-ctl doctor ===\n" + d.Text + "\n", "=== reims-ctl doctor ===\n" + d.Text + "\n", MacTheme.TextSecondary);
                    var bad = d.Snapshot().Where(l => Regex.IsMatch(l, @"^\s*(fail|warn|error|no)\b", RegexOptions.IgnoreCase)).ToList();
                    if (bad.Count > 0)
                    {
                        AppendLog("  Dòng báo lỗi/cảnh báo của Engine:\n", "  Engine errors/warnings:\n", MacTheme.Amber);
                        ShowAdvice(ErrorAdvisor.MatchAll(bad), bad);
                    }

                    var g = RunReims("gpus", 30000, false);
                    var list = g.Exit == 0 ? VkGpuList.Parse(g.Text) : new List<VkGpu>();
                    var sb = new StringBuilder();
                    foreach (var x in list)
                        sb.AppendFormat("  số {0}: {1} [{2}]{3}\n", x.Number, x.Name, x.PciId, x.Duplicate ? "  ← trùng tên, app chọn theo số" : "");
                    AppendLog("=== DANH SÁCH GPU VULKAN (app chọn theo SỐ) ===\n" + (list.Count > 0 ? sb.ToString() : "  (không đọc được — cập nhật driver card đồ họa)\n"),
                              "=== VULKAN GPU LIST (the app selects by NUMBER) ===\n" + (list.Count > 0 ? sb.ToString().Replace("số ", "#").Replace("← trùng tên, app chọn theo số", "← duplicate name, selected by number") : "  (could not read — update the GPU driver)\n"),
                              list.Count > 0 ? MacTheme.Teal : MacTheme.Amber);
                    if (list.Count > 0)
                    {
                        _vkGpus = list;
                        try { BeginInvoke(new Action(() => { _updatingControls = true; try { FillGpuCombo(_host); } finally { _updatingControls = false; } })); } catch { }
                    }

                    string dir = VmPaths.VmDir(name), toml = Path.Combine(dir, "vm.toml");
                    if (!File.Exists(toml))
                        AppendLog("=== MÁY ẢO ===\n  Chưa có máy ảo '" + name + "'. Bấm '3. Tạo VM & Tải macOS'.\n",
                                  "=== VM ===\n  No VM named '" + name + "' yet. Click '3. Create VM & macOS'.\n", MacTheme.Amber);
                    else
                    {
                        int cut = VmTomlRepair.FindCut(File.ReadAllLines(toml));
                        long free = VmPaths.FreeBytes(dir);
                        long disk = 0;
                        try { string dq = Path.Combine(dir, "disk.qcow2"); if (File.Exists(dq)) disk = new FileInfo(dq).Length; } catch { }
                        AppendLog(string.Format("=== MÁY ẢO '{0}' ===\n  Thư mục: {1}\n  vm.toml: {2}\n  Ổ macOS: {3} · Ổ {4} còn trống {5}\n  Đĩa cài: {6}\n",
                                      name, dir, cut < 0 ? "lành ✓" : "HỎNG từ dòng " + (cut + 1) + " → bấm '🛠 Sửa vm.toml' (hoặc cứ bấm Khởi động, app tự sửa)",
                                      FormatBytes(disk), Path.GetPathRoot(dir), free >= 0 ? FormatBytes(free) : "?", IsInstallerAttached() ? "đang gắn (đang cài macOS)" : "đã tháo"),
                                  string.Format("=== VM '{0}' ===\n  Folder: {1}\n  vm.toml: {2}\n  macOS disk: {3} · drive {4} free {5}\n  Installer: {6}\n",
                                      name, dir, cut < 0 ? "healthy ✓" : "CORRUPTED from line " + (cut + 1) + " → click '🛠 Repair vm.toml' (or just Start, the app repairs it)",
                                      FormatBytes(disk), Path.GetPathRoot(dir), free >= 0 ? FormatBytes(free) : "?", IsInstallerAttached() ? "attached (installing)" : "ejected"),
                                  cut < 0 ? MacTheme.Green : MacTheme.Red);
                        WarnSharedSerial(dir);
                    }
                    AppendLog(w.Ready && bad.Count == 0 ? "=> Mọi thứ sẵn sàng. Bấm ▶ Khởi động macOS.\n" : "=> Còn mục cần sửa ở trên (xem các dòng LỖI / CÁCH SỬA).\n",
                              w.Ready && bad.Count == 0 ? "=> All good. Click ▶ Start macOS.\n" : "=> Some items above need fixing (see ERROR / FIX lines).\n",
                              w.Ready && bad.Count == 0 ? MacTheme.Green : MacTheme.Amber);
                }
                catch (Exception ex) { AppendLog("[Doctor] " + ex.Message + "\n", MacTheme.Red); }
            });
        }

        // The identity v2.3 fell back to, field by field, when it could not read OpenCore: every such VM
        // shared it (it is also the author's own VM). v2.3.1 replaces it automatically before each start.
        private const string SharedFallbackSerial = "C02D83ZDPN5T";
        private const string SharedFallbackMlb = "C02034609CDPHC1FB";
        private const string SharedFallbackUuid = "205264C3-2728-4273-B107-928E084A658F";
        private const string SharedFallbackMac = "52:54:00:2c:23:46";

        private static string ReadVmMac(string vmDir)
        {
            try
            {
                string t = Path.Combine(vmDir, "vm.toml");
                if (!File.Exists(t)) return null;
                var m = Regex.Match(File.ReadAllText(t), @"(?m)^\s*mac\s*=\s*[""']([0-9A-Fa-f]{2}(?::[0-9A-Fa-f]{2}){5})[""']");
                return m.Success ? m.Groups[1].Value : null;
            }
            catch { return null; }
        }

        // Which parts of this VM's identity are the shared v2.3 values (empty = none).
        private static List<string> SharedIdentityParts(string vmDir)
        {
            var parts = new List<string>();
            try
            {
                string oc = Path.Combine(vmDir, "opencore.qcow2");
                if (File.Exists(oc))
                {
                    string a = Encoding.ASCII.GetString(File.ReadAllBytes(oc));
                    if (ExtractPlistString(a, "SystemSerialNumber") == SharedFallbackSerial) parts.Add("serial");
                    if (ExtractPlistString(a, "MLB") == SharedFallbackMlb) parts.Add("MLB");
                    if (string.Equals(ExtractPlistString(a, "SystemUUID"), SharedFallbackUuid, StringComparison.OrdinalIgnoreCase)) parts.Add("UUID");
                }
                if (string.Equals(ReadVmMac(vmDir), SharedFallbackMac, StringComparison.OrdinalIgnoreCase)) parts.Add("MAC");
            }
            catch { }
            return parts;
        }

        // Doctor: report only (the fix runs automatically at the next Start, with the VM stopped).
        private void WarnSharedSerial(string vmDir)
        {
            var parts = SharedIdentityParts(vmDir);
            if (parts.Count == 0)
            {
                AppendLog("  Danh tính Mac: riêng của máy này ✓\n", "  Mac identity: unique to this PC ✓\n", MacTheme.Green);
                return;
            }
            AppendLog("  Danh tính Mac: đang dùng " + string.Join("/", parts) + " DÙNG CHUNG của bản 2.3 → lần bấm ▶ Khởi động tới app TỰ tạo danh tính mới.\n",
                      "  Mac identity: uses v2.3's SHARED " + string.Join("/", parts) + " → the next ▶ Start creates a new one automatically.\n", MacTheme.Amber);
        }

        // v2.3.1: runs before every start while the VM is stopped. If this VM carries any part of the shared
        // v2.3 identity, it gets a new serial/MLB/UUID (made by reims-util for the same model) and, if needed,
        // a new MAC. Kexts and boot-args of the current OpenCore are kept; the macOS disk is not touched.
        private bool EnsureUniqueMacIdentity()
        {
            string vmDir = VmPaths.VmDir(_cfg.VmName);
            var parts = SharedIdentityParts(vmDir);
            if (parts.Count == 0) return true;
            if (IsQemuRunning()) return false;

            string list = string.Join("/", parts);
            AppendLog("[Danh tính Mac] Máy ảo đang dùng " + list + " DÙNG CHUNG của bản 2.3 (nhiều máy trùng nhau → Apple dễ khóa Apple ID / chặn iMessage). Đang tự tạo danh tính mới cho máy này...\n",
                      "[Mac identity] This VM uses v2.3's SHARED " + list + " (many PCs share it → Apple ID locks / iMessage refused). Creating a new identity for this PC...\n", MacTheme.Amber);

            // 1) network MAC (OpenCore also uses it as the ROM)
            string mac = ReadVmMac(vmDir);
            if (parts.Contains("MAC") || string.IsNullOrEmpty(mac))
            {
                var rnd = new byte[3];
                using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create()) rng.GetBytes(rnd);
                string newMac = string.Format("52:54:00:{0:x2}:{1:x2}:{2:x2}", rnd[0], rnd[1], rnd[2]);
                if (RunStep("Đổi địa chỉ MAC mạng", "New network MAC", "set " + _cfg.VmName + " --mac " + newMac)) mac = newMac;
                else mac = null;
            }

            // 2) serial/MLB/UUID (+ROM): a new OpenCore with the same model, kexts and boot-args
            string oc = Path.Combine(vmDir, "opencore.qcow2");
            if (File.Exists(oc))
            {
                if (!File.Exists(_reimsUtil))
                {
                    AppendLog("  ✗ Thiếu reims-util.exe → chưa đổi được serial. Cách sửa: chạy lại bộ cài MacVM Studio.\n",
                              "  ✗ reims-util.exe is missing → serial not changed. Fix: re-run the MacVM Studio installer.\n", MacTheme.Red);
                    return false;
                }
                string a = Encoding.ASCII.GetString(File.ReadAllBytes(oc));
                string model = ExtractPlistString(a, "SystemProductName");
                if (string.IsNullOrEmpty(model)) model = "iMac20,1";
                string bootArgs = ExtractPlistString(a, "boot-args");
                if (string.IsNullOrWhiteSpace(bootArgs)) bootArgs = _cfg.BootArgs;
                string tmp = Path.Combine(vmDir, "opencore.newid.qcow2");
                string ovmfTmpDir = Path.Combine(vmDir, ".ovmf-newid");
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                try { if (Directory.Exists(ovmfTmpDir)) Directory.Delete(ovmfTmpDir, true); Directory.CreateDirectory(ovmfTmpDir); } catch { }
                var args = new StringBuilder();
                // no --serial/--mlb/--uuid: reims-util makes a new, valid set for the model
                // v2.3.1: also regenerate OVMF_VARS.fd (clean NVRAM so old shared MLB/ROM/system-id are wiped)
                args.AppendFormat("opencore -o \"{0}\" --model \"{1}\" --ovmf-dir \"{2}\"", tmp, model, ovmfTmpDir);
                if (!string.IsNullOrEmpty(mac)) args.AppendFormat(" --rom \"{0}\"", mac);
                if (!string.IsNullOrEmpty(bootArgs)) args.AppendFormat(" --boot-args \"{0}\"", bootArgs.Replace("\"", ""));
                if (_cfg.DisableSip) args.Append(" --disable-sip");

                // the same kexts, in the same order, as the current OpenCore
                string prebuiltRoot = Path.Combine(VmPaths.DataDir, "prebuilt");
                string reimsKextDir = Directory.Exists(prebuiltRoot)
                    ? Directory.GetDirectories(prebuiltRoot, "kexts-*").OrderByDescending(d => Directory.GetLastWriteTimeUtc(d)).FirstOrDefault()
                    : null;
                foreach (var k in new[] { "Graft.kext", "ReimsGraphics.kext", "RgfxGate.kext" })
                {
                    if (a.IndexOf(k, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    string kp = reimsKextDir != null ? Path.Combine(reimsKextDir, k) : null;
                    if (kp == null || !Directory.Exists(kp))
                    {
                        AppendLog("  ✗ Không tìm thấy " + k + " của Engine → chưa đổi serial (để không mất driver đồ họa). Cách sửa: chạy lại bộ cài rồi bấm Khởi động.\n",
                                  "  ✗ Engine's " + k + " not found → serial not changed (to keep the graphics driver). Fix: re-run the installer, then Start.\n", MacTheme.Red);
                        return false;
                    }
                    args.AppendFormat(" --add-kext \"{0},20.0.0\"", kp);
                }
                string kextCustomDir = Path.Combine(_appDir, "kexts");
                foreach (var k in new[] { "Lilu.kext", "RestrictEvents.kext" })
                    if (a.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0 && Directory.Exists(Path.Combine(kextCustomDir, k)))
                        args.AppendFormat(" --add-kext \"{0},20.0.0\"", Path.Combine(kextCustomDir, k));

                string outText;
                int code = RunReimsUtil(args.ToString(), 60000, out outText);
                if (code != 0 || !File.Exists(tmp))
                {
                    AppendLog("  ✗ reims-util không tạo được OpenCore mới (mã " + code + "): " + outText + "\n  Máy ảo vẫn khởi động với danh tính cũ; lần Khởi động sau app thử lại.\n",
                              "  ✗ reims-util could not make the new OpenCore (exit " + code + "): " + outText + "\n  The VM still starts with the old identity; the app retries at the next Start.\n", MacTheme.Red);
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                    try { if (Directory.Exists(ovmfTmpDir)) Directory.Delete(ovmfTmpDir, true); } catch { }
                    return false;
                }
                lock (_reimsCfgLock)
                {
                    string bak = Path.Combine(vmDir, "opencore.shared-id.bak.qcow2");
                    if (!File.Exists(bak)) File.Copy(oc, bak, true);
                    File.Copy(tmp, oc, true);
                    File.Delete(tmp);
                    // Also replace OVMF_VARS.fd so cached NVRAM (MLB/ROM/system-id) from the shared v2.3 identity is cleared
                    string newVars = Path.Combine(ovmfTmpDir, "OVMF_VARS.fd");
                    string curVars = Path.Combine(vmDir, "OVMF_VARS.fd");
                    if (File.Exists(newVars))
                    {
                        string varsBak = Path.Combine(vmDir, "OVMF_VARS.shared-id.bak.fd");
                        if (File.Exists(curVars) && !File.Exists(varsBak)) File.Copy(curVars, varsBak, true);
                        File.Copy(newVars, curVars, true);
                    }
                    try { if (Directory.Exists(ovmfTmpDir)) Directory.Delete(ovmfTmpDir, true); } catch { }
                    // the pre-realcpu backup carries the same shared identity: drop it so it is never restored
                    string pre = Path.Combine(vmDir, "opencore.pre-realcpu.qcow2");
                    try { if (File.Exists(pre)) File.Delete(pre); } catch { }
                }
            }

            var left = SharedIdentityParts(vmDir);
            if (left.Count > 0)
            {
                AppendLog("  ✗ Vẫn còn " + string.Join("/", left) + " dùng chung. Lần Khởi động sau app thử lại.\n",
                          "  ✗ Shared " + string.Join("/", left) + " still there. The app retries at the next Start.\n", MacTheme.Red);
                return false;
            }
            string sn = ExtractPlistString(Encoding.ASCII.GetString(File.ReadAllBytes(oc)), "SystemSerialNumber") ?? "";
            string tail = sn.Length > 4 ? sn.Substring(sn.Length - 4) : sn;
            AppendLog("  ✓ Đã tạo danh tính Mac riêng cho máy này (serial ****" + tail + ", MLB, UUID, MAC mới). Ổ macOS và dữ liệu giữ nguyên.\n" +
                      "  ↳ Vào macOS: nếu trước đó đã đăng nhập iCloud/iMessage thì đăng xuất rồi đăng nhập lại (Apple coi đây là một máy Mac mới).\n",
                      "  ✓ New Mac identity for this PC (serial ****" + tail + ", new MLB, UUID, MAC). The macOS disk and data are kept.\n" +
                      "  ↳ In macOS: if iCloud/iMessage was signed in, sign out and back in (Apple sees a new Mac).\n", MacTheme.Green);
            return true;
        }

        // Runs reims-util, reading both pipes while waiting; kills it on timeout (returns -1).
        private int RunReimsUtil(string args, int timeoutMs, out string output)
        {
            output = "";
            var psi = new ProcessStartInfo
            {
                FileName = _reimsUtil, Arguments = args, UseShellExecute = false,
                RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true
            };
            psi.EnvironmentVariables["HOME"] = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            using (var p = Process.Start(psi))
            {
                var outTask = p.StandardOutput.ReadToEndAsync();
                var errTask = p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } output = "quá thời gian / timeout"; return -1; }
                p.WaitForExit();
                try { output = (errTask.Result + "\n" + outTask.Result).Trim(); } catch { }
                return p.ExitCode;
            }
        }

        // ===== GPU list (v2.3.1: numbered entries from `reims-ctl gpus`) =====
        private void FillGpuCombo(HostInfo host)
        {
            _cbGpu.Items.Clear();
            _gpuItems.Clear();
            _gpuFromReims = _vkGpus != null && _vkGpus.Count > 0;
            if (_gpuFromReims)
            {
                _cbGpu.Items.Add(Tr("Tự động (reims-ctl tự chọn GPU rời)", "Auto (reims-ctl picks the discrete GPU)"));
                _gpuItems.Add(null);
                foreach (var g in _vkGpus) { _cbGpu.Items.Add(g.Label); _gpuItems.Add(g); }
            }
            else if (host != null)
            {
                foreach (var gpu in host.Gpus) { _cbGpu.Items.Add(gpu.Name); _gpuItems.Add(new VkGpu { Number = -1, Name = gpu.Name }); }
            }
            int idx = -1;
            if (string.Equals(_cfg.GpuName, "auto", StringComparison.OrdinalIgnoreCase) && _gpuFromReims) idx = 0;
            if (idx < 0 && _gpuFromReims)
            {
                var g = VkGpuList.Resolve(_vkGpus, _cfg.GpuKey, _cfg.GpuName);
                if (g != null) idx = _gpuItems.IndexOf(g);
            }
            if (idx < 0) idx = IndexOfGpuName(_cfg.GpuName);
            if (idx < 0 && host != null) idx = IndexOfGpuName(host.SugGpu);
            if (idx < 0 && _cbGpu.Items.Count > 0) idx = 0;
            if (idx >= 0) _cbGpu.SelectedIndex = idx;
        }

        private int IndexOfGpuName(string name)
        {
            if (string.IsNullOrEmpty(name)) return -1;
            for (int i = 0; i < _gpuItems.Count; i++)
                if (_gpuItems[i] != null && _gpuItems[i].Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        private void SelectGpuByName(string name)
        {
            int i = IndexOfGpuName(name);
            if (i >= 0) _cbGpu.SelectedIndex = i;
        }

        private string SelectedGpuName()
        {
            int i = _cbGpu.SelectedIndex;
            if (i >= 0 && i < _gpuItems.Count)
            {
                var g = _gpuItems[i];
                if (g == null) return (_host != null && !string.IsNullOrEmpty(_host.SugGpu)) ? _host.SugGpu : "Auto";
                return g.Name;
            }
            return _cfg.GpuName;
        }

        private void SyncGpuToConfig()
        {
            int i = _cbGpu.SelectedIndex;
            if (i < 0 || i >= _gpuItems.Count) return; // keep the saved choice while the list is not loaded yet
            var g = _gpuItems[i];
            if (g == null) { _cfg.GpuName = "auto"; _cfg.GpuKey = ""; }
            else { _cfg.GpuName = g.Name; _cfg.GpuKey = g.Number > 0 ? g.Key : ""; }
        }

        // The --gpu value for reims-ctl: a NUMBER from `reims-ctl gpus` (never a name, which two laptop GPUs can share)
        private string ResolveGpuArg()
        {
            if (string.Equals(_cfg.GpuName, "auto", StringComparison.OrdinalIgnoreCase) || (string.IsNullOrEmpty(_cfg.GpuName) && string.IsNullOrEmpty(_cfg.GpuKey)))
            {
                AppendLog("  ✓ GPU: Tự động\n", "  ✓ GPU: Auto\n", MacTheme.TextSecondary);
                return "auto";
            }
            var r = RunReims("gpus", 30000, false);
            var list = r.Exit == 0 ? VkGpuList.Parse(r.Text) : new List<VkGpu>();
            if (list.Count > 0) _vkGpus = list;
            var g = VkGpuList.Resolve(list, _cfg.GpuKey, _cfg.GpuName);
            if (g == null)
            {
                AppendLog(string.Format("  ⚠ Không tìm thấy GPU '{0}' trong danh sách Vulkan của reims-ctl → dùng 'Tự động'.\n", _cfg.GpuName),
                          string.Format("  ⚠ GPU '{0}' is not in reims-ctl's Vulkan list → using 'Auto'.\n", _cfg.GpuName), MacTheme.Amber);
                return "auto";
            }
            AppendLog(string.Format("  ✓ GPU: số {0} — {1} [{2}]\n", g.Number, g.Label, g.PciId),
                      string.Format("  ✓ GPU: #{0} — {1} [{2}]\n", g.Number, g.Label, g.PciId), MacTheme.TextSecondary);
            return g.Number.ToString();
        }

        // ===== Create / Reinstall (v2.3.1: pick the drive, keep the Mac identity, delete in sequence) =====
        private string _dlgTargetDir;
        private bool _dlgReplace, _dlgKeepIdentity;

        private void CreateVm(bool reinstall = false)
        {
            SaveConfig();
            if (!File.Exists(_reimsCtl))
            {
                AppendLog("[Chưa cài Engine] Bấm nút '2. Cài Reims Engine' trên thanh ngang trên cùng trước.\n",
                          "[Missing Engine] Click '2. Install Engine' on the top setup bar first.\n", MacTheme.Red);
                return;
            }
            if (_vmOp != 0 || _taskRunning)
            {
                AppendLog("[Đang bận] Vui lòng đợi tác vụ hiện tại hoàn tất trước.\n",
                          "[Busy] Please wait for the current task to finish first.\n", MacTheme.Amber);
                return;
            }
            if (reinstall && !VmPaths.VmExists(_cfg.VmName))
            {
                AppendLog("[Cài lại macOS] Chưa có máy ảo '" + _cfg.VmName + "' để cài lại. Bấm '3. Tạo VM & Tải macOS'.\n",
                          "[Reinstall macOS] There is no VM '" + _cfg.VmName + "' to reinstall. Click '3. Create VM & macOS'.\n", MacTheme.Amber);
                return;
            }

            if (!ShowCreateVmDialog(reinstall)) return;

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

            bool replace = _dlgReplace, keepId = _dlgKeepIdentity;
            string targetDir = _dlgTargetDir;
            string name = _cfg.VmName;
            if (!TryBeginVmOp(replace ? "Cài lại / tạo lại máy ảo" : "Tạo máy ảo", replace ? "Reinstall / recreate VM" : "Create VM")) return;

            Task.Run(() =>
            {
                bool handedOff = false;
                string identDir = null, keepMac = null;
                try
                {
                    AppendLog(string.Format("\n>>> [{0}] '{1}' → {2}\n", replace ? "Cài lại macOS" : "Tạo máy ảo", name, targetDir),
                              string.Format("\n>>> [{0}] '{1}' → {2}\n", replace ? "Reinstall macOS" : "Create VM", name, targetDir), MacTheme.Blue);

                    bool isDownloadSrc = (_cfg.InstallSource == "offline" || _cfg.InstallSource == "online");
                    bool isOfflineDownload = (_cfg.InstallSource == "offline");
                    string customInstDir = null;
                    if (isDownloadSrc && !string.IsNullOrEmpty(targetDir))
                    {
                        string candDir = VmPaths.InstallerDirFor(targetDir);
                        if (!string.Equals(Path.GetFullPath(candDir).TrimEnd('\\'), Path.GetFullPath(VmPaths.InstallerCache).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                            customInstDir = candDir;
                    }

                    // Helper to delete the existing VM when replacing/reinstalling
                    Func<bool> deleteExistingVm = () =>
                    {
                        string st; int pid;
                        if (GetVmRuntime(name, out st, out pid) && IsRunningState(st))
                        {
                            AppendBigRedWarning("✗ Máy ảo '" + name + "' đang chạy. Tắt macOS (Shut Down) hoặc bấm '■ Dừng VM' rồi làm lại.",
                                                "✗ VM '" + name + "' is running. Shut macOS down or click '■ Stop VM', then retry.");
                            return false;
                        }
                        string oldDir = VmPaths.VmDir(name);
                        if (keepId)
                        {
                            identDir = BackupMacIdentity(name, out keepMac);
                            if (identDir == null)
                                AppendLog("  ⚠ Không sao lưu được danh tính Mac cũ → máy ảo mới sẽ có serial/UUID mới (iCloud coi là máy mới).\n",
                                          "  ⚠ Could not back up the old Mac identity → the new VM gets a new serial/UUID (iCloud sees a new Mac).\n", MacTheme.Amber);
                        }
                        if (!RunStep("Xóa ổ macOS cũ của '" + name + "'", "Delete the old macOS disk of '" + name + "'", "delete " + name + " --yes", 300000)) return false;
                        try { if (Directory.Exists(oldDir)) Directory.Delete(oldDir, true); }
                        catch (Exception ex)
                        {
                            AppendLog("  ⚠ Còn sót thư mục cũ " + oldDir + ": " + ex.Message + "\n", "  ⚠ Old folder left behind " + oldDir + ": " + ex.Message + "\n", MacTheme.Amber);
                        }
                        return true;
                    };

                    // If target is on another drive (D:, E:, ...), download installer directly onto that drive via reims-util
                    // so drive C: is NOT used for the 13–20 GB offline installer (or ~1 GB online recovery).
                    string downloadedInstPath = null;
                    bool deletedOldAlready = false;
                    if (customInstDir != null)
                    {
                        // If replacing and free space is tight before deleting the old VM, delete old VM first to make room;
                        // otherwise download first so a network drop won't wipe the existing VM.
                        if (replace)
                        {
                            long dlNeed = isOfflineDownload ? (22L * 1073741824L) : (2L * 1073741824L);
                            long curFree = VmPaths.FreeBytes(customInstDir);
                            if (curFree >= 0 && curFree < dlNeed)
                            {
                                if (!deleteExistingVm()) return;
                                deletedOldAlready = true;
                            }
                        }
                        try { Directory.CreateDirectory(customInstDir); }
                        catch
                        {
                            customInstDir = Path.Combine(Path.GetDirectoryName(targetDir.TrimEnd('\\')) ?? targetDir, "MacVM-Installers");
                            Directory.CreateDirectory(customInstDir);
                        }
                        string dlTitleVi = isOfflineDownload ? "Tải bộ cài Full Offline về " + customInstDir : "Tải macOS Recovery về " + customInstDir;
                        string dlTitleEn = isOfflineDownload ? "Download Full Offline Installer to " + customInstDir : "Download macOS Recovery to " + customInstDir;
                        List<string> dlLines;
                        int dlCode = DownloadInstallerToDir(_cfg.MacOS, isOfflineDownload, customInstDir, dlTitleVi, dlTitleEn, out downloadedInstPath, out dlLines);
                        if (dlCode != 0 || string.IsNullOrEmpty(downloadedInstPath) || !File.Exists(downloadedInstPath))
                        {
                            AppendBigRedWarning("✗ TẢI BỘ CÀI MACOS THẤT BẠI (mã thoát " + dlCode + "). Nguyên nhân & cách sửa ngay bên dưới:",
                                                "✗ MACOS INSTALLER DOWNLOAD FAILED (exit " + dlCode + "). Cause & fix right below:");
                            ShowAdvice(ErrorAdvisor.MatchAll(dlLines), dlLines);
                            if (identDir != null)
                                AppendLog("  (Bản sao danh tính Mac cũ vẫn giữ ở: " + identDir + ")\n", "  (The old Mac identity backup is kept at: " + identDir + ")\n", MacTheme.Amber);
                            return;
                        }
                        AppendLog("[✓] Đã lưu bộ cài tại ổ đã chọn: " + downloadedInstPath + "\n",
                                  "[✓] Installer saved on chosen drive: " + downloadedInstPath + "\n", MacTheme.Green);
                    }

                    if (replace && !deletedOldAlready)
                    {
                        if (!deleteExistingVm()) return;
                    }

                    string args, titleVi, titleEn;
                    if (_cfg.InstallSource == "existing_disk")
                    {
                        string mode = (_cfg.DiskImportMode == "in-place") ? "in-place" : "copy";
                        args = string.Format("create {0} --disk \"{1}\" --disk-mode {2} --cpus {3} --memory {4}G --resolution {5}",
                            name, _cfg.LocalImagePath, mode, _cfg.Cores, _cfg.RamGB, _cfg.Resolution);
                        titleVi = "Nhập ổ đĩa macOS có sẵn"; titleEn = "Import Pre-installed macOS Disk";
                    }
                    else if (_cfg.InstallSource == "local_installer")
                    {
                        args = string.Format("create {0} --installer \"{1}\" --cpus {2} --memory {3}G --disk-size {4}G --resolution {5}",
                            name, _cfg.LocalImagePath, _cfg.Cores, _cfg.RamGB, _cfg.DiskGB, _cfg.Resolution);
                        if (_cfg.OfflineDisableNet) args += " --network false";
                        titleVi = "Tạo VM từ file cài macOS có sẵn"; titleEn = "Create VM from Local macOS Installer";
                    }
                    else if (_cfg.InstallSource == "offline")
                    {
                        if (!string.IsNullOrEmpty(downloadedInstPath))
                            args = string.Format("create {0} --installer \"{1}\" --cpus {2} --memory {3}G --disk-size {4}G --resolution {5}",
                                name, downloadedInstPath, _cfg.Cores, _cfg.RamGB, _cfg.DiskGB, _cfg.Resolution);
                        else
                            args = string.Format("create {0} --macos {1} --offline --cpus {2} --memory {3}G --disk-size {4}G --resolution {5}",
                                name, _cfg.MacOS, _cfg.Cores, _cfg.RamGB, _cfg.DiskGB, _cfg.Resolution);
                        if (_cfg.OfflineDisableNet) args += " --network false";
                        titleVi = "Tạo VM & Gắn bộ cài Full Offline"; titleEn = "Create VM & Attach Full Offline Installer";
                    }
                    else
                    {
                        if (!string.IsNullOrEmpty(downloadedInstPath))
                            args = string.Format("create {0} --installer \"{1}\" --cpus {2} --memory {3}G --disk-size {4}G --resolution {5}",
                                name, downloadedInstPath, _cfg.Cores, _cfg.RamGB, _cfg.DiskGB, _cfg.Resolution);
                        else
                            args = string.Format("create {0} --macos {1} --cpus {2} --memory {3}G --disk-size {4}G --resolution {5}",
                                name, _cfg.MacOS, _cfg.Cores, _cfg.RamGB, _cfg.DiskGB, _cfg.Resolution);
                        titleVi = "Tạo VM + Tải macOS Recovery"; titleEn = "Create VM & Download macOS Recovery";
                    }
                    if (replace) { titleVi = "Cài lại macOS: " + titleVi; titleEn = "Reinstall macOS: " + titleEn; }

                    // (5) the drive/folder chosen in the dialog
                    if (!string.IsNullOrEmpty(targetDir) &&
                        !string.Equals(Path.GetFullPath(targetDir).TrimEnd('\\'), Path.GetFullPath(VmPaths.DefaultVmDir(name)).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    {
                        try { Directory.CreateDirectory(Path.GetDirectoryName(targetDir)); } catch { }
                        args += " --dir \"" + targetDir + "\"";
                    }
                    // (A2) GPU by number
                    string gpuArg = ResolveGpuArg();
                    if (gpuArg != "auto") args += " --gpu " + gpuArg;
                    // (iCloud/iMessage) keep the same Mac: same OpenCore (serial, MLB, UUID, ROM) and same network MAC
                    // (reims-ctl's own --opencore copy fails with "Incorrect function" on exFAT drives, so the
                    //  OpenCore files are put back by the app right after create — that works on any drive.)
                    if (identDir != null && !string.IsNullOrEmpty(keepMac)) args += " --mac " + keepMac;

                    _stallWarned = false; _nearDoneHinted = false;
                    handedOff = true;
                    string identCopy = identDir;
                    RunStreamingCommand(_reimsCtl, args, titleVi, titleEn, (code, lines) =>
                    {
                        try
                        {
                            if (code == 0)
                            {
                                AppendLog(string.Format("[✓] Đã tạo xong máy ảo '{0}' tại {1}.\n  ➜ Bấm '▶ Khởi động macOS' để bắt đầu cài. Tiến trình cài hiện trong khung này mỗi phút; cài xong app tự tháo đĩa cài.\n", name, VmPaths.VmDir(name)),
                                          string.Format("[✓] VM '{0}' created at {1}.\n  ➜ Click '▶ Start macOS' to install. Progress shows here every minute; the app ejects the installer when done.\n", name, VmPaths.VmDir(name)), MacTheme.Green);
                                if (identCopy != null)
                                {
                                    if (RestoreMacIdentity(name, identCopy))
                                    {
                                        AppendLog("[✓] Giữ nguyên danh tính Mac cũ (serial/UUID/MAC) — iCloud, iMessage nhận là máy cũ.\n",
                                                  "[✓] Kept the old Mac identity (serial/UUID/MAC) — iCloud and iMessage see the same Mac.\n", MacTheme.Green);
                                        try { Directory.Delete(identCopy, true); } catch { }
                                    }
                                    else
                                        AppendLog("  ⚠ Không chép lại được danh tính Mac cũ → máy ảo dùng serial mới. Bản sao cũ vẫn giữ ở: " + identCopy + "\n",
                                                  "  ⚠ Could not put the old Mac identity back → the VM uses a new serial. The backup is kept at: " + identCopy + "\n", MacTheme.Amber);
                                }
                            }
                            else
                            {
                                AppendBigRedWarning("✗ TẠO MÁY ẢO THẤT BẠI (mã thoát " + code + "). Nguyên nhân & cách sửa ngay bên dưới:",
                                                    "✗ VM CREATION FAILED (exit " + code + "). Cause & fix right below:");
                                ShowAdvice(ErrorAdvisor.MatchAll(lines), lines);
                                if (identCopy != null)
                                    AppendLog("  (Bản sao danh tính Mac cũ vẫn giữ ở: " + identCopy + ")\n", "  (The old Mac identity backup is kept at: " + identCopy + ")\n", MacTheme.Amber);
                            }
                        }
                        finally { EndVmOp(); }
                    });
                }
                catch (Exception ex)
                {
                    AppendLog("[Lỗi tạo VM] " + ex.Message + "\n", "[Create VM Error] " + ex.Message + "\n", MacTheme.Red);
                }
                finally { if (!handedOff) EndVmOp(); }
            });
        }

        // Downloads online/offline installer directly to a chosen folder via `reims-util --json`,
        // streaming live progress to the progress bar and console log, and returning the created image path.
        private int DownloadInstallerToDir(string macOsVer, bool offline, string instDir, string titleVi, string titleEn, out string imagePath, out List<string> captured)
        {
            imagePath = null;
            captured = new List<string>();
            if (!File.Exists(_reimsUtil))
            {
                string msg = "reims-util is not installed: " + _reimsUtil;
                captured.Add(msg);
                AppendLog("[✗] Thiếu reims-util.exe — chạy lại bộ cài MacVM Studio Setup.exe.\n", "[✗] Missing reims-util.exe — re-run MacVM Studio Setup.exe.\n", MacTheme.Red);
                return -3;
            }
            string cleanDir = (instDir ?? "").TrimEnd('\\', '/');
            string subcmd = offline ? "offline-installer" : "online-installer";
            string args = string.Format("--json {0} {1} -o \"{2}\"", subcmd, macOsVer, cleanDir);
            AppendLog("\n>>> [" + titleVi + "] " + _reimsUtil + " " + args + "\n",
                      "\n>>> [" + titleEn + "] " + _reimsUtil + " " + args + "\n", MacTheme.Blue);

            _taskTitleVi = titleVi;
            _taskTitleEn = titleEn;
            _taskStepDetail = "";
            _taskSizeDetail = "";
            _taskPct = -1;
            _taskStartUtc = DateTime.UtcNow;
            _taskRunning = true;
            try { if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(RenderTaskProgressBar)); } catch { }

            int exitCode = -1;
            string foundImage = null;
            string curStep = "";
            int lastLoggedPct = -1;
            DateTime lastUiPush = DateTime.MinValue;
            DateTime lastLogPush = DateTime.MinValue;
            var capRef = captured;

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = _reimsUtil,
                    Arguments = args,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };
                ApplyEngineEnv(psi);

                using (var p = new Process { StartInfo = psi })
                {
                    p.OutputDataReceived += (s, e) =>
                    {
                        if (string.IsNullOrWhiteSpace(e.Data)) return;
                        string line = e.Data.Trim();
                        string ev = JsonGetString(line, "event");
                        if (ev == "step")
                        {
                            string msg = JsonGetString(line, "message") ?? "";
                            curStep = msg;
                            lastLoggedPct = -1;
                            lock (capRef) { if (capRef.Count >= 400) capRef.RemoveAt(0); capRef.Add(msg); }
                            AppendLog("  • " + msg + "\n", "  • " + msg + "\n", MacTheme.TextSecondary);
                            _taskStepDetail = msg.Length > 58 ? msg.Substring(0, 58) + "..." : msg;
                            _taskPct = -1;
                            _taskSizeDetail = "";
                            lastUiPush = DateTime.UtcNow;
                            try { if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(RenderTaskProgressBar)); } catch { }
                        }
                        else if (ev == "note")
                        {
                            string msg = JsonGetString(line, "message") ?? "";
                            lock (capRef) { if (capRef.Count >= 400) capRef.RemoveAt(0); capRef.Add(msg); }
                            AppendLog("  • " + msg + "\n", "  • " + msg + "\n", MacTheme.Teal);
                        }
                        else if (ev == "progress")
                        {
                            long done = JsonGetLong(line, "done");
                            long total = JsonGetLong(line, "total");
                            DateTime now = DateTime.UtcNow;
                            int pct = (total > 0) ? (int)Math.Min(100L, Math.Max(0L, done * 100L / total)) : -1;
                            string sz = (total > 0) ? (FormatBytes(done) + " / " + FormatBytes(total)) : (done > 0 ? FormatBytes(done) : "");
                            if (pct >= 0) _taskPct = pct;
                            if (!string.IsNullOrEmpty(sz)) _taskSizeDetail = sz;
                            if ((now - lastUiPush).TotalMilliseconds >= 300 || pct == 100)
                            {
                                lastUiPush = now;
                                try { if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(RenderTaskProgressBar)); } catch { }
                            }
                            if (pct >= 0 && (pct == 100 || (pct >= lastLoggedPct + 5 && (now - lastLogPush).TotalSeconds >= 2) || (pct != lastLoggedPct && (now - lastLogPush).TotalSeconds >= 10)))
                            {
                                lastLoggedPct = pct;
                                lastLogPush = now;
                                string pl = string.Format("  {0}: {1}% ({2})\n", string.IsNullOrEmpty(curStep) ? "Downloading" : curStep, pct, sz);
                                AppendLog(pl, pl, MacTheme.TextSecondary);
                            }
                        }
                        else if (ev == "done")
                        {
                            string img = JsonGetString(line, "image");
                            if (!string.IsNullOrEmpty(img)) foundImage = img;
                        }
                        else if (ev == "error")
                        {
                            string msg = JsonGetString(line, "message") ?? line;
                            lock (capRef) { if (capRef.Count >= 400) capRef.RemoveAt(0); capRef.Add(msg); }
                            AppendLog("  [✗] " + msg + "\n", "  [✗] " + msg + "\n", MacTheme.Red);
                        }
                        else
                        {
                            lock (capRef) { if (capRef.Count >= 400) capRef.RemoveAt(0); capRef.Add(line); }
                            AppendExternalLine(line);
                        }
                    };
                    p.ErrorDataReceived += (s, e) =>
                    {
                        if (string.IsNullOrWhiteSpace(e.Data)) return;
                        lock (capRef) { if (capRef.Count >= 400) capRef.RemoveAt(0); capRef.Add(e.Data); }
                        AppendExternalLine(e.Data, MacTheme.Amber);
                    };
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    p.WaitForExit();
                    exitCode = p.ExitCode;
                }
            }
            catch (Exception ex)
            {
                captured.Add(ex.Message);
                AppendLog("[Lỗi tải bộ cài] " + ex.Message + "\n", "[Download Error] " + ex.Message + "\n", MacTheme.Red);
            }
            finally
            {
                _taskRunning = false;
                _lastTaskExitCode = exitCode;
                _hasCompletedTask = true;
                try { if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(RefreshProgressStripIdle)); } catch { }
            }
            imagePath = foundImage;
            return exitCode;
        }

        private static string JsonGetString(string json, string key)
        {
            if (string.IsNullOrEmpty(json)) return null;
            var m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            if (!m.Success) return null;
            string raw = m.Groups[1].Value;
            var sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                if (raw[i] == '\\' && i + 1 < raw.Length)
                {
                    char c = raw[++i];
                    switch (c)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (i + 4 < raw.Length)
                            {
                                int code;
                                if (int.TryParse(raw.Substring(i + 1, 4), System.Globalization.NumberStyles.HexNumber, null, out code))
                                {
                                    sb.Append((char)code);
                                    i += 4;
                                }
                            }
                            break;
                        default: sb.Append(c); break;
                    }
                }
                else sb.Append(raw[i]);
            }
            return sb.ToString();
        }

        private static long JsonGetLong(string json, string key)
        {
            if (string.IsNullOrEmpty(json)) return -1;
            var m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(\\d+)");
            long v;
            return (m.Success && long.TryParse(m.Groups[1].Value, out v)) ? v : -1;
        }

        // Copies OpenCore (+ the OVMF files reims-ctl wants beside it) so a recreated VM presents the same Mac.
        private string BackupMacIdentity(string name, out string mac)
        {
            mac = null;
            try
            {
                string dir = VmPaths.VmDir(name);
                string oc = Path.Combine(dir, "opencore.qcow2");
                string code = Path.Combine(dir, "OVMF_CODE.fd"), vars = Path.Combine(dir, "OVMF_VARS.fd");
                if (!File.Exists(oc) || !File.Exists(code) || !File.Exists(vars)) return null;
                string bak = Path.Combine(Path.GetTempPath(), "MacVMStudio-identity-" + name + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                Directory.CreateDirectory(bak);
                File.Copy(oc, Path.Combine(bak, "opencore.qcow2"), true);
                File.Copy(code, Path.Combine(bak, "OVMF_CODE.fd"), true);
                File.Copy(vars, Path.Combine(bak, "OVMF_VARS.fd"), true);
                string toml = Path.Combine(dir, "vm.toml");
                if (File.Exists(toml))
                {
                    var m = Regex.Match(File.ReadAllText(toml), @"(?m)^\s*mac\s*=\s*[""']([0-9A-Fa-f]{2}(?::[0-9A-Fa-f]{2}){5})[""']");
                    if (m.Success) mac = m.Groups[1].Value;
                }
                AppendLog("  • Đã sao lưu danh tính Mac (OpenCore" + (mac != null ? ", MAC " + mac : "") + ") vào " + bak + "\n",
                          "  • Backed up the Mac identity (OpenCore" + (mac != null ? ", MAC " + mac : "") + ") to " + bak + "\n", MacTheme.TextSecondary);
                return bak;
            }
            catch (Exception ex)
            {
                AppendLog("  ⚠ Sao lưu danh tính lỗi: " + ex.Message + "\n", "  ⚠ Identity backup failed: " + ex.Message + "\n", MacTheme.Amber);
                return null;
            }
        }

        // Puts the backed-up OpenCore + OVMF files over the ones `create` just made (the VM is not running yet).
        private bool RestoreMacIdentity(string name, string identDir)
        {
            try
            {
                string dir = VmPaths.VmDir(name);
                lock (_reimsCfgLock)
                {
                    foreach (var f in new[] { "opencore.qcow2", "OVMF_CODE.fd", "OVMF_VARS.fd" })
                    {
                        string src = Path.Combine(identDir, f);
                        if (!File.Exists(src)) return false;
                        File.Copy(src, Path.Combine(dir, f), true);
                    }
                }
                string serial = ExtractPlistString(Encoding.ASCII.GetString(File.ReadAllBytes(Path.Combine(dir, "opencore.qcow2"))), "SystemSerialNumber");
                if (!string.IsNullOrEmpty(serial) && serial.Length > 4)
                    AppendLog("  • Serial giữ nguyên: ****" + serial.Substring(serial.Length - 4) + "\n", "  • Serial kept: ****" + serial.Substring(serial.Length - 4) + "\n", MacTheme.TextSecondary);
                return true;
            }
            catch (Exception ex)
            {
                AppendLog("  ⚠ " + ex.Message + "\n", MacTheme.Amber);
                return false;
            }
        }

        private static long DirSize(string d)
        {
            try { return new DirectoryInfo(d).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length); }
            catch { return 0; }
        }

        // ===== (4) Delete VM =====
        private void DeleteVm()
        {
            SaveConfig();
            string name = _cfg.VmName;
            if (!File.Exists(_reimsCtl)) return;
            if (!VmPaths.VmExists(name))
            {
                AppendLog("[Xóa máy ảo] Không có máy ảo '" + name + "'.\n", "[Delete VM] There is no VM '" + name + "'.\n", MacTheme.Amber);
                return;
            }
            string dir = VmPaths.VmDir(name);
            long size = DirSize(dir);
            var ans = MessageBox.Show(this,
                Tr(string.Format("XÓA HẲN máy ảo '{0}'?\n\nThư mục: {1}\nDung lượng: {2}\n\nToàn bộ macOS, ứng dụng và dữ liệu bên trong máy ảo sẽ mất vĩnh viễn (không vào Thùng rác). File trong C:\\MacVM-Share không bị ảnh hưởng.\n\nChỉ muốn cài lại macOS (giữ cấu hình và danh tính máy)? Bấm 'No' rồi dùng '♻ Cài lại macOS'.", name, dir, FormatBytes(size)),
                   string.Format("PERMANENTLY delete VM '{0}'?\n\nFolder: {1}\nSize: {2}\n\nmacOS, apps and all data inside the VM are lost for good (not sent to the Recycle Bin). Files in C:\\MacVM-Share are not touched.\n\nOnly want to reinstall macOS (keeping settings and the Mac identity)? Click 'No' and use '♻ Reinstall macOS'.", name, dir, FormatBytes(size))),
                Tr("Xác nhận xóa máy ảo", "Confirm Delete VM"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (ans != DialogResult.Yes) return;
            if (!TryBeginVmOp("Xóa máy ảo", "Delete VM")) return;
            Task.Run(() =>
            {
                try
                {
                    string st; int pid;
                    if (GetVmRuntime(name, out st, out pid) && IsRunningState(st))
                    {
                        AppendBigRedWarning("✗ Máy ảo đang chạy — tắt macOS hoặc bấm '■ Dừng VM' trước khi xóa.",
                                            "✗ The VM is running — shut macOS down or click '■ Stop VM' before deleting.");
                        return;
                    }
                    AppendLog("\n>>> [Xóa máy ảo] " + name + " (" + dir + ")\n", "\n>>> [Delete VM] " + name + " (" + dir + ")\n", MacTheme.Blue);
                    if (!RunStep("Xóa máy ảo", "Delete VM", "delete " + name + " --yes", 300000)) return;
                    try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
                    catch (Exception ex)
                    {
                        AppendLog("  ⚠ Còn sót thư mục " + dir + ": " + ex.Message + " (có thể xóa tay)\n", "  ⚠ Folder left behind " + dir + ": " + ex.Message + " (delete it by hand)\n", MacTheme.Amber);
                    }
                    _stallWarned = false; _nearDoneHinted = false;
                    AppendLog(string.Format("[✓] Đã xóa máy ảo '{0}', giải phóng khoảng {1}. Bấm '3. Tạo VM & Tải macOS' để tạo máy mới.\n", name, FormatBytes(size)),
                              string.Format("[✓] VM '{0}' deleted, about {1} freed. Click '3. Create VM & macOS' to make a new one.\n", name, FormatBytes(size)), MacTheme.Green);
                }
                catch (Exception ex) { AppendLog("[Xóa máy ảo] " + ex.Message + "\n", "[Delete VM] " + ex.Message + "\n", MacTheme.Red); }
                finally { EndVmOp(); }
            });
        }

        // ===== Repair vm.toml left corrupted by v2.3's parallel Eject =====
        private void RepairVmTomlNow()
        {
            string name = _cfg.VmName;
            string toml = Path.Combine(VmPaths.VmDir(name), "vm.toml");
            if (!File.Exists(toml))
            {
                AppendLog("[vm.toml] Chưa có máy ảo '" + name + "'.\n", "[vm.toml] There is no VM '" + name + "'.\n", MacTheme.Amber);
                return;
            }
            if (!TryBeginVmOp("Sửa vm.toml", "Repair vm.toml")) return;
            Task.Run(() =>
            {
                try
                {
                    int n;
                    string removed;
                    lock (_reimsCfgLock) n = VmTomlRepair.TryRepair(toml, out removed);
                    if (n < 0)
                    {
                        AppendBigRedWarning("✗ vm.toml hỏng ngay từ dòng đầu, không tự sửa được.\nCách sửa: '♻ Cài lại macOS' (giữ danh tính máy), hoặc gửi file " + toml + " cho HauTranVN.",
                                            "✗ vm.toml is broken from its first line and cannot be auto-repaired.\nFix: '♻ Reinstall macOS' (keeps the Mac identity), or send " + toml + " to HauTranVN.");
                        return;
                    }
                    if (n > 0)
                    {
                        AppendLog(string.Format("[vm.toml] Đã cắt {0} dòng rác ở cuối file (do 2 lệnh ghi chồng ở bản 2.3):\n    {1}\n  Bản cũ lưu ở vm.toml.bak\n", n, removed.Replace("\n", "\n    ")),
                                  string.Format("[vm.toml] Cut {0} junk line(s) from the end (two writers at once in v2.3):\n    {1}\n  Old copy saved as vm.toml.bak\n", n, removed.Replace("\n", "\n    ")), MacTheme.Amber);
                        // the step that ran beside eject in v2.3 may have been lost (only once installed: offline installs keep the network off)
                        if (!IsInstallerAttached()) RunStep("Bật lại mạng", "Re-enable network", "set " + name + " --network true");
                    }
                    var show = RunReims("show " + name, 30000, false);
                    if (show.Exit == 0)
                        AppendLog(n > 0 ? "[✓] vm.toml đã sửa xong, reims-ctl đọc bình thường. Bấm ▶ Khởi động macOS.\n" : "[vm.toml] ✓ File cấu hình lành, reims-ctl đọc bình thường. Không cần sửa.\n",
                                  n > 0 ? "[✓] vm.toml repaired, reims-ctl reads it fine. Click ▶ Start macOS.\n" : "[vm.toml] ✓ The settings file is healthy. Nothing to repair.\n", MacTheme.Green);
                    else
                        ReportReimsFailure("reims-ctl đọc vm.toml", "reims-ctl reading vm.toml", "show " + name, show);
                }
                catch (Exception ex) { AppendLog("[vm.toml] " + ex.Message + "\n", MacTheme.Red); }
                finally { EndVmOp(); }
            });
        }

        private bool ShowCreateVmDialog(bool reinstall)
        {
            using (var dlg = new Form())
            {
                dlg.Text = reinstall
                    ? Tr("Cài lại macOS cho máy ảo '" + _cfg.VmName + "'", "Reinstall macOS on VM '" + _cfg.VmName + "'")
                    : Tr("Tạo Máy Ảo macOS — Chọn nguồn cài đặt", "Create macOS VM — Choose Install Source");
                dlg.ClientSize = new Size(628, 640);
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.BackColor = MacTheme.Canvas;
                dlg.ForeColor = MacTheme.TextPrimary;
                dlg.Font = new Font("Segoe UI", 9f);
                dlg.HandleCreated += delegate { MacTheme.ApplyDarkTitleBar(dlg.Handle); };

                var card = new MacCard { Location = new Point(16, 14), Size = new Size(596, 566) };

                var lblHdr = new Label
                {
                    Location = new Point(16, 12),
                    Size = new Size(564, 22),
                    Font = new Font("Segoe UI Semibold", 10f, FontStyle.Bold),
                    ForeColor = MacTheme.TextPrimary,
                    Text = reinstall
                        ? Tr("Cài lại macOS: xóa ổ macOS cũ/cài dở, giữ cấu hình máy ảo", "Reinstall macOS: wipe the old/half-done macOS disk, keep the VM settings")
                        : Tr("Chọn cách cài macOS (tải trực tiếp hoặc dùng file có sẵn trên máy)", "Choose how to install macOS (download or use a local file)")
                };
                card.Controls.Add(lblHdr);

                var radOnline = new MacDarkRadio
                {
                    Location = new Point(16, 40), Size = new Size(564, 42),
                    Text = Tr("1. Tải Recovery Online từ Apple (~1 GB · mặc định)", "1. Download Online Recovery from Apple (~1 GB · Default)"),
                    SubText = Tr("Tải ~1 GB về ổ bạn chọn; lúc boot vào macOS Recovery sẽ tải ~14 GB từ Apple.", "Downloads ~1 GB to your chosen drive; macOS Recovery downloads ~14 GB during install."),
                    Checked = (_cfg.InstallSource == "online" || string.IsNullOrEmpty(_cfg.InstallSource))
                };
                var radOffline = new MacDarkRadio
                {
                    Location = new Point(16, 88), Size = new Size(564, 42),
                    Text = Tr("2. Tải Full Offline Installer trên Windows (13–20 GB · có Resume)", "2. Download Full Offline Installer on Windows (13–20 GB · Resumable)"),
                    SubText = Tr("Tải trọn bộ ngoài Windows (đứt mạng tải tiếp), lưu thẳng vào ổ đĩa bạn chọn bên dưới.", "Resumable download on Windows; saved straight to the drive you choose below."),
                    Checked = (_cfg.InstallSource == "offline")
                };
                var radLocal = new MacDarkRadio
                {
                    Location = new Point(16, 136), Size = new Size(564, 42),
                    Text = Tr("3. Dùng file bộ cài macOS có sẵn trên máy (.dmg / .img / .iso)", "3. Use a local macOS installer image (.dmg / .img / .iso)"),
                    SubText = Tr("Không cần tải lại! Nhận bộ cài Offline (.img/.dmg zlib) hoặc BaseSystem.dmg tải sẵn.", "Skip downloading! Accepts offline installers (.img/.dmg zlib) or BaseSystem.dmg."),
                    Checked = (_cfg.InstallSource == "local_installer")
                };
                var radDisk = new MacDarkRadio
                {
                    Location = new Point(16, 184), Size = new Size(564, 42),
                    Text = Tr("4. Nhập ổ cứng macOS đã cài sẵn (.qcow2 / .img — vào thẳng Desktop)", "4. Import a pre-installed macOS disk (.qcow2 / .img — instant boot)"),
                    SubText = Tr("Bỏ qua toàn bộ bước cài macOS! Tự sinh OpenCore & cấu hình mới trong 1 phút.", "Skip macOS setup completely! Generates fresh OpenCore & SMBIOS in under a minute."),
                    Checked = (_cfg.InstallSource == "existing_disk")
                };
                card.Controls.AddRange(new Control[] { radOnline, radOffline, radLocal, radDisk });

                var lblPath = new Label { Location = new Point(16, 236), Size = new Size(564, 18), Font = new Font("Segoe UI Semibold", 8.25f, FontStyle.Bold), ForeColor = MacTheme.TextSecondary, UseMnemonic = false };
                var txtPath = MakeTextBox(16, 256, 462, _cfg.LocalImagePath ?? "");
                var btnBrowse = new MacButton { Location = new Point(486, 256), Size = new Size(94, 25), Radius = 6, FillColor = MacTheme.Blue, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 8.25f, FontStyle.Bold), Text = Tr("Chọn file...", "Browse...") };
                card.Controls.AddRange(new Control[] { lblPath, txtPath, btnBrowse });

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
                if (reinstall) { txtName.ReadOnly = true; txtName.ForeColor = MacTheme.TextSecondary; }
                var cbDiskMode = MakeCombo(284, 314, 144, new[] {
                    Tr("copy — Sao chép an toàn", "copy — Safe copy"),
                    Tr("in-place — Dùng trực tiếp", "in-place — Use in place")
                }, _cfg.DiskImportMode == "in-place" ? 1 : 0);
                cbDiskMode.Visible = false;
                card.Controls.AddRange(new Control[] { lblRel, cbRel, lblDiskSz, stpSz, cbDiskMode, lblName, txtName });

                var chkOfflineNet = new MacDarkCheck
                {
                    Location = new Point(16, 352), Size = new Size(448, 22), Checked = _cfg.OfflineDisableNet,
                    Text = Tr("Tắt mạng VM lúc cài bộ cài Offline (tự bật lại mạng khi cài xong)", "Disable VM network during offline install (auto re-enabled once installed)")
                };
                var btnCache = new MacButton { Location = new Point(472, 350), Size = new Size(108, 25), Radius = 6, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder, Font = new Font("Segoe UI Semibold", 7.8f, FontStyle.Bold), Text = Tr("Thư mục bộ cài", "Installers") };

                // ===== (5) v2.3.1: where to store the VM & installers (any fixed drive, not only C:) =====
                var lblDrive = new Label { Location = new Point(16, 386), Size = new Size(460, 18), ForeColor = MacTheme.TextSecondary, Font = new Font("Segoe UI Semibold", 8.25f, FontStyle.Bold), UseMnemonic = false, Text = Tr("Lưu máy ảo & bộ cài ở ổ đĩa:", "Store VM & installer on drive:") };
                var drives = new List<string>();
                var driveFixed = new List<bool>();
                var driveItems = new List<string>();
                foreach (var d in DriveInfo.GetDrives())
                {
                    try
                    {
                        if (!d.IsReady || (d.DriveType != DriveType.Fixed && d.DriveType != DriveType.Removable)) continue;
                        bool isFixed = (d.DriveType == DriveType.Fixed);
                        drives.Add(d.RootDirectory.FullName);
                        driveFixed.Add(isFixed);
                        string tag = isFixed ? d.DriveFormat : (d.DriveFormat + " · USB");
                        driveItems.Add(string.Format(Tr("{0}  {1} — trống {2} / {3} · {4}", "{0}  {1} — {2} free / {3} · {4}"),
                            d.RootDirectory.FullName.TrimEnd('\\'), string.IsNullOrEmpty(d.VolumeLabel) ? "" : "(" + d.VolumeLabel + ")",
                            FormatBytes(d.AvailableFreeSpace), FormatBytes(d.TotalSize), tag));
                    }
                    catch { }
                }
                var cbDrive = MakeCombo(16, 406, 330, driveItems.ToArray(), 0);
                string customBase = null;
                var btnPickDir = new MacButton { Location = new Point(354, 405), Size = new Size(120, 25), Radius = 6, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder, Font = new Font("Segoe UI Semibold", 7.8f, FontStyle.Bold), Text = Tr("Thư mục khác...", "Other folder...") };
                var lblDriveInfo = new Label { Location = new Point(16, 436), Size = new Size(564, 34), Font = new Font("Segoe UI", 8f), UseMnemonic = false };

                var lblWarn = new Label { Location = new Point(16, 474), Size = new Size(564, 30), ForeColor = MacTheme.Amber, Font = new Font("Segoe UI", 8f), UseMnemonic = false };
                var chkReplace = new MacDarkCheck
                {
                    Location = new Point(16, 506), Size = new Size(564, 22), Checked = reinstall, Visible = false,
                    Text = reinstall
                        ? Tr("Xóa ổ macOS cũ / cài dở của máy ảo này rồi cài lại (bắt buộc khi cài lại)", "Wipe this VM's old / half-done macOS disk and reinstall (required)")
                        : Tr("Xóa VM cũ cùng tên trước khi tạo lại (cẩn thận: xóa sạch ổ đĩa VM cũ!)", "Delete existing VM with the same name first (warning: erases old VM disk!)")
                };
                if (reinstall) chkReplace.Enabled = false;
                var chkKeepId = new MacDarkCheck
                {
                    Location = new Point(16, 532), Size = new Size(564, 22), Checked = true, Visible = false,
                    Text = Tr("Giữ nguyên danh tính Mac cũ (serial/UUID/MAC) — iCloud, iMessage không bị coi là máy mới",
                              "Keep the old Mac identity (serial/UUID/MAC) — iCloud and iMessage see the same Mac")
                };
                card.Controls.AddRange(new Control[] { chkOfflineNet, btnCache, lblDrive, cbDrive, btnPickDir, lblDriveInfo, lblWarn, chkReplace, chkKeepId });

                // Existing VM (reinstall): start on its drive; otherwise C: if it has room, else the drive with most space
                {
                    string curDir = VmPaths.VmDir(_cfg.VmName);
                    bool curExists = VmPaths.VmExists(_cfg.VmName);
                    int sel = -1;
                    if (curExists)
                    {
                        string curRoot = Path.GetPathRoot(curDir);
                        sel = drives.FindIndex(x => string.Equals(x, curRoot, StringComparison.OrdinalIgnoreCase));
                        bool isDefault = string.Equals(curDir.TrimEnd('\\'), VmPaths.DefaultVmDir(_cfg.VmName).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
                        bool isMacVmVms = string.Equals(Path.GetDirectoryName(curDir.TrimEnd('\\')), Path.Combine(curRoot, "MacVM-VMs"), StringComparison.OrdinalIgnoreCase);
                        if (!isDefault && !isMacVmVms) customBase = Path.GetDirectoryName(curDir.TrimEnd('\\'));
                    }
                    if (sel < 0)
                    {
                        string sysRoot = Path.GetPathRoot(VmPaths.DataDir);
                        int c = drives.FindIndex(x => string.Equals(x, sysRoot, StringComparison.OrdinalIgnoreCase));
                        long cFree = c >= 0 ? VmPaths.FreeBytes(drives[c]) : -1;
                        if (c >= 0 && cFree >= 60L * 1073741824L) sel = c;
                        else
                        {
                            long best = -1;
                            for (int i = 0; i < drives.Count; i++)
                            {
                                if (!driveFixed[i]) continue;
                                long f = VmPaths.FreeBytes(drives[i]);
                                if (f > best) { best = f; sel = i; }
                            }
                            if (sel < 0)
                            {
                                for (int i = 0; i < drives.Count; i++) { long f = VmPaths.FreeBytes(drives[i]); if (f > best) { best = f; sel = i; } }
                            }
                        }
                    }
                    if (sel >= 0 && sel < cbDrive.Items.Count) cbDrive.SelectedIndex = sel;
                }

                long oldVmBytes = VmPaths.VmExists(_cfg.VmName) ? DirSize(VmPaths.VmDir(_cfg.VmName)) : 0;

                Func<string> targetDirFor = () =>
                {
                    string vmName = txtName.Text.Trim();
                    if (vmName.Length == 0) vmName = "macos-vm";
                    if (!string.IsNullOrEmpty(customBase)) return Path.Combine(customBase, vmName);
                    int i = cbDrive.SelectedIndex;
                    string root = (i >= 0 && i < drives.Count) ? drives[i] : Path.GetPathRoot(VmPaths.DataDir);
                    string def = VmPaths.DefaultVmDir(vmName);
                    if (string.Equals(Path.GetPathRoot(def), root, StringComparison.OrdinalIgnoreCase)) return def;
                    return Path.Combine(root, "MacVM-VMs", vmName);
                };

                btnCache.Click += (s, e) =>
                {
                    string cacheDir = VmPaths.InstallerDirFor(targetDirFor());
                    try { Directory.CreateDirectory(cacheDir); Process.Start("explorer.exe", cacheDir); } catch { }
                };

                // Minimum free space on the VM's drive for each install source (GB)
                Func<long> requiredBytes = () =>
                {
                    const long GB = 1073741824L;
                    long need = 45 * GB; // an installed macOS 26 plus its first updates
                    if (radDisk.Checked)
                    {
                        long f = 0;
                        try { if (File.Exists(txtPath.Text.Trim())) f = new FileInfo(txtPath.Text.Trim()).Length; } catch { }
                        need = cbDiskMode.SelectedIndex == 1 ? 5 * GB : f + 10 * GB;
                    }
                    else if (radOffline.Checked)
                    {
                        string relCode = cbRel.SelectedIndex == 1 ? "15" : (cbRel.SelectedIndex == 2 ? "14" : "tahoe");
                        string instDir = VmPaths.InstallerDirFor(targetDirFor());
                        long existing = VmPaths.ExistingOfflineInstallerBytes(instDir, relCode);
                        if (existing < 10L * GB) need += 20L * GB; // bộ cài Full Offline (13–20 GB) tải thẳng về ổ này
                    }
                    else if (radLocal.Checked)
                    {
                        try
                        {
                            string p = txtPath.Text.Trim();
                            if (File.Exists(p) && p.EndsWith(".dmg", StringComparison.OrdinalIgnoreCase)) need += new FileInfo(p).Length; // converted to a raw image in the VM folder
                        }
                        catch { }
                    }
                    return need;
                };

                Func<long> freeForTarget = () =>
                {
                    string t = targetDirFor();
                    long free = VmPaths.FreeBytes(t);
                    // when recreating on the same drive the old VM's files are freed first
                    if (free >= 0 && (chkReplace.Checked || reinstall) && VmPaths.VmExists(txtName.Text.Trim()) &&
                        string.Equals(Path.GetPathRoot(t), Path.GetPathRoot(VmPaths.VmDir(txtName.Text.Trim())), StringComparison.OrdinalIgnoreCase))
                        free += oldVmBytes;
                    return free;
                };

                Action refreshDriveInfo = () =>
                {
                    string t = targetDirFor();
                    string instDir = VmPaths.InstallerDirFor(t);
                    long free = freeForTarget(), need = requiredBytes();
                    bool ok = free < 0 || free >= need;
                    string extra = "";
                    string fsName = null;
                    try { fsName = new DriveInfo(Path.GetPathRoot(t)).DriveFormat; } catch { }
                    bool isFatLimit = !string.IsNullOrEmpty(fsName) && fsName.StartsWith("FAT", StringComparison.OrdinalIgnoreCase);
                    bool isExFat = !string.IsNullOrEmpty(fsName) && fsName.Equals("exFAT", StringComparison.OrdinalIgnoreCase);
                    if (isFatLimit)
                    {
                        ok = false;
                        extra = Tr(string.Format(" · ✗ Ổ {0} là {1} (giới hạn 4 GB/file — format exFAT/NTFS)", Path.GetPathRoot(t), fsName),
                                   string.Format(" · ✗ Drive {0} is {1} (4 GB file limit — format exFAT/NTFS)", Path.GetPathRoot(t), fsName));
                    }
                    else if (isExFat)
                    {
                        extra = Tr(" · exFAT ✓ (tắt VM trước khi rút ổ/tắt máy)",
                                   " · exFAT ✓ (shut down VM before unplugging)");
                    }
                    bool showInst = (radOnline.Checked || radOffline.Checked) &&
                        !string.Equals(Path.GetFullPath(instDir).TrimEnd('\\'), Path.GetFullPath(VmPaths.InstallerCache).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
                    lblDriveInfo.ForeColor = ok ? MacTheme.Green : MacTheme.Red;
                    string locLine = showInst
                        ? Tr(string.Format("→ VM: {0}  |  Bộ cài: {1}", t, instDir),
                             string.Format("→ VM: {0}  |  Installer: {1}", t, instDir))
                        : Tr(string.Format("→ Lưu tại: {0}", t),
                             string.Format("→ Location: {0}", t));
                    lblDriveInfo.Text = locLine + "\n" + Tr(
                        string.Format("   Trống: {0} · cần tối thiểu: {1} {2}{3}", free >= 0 ? FormatBytes(free) : "?", FormatBytes(need), ok ? "✓" : "✗", extra),
                        string.Format("   Free: {0} · minimum needed: {1} {2}{3}", free >= 0 ? FormatBytes(free) : "?", FormatBytes(need), ok ? "✓" : "✗", extra));
                };

                btnPickDir.Click += (s, e) =>
                {
                    using (var fbd = new FolderBrowserDialog())
                    {
                        fbd.Description = Tr("Chọn thư mục chứa máy ảo (app sẽ tạo thư mục con theo tên VM)", "Pick the folder for the VM (a subfolder named after the VM is created)");
                        if (fbd.ShowDialog(dlg) == DialogResult.OK)
                        {
                            customBase = fbd.SelectedPath;
                            btnPickDir.Text = Tr("✓ Thư mục riêng", "✓ Custom folder");
                            refreshDriveInfo();
                        }
                    }
                };
                cbDrive.SelectedIndexChanged += (s, e) => { customBase = null; btnPickDir.Text = Tr("Thư mục khác...", "Other folder..."); refreshDriveInfo(); };

                Action refreshDialogState = () =>
                {
                    bool isOnline = radOnline.Checked, isOffline = radOffline.Checked, isLocal = radLocal.Checked, isDisk = radDisk.Checked;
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
                            : Tr("Đường dẫn file (chỉ dùng cho mục 3 hoặc 4 — mục 1 & 2 tải thẳng về ổ đĩa chọn bên dưới):", "Local file path (for options 3 or 4 — options 1 & 2 download straight to the chosen drive):"));
                    cbRel.Enabled = isOnline || isOffline;
                    stpSz.Visible = !isDisk;
                    cbDiskMode.Visible = isDisk;
                    lblDiskSz.Text = isDisk ? Tr("Chế độ nhập ổ", "Disk Import Mode") : Tr("Ổ cứng ảo mới", "New Disk Size");
                    chkOfflineNet.Enabled = isOffline || isLocal;
                    chkOfflineNet.Invalidate();

                    string vmName = txtName.Text.Trim();
                    bool exists = !string.IsNullOrEmpty(vmName) && VmPaths.VmExists(vmName);
                    chkReplace.Visible = exists;
                    chkKeepId.Visible = exists && chkReplace.Checked;
                    if (exists)
                    {
                        lblWarn.ForeColor = MacTheme.Amber;
                        lblWarn.Text = reinstall
                            ? Tr("⚠ Ổ macOS hiện tại của máy ảo này sẽ bị XÓA rồi cài lại từ đầu. Dữ liệu bên trong macOS cũ sẽ mất.", "⚠ This VM's current macOS disk will be ERASED and installed from scratch. Data inside the old macOS is lost.")
                            : Tr(string.Format("⚠ Đã có sẵn VM tên '{0}'. Đổi sang tên khác (vd: macos-vm2) hoặc tích xóa VM cũ ở dưới.", vmName),
                                 string.Format("⚠ A VM named '{0}' already exists. Rename it (e.g. macos-vm2) or check delete below.", vmName));
                    }
                    else
                    {
                        lblWarn.ForeColor = MacTheme.TextSecondary;
                        lblWarn.Text = Tr("Mẹo: Tiến độ tải / chuyển đổi DMG / sao chép ổ đĩa hiện trực tiếp trên thanh tiến trình bên phải.",
                                          "Tip: Download, DMG conversion and disk copy progress appear live on the progress bar on the right.");
                    }
                    refreshDriveInfo();
                };

                radOnline.CheckedChanged += (s, e) => refreshDialogState();
                radOffline.CheckedChanged += (s, e) => refreshDialogState();
                radLocal.CheckedChanged += (s, e) => refreshDialogState();
                radDisk.CheckedChanged += (s, e) => refreshDialogState();
                txtName.TextChanged += (s, e) => refreshDialogState();
                txtPath.TextChanged += (s, e) => refreshDriveInfo();
                cbRel.SelectedIndexChanged += (s, e) => refreshDriveInfo();
                cbDiskMode.SelectedIndexChanged += (s, e) => refreshDriveInfo();
                chkReplace.CheckedChanged += (s, e) => refreshDialogState();

                btnBrowse.Click += (s, e) =>
                {
                    string picked = PickMacOsFile(radDisk.Checked);
                    if (!string.IsNullOrEmpty(picked))
                    {
                        txtPath.Text = picked;
                        if (radLocal.Checked)
                        {
                            try { chkOfflineNet.Checked = (new FileInfo(picked).Length > 4L * 1073741824L); } catch { }
                        }
                    }
                };

                var btnCancel = new MacButton { Location = new Point(388, 592), Size = new Size(104, 34), Radius = 8, FillColor = MacTheme.NeutralBtn, BorderColor = MacTheme.NeutralBorder, Text = Tr("Hủy", "Cancel") };
                btnCancel.Click += (s, e) => { dlg.DialogResult = DialogResult.Cancel; dlg.Close(); };

                var btnGo = new MacButton
                {
                    Location = new Point(500, 592), Size = new Size(112, 34), Radius = 8, FillColor = reinstall ? MacTheme.Amber : MacTheme.Blue, ForeColor = Color.White,
                    Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold),
                    Text = reinstall ? Tr("Cài lại", "Reinstall") : Tr("Bắt đầu tạo", "Create VM")
                };
                btnGo.Click += (s, e) =>
                {
                    string vmName = txtName.Text.Trim();
                    if (string.IsNullOrEmpty(vmName) || !Regex.IsMatch(vmName, @"^[A-Za-z0-9][A-Za-z0-9._-]*$"))
                    {
                        MessageBox.Show(dlg, Tr("Tên VM chỉ gồm chữ không dấu, số, dấu chấm, gạch ngang/gạch dưới, không có dấu cách (ví dụ: macos-vm).",
                                                "The VM name may only use letters, digits, '.', '-' and '_', no spaces (e.g. macos-vm)."),
                            "MacVMStudio", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (radLocal.Checked || radDisk.Checked)
                    {
                        string p = txtPath.Text.Trim();
                        if (string.IsNullOrEmpty(p) || !File.Exists(p))
                        {
                            MessageBox.Show(dlg, Tr("Vui lòng chọn đường dẫn file macOS hợp lệ đang tồn tại trên máy!", "Please select an existing macOS image or disk file!"),
                                "MacVMStudio", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                        _cfg.LocalImagePath = p;
                    }

                    bool exists = VmPaths.VmExists(vmName);
                    if (exists && !chkReplace.Checked)
                    {
                        MessageBox.Show(dlg, Tr("VM tên '" + vmName + "' đã tồn tại. Hãy đổi tên khác hoặc tích ô 'Xóa VM cũ cùng tên' trước khi tiếp tục.",
                                                "VM '" + vmName + "' already exists. Rename it or check 'Delete existing VM' first."),
                            "MacVMStudio", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    // (5) target folder + free space
                    string target = targetDirFor();
                    if (!exists && Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any())
                    {
                        MessageBox.Show(dlg, Tr("Thư mục '" + target + "' đã có dữ liệu khác. Chọn ổ/thư mục khác hoặc đổi tên VM.",
                                                "Folder '" + target + "' already holds other data. Pick another drive/folder or rename the VM."),
                            "MacVMStudio", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    long free = freeForTarget(), need = requiredBytes();
                    if (free >= 0 && free < need)
                    {
                        MessageBox.Show(dlg, Tr(string.Format("Ổ {0} chỉ còn {1} trống, cần tối thiểu {2} để cài macOS.\n\nHãy chọn ổ khác còn trống nhiều hơn ở mục 'Lưu máy ảo ở ổ đĩa', hoặc giải phóng dung lượng.", Path.GetPathRoot(target), FormatBytes(free), FormatBytes(need)),
                                                string.Format("Drive {0} has only {1} free; macOS needs at least {2}.\n\nPick a drive with more space under 'Store the VM on drive', or free some space.", Path.GetPathRoot(target), FormatBytes(free), FormatBytes(need))),
                            "MacVMStudio", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    // v2.3.1: ho tro moi o >= 4 GB/file (NTFS, ReFS, exFAT — reims-ctl tu doi qmp.sock ve %TEMP% va bo sparse tren exFAT).
                    // Chi chan FAT/FAT32 vi gioi han vat ly 4 GB/file cua dinh dang FAT32.
                    {
                        string fsName = null;
                        try { fsName = new DriveInfo(Path.GetPathRoot(target)).DriveFormat; } catch { }
                        if (!string.IsNullOrEmpty(fsName) && fsName.StartsWith("FAT", StringComparison.OrdinalIgnoreCase))
                        {
                            MessageBox.Show(dlg, Tr(string.Format("Ổ {0} đang có định dạng {1} — giới hạn vật lý tối đa 4 GB mỗi file nên không thể chứa ổ macOS (40–128 GB) hay bộ cài Offline (18 GB).\n\nHãy chọn ổ NTFS hoặc exFAT, hoặc sao lưu dữ liệu rồi format ổ {0} sang exFAT / NTFS.", Path.GetPathRoot(target), fsName),
                                                    string.Format("Drive {0} is formatted as {1} — its hard 4 GB per-file limit cannot hold a macOS disk (40–128 GB) or Offline installer (18 GB).\n\nPick an NTFS or exFAT drive, or back up and format {0} as exFAT / NTFS.", Path.GetPathRoot(target), fsName)),
                                "MacVMStudio", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                    }
                    if (!radDisk.Checked && free >= 0 && free < (long)stpSz.Value * 1073741824L)
                    {
                        var a = MessageBox.Show(dlg, Tr(string.Format("Ổ ảo đặt tối đa {0} GB nhưng ổ {1} chỉ còn {2}. macOS chạy được, nhưng dùng lâu có thể làm đầy ổ thật.\n\nVẫn tiếp tục?", stpSz.Value, Path.GetPathRoot(target), FormatBytes(free)),
                                                       string.Format("The virtual disk may grow to {0} GB but {1} only has {2} free. macOS will run, but over time it may fill the real drive.\n\nContinue anyway?", stpSz.Value, Path.GetPathRoot(target), FormatBytes(free))),
                            "MacVMStudio", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                        if (a != DialogResult.Yes) return;
                    }

                    if (exists)
                    {
                        var cf = MessageBox.Show(dlg,
                            Tr("Xác nhận XÓA SẠCH ổ macOS của VM '" + vmName + "' (toàn bộ dữ liệu trên disk.qcow2) để " + (reinstall ? "cài lại" : "tạo mới") + "?",
                               "Confirm ERASING the macOS disk of VM '" + vmName + "' (all data on disk.qcow2) to " + (reinstall ? "reinstall" : "recreate") + " it?"),
                            Tr("Xác nhận xóa ổ macOS cũ", "Confirm Erase Old macOS Disk"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                        if (cf != DialogResult.Yes) return;
                    }

                    _dlgReplace = exists;
                    _dlgKeepIdentity = exists && chkKeepId.Checked;
                    _dlgTargetDir = target;
                    _cfg.VmName = vmName;
                    _cfg.MacOS = cbRel.SelectedIndex == 1 ? "15" : (cbRel.SelectedIndex == 2 ? "14" : "tahoe");
                    _cfg.DiskGB = stpSz.Value;
                    _cfg.InstallSource = radOffline.Checked ? "offline" : (radLocal.Checked ? "local_installer" : (radDisk.Checked ? "existing_disk" : "online"));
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

        // ===== Start (v2.3.1: checks first, every step checked, exact Vietnamese cause when it fails) =====
        private void StartVm()
        {
            SaveConfig();
            if (!File.Exists(_reimsCtl))
            {
                AppendLog("[Chưa cài Engine] Bấm nút '2. Cài Reims Engine' trên thanh ngang trên cùng trước.\n",
                          "[Missing Engine] Click '2. Install Engine' on the top setup bar first.\n", MacTheme.Red);
                return;
            }
            if (!TryBeginVmOp("Khởi động macOS", "Start macOS")) return;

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
                bool handedOff = false;
                try
                {
                    AppendLog("\n>>> [Khởi động macOS] Kiểm tra trước khi chạy...\n", "\n>>> [Start macOS] Pre-flight checks...\n", MacTheme.Blue);
                    if (!PreflightStart()) return;

                    AppendLog(
                        string.Format(">>> Áp dụng cấu hình cho '{0}': {1} vCPU, {2} GB RAM, {3} màn hình ({4}, Full={5})\n",
                            _cfg.VmName, _cfg.Cores, _cfg.RamGB, _cfg.Displays, _cfg.Resolution, _cfg.Borderless),
                        string.Format(">>> Applying config to '{0}': {1} vCPU, {2} GB RAM, {3} displays ({4}, Full={5})\n",
                            _cfg.VmName, _cfg.Cores, _cfg.RamGB, _cfg.Displays, _cfg.Resolution, _cfg.Borderless), MacTheme.Blue);

                    // Covers a VM shut down while the app was closed: eject before this start if installed.
                    AutoEjectInstallerCore(false);

                    // (iCloud/iMessage) replace v2.3's shared serial/MLB/UUID/MAC automatically
                    try { EnsureUniqueMacIdentity(); }
                    catch (Exception ex)
                    {
                        AppendLog("[Danh tính Mac] Bỏ qua (không ảnh hưởng khởi động): " + ex.Message + "\n",
                                  "[Mac identity] Skipped (start is not affected): " + ex.Message + "\n", MacTheme.Amber);
                    }

                    // (#1) Auto-inject RestrictEvents.kext into OpenCore while VM is stopped so About This Mac shows real CPU name
                    if (_cfg.PassRealCpuName)
                    {
                        try
                        {
                            if (EnsureOpenCoreRealCpuKexts(false))
                                AppendLog("[OpenCore] Đã đồng bộ RestrictEvents.kext để hiển thị đúng tên CPU thật trong About This Mac.\n",
                                          "[OpenCore] Synced RestrictEvents.kext to display real host CPU name in About This Mac.\n", MacTheme.Green);
                        }
                        catch (Exception ex)
                        {
                            AppendLog("[OpenCore] Bỏ qua bước nạp tên CPU thật (không ảnh hưởng khởi động): " + ex.Message + "\n",
                                      "[OpenCore] Skipped the real CPU name step (start is not affected): " + ex.Message + "\n", MacTheme.Amber);
                        }
                    }

                    if (!RunStep("Đặt CPU / RAM / màn hình", "Set CPU / RAM / display",
                        string.Format("set {0} --cpus {1} --memory {2}G --resolution {3} --displays {4} --borderless {5}",
                            _cfg.VmName, _cfg.Cores, _cfg.RamGB, _cfg.Resolution, _cfg.Displays, _cfg.Borderless ? "true" : "false")))
                    { StartAborted(); return; }

                    string gpuArg = ResolveGpuArg();
                    if (!RunStep("Chọn GPU (" + gpuArg + ")", "Select GPU (" + gpuArg + ")", "set " + _cfg.VmName + " --gpu " + gpuArg))
                    { StartAborted(); return; }

                    bool installing = IsInstallerAttached();
                    bool offlineInst = installing && (IsOfflineInstallerAttached() || _cfg.InstallSource == "offline" || (_cfg.InstallSource == "local_installer" && _cfg.OfflineDisableNet));
                    // The full offline installer must install with the network off, or macOS's
                    // installer downloads the release again from Apple (reims-ctl's own advice).
                    if (offlineInst && _cfg.OfflineDisableNet)
                    {
                        if (!RunStep("Tắt mạng khi cài Offline", "Network off for the offline install", "set " + _cfg.VmName + " --network false"))
                        { StartAborted(); return; }
                    }
                    if (!installing)
                    {
                        if (!RunStep("Bật mạng + ổ NVMe", "Enable network + NVMe", string.Format("set {0} --disk-controller nvme --network true", _cfg.VmName)))
                        { StartAborted(); return; }
                        string instImg = Path.Combine(VmPaths.VmDir(_cfg.VmName), "installer.img");
                        try { if (File.Exists(instImg)) File.Delete(instImg); } catch { }
                    }

                    if (!AttachToolsDiskAndSmbios()) { StartAborted(); return; }

                    if (offlineInst)
                        AppendLog("[Cài macOS Offline] Máy ảo đang gắn bộ cài FULL OFFLINE. Các bước trong cửa sổ macOS:\n" +
                                  "  1) Chọn ngôn ngữ → mở 'Disk Utility' → chọn ổ 'QEMU HARDDISK Media' LỚN NHẤT → Erase, đặt tên 'Macintosh HD', định dạng APFS → thoát Disk Utility.\n" +
                                  "  2) KHÔNG bấm 'Reinstall macOS' (nút đó luôn tải macOS từ Apple, bắt phải có mạng).\n" +
                                  "     Thay vào đó: menu trên cùng 'Utilities' → 'Terminal', rồi bấm nút '⌨ 4. Gõ lệnh cài Offline' trên thanh trên cùng của app.\n" +
                                  "     App tự gõ lệnh chạy script trên đĩa MACVM_SETUP (~4 giây), KHÔNG cần gõ tay.\n" +
                                  "     Script giải nén app đúng phiên bản từ gói cài + chép gói vào ổ (vài phút) rồi tự khởi động lại vào trình cài. Không cần mạng.\n" +
                                  "  3) Khung này báo tiến trình mỗi phút; nếu đứng quá lâu app sẽ báo và gợi ý cách xử lý.\n",
                                  "[Offline macOS install] The FULL OFFLINE installer is attached. In the macOS window:\n" +
                                  "  1) Pick a language → open 'Disk Utility' → select the LARGEST 'QEMU HARDDISK Media' → Erase as APFS named 'Macintosh HD' → quit Disk Utility.\n" +
                                  "  2) Do NOT click 'Reinstall macOS' (it always downloads macOS from Apple and needs a network).\n" +
                                  "     Instead: top menu 'Utilities' → 'Terminal', then click '⌨ 4. Type offline install' in the app's top bar.\n" +
                                  "     The app types a short command (~4 sec) to run the script on the MACVM_SETUP disc.\n" +
                                  "     It extracts the matching installer app + copies the package (minutes) and restarts into the installer. No network needed.\n" +
                                  "  3) Progress shows here every minute; if it stalls too long the app says so and suggests a fix.\n", MacTheme.Teal);
                    else if (installing)
                        AppendLog("[Cài macOS] Máy ảo đang gắn đĩa cài. Các bước trong cửa sổ macOS:\n" +
                                  "  1) Chọn ngôn ngữ → mở 'Disk Utility' → chọn ổ 'QEMU HARDDISK Media' LỚN NHẤT (đúng dung lượng ổ ảo đã đặt; các ổ nhỏ là bộ cài và OpenCore) → Erase (APFS) → thoát Disk Utility.\n" +
                                  "  2) Chọn 'Reinstall macOS' → chọn ổ vừa Erase → chờ. Máy ảo tự khởi động lại vài lần, đó là bình thường.\n" +
                                  "     (Nếu file bạn chọn là bộ cài FULL OFFLINE: Finder/Terminal thấy ổ 'Installer' → KHÔNG bấm Reinstall, mở Utilities → Terminal rồi bấm nút '⌨ 4. Gõ lệnh cài Offline' trên app)\n" +
                                  "  3) Khung này báo tiến trình mỗi phút; nếu đứng quá lâu app sẽ báo và gợi ý cách xử lý.\n",
                                  "[Installing macOS] The installer is attached. In the macOS window:\n" +
                                  "  1) Pick a language → open 'Disk Utility' → select the LARGEST 'QEMU HARDDISK Media' (the size you set; the small ones are the installer and OpenCore) → Erase (APFS) → quit Disk Utility.\n" +
                                  "  2) Choose 'Reinstall macOS' → pick the erased disk → wait. The VM restarts a few times, that is normal.\n" +
                                  "     (If the file you chose is a FULL OFFLINE installer — there is an 'Installer' volume — do NOT click Reinstall; open Utilities → Terminal and click '⌨ 4. Type offline install' in the app)\n" +
                                  "  3) Progress shows here every minute; if it stalls too long the app says so and suggests a fix.\n", MacTheme.Teal);

                    _vmPaused = false;
                    handedOff = true;
                    LaunchAndWatch();
                }
                catch (Exception ex)
                {
                    AppendLog("[Lỗi khởi chạy VM] " + ex.Message + "\n", "[Start VM Error] " + ex.Message + "\n", MacTheme.Red);
                    ShowAdvice(ErrorAdvisor.MatchAll(new List<string> { ex.Message }), new List<string> { ex.Message });
                }
                finally { if (!handedOff) EndVmOp(); }
            });
        }

        private void StartAborted()
        {
            AppendBigRedWarning("✗ ĐÃ DỪNG KHỞI ĐỘNG: một bước áp cấu hình bị lỗi (xem dòng 'LỖI / CÁCH SỬA' ở trên). Máy ảo CHƯA được bật để tránh chạy với cấu hình sai.",
                                "✗ START ABORTED: a configuration step failed (see 'ERROR / FIX' above). The VM was NOT started, to avoid running with wrong settings.");
        }

        private bool PreflightStart()
        {
            string name = _cfg.VmName;
            // 1) WHPX must really be running (the API QEMU uses), not just installed
            var w = WhpxProbe.Check(false);
            _whpx = w;
            try { BeginInvoke(new Action(RefreshStatusPills)); } catch { }
            if (!w.Ready)
            {
                AppendBigRedWarning("✗ KHÔNG THỂ KHỞI ĐỘNG macOS: " + w.ShortVi + "\nNguyên nhân: " + w.ReasonVi + "\nCách sửa: " + w.FixVi,
                                    "✗ CANNOT START macOS: " + w.ShortEn + "\nCause: " + w.ReasonEn + "\nFix: " + w.FixEn);
                return false;
            }
            AppendLog("  ✓ WHPX đang chạy\n", "  ✓ WHPX running\n", MacTheme.Green);

            // 2) Engine
            string qemuExe = Path.Combine(VmPaths.DataDir, @"qemu\current\bin\qemu-system-x86_64.exe");
            if (!File.Exists(qemuExe))
            {
                AppendBigRedWarning("✗ Thiếu QEMU (" + qemuExe + ").\nCách sửa: chạy lại bộ cài 'MacVMStudio by HauTranVN Setup.exe'.",
                                    "✗ QEMU is missing (" + qemuExe + ").\nFix: re-run 'MacVMStudio by HauTranVN Setup.exe'.");
                return false;
            }

            // 3) The VM exists
            string dir = VmPaths.VmDir(name), toml = Path.Combine(dir, "vm.toml");
            if (!File.Exists(toml))
            {
                AppendBigRedWarning(string.Format("✗ Chưa có máy ảo '{0}' (không thấy {1}).\nCách sửa: bấm '3. Tạo VM & Tải macOS'.", name, toml),
                                    string.Format("✗ There is no VM '{0}' (no {1}).\nFix: click '3. Create VM & macOS'.", name, toml));
                return false;
            }

            // 4) vm.toml health: repair what v2.3's parallel Eject left behind
            lock (_reimsCfgLock)
            {
                if (VmTomlRepair.FindCut(File.ReadAllLines(toml)) >= 0)
                {
                    string removed;
                    int n = VmTomlRepair.TryRepair(toml, out removed);
                    if (n > 0)
                        AppendLog(string.Format("  ⚠ vm.toml bị hỏng (dính rác do lệnh ghi chồng ở bản 2.3) → đã tự cắt {0} dòng rác, bản cũ lưu ở vm.toml.bak\n", n),
                                  string.Format("  ⚠ vm.toml was corrupted (junk from two writers in v2.3) → cut {0} junk line(s), old copy in vm.toml.bak\n", n), MacTheme.Amber);
                    else
                    {
                        AppendBigRedWarning("✗ vm.toml hỏng nặng, không tự sửa được.\nCách sửa: '♻ Cài lại macOS' trong 'Tinh chỉnh Nâng cao' (giữ danh tính máy), hoặc gửi file " + toml + " cho HauTranVN.",
                                            "✗ vm.toml is badly corrupted and cannot be auto-repaired.\nFix: '♻ Reinstall macOS' in Advanced Tuning (keeps the Mac identity), or send " + toml + " to HauTranVN.");
                        return false;
                    }
                }
            }
            var show = RunReims("show " + name, 30000, false);
            if (show.Exit != 0)
            {
                ReportReimsFailure("reims-ctl đọc cấu hình máy ảo", "reims-ctl reading the VM settings", "show " + name, show);
                return false;
            }
            AppendLog("  ✓ Cấu hình máy ảo (vm.toml) đọc được\n", "  ✓ VM settings (vm.toml) readable\n", MacTheme.Green);

            // 5) Already running?
            foreach (var l in show.Snapshot())
            {
                var m = Regex.Match(l, @"^\s*state\s+(\S+)");
                if (m.Success && IsRunningState(m.Groups[1].Value))
                {
                    AppendLog("  ℹ Máy ảo đang chạy rồi — tìm cửa sổ macOS trên Taskbar. Muốn khởi động lại thì bấm '■ Dừng VM' trước.\n",
                              "  ℹ The VM is already running — find the macOS window on the taskbar. To restart it click '■ Stop VM' first.\n", MacTheme.Amber);
                    return false;
                }
            }

            // 6) Free space on the VM's drive
            bool installing = IsInstallerAttached();
            long free = VmPaths.FreeBytes(dir);
            if (free >= 0)
            {
                double gb = free / 1073741824.0;
                string root = Path.GetPathRoot(dir);
                if (gb < 3)
                {
                    AppendBigRedWarning(string.Format("✗ Ổ {0} chỉ còn {1:0.0} GB trống — macOS sẽ treo hoặc hỏng ổ ảo khi ổ thật đầy.\nCách sửa: giải phóng ổ {0} (nên trống ít nhất 10 GB).", root, gb),
                                        string.Format("✗ Drive {0} has only {1:0.0} GB free — macOS hangs or corrupts its disk when the real drive fills up.\nFix: free space on {0} (10 GB+ recommended).", root, gb));
                    return false;
                }
                if (installing && gb < 40)
                    AppendLog(string.Format("  ⚠ Ổ {0} chỉ còn {1:0} GB trống, cài macOS cần khoảng 40 GB — có thể đầy giữa chừng.\n", root, gb),
                              string.Format("  ⚠ Drive {0} has only {1:0} GB free; installing macOS needs about 40 GB — it may fill up midway.\n", root, gb), MacTheme.Amber);
                else if (gb < 10)
                    AppendLog(string.Format("  ⚠ Ổ {0} chỉ còn {1:0.0} GB trống.\n", root, gb), string.Format("  ⚠ Drive {0} has only {1:0.0} GB free.\n", root, gb), MacTheme.Amber);
                else
                    AppendLog(string.Format("  ✓ Ổ {0} còn trống {1:0} GB\n", root, gb), string.Format("  ✓ Drive {0}: {1:0} GB free\n", root, gb), MacTheme.Green);
            }

            // 7) RAM actually available right now
            try
            {
                var ci = new Microsoft.VisualBasic.Devices.ComputerInfo();
                double availGb = ci.AvailablePhysicalMemory / 1073741824.0;
                if (availGb + 1 < _cfg.RamGB)
                    AppendLog(string.Format("  ⚠ RAM trống hiện chỉ còn {0:0.0} GB mà máy ảo xin {1} GB → Windows phải dùng pagefile, máy có thể chậm hoặc QEMU báo thiếu bộ nhớ. Nên đóng bớt app hoặc bấm '✦ Tối ưu'.\n", availGb, _cfg.RamGB),
                              string.Format("  ⚠ Only {0:0.0} GB RAM free but the VM asks for {1} GB → Windows will page, things may crawl or QEMU may run out of memory. Close apps or click '✦ Optimal'.\n", availGb, _cfg.RamGB), MacTheme.Amber);
                else
                    AppendLog(string.Format("  ✓ RAM trống {0:0.0} GB (máy ảo dùng {1} GB)\n", availGb, _cfg.RamGB),
                              string.Format("  ✓ {0:0.0} GB RAM free (VM uses {1} GB)\n", availGb, _cfg.RamGB), MacTheme.Green);
            }
            catch { }
            return true;
        }

        // Runs `reims-ctl start`, waits for this VM's QEMU (by PID from reims-ctl), and explains a failed start.
        private void LaunchAndWatch()
        {
            string name = _cfg.VmName;
            var startDone = new ManualResetEventSlim(false);
            int startExit = int.MinValue;
            List<string> startLines = new List<string>();
            RunStreamingCommand(_reimsCtl, "start " + name, "Khởi chạy macOS (SDL3 + Vulkan Metal 3)", "Start macOS (SDL3 + Vulkan Metal 3)",
                (code, lines) => { startLines = lines; startExit = code; startDone.Set(); });
            WatchAgentAfterStart();

            Task.Run(() =>
            {
                int pid = -1;
                try
                {
                    DateTime t0 = DateTime.UtcNow;
                    while ((DateTime.UtcNow - t0).TotalSeconds < 90)
                    {
                        string st; int p;
                        if (GetVmRuntime(name, out st, out p) && p > 0 && IsRunningState(st)) { pid = p; break; }
                        if (startDone.IsSet && startExit != 0) break;
                        Thread.Sleep(2000);
                    }
                }
                catch { }
                finally { EndVmOp(); }

                if (pid <= 0)
                {
                    startDone.Wait(5000);
                    if (startDone.IsSet && startExit != 0)
                        AppendBigRedWarning("✗ KHÔNG KHỞI ĐỘNG ĐƯỢC MÁY ẢO — reims-ctl start báo lỗi (mã thoát " + startExit + "). Nguyên nhân & cách sửa ngay bên dưới:",
                                            "✗ THE VM DID NOT START — reims-ctl start failed (exit " + startExit + "). Cause & fix right below:");
                    else
                        AppendBigRedWarning("✗ Đã chờ 90 giây mà QEMU vẫn chưa chạy. Nguyên nhân & cách sửa ngay bên dưới:",
                                            "✗ Waited 90 seconds and QEMU is still not running. Cause & fix right below:");
                    DiagnoseLaunchFailure(startLines);
                    return;
                }

                AppendLog(string.Format("[✓] QEMU đã chạy (PID {0}). Cửa sổ macOS sẽ hiện trong giây lát.\n", pid),
                          string.Format("[✓] QEMU is running (PID {0}). The macOS window appears shortly.\n", pid), MacTheme.Green);
                ApplyPCorePinning(pid);

                // QEMU that dies within 45 s is a failed start (WHPX/GPU/firmware), not a user shutdown
                DateTime launched = DateTime.UtcNow;
                bool died = false;
                try { using (var proc = Process.GetProcessById(pid)) died = proc.WaitForExit(45000); }
                catch (ArgumentException) { died = true; }
                catch { }
                if (died)
                {
                    int secs = Math.Max(1, (int)(DateTime.UtcNow - launched).TotalSeconds);
                    AppendBigRedWarning(string.Format("✗ QEMU ĐÃ TẮT SAU {0} GIÂY — máy ảo bị crash lúc khởi động. Nguyên nhân & cách sửa ngay bên dưới:", secs),
                                        string.Format("✗ QEMU EXITED AFTER {0} SECONDS — the VM crashed while starting. Cause & fix right below:", secs));
                    startDone.Wait(3000);
                    DiagnoseLaunchFailure(startLines);
                }
            });
        }

        private void DiagnoseLaunchFailure(List<string> startLines)
        {
            string name = _cfg.VmName;
            var all = new List<string>();
            if (startLines != null) all.AddRange(startLines);
            var lg = RunReims("logs " + name + " -n 150", 20000, false);
            var errLines = new List<string>();
            foreach (var l in lg.Snapshot())
            {
                if (l.IndexOf("rt-diag", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("degradation counts", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                all.Add(l);
                if (Regex.IsMatch(l, @"error|fail|cannot|could not|unable|denied|panic|abort|whpx|accel|vulkan|VK_|out of memory", RegexOptions.IgnoreCase))
                    errLines.Add(l.Trim().Length > 220 ? l.Trim().Substring(0, 220) + "..." : l.Trim());
            }
            if (errLines.Count > 0)
            {
                string tail = string.Join("\n    ", errLines.Skip(Math.Max(0, errLines.Count - 12)).ToArray());
                AppendLog("  Dòng lỗi trong log QEMU (reims-ctl logs):\n    " + tail + "\n", "  Error lines in the QEMU log (reims-ctl logs):\n    " + tail + "\n", MacTheme.Amber);
            }

            var adv = ErrorAdvisor.MatchAll(all);
            bool whpxPrinted = false;
            if (adv.Count == 0 || adv.Any(a => a.Key == "whpx"))
            {
                // WHPX can stop between the pre-check and QEMU's start; recheck with the full report
                var w = WhpxProbe.Check(true);
                _whpx = w;
                try { BeginInvoke(new Action(RefreshStatusPills)); } catch { }
                if (!w.Ready)
                {
                    adv.RemoveAll(a => a.Key == "whpx");
                    AppendLog(w.Report(false), w.Report(true), MacTheme.Red);
                    AppendLog("  ➜ LỖI: " + w.ShortVi + " " + w.ReasonVi + "\n  ➜ CÁCH SỬA: " + w.FixVi + "\n",
                              "  ➜ ERROR: " + w.ShortEn + " " + w.ReasonEn + "\n  ➜ FIX: " + w.FixEn + "\n", Color.FromArgb(255, 140, 110));
                    whpxPrinted = true;
                }
                else if (adv.Any(a => a.Key == "whpx"))
                    AppendLog("  (Kiểm tra lại: WHPX vẫn đang chạy bình thường. Lỗi tăng tốc lúc này thường do VBS / Memory Integrity đang bật, hoặc một phần mềm ảo hóa khác (VMware, VirtualBox, BlueStacks, LDPlayer, Nox) đang chạy. Tắt chúng rồi thử lại.)\n",
                              "  (Rechecked: WHPX is still running. An accelerator error now usually means VBS / Memory Integrity, or another hypervisor app (VMware, VirtualBox, BlueStacks, LDPlayer, Nox) is running. Close them and retry.)\n", MacTheme.Amber);
            }
            if (adv.Count > 0 || !whpxPrinted) ShowAdvice(adv, all);
            AppendLog("  ➜ Cần gửi lỗi cho HauTranVN: mở CMD, chạy 'reims-ctl report " + name + "' (đóng gói log vào thư mục Downloads) rồi gửi file zip đó.\n",
                      "  ➜ To report it to HauTranVN: open CMD, run 'reims-ctl report " + name + "' (zips the logs into Downloads) and send that zip.\n", MacTheme.TextSecondary);
        }

        private void ApplyPCorePinning(int pid = -1)
        {
            if (!_cfg.PinPCores)
            {
                AppendLog("[P-Core Pinning] Đang tắt (QEMU dùng toàn bộ luồng CPU được cấp).\n",
                          "[P-Core Pinning] Disabled (QEMU schedules across all allocated host threads).\n", MacTheme.TextSecondary);
                return;
            }
            if (pid <= 0)
            {
                string st; int p;
                if (GetVmRuntime(_cfg.VmName, out st, out p) && p > 0) pid = p;
            }
            var targets = new List<Process>();
            try
            {
                if (pid > 0) { try { targets.Add(Process.GetProcessById(pid)); } catch { } }
                else targets.AddRange(Process.GetProcessesByName("qemu-system-x86_64"));
                if (targets.Count == 0)
                {
                    AppendLog("[P-Core Pinning] Máy ảo chưa chạy nên chưa ghim được.\n", "[P-Core Pinning] The VM is not running yet.\n", MacTheme.Amber);
                    return;
                }
                bool isHybrid = (_host != null && _host.ECores > 0 && _host.PCoreMask > 0);
                int totalThreads = Environment.ProcessorCount;
                ulong allMask = (totalThreads > 0 && totalThreads < 64) ? ((1UL << totalThreads) - 1UL) : 0x0FFFFFFFUL;
                bool usePCoreMask = isHybrid && _cfg.Cores <= _host.PThreads;
                ulong mask = usePCoreMask ? _host.PCoreMask : allMask;
                foreach (var proc in targets)
                {
                    try
                    {
                        if (usePCoreMask) proc.ProcessorAffinity = (IntPtr)(long)mask;
                        proc.PriorityClass = ProcessPriorityClass.High;
                        AppendLog(
                            usePCoreMask
                                ? string.Format("[CPU Tuning] Đã ghim PID {0} vào P-Core (mask 0x{1:X}) + High Priority.\n", proc.Id, mask)
                                : string.Format("[CPU Tuning] Đã đặt High Priority cho PID {0}.\n", proc.Id),
                            usePCoreMask
                                ? string.Format("[CPU Tuning] Pinned PID {0} to P-Cores (mask 0x{1:X}) + High Priority.\n", proc.Id, mask)
                                : string.Format("[CPU Tuning] Set High Priority on PID {0}.\n", proc.Id), MacTheme.Green);
                    }
                    catch (Exception ex)
                    {
                        AppendLog("[CPU Tuning] Không ghim được PID " + proc.Id + ": " + ex.Message + "\n", "[CPU Tuning] Could not pin PID " + proc.Id + ": " + ex.Message + "\n", MacTheme.Amber);
                    }
                }
            }
            finally { foreach (var p in targets) { try { p.Dispose(); } catch { } } }
        }

        private void InstallReimsEngine()
        {
            SaveConfig();
            string qemuExe = Path.Combine(VmPaths.DataDir, @"qemu\current\bin\qemu-system-x86_64.exe");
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

        private string VmDirPath()
        {
            return VmPaths.VmDir(_cfg.VmName);
        }

        private bool IsInstallerAttached()
        {
            try
            {
                string vmToml = Path.Combine(VmDirPath(), "vm.toml");
                if (!File.Exists(vmToml)) return false;
                foreach (string line in File.ReadAllLines(vmToml))
                    if (line.TrimStart().StartsWith("installer ") || line.TrimStart().StartsWith("installer=")) return true;
            }
            catch { }
            return false;
        }

        // reims-util names a full offline installer "...-offline-installer.img". It boots into macOS
        // Recovery, but it installs from Terminal (app gõ script qua QMP, xem QmpTyper.OfflineInstallScript):
        // Recovery's "Reinstall macOS" ignores the offline package and downloads macOS from Apple.
        // v2.3.1: VM đang chạy và đang gắn bộ cài có thể là bản Full Offline → cho phép app tự gõ lệnh cài.
        private bool OfflineTypeMode()
        {
            if (!IsQemuRunning() || !IsInstallerAttached()) return false;
            return IsOfflineInstallerAttached() || _cfg.InstallSource == "offline" || _cfg.InstallSource == "local_installer";
        }

        private bool _typingOffline;
        // Terminal trong Recovery hay mất chữ khi gõ tay qua cửa sổ VM (nhất là khi bật Unikey/EVKey)
        // và không dán được từ Windows → app gửi từng phím qua QMP thẳng vào bàn phím ảo của QEMU.
        private void TypeOfflineInstallCommand()
        {
            if (_typingOffline) return;
            var ok = MessageBox.Show(this,
                Tr("Trước khi bấm OK, trong cửa sổ macOS:\n\n" +
                   "1) Disk Utility: Erase ổ 'QEMU HARDDISK Media' LỚN NHẤT → APFS, tên 'Macintosh HD' → thoát Disk Utility.\n" +
                   "2) Menu trên cùng 'Utilities' → 'Terminal' (cửa sổ Terminal đang mở).\n\n" +
                   "Bấm OK, app sẽ tự gõ lệnh:\n  " + QmpTyper.OfflineInstallCommand + "\n(chỉ mất ~4 giây, không cần mạng, không dùng nút Reinstall macOS).",
                   "Before clicking OK, in the macOS window:\n\n" +
                   "1) Disk Utility: Erase the LARGEST 'QEMU HARDDISK Media' → APFS named 'Macintosh HD' → quit Disk Utility.\n" +
                   "2) Top menu 'Utilities' → 'Terminal' (Terminal window open).\n\n" +
                   "Click OK and the app types:\n  " + QmpTyper.OfflineInstallCommand + "\n(takes ~4 seconds, no network needed, skips Reinstall macOS)."),
                Tr("Gõ lệnh cài macOS Offline", "Type offline install command"), MessageBoxButtons.OKCancel, MessageBoxIcon.Information);
            if (ok != DialogResult.OK) return;
            _typingOffline = true;
            _btnStep4Tools.Enabled = false;
            _btnStep4Tools.Text = Tr("⌨ Đang gõ (~4s)...", "⌨ Typing (~4s)...");
            _btnStep4Tools.Invalidate();
            string vmDir = VmDirPath();
            string vmName = _cfg.VmName;
            AppendLog("[Cài Offline] Đang gõ '" + QmpTyper.OfflineInstallCommand + "' vào Terminal (~4 giây)…\n",
                      "[Offline install] Typing '" + QmpTyper.OfflineInstallCommand + "' into Terminal (~4 sec)…\n", MacTheme.Teal);
            Task.Run(() =>
            {
                string err = QmpTyper.TypeLine(vmDir, vmName, QmpTyper.OfflineInstallCommand, true);
                BeginInvoke((Action)(() =>
                {
                    _typingOffline = false;
                    _btnStep4Tools.Enabled = true;
                    RefreshStatusPills();
                    if (err == null)
                        AppendLog("[Cài Offline] ✓ Đã gõ xong. Terminal sẽ hiện 1/3 Giải nén app từ gói cài → 2/3 Chép gói cài (vài phút) → 3/3 Chạy trình cài; sau đó máy ảo tự khởi động lại vào trình cài. Đừng tắt máy ảo.\n" +
                                  "  • 'LOI: khong thay .../InstallAssistant.pkg' → máy ảo không gắn bản Offline (đang là Online Recovery): dùng 'Reinstall macOS' (cần mạng) hoặc '♻ Cài lại macOS' chọn 'Tải Full Offline'.\n" +
                                  "  • 'LOI: chua Erase o dia' → vào Disk Utility Erase ổ lớn nhất thành APFS tên 'Macintosh HD', rồi bấm nút này lần nữa.\n" +
                                  "  • 'LOI: chep that bai' → ổ ảo không đủ chỗ: '♻ Cài lại macOS' với ổ lớn hơn.\n" +
                                  "  • 'No such file .../MACVM_SETUP/...' → chạy lại bộ cài Setup.exe mới để cập nhật đĩa MACVM_SETUP.\n" +
                                  "  • startosinstall báo lỗi → chụp màn hình Terminal gửi người hỗ trợ (khoan tắt VM).\n",
                                  "[Offline install] ✓ Typed. Terminal shows 1/3 extract matching app → 2/3 copy package (minutes) → 3/3 start installer; then the VM restarts into the installer. Don't shut the VM down.\n" +
                                  "  • 'LOI: khong thay .../InstallAssistant.pkg' → no offline installer attached (Online Recovery): use 'Reinstall macOS' (network) or '♻ Reinstall macOS' with 'Full Offline'.\n" +
                                  "  • 'LOI: chua Erase o dia' → erase the largest disk as APFS 'Macintosh HD' in Disk Utility, then click this button again.\n" +
                                  "  • 'LOI: chep that bai' → virtual disk too small: '♻ Reinstall macOS' with a bigger disk.\n" +
                                  "  • 'No such file .../MACVM_SETUP/...' → re-run the new Setup.exe to update the MACVM_SETUP disc.\n" +
                                  "  • startosinstall errors → send a screenshot of Terminal to support before stopping the VM.\n", MacTheme.Green);
                    else
                        AppendLog("[Cài Offline] ✗ Không gõ được: " + err + "\n", "[Offline install] ✗ Could not type: " + err + "\n", MacTheme.Red);
                }));
            });
        }

        private bool IsOfflineInstallerAttached()
        {
            try
            {
                string vmDir = VmDirPath();
                string vmToml = Path.Combine(vmDir, "vm.toml");
                if (!File.Exists(vmToml)) return false;
                foreach (string line in File.ReadAllLines(vmToml))
                {
                    string t = line.TrimStart();
                    if (!t.StartsWith("installer ") && !t.StartsWith("installer=")) continue;
                    if (t.IndexOf("offline-installer", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    // Also detect local/renamed offline installers or reims-ctl's copied installer.img by size:
                    // Online Recovery is ~0.7–1.2 GB, whereas any Full Offline installer is ~13–20 GB (>= 4 GB).
                    int eq = t.IndexOf('=');
                    if (eq > 0)
                    {
                        string val = t.Substring(eq + 1).Trim();
                        if (val.Length >= 2 && ((val[0] == '"' && val[val.Length - 1] == '"') || (val[0] == '\'' && val[val.Length - 1] == '\'')))
                            val = val.Substring(1, val.Length - 2);
                        val = val.Replace(@"\\", @"\");
                        if (!string.IsNullOrEmpty(val))
                        {
                            string fullPath = Path.IsPathRooted(val) ? val : Path.Combine(vmDir, val);
                            if (File.Exists(fullPath) && new FileInfo(fullPath).Length >= 4L * 1073741824L) return true;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        // Ejects the installer in the background when macOS is installed. agentConfirmed = MacVM Tools
        // has talked to us from inside the guest, which only happens in an installed macOS.
        private void TryAutoEjectInstaller(bool agentConfirmed)
        {
            if (!File.Exists(_reimsCtl) || !IsInstallerAttached()) return;
            if (Interlocked.CompareExchange(ref _autoEjectBusy, 1, 0) != 0) return;
            Task.Run(() =>
            {
                try { AutoEjectInstallerCore(agentConfirmed); }
                finally { Interlocked.Exchange(ref _autoEjectBusy, 0); }
            });
        }

        // Synchronous: decides and ejects. Returns true if the installer was taken out.
        // Without Tools' confirmation it only acts while the VM is off and the disk holds a finished install.
        private bool AutoEjectInstallerCore(bool agentConfirmed)
        {
            lock (_reimsCfgLock) // re-entrant with RunReimsSync; stops two callers ejecting twice
            {
            if (!File.Exists(_reimsCtl) || !IsInstallerAttached()) return false;
            if ((DateTime.UtcNow - _autoEjectLastFailUtc).TotalMinutes < 5) return false; // don't retry-spam the log
            long diskBytes = 0;
            try
            {
                string disk = Path.Combine(VmDirPath(), "disk.qcow2");
                if (File.Exists(disk)) diskBytes = new FileInfo(disk).Length;
            }
            catch { }
            bool vmRunning = IsQemuRunning();
            bool isOffline = IsOfflineInstallerAttached() || _cfg.InstallSource == "offline" || _cfg.InstallSource == "local_installer";
            long minBytes = isOffline ? AutoEjectMinOfflineDiskBytes : AutoEjectMinDiskBytes;
            bool installed = agentConfirmed || (!vmRunning && diskBytes >= minBytes);
            if (!installed) return false;

            AppendLog(string.Format("\n>>> [Tự tháo đĩa cài] macOS đã cài xong ({0}) → tháo đĩa cài đặt...\n",
                          agentConfirmed ? "MacVM Tools đã kết nối" : "ổ VM " + FormatBytes(diskBytes)),
                      string.Format("\n>>> [Auto-eject] macOS is installed ({0}) → ejecting the installer...\n",
                          agentConfirmed ? "MacVM Tools connected" : "VM disk " + FormatBytes(diskBytes)), MacTheme.Blue);
            if (RunReimsSync("eject " + _cfg.VmName) != 0)
            {
                _autoEjectLastFailUtc = DateTime.UtcNow;
                AppendLog("[Tự tháo đĩa cài] Không tháo được, xem lỗi reims-ctl ở trên. App sẽ thử lại sau 5 phút hoặc ở lần khởi động tới.\n",
                          "[Auto-eject] Failed, see the reims-ctl error above. Retrying in 5 minutes or at the next start.\n", MacTheme.Red);
                return false;
            }
            // The network (if the offline install turned it off) and the NVMe controller are switched on
            // by StartVm right before the next start, in sequence with the other settings.
            AppendLog(vmRunning
                          ? "[Tự tháo đĩa cài] Xong. Đĩa cài sẽ được bỏ ở lần khởi động tới; mạng và NVMe cũng bật lúc đó.\n"
                          : "[Tự tháo đĩa cài] Xong. Mạng và NVMe sẽ bật ở lần khởi động tới.\n",
                      vmRunning
                          ? "[Auto-eject] Done. The installer is dropped at the next start; network and NVMe switch on then too.\n"
                          : "[Auto-eject] Done. Network and NVMe switch on at the next start.\n", MacTheme.Green);
            try
            {
                if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(() => { RefreshStatusPills(); RefreshProgressStripIdle(); }));
            }
            catch { }
            return true;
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
            // No longer wired to a button (auto-eject replaced it). Kept sequential: running eject and
            // set --network side by side is what corrupted vm.toml in v2.3.
            Task.Run(() =>
            {
                if (RunReimsSync("eject " + _cfg.VmName) == 0)
                    RunReimsSync("set " + _cfg.VmName + " --network true");
            });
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

        // v2.3.1 (B1): the share server only listens on 127.0.0.1, but any web page open in a Windows browser
        // could still call it (write the clipboard / drop files) and, through DNS rebinding, read it back.
        // macOS reaches it as http://10.0.2.2:18765 with curl (no Origin, no Sec-Fetch-*), and its drop page
        // is same-origin — so: accept only our own Host names, and refuse cross-site browser requests.
        private bool IsTrustedShareRequest(HttpListenerRequest req)
        {
            return ClipBridge.IsTrustedRequest(req, _sharePort);
        }

        private void HandleDropRequest(HttpListenerContext ctx)
        {
            var req = ctx.Request;
            var res = ctx.Response;
            try
            {
                if (!IsTrustedShareRequest(req))
                {
                    res.StatusCode = 403;
                    SendHttp(res, "forbidden", "text/plain");
                    return;
                }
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

        private bool AttachToolsDiskAndSmbios()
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

            if (parts.Count == 0) return true;
            return RunStep("Gắn đĩa MacVM Tools + SMBIOS RAM/CPU", "Attach MacVM Tools disk + SMBIOS RAM/CPU",
                "set " + _cfg.VmName + " --extra-args \"" + string.Join(" ", parts.ToArray()) + "\"");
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
                    Text = Tr("v2.3.1 · Bản cài đặt Offline đầy đủ các bản vá", "v2.3.1 · Offline Full Patch Edition"),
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
                        "• Đóng gói Windows, bản vá Blender/C4D/Photoshop Metal, HiDPI Retina, nhập file macOS offline, thanh theo dõi tiến trình trực tiếp & MacVMStudio by HauTranVN (v2.3.1).",
                        "Special thanks to the open-source authors and projects powering this stack:\n\n" +
                        "• steelbrain — creator of reims-vgpu & metal2vulkan\n" +
                        "  (https://github.com/steelbrain/reims-vgpu · Metal 3 → Vulkan 1.4 vGPU & reims-ctl)\n\n" +
                        "• QEMU Project — qemu-system-x86_64 & WHPX hypervisor backend\n\n" +
                        "• Acidanthera — OpenCorePkg, Lilu & RestrictEvents\n\n" +
                        "• Windows installer, Blender/C4D/Photoshop Metal patches, HiDPI Retina, offline macOS image import, live progress monitor & MacVMStudio by HauTranVN (v2.3.1).")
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
<footer>MacVMStudio by HauTranVN (v2.3.1) &middot; Powered by reims-vgpu, QEMU &amp; OpenCore</footer>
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
                // v2.3.1: tell the user instead of failing silently
                try
                {
                    MessageBox.Show("MacVMStudio gặp lỗi / hit an error:\n\n" + e.Exception.Message + "\n\nChi tiết đã lưu ở / Details saved to crash.log",
                        "MacVMStudio", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch { }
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
