using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MacVMStudioSetup
{
    internal sealed class SubStream : Stream
    {
        private readonly Stream _base;
        private readonly long _offset;
        private readonly long _length;
        private long _pos;

        public SubStream(Stream baseStream, long offset, long length)
        {
            _base = baseStream;
            _offset = offset;
            _length = length;
            _pos = 0;
            _base.Seek(_offset, SeekOrigin.Begin);
        }

        public override bool CanRead { get { return true; } }
        public override bool CanSeek { get { return true; } }
        public override bool CanWrite { get { return false; } }
        public override long Length { get { return _length; } }
        public override long Position
        {
            get { return _pos; }
            set { Seek(value, SeekOrigin.Begin); }
        }

        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count)
        {
            long rem = _length - _pos;
            if (rem <= 0) return 0;
            if (count > rem) count = (int)rem;
            if (_base.Position != _offset + _pos) _base.Seek(_offset + _pos, SeekOrigin.Begin);
            int n = _base.Read(buffer, offset, count);
            _pos += n;
            return n;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            long target = origin == SeekOrigin.Begin ? offset
                        : origin == SeekOrigin.Current ? _pos + offset
                        : _length + offset;
            if (target < 0) target = 0;
            if (target > _length) target = _length;
            _pos = target;
            _base.Seek(_offset + _pos, SeekOrigin.Begin);
            return _pos;
        }

        public override void SetLength(long value) { throw new NotSupportedException(); }
        public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
    }

    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(16, 17, 21);
        public static readonly Color Header = Color.FromArgb(21, 22, 27);
        public static readonly Color Card = Color.FromArgb(24, 26, 32);
        public static readonly Color Border = Color.FromArgb(40, 44, 56);
        public static readonly Color Blue = Color.FromArgb(28, 126, 255);
        public static readonly Color Indigo = Color.FromArgb(98, 96, 234);
        public static readonly Color Green = Color.FromArgb(46, 209, 102);
        public static readonly Color Amber = Color.FromArgb(255, 169, 36);
        public static readonly Color Red = Color.FromArgb(245, 76, 70);
        public static readonly Color Text = Color.FromArgb(238, 241, 248);
        public static readonly Color Muted = Color.FromArgb(146, 154, 172);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public static void ApplyDarkTitle(IntPtr h)
        {
            try
            {
                int dark = 1;
                if (DwmSetWindowAttribute(h, 20, ref dark, sizeof(int)) != 0)
                    DwmSetWindowAttribute(h, 19, ref dark, sizeof(int));
                int cap = (Header.B << 16) | (Header.G << 8) | Header.R;
                DwmSetWindowAttribute(h, 35, ref cap, sizeof(int));
            }
            catch { }
        }

        public static GraphicsPath Rounded(Rectangle r, int rad)
        {
            var p = new GraphicsPath();
            int d = Math.Max(2, rad * 2);
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    internal class FlatBtn : Control
    {
        public Color Fill = Theme.Blue;
        public Color Border = Color.Transparent;
        private bool _hover, _down;
        public FlatBtn()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = Color.White;
            Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold);
            Cursor = Cursors.Hand;
        }
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            int d = !Enabled ? -40 : _down ? -20 : _hover ? 16 : 0;
            Color bg = Color.FromArgb(
                Math.Max(0, Math.Min(255, Fill.R + d)),
                Math.Max(0, Math.Min(255, Fill.G + d)),
                Math.Max(0, Math.Min(255, Fill.B + d)));
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var p = Theme.Rounded(r, 8))
            using (var b = new SolidBrush(bg))
            {
                e.Graphics.FillPath(b, p);
                if (Border != Color.Transparent)
                    using (var pen = new Pen(Border, 1f)) e.Graphics.DrawPath(pen, p);
            }
            TextRenderer.DrawText(e.Graphics, Text, Font, r, Enabled ? ForeColor : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    internal class LogoBadge : Control
    {
        public LogoBadge()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            Size = new Size(44, 44);
            BackColor = Color.Transparent;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var p = Theme.Rounded(r, 10))
            using (var br = new LinearGradientBrush(r, Theme.Blue, Theme.Indigo, 45f))
                e.Graphics.FillPath(br, p);
            using (var f = new Font("Segoe UI Semibold", 17f, FontStyle.Bold))
                TextRenderer.DrawText(e.Graphics, "M", f, r, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    internal class DarkProgress : Control
    {
        private int _val;
        public int Value { get { return _val; } set { _val = Math.Max(0, Math.Min(100, value)); Invalidate(); } }
        public DarkProgress()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Theme.Bg;
            Size = new Size(560, 12);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var p = Theme.Rounded(r, 6))
            using (var bg = new SolidBrush(Color.FromArgb(42, 42, 50)))
                e.Graphics.FillPath(bg, p);
            if (_val > 0)
            {
                int fw = Math.Max(10, (int)(Width * (_val / 100.0)));
                var fr = new Rectangle(0, 0, Math.Min(Width - 1, fw), Height - 1);
                using (var fp = Theme.Rounded(fr, 6))
                using (var br = new LinearGradientBrush(r, Theme.Blue, Theme.Green, 0f))
                    e.Graphics.FillPath(br, fp);
            }
        }
    }

    internal class DarkCheckBox : CheckBox
    {
        private bool _hover;
        public DarkCheckBox()
        {
            AutoSize = false;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Cursor = Cursors.Hand;
        }
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
            base.OnEnabledChanged(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var bg = new SolidBrush(Theme.Bg))
                e.Graphics.FillRectangle(bg, ClientRectangle);

            int boxSize = 15;
            int boxY = (Height - boxSize) / 2;
            var box = new Rectangle(1, boxY, boxSize, boxSize);

            Color fill, border, checkCol;
            if (Checked)
            {
                fill = Enabled ? Theme.Blue : Color.FromArgb(46, 92, 148);
                border = fill;
                checkCol = Enabled ? Color.White : Color.FromArgb(205, 215, 230);
            }
            else
            {
                fill = Enabled ? Color.FromArgb(34, 34, 42) : Color.FromArgb(28, 28, 34);
                border = !Enabled ? Color.FromArgb(72, 72, 84) : (_hover ? Theme.Blue : Color.FromArgb(108, 108, 122));
                checkCol = Color.Transparent;
            }

            using (var path = Theme.Rounded(box, 3))
            using (var fb = new SolidBrush(fill))
            using (var bp = new Pen(border, 1.2f))
            {
                e.Graphics.FillPath(fb, path);
                e.Graphics.DrawPath(bp, path);
            }

            if (Checked)
            {
                using (var pen = new Pen(checkCol, 2f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    e.Graphics.DrawLines(pen, new[]
                    {
                        new Point(box.X + 3, box.Y + 8),
                        new Point(box.X + 6, box.Y + 11),
                        new Point(box.X + 12, box.Y + 4)
                    });
                }
            }

            var textRect = new Rectangle(box.Right + 8, 0, Math.Max(1, Width - box.Right - 8), Height);
            Color textColor = Enabled ? Theme.Text : Theme.Muted;
            TextRenderer.DrawText(e.Graphics, Text, Font, textRect, textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    public static class InstallerCore
    {
        public const string AppDisplayName = "MacVMStudio by HauTranVN";
        public const string AppVersion = "2.3.1";
        public const string Magic = "MVMSFX23";

        [DllImport("WinHvPlatform.dll")]
        private static extern int WHvGetCapability(int CapabilityCode, out long CapabilityBuffer, uint CapabilityBufferSizeInBytes, out uint WrittenSizeInBytes);

        public static bool IsWhpxActiveFast()
        {
            try
            {
                long val;
                uint written;
                int hr = WHvGetCapability(0, out val, 8, out written);
                return hr == 0 && (val & 1) != 0;
            }
            catch { return false; }
        }

        // v2.3.1: 1 = the hypervisor REALLY runs (WHPX API, what QEMU needs);
        //         3 = feature installed but the hypervisor is not running (restart / VT-x in BIOS / bcdedit Off);
        //         otherwise the WMI InstallState (2 = not installed).
        public const int WhpxInstalledNotRunning = 3;
        public static int GetWhpxState()
        {
            if (IsWhpxActiveFast()) return 1;
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT InstallState FROM Win32_OptionalFeature WHERE Name='HypervisorPlatform'"))
                {
                    foreach (ManagementObject o in s.Get())
                    {
                        int st = Convert.ToInt32(o["InstallState"] ?? 2);
                        return st == 1 ? WhpxInstalledNotRunning : st;
                    }
                }
            }
            catch { }
            return 2;
        }

        public static long FindPayloadOffset(FileStream fs)
        {
            if (fs.Length < 16) throw new Exception("File bo cai khong hop le (thieu du lieu nen).");
            fs.Seek(-16, SeekOrigin.End);
            byte[] tail = new byte[16];
            fs.Read(tail, 0, 16);
            string sig = Encoding.ASCII.GetString(tail, 8, 8);
            if (sig != Magic) throw new Exception("Khong tim thay goi cai dat nhung trong file .exe (magic mismatch).");
            long off = BitConverter.ToInt64(tail, 0);
            if (off <= 0 || off >= fs.Length - 16) throw new Exception("Vi tri du lieu bo cai khong hop le.");
            return off;
        }

        public static bool RunInstall(
            string exePath,
            bool enableWhpx,
            bool createShortcuts,
            string testHomeOverride,
            Action<int, string> onProgress,
            out bool whpxEnabledNow,
            out bool rebootRecommended,
            out string installedExePath,
            bool isEn = false)
        {
            Func<string, string, string> tr = (vi, en) => isEn ? en : vi;
            bool isTest = !string.IsNullOrEmpty(testHomeOverride);
            string userHome = isTest ? testHomeOverride : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string localAppData = isTest ? Path.Combine(testHomeOverride, "LocalAppData") : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appDir = Path.Combine(localAppData, AppDisplayName);
            string cargoBin = Path.Combine(userHome, @".cargo\bin");
            string reimsData = Path.Combine(userHome, @".local\share\reims-ctl");
            string shareDir = isTest ? Path.Combine(testHomeOverride, "MacVM-Share") : @"C:\MacVM-Share";

            installedExePath = Path.Combine(appDir, "MacVMStudio.exe");
            whpxEnabledNow = (GetWhpxState() == 1);
            rebootRecommended = false;

            onProgress(2, tr("[1/5] Đang kiểm tra tiến trình đang chạy...", "[1/5] Checking running processes..."));
            if (!isTest)
            {
                if (Process.GetProcessesByName("qemu-system-x86_64").Length > 0)
                    throw new Exception(tr(
                        "Máy ảo macOS đang chạy (qemu-system-x86_64). Hãy Dừng VM trước khi cài đặt.",
                        "macOS VM is currently running (qemu-system-x86_64). Please stop the VM before installing."));
                foreach (var p in Process.GetProcessesByName("MacVMStudio"))
                {
                    try { p.Kill(); p.WaitForExit(3000); } catch { }
                }
            }

            Directory.CreateDirectory(appDir);
            Directory.CreateDirectory(cargoBin);
            Directory.CreateDirectory(Path.Combine(reimsData, "qemu"));
            Directory.CreateDirectory(Path.Combine(reimsData, "prebuilt"));
            Directory.CreateDirectory(shareDir);

            string qemuBuildName = null;
            string commitText = "bef77deaf+macvm-patches-20261128";
            string keepCfgPath = Path.Combine(appDir, "macvm-studio.cfg");

            onProgress(6, tr("[2/5] Đang giải nén ứng dụng & Engine Reims-vGPU đã vá...", "[2/5] Extracting application & patched Reims-vGPU Engine..."));
            using (var fs = new FileStream(exePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                long offset = FindPayloadOffset(fs);
                long payloadLen = fs.Length - 16 - offset;
                using (var sub = new SubStream(fs, offset, payloadLen))
                using (var zip = new ZipArchive(sub, ZipArchiveMode.Read))
                {
                    int total = Math.Max(1, zip.Entries.Count);
                    int idx = 0;
                    foreach (var entry in zip.Entries)
                    {
                        idx++;
                        string name = entry.FullName.Replace('\\', '/').TrimStart('/');
                        if (string.IsNullOrEmpty(name) || name.EndsWith("/")) continue;

                        string targetPath = null;
                        if (name.StartsWith("app/", StringComparison.OrdinalIgnoreCase))
                        {
                            string rel = name.Substring(4);
                            if (string.Equals(rel, "macvm-studio.cfg", StringComparison.OrdinalIgnoreCase) && File.Exists(keepCfgPath))
                                continue;
                            targetPath = Path.Combine(appDir, rel.Replace('/', Path.DirectorySeparatorChar));
                        }
                        else if (name.StartsWith("engine-bundle/", StringComparison.OrdinalIgnoreCase))
                        {
                            string rel = name.Substring("engine-bundle/".Length);
                            if (string.Equals(rel, "reims-ctl.exe", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(rel, "reims-util.exe", StringComparison.OrdinalIgnoreCase))
                            {
                                targetPath = Path.Combine(cargoBin, rel);
                            }
                            else if (string.Equals(rel, "COMMIT.txt", StringComparison.OrdinalIgnoreCase))
                            {
                                using (var sr = new StreamReader(entry.Open(), Encoding.UTF8))
                                    commitText = sr.ReadToEnd().Trim();
                                continue;
                            }
                            else if (rel.StartsWith("qemu/", StringComparison.OrdinalIgnoreCase))
                            {
                                string subRel = rel.Substring(5);
                                int slash = subRel.IndexOf('/');
                                if (slash > 0 && qemuBuildName == null)
                                    qemuBuildName = subRel.Substring(0, slash);
                                targetPath = Path.Combine(reimsData, "qemu", subRel.Replace('/', Path.DirectorySeparatorChar));
                            }
                            else if (rel.StartsWith("prebuilt/", StringComparison.OrdinalIgnoreCase))
                            {
                                string subRel = rel.Substring(9);
                                targetPath = Path.Combine(reimsData, "prebuilt", subRel.Replace('/', Path.DirectorySeparatorChar));
                            }
                        }

                        if (targetPath != null)
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(targetPath));
                            entry.ExtractToFile(targetPath, true);
                        }

                        if (idx % 12 == 0 || idx == total)
                        {
                            int pct = 6 + (int)(74.0 * idx / total);
                            onProgress(pct, string.Format(
                                tr("[2/5] Đang giải nén ({0}/{1}): {2}", "[2/5] Extracting ({0}/{1}): {2}"),
                                idx, total, Path.GetFileName(name)));
                        }
                    }
                }
            }

            // Enforce single display on existing config if upgrading
            if (File.Exists(keepCfgPath))
            {
                var lines = File.ReadAllLines(keepCfgPath, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].StartsWith("Displays=", StringComparison.OrdinalIgnoreCase))
                        lines[i] = "Displays=1";
                }
                File.WriteAllLines(keepCfgPath, lines, Encoding.UTF8);
            }

            if (string.IsNullOrEmpty(qemuBuildName))
                throw new Exception(tr("Không tìm thấy thư mục QEMU trong gói cài đặt.", "QEMU folder not found inside installer package."));

            onProgress(82, tr("[3/5] Đang cấu hình Engine Reims-vGPU, Junction & PATH...", "[3/5] Configuring Reims-vGPU Engine, Junction & PATH..."));
            string dstBuild = Path.Combine(reimsData, "qemu", qemuBuildName);
            string currentLink = Path.Combine(reimsData, "qemu", "current");
            if (Directory.Exists(currentLink))
            {
                RunHidden("cmd.exe", "/c rmdir \"" + currentLink + "\"");
                if (Directory.Exists(currentLink)) Directory.Delete(currentLink, true);
            }
            RunHidden("cmd.exe", "/c mklink /J \"" + currentLink + "\" \"" + dstBuild + "\"");
            if (!File.Exists(Path.Combine(currentLink, @"bin\qemu-system-x86_64.exe")))
                throw new Exception(tr("Không tạo được liên kết qemu\\current.", "Failed to create qemu\\current junction."));

            string toml = "repo = '" + appDir + "'\r\n" +
                          "commit = \"" + commitText + "\"\r\n" +
                          "qemu = '" + dstBuild + "'\r\n" +
                          "installed_at = \"" + DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz") + "\"\r\n";
            File.WriteAllText(Path.Combine(reimsData, "install.toml"), toml, new UTF8Encoding(false));

            if (!isTest)
            {
                string userPath = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User) ?? "";
                if (userPath.IndexOf(cargoBin, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    string newPath = string.IsNullOrEmpty(userPath) ? cargoBin : (cargoBin + ";" + userPath);
                    Environment.SetEnvironmentVariable("Path", newPath, EnvironmentVariableTarget.User);
                }
            }

            // Verify engine binary & SHA-256
            onProgress(88, tr("[4/5] Đang kiểm tra toàn vẹn Engine & tạo lối tắt...", "[4/5] Verifying Engine integrity & creating shortcuts..."));
            string qemuExe = Path.Combine(currentLink, @"bin\qemu-system-x86_64.exe");
            string manifestPath = Path.Combine(appDir, "engine-manifest.txt");
            if (File.Exists(manifestPath))
            {
                foreach (var ln in File.ReadAllLines(manifestPath))
                {
                    if (ln.StartsWith("QEMU_SHA256="))
                    {
                        string expected = ln.Substring("QEMU_SHA256=".Length).Trim();
                        string actual = Sha256File(qemuExe);
                        if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
                            throw new Exception(tr("Lỗi kiểm tra SHA-256 của qemu-system-x86_64.exe!", "SHA-256 verification failed for qemu-system-x86_64.exe!"));
                    }
                }
            }

            if (!isTest)
            {
                if (createShortcuts)
                {
                    CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppDisplayName + ".lnk"), installedExePath, appDir);
                    CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppDisplayName + ".lnk"), installedExePath, appDir);
                }
                RegisterUninstaller(appDir, installedExePath);
            }

            onProgress(93, tr("[5/5] Đang kiểm tra Windows Hypervisor Platform (WHPX)...", "[5/5] Checking Windows Hypervisor Platform (WHPX)..."));
            int whpxSt = GetWhpxState();
            whpxEnabledNow = (whpxSt == 1);
            // v2.3.1: installed but not running = a restart is still needed (v2.3 said "ready" here and QEMU crashed)
            if (whpxSt == WhpxInstalledNotRunning) rebootRecommended = true;
            if (!whpxEnabledNow && enableWhpx && !isTest)
            {
                onProgress(95, tr("[5/5] Đang bật WHPX (vui lòng xác nhận cửa sổ Admin/UAC)...", "[5/5] Enabling WHPX (please approve the Admin/UAC prompt)..."));
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = "powershell.exe",
                        // v2.3.1: also make sure the hypervisor is allowed to start (hypervisorlaunchtype = auto)
                        Arguments = "-NoProfile -Command \"Enable-WindowsOptionalFeature -Online -FeatureName HypervisorPlatform -All -NoRestart; bcdedit /set hypervisorlaunchtype auto\"",
                        Verb = "RunAs",
                        UseShellExecute = true,
                        WindowStyle = ProcessWindowStyle.Hidden
                    };
                    using (var p = Process.Start(psi))
                    {
                        if (p != null)
                        {
                            p.WaitForExit();
                            if (p.ExitCode == 0)
                            {
                                whpxEnabledNow = IsWhpxActiveFast();
                                rebootRecommended = !whpxEnabledNow;
                            }
                        }
                    }
                }
                catch { }
            }

            onProgress(100, tr("Hoàn tất cài đặt " + AppDisplayName + "!", "Completed installing " + AppDisplayName + "!"));
            return true;
        }

        private static string Sha256File(string path)
        {
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "");
        }

        private static void RunHidden(string file, string args)
        {
            var psi = new ProcessStartInfo
            {
                FileName = file,
                Arguments = args,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using (var p = Process.Start(psi))
            {
                if (p != null) p.WaitForExit(15000);
            }
        }

        private static void CreateShortcut(string lnkPath, string targetPath, string workDir)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(t);
                object sc = t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type st = sc.GetType();
                st.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { targetPath });
                st.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { workDir });
                st.InvokeMember("IconLocation", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { targetPath + ",0" });
                st.InvokeMember("Description", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { AppDisplayName });
                st.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, sc, null);
                Marshal.FinalReleaseComObject(sc);
                Marshal.FinalReleaseComObject(shell);
            }
            catch { }
        }

        private static void RegisterUninstaller(string appDir, string exePath)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\MacVMStudioByHauTranVN"))
                {
                    if (k == null) return;
                    k.SetValue("DisplayName", AppDisplayName);
                    k.SetValue("DisplayVersion", AppVersion);
                    k.SetValue("Publisher", "HauTranVN");
                    k.SetValue("DisplayIcon", exePath);
                    k.SetValue("InstallLocation", appDir);
                    k.SetValue("UninstallString", "\"" + Path.Combine(appDir, "Uninstall.cmd") + "\"");
                    k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    k.SetValue("EstimatedSize", 620000, RegistryValueKind.DWord);
                }
            }
            catch { }
        }
    }

    public class SetupForm : Form
    {
        private CheckBox _chkWhpx, _chkShortcuts, _chkLaunch;
        private FlatBtn _btnInstall, _btnClose, _btnLangVi, _btnLangEn;
        private DarkProgress _prog;
        private Label _lblSub, _lblDesc, _lblStatus, _lblWhpxBadge;
        private TextBox _txtLog;
        private bool _done, _installing, _whpxOn, _whpxPending, _rebootRec, _isEn;
        private string _installedExe;

        public SetupForm(bool startEnglish = false)
        {
            _isEn = startEnglish;
            ClientSize = new Size(620, 495);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 9.25f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            HandleCreated += delegate { Theme.ApplyDarkTitle(Handle); };

            // Header
            var pnlHead = new Panel { Dock = DockStyle.Top, Height = 76, BackColor = Theme.Header };
            pnlHead.Paint += (s, e) => { using (var pen = new Pen(Theme.Border)) e.Graphics.DrawLine(pen, 0, 75, pnlHead.Width, 75); };
            var logo = new LogoBadge { Location = new Point(22, 16) };
            var lblT = new Label
            {
                Text = InstallerCore.AppDisplayName,
                Font = new Font("Segoe UI Semibold", 14f, FontStyle.Bold),
                ForeColor = Theme.Text,
                Location = new Point(78, 14),
                AutoSize = true
            };
            _lblSub = new Label
            {
                Font = new Font("Segoe UI", 8.75f),
                ForeColor = Theme.Muted,
                Location = new Point(79, 43),
                AutoSize = true
            };

            // Language switcher (VN | EN)
            _btnLangVi = new FlatBtn
            {
                Text = "VN",
                Location = new Point(518, 14),
                Size = new Size(38, 24),
                Font = new Font("Segoe UI Semibold", 8.25f, FontStyle.Bold)
            };
            _btnLangEn = new FlatBtn
            {
                Text = "EN",
                Location = new Point(560, 14),
                Size = new Size(38, 24),
                Font = new Font("Segoe UI Semibold", 8.25f, FontStyle.Bold)
            };
            _btnLangVi.Click += (s, e) => { if (_isEn) { _isEn = false; ApplyLanguage(); } };
            _btnLangEn.Click += (s, e) => { if (!_isEn) { _isEn = true; ApplyLanguage(); } };

            pnlHead.Controls.AddRange(new Control[] { logo, lblT, _lblSub, _btnLangVi, _btnLangEn });

            // Info card
            var pnlInfo = new Panel { Location = new Point(22, 92), Size = new Size(576, 146), BackColor = Theme.Card };
            pnlInfo.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var p = Theme.Rounded(new Rectangle(0, 0, pnlInfo.Width - 1, pnlInfo.Height - 1), 10))
                using (var pen = new Pen(Theme.Border)) e.Graphics.DrawPath(pen, p);
            };
            _lblDesc = new Label
            {
                Location = new Point(16, 12),
                Size = new Size(544, 122),
                ForeColor = Theme.Text,
                Font = new Font("Segoe UI", 8.85f),
                UseMnemonic = false
            };
            pnlInfo.Controls.Add(_lblDesc);

            // Options (fast non-blocking check via WinHvPlatform.dll; fallback to WMI asynchronously)
            _whpxOn = InstallerCore.IsWhpxActiveFast();
            _lblWhpxBadge = new Label
            {
                Location = new Point(24, 248),
                Size = new Size(572, 20),
                Font = new Font("Segoe UI Semibold", 8.75f, FontStyle.Bold)
            };

            _chkWhpx = new DarkCheckBox
            {
                Location = new Point(24, 274),
                Size = new Size(572, 22),
                Checked = !_whpxOn,
                Enabled = !_whpxOn
            };
            if (!_whpxOn)
            {
                Shown += (s, e) => Task.Run(() =>
                {
                    int st = InstallerCore.GetWhpxState();
                    if (st == InstallerCore.WhpxInstalledNotRunning)
                    {
                        try { BeginInvoke(new Action(() => { _whpxPending = true; ApplyLanguage(); })); } catch { }
                    }
                    if (st == 1)
                    {
                        try
                        {
                            BeginInvoke(new Action(() =>
                            {
                                _whpxOn = true;
                                _chkWhpx.Checked = false;
                                _chkWhpx.Enabled = false;
                                ApplyLanguage();
                            }));
                        }
                        catch { }
                    }
                });
            }
            _chkShortcuts = new DarkCheckBox
            {
                Location = new Point(24, 299),
                Size = new Size(572, 22),
                Checked = true
            };
            _chkLaunch = new DarkCheckBox
            {
                Location = new Point(24, 324),
                Size = new Size(572, 22),
                Checked = true
            };

            // Progress & status
            _lblStatus = new Label
            {
                Location = new Point(22, 356),
                Size = new Size(576, 20),
                ForeColor = Theme.Muted,
                UseMnemonic = false
            };
            _prog = new DarkProgress { Location = new Point(22, 380), Size = new Size(576, 12), Value = 0 };

            _txtLog = new TextBox
            {
                Location = new Point(22, 398),
                Size = new Size(576, 38),
                Multiline = true,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(16, 16, 20),
                ForeColor = Theme.Muted,
                Font = new Font("Consolas", 8f)
            };

            // Buttons
            _btnClose = new FlatBtn
            {
                Location = new Point(360, 446),
                Size = new Size(106, 36),
                Fill = Color.FromArgb(48, 48, 56),
                Border = Theme.Border
            };
            _btnClose.Click += (s, e) => Close();

            _btnInstall = new FlatBtn
            {
                Location = new Point(476, 446),
                Size = new Size(122, 36),
                Fill = Theme.Blue
            };
            _btnInstall.Click += OnInstallClick;

            Controls.AddRange(new Control[] { pnlHead, pnlInfo, _lblWhpxBadge, _chkWhpx, _chkShortcuts, _chkLaunch, _lblStatus, _prog, _txtLog, _btnClose, _btnInstall });
            ApplyLanguage();
        }

        private string Tr(string vi, string en) { return _isEn ? en : vi; }

        private void ApplyLanguage()
        {
            Text = InstallerCore.AppDisplayName + Tr(" — Trình cài đặt (v", " — Installer (v") + InstallerCore.AppVersion + ")";
            _lblSub.Text = Tr(
                "Phiên bản v2.3.1 · Bộ cài Offline đầy đủ bản vá (Nhập file macOS offline · Thanh tiến trình trực tiếp)",
                "Version 2.3.1 · Offline Installer with All Patches (Local macOS Image Import · Live Progress Monitor)");

            // Update VN / EN toggle visuals
            _btnLangVi.Fill = !_isEn ? Theme.Blue : Color.FromArgb(38, 38, 46);
            _btnLangVi.Border = !_isEn ? Color.Transparent : Theme.Border;
            _btnLangVi.ForeColor = !_isEn ? Color.White : Theme.Muted;
            _btnLangVi.Invalidate();

            _btnLangEn.Fill = _isEn ? Theme.Blue : Color.FromArgb(38, 38, 46);
            _btnLangEn.Border = _isEn ? Color.Transparent : Theme.Border;
            _btnLangEn.ForeColor = _isEn ? Color.White : Theme.Muted;
            _btnLangEn.Invalidate();

            _lblDesc.Text = Tr(
                "Trình cài đặt sẽ tự động cấu hình đầy đủ cho máy mới (không cần MSYS2 hay build lại):\n\n" +
                "  ✓  Ứng dụng MacVMStudio by HauTranVN (giao diện 1 màn hình ổn định, tự nhận phần cứng)\n" +
                "  ✓  Engine Reims-vGPU + QEMU đã vá sẵn (Blender/C4D Metal 3, HiDPI Retina, sửa lỗi chuột)\n" +
                "  ✓  Lilu + RestrictEvents (hiện tên CPU thật), MacVM Tools (copy/paste 2 chiều, C:\\MacVM-Share)\n" +
                "  ✓  Thư mục cài: %LOCALAPPDATA%\\MacVMStudio by HauTranVN",
                "This installer automatically configures everything for a new PC (no MSYS2 or manual build):\n\n" +
                "  ✓  MacVMStudio by HauTranVN app (stable single-display UI, auto hardware detection)\n" +
                "  ✓  Pre-patched Reims-vGPU + QEMU Engine (Blender/C4D Metal 3, HiDPI Retina, mouse fix)\n" +
                "  ✓  Lilu + RestrictEvents (real CPU name), MacVM Tools (2-way clipboard & C:\\MacVM-Share)\n" +
                "  ✓  Install folder: %LOCALAPPDATA%\\MacVMStudio by HauTranVN");

            _lblWhpxBadge.ForeColor = _whpxOn ? Theme.Green : Theme.Amber;
            _lblWhpxBadge.Text = _whpxOn
                ? Tr("● Windows Hypervisor Platform (WHPX): ĐANG CHẠY — sẵn sàng chạy macOS ngay!",
                     "● Windows Hypervisor Platform (WHPX): RUNNING — ready to run macOS right away!")
                : _whpxPending
                    ? Tr("● WHPX: ĐÃ CÀI nhưng CHƯA CHẠY — cần khởi động lại máy (nếu vẫn vậy: bật VT-x/SVM trong BIOS).",
                         "● WHPX: INSTALLED but NOT RUNNING — restart Windows (if it stays so: enable VT-x/SVM in BIOS).")
                    : Tr("● Windows Hypervisor Platform (WHPX): CHƯA BẬT — trình cài đặt sẽ tự bật giúp bạn (cần Restart 1 lần).",
                         "● Windows Hypervisor Platform (WHPX): NOT ENABLED — installer will enable it (1 reboot needed).");

            _chkWhpx.Text = _whpxOn
                ? Tr("Tự động bật Windows Hypervisor Platform (WHPX) — đã bật sẵn, không cần chạy lại",
                     "Auto-enable Windows Hypervisor Platform (WHPX) — already enabled, no action needed")
                : Tr("Tự động bật Windows Hypervisor Platform (WHPX) nếu chưa bật (hiện hộp thoại Admin)",
                     "Auto-enable Windows Hypervisor Platform (WHPX) if disabled (Admin/UAC prompt)");
            _chkShortcuts.Text = Tr(
                "Tạo lối tắt \"MacVMStudio by HauTranVN\" ngoài Desktop & Start Menu",
                "Create \"MacVMStudio by HauTranVN\" shortcuts on Desktop & Start Menu");
            _chkLaunch.Text = Tr(
                "Mở MacVMStudio by HauTranVN ngay sau khi cài đặt xong",
                "Launch MacVMStudio by HauTranVN right after installation completes");

            if (_done)
            {
                _lblStatus.Text = _rebootRec
                    ? Tr("✓ Cài đặt thành công! Hãy KHỞI ĐỘNG LẠI Windows 1 lần để WHPX có hiệu lực.",
                         "✓ Installed successfully! Please RESTART Windows once for WHPX to take effect.")
                    : Tr("✓ Cài đặt hoàn tất! Engine đã vá & ứng dụng đã sẵn sàng.",
                         "✓ Installation complete! Patched Engine & app are ready.");
                _txtLog.Text = _rebootRec
                    ? Tr("Đã cài MacVMStudio by HauTranVN + Engine + bật WHPX. Vui lòng Restart Windows 1 lần, sau đó mở app bấm '3. Tạo VM & Tải macOS'!",
                         "Installed MacVMStudio by HauTranVN + Engine + WHPX. Please restart Windows once, then open the app and click '3. Create VM & Download macOS'!")
                    : Tr("Đã cài MacVMStudio by HauTranVN + Engine hoàn chỉnh. Bấm 'Hoàn tất' để mở app -> '3. Tạo VM & Tải macOS' -> Start!",
                         "Installed MacVMStudio by HauTranVN + Engine. Click 'Finish' to open app -> '3. Create VM & Download macOS' -> Start!");
                _btnInstall.Text = Tr("Hoàn tất", "Finish");
                _btnClose.Text = Tr("Đóng", "Close");
            }
            else if (!_installing)
            {
                _lblStatus.Text = Tr(
                    "Sẵn sàng cài đặt. Bấm \"Cài đặt ngay\" để bắt đầu.",
                    "Ready to install. Click \"Install Now\" to begin.");
                _txtLog.Text = Tr(
                    "Thứ tự sau khi cài: Mở app -> 3. Tạo VM & Tải macOS -> Khởi động macOS -> Cài MacVM Tools.",
                    "Next steps: Open app -> 3. Create VM & Download macOS -> Start macOS -> Install MacVM Tools.");
                _btnInstall.Text = Tr("Cài đặt ngay", "Install Now");
                _btnClose.Text = Tr("Hủy", "Cancel");
            }
            else
            {
                _btnInstall.Text = Tr("Đang cài...", "Installing...");
                _btnClose.Text = Tr("Hủy", "Cancel");
            }
            _btnInstall.Invalidate();
            _btnClose.Invalidate();
        }

        private void OnInstallClick(object sender, EventArgs e)
        {
            if (_done)
            {
                if (_chkLaunch.Checked && !string.IsNullOrEmpty(_installedExe) && File.Exists(_installedExe))
                    Process.Start(new ProcessStartInfo(_installedExe) { WorkingDirectory = Path.GetDirectoryName(_installedExe) });
                Close();
                return;
            }

            _installing = true;
            _btnInstall.Enabled = false;
            _btnClose.Enabled = false;
            _btnLangVi.Enabled = false;
            _btnLangEn.Enabled = false;
            _chkWhpx.Enabled = false;
            _chkShortcuts.Enabled = false;
            ApplyLanguage();
            bool doWhpx = _chkWhpx.Checked;
            bool doShortcuts = _chkShortcuts.Checked;
            bool runEn = _isEn;

            Task.Run(() =>
            {
                try
                {
                    bool whpxNow, rebootRec;
                    string exeOut;
                    InstallerCore.RunInstall(
                        Application.ExecutablePath,
                        doWhpx,
                        doShortcuts,
                        null,
                        (pct, msg) =>
                        {
                            try
                            {
                                BeginInvoke(new Action(() =>
                                {
                                    _prog.Value = pct;
                                    _lblStatus.Text = msg;
                                    _lblStatus.ForeColor = Theme.Text;
                                }));
                            }
                            catch { }
                        },
                        out whpxNow,
                        out rebootRec,
                        out exeOut,
                        runEn);

                    _installedExe = exeOut;
                    _rebootRec = rebootRec;
                    _installing = false;
                    _done = true;

                    BeginInvoke(new Action(() =>
                    {
                        _prog.Value = 100;
                        _lblStatus.ForeColor = Theme.Green;
                        _txtLog.ForeColor = Theme.Green;
                        _btnInstall.Fill = Theme.Green;
                        _btnInstall.ForeColor = Color.FromArgb(14, 26, 18);
                        _btnInstall.Enabled = true;
                        _btnClose.Enabled = true;
                        _btnLangVi.Enabled = true;
                        _btnLangEn.Enabled = true;
                        ApplyLanguage();
                    }));
                }
                catch (Exception ex)
                {
                    _installing = false;
                    BeginInvoke(new Action(() =>
                    {
                        _lblStatus.ForeColor = Theme.Red;
                        _lblStatus.Text = Tr("Lỗi cài đặt: ", "Installation error: ") + ex.Message;
                        _txtLog.ForeColor = Theme.Red;
                        _txtLog.Text = ex.Message;
                        _btnInstall.Text = Tr("Cài đặt ngay", "Install Now");
                        _btnInstall.Enabled = true;
                        _btnClose.Enabled = true;
                        _btnLangVi.Enabled = true;
                        _btnLangEn.Enabled = true;
                        MessageBox.Show(this, ex.Message, Tr("Lỗi cài đặt", "Installation Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
            });
        }
    }

    internal static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            bool startEn = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (i + 1 < args.Length && string.Equals(args[i], "--lang", StringComparison.OrdinalIgnoreCase))
                    startEn = string.Equals(args[i + 1], "en", StringComparison.OrdinalIgnoreCase);

                // Headless sandbox verification mode: --test-home <dir>
                if (i + 1 < args.Length && string.Equals(args[i], "--test-home", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        bool whpx, reboot;
                        string exe;
                        InstallerCore.RunInstall(
                            Application.ExecutablePath,
                            false,
                            false,
                            args[i + 1],
                            (pct, msg) => Console.WriteLine(pct + "% " + msg),
                            out whpx,
                            out reboot,
                            out exe,
                            startEn);
                        Console.WriteLine("TEST_OK:" + exe);
                        return 0;
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine("TEST_FAIL:" + ex);
                        return 2;
                    }
                }
            }

            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) =>
                {
                    MessageBox.Show(e.Exception.ToString(), startEn ? "Installer Error" : "Lỗi trình cài đặt", MessageBoxButtons.OK, MessageBoxIcon.Error);
                };
                Application.Run(new SetupForm(startEn));
                return 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), startEn ? "Startup Error" : "Lỗi khởi động trình cài đặt", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }
    }
}
