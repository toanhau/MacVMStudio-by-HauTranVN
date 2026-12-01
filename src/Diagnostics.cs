// MacVMStudio by HauTranVN v2.3.1 — chẩn đoán lỗi: WHPX thật, gợi ý sửa lỗi bằng tiếng Việt,
// sửa vm.toml bị ghi chồng, danh sách GPU theo số của reims-ctl, thư mục VM thật.
// Viết theo C# 5 để csc.exe của .NET Framework 4.x biên dịch được.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace MacVMStudio
{
    public enum WhpxLevel { Ready, InstalledNotRunning, NotInstalled, Unknown }

    public class WhpxReport
    {
        public int FeatureState = -1;          // Win32_OptionalFeature.InstallState: 1 = đã cài
        public bool HypervisorPresent;          // Win32_ComputerSystem.HypervisorPresent
        public bool ApiLoaded;                  // nạp được WinHvPlatform.dll
        public int ApiHr = -1;
        public bool ApiHypervisorPresent;       // WHvGetCapability(HypervisorPresent)
        public int VtxFirmware = -1;            // -1 không rõ, 0 tắt, 1 bật (chỉ tin được khi hypervisor chưa chạy)
        public bool RebootPending;
        public string LaunchType;               // null = không đọc được (cần Admin)
        public int VbsStatus = -1;
        public WhpxLevel Level = WhpxLevel.Unknown;
        public string ShortVi = "", ShortEn = "";
        public string ReasonVi = "", ReasonEn = "";
        public string FixVi = "", FixEn = "";

        public bool Ready { get { return Level == WhpxLevel.Ready; } }

        public string Report(bool en)
        {
            var sb = new StringBuilder();
            Func<string, string, string> t = (vi, e) => en ? e : vi;
            sb.AppendLine(t("=== KIỂM TRA WHPX (Windows Hypervisor Platform) ===", "=== WHPX CHECK (Windows Hypervisor Platform) ==="));
            sb.AppendLine(t("1. Tính năng HypervisorPlatform: ", "1. HypervisorPlatform feature: ")
                + (FeatureState == 1 ? t("ĐÃ CÀI", "INSTALLED") : FeatureState < 0 ? t("không đọc được", "unknown") : t("CHƯA CÀI", "NOT INSTALLED") + " (InstallState=" + FeatureState + ")"));
            sb.AppendLine(t("2. Hypervisor đang chạy: ", "2. Hypervisor running: ") + (HypervisorPresent ? t("CÓ", "YES") : t("KHÔNG", "NO")));
            sb.AppendLine(t("3. API WHPX (WHvGetCapability): ", "3. WHPX API (WHvGetCapability): ")
                + (!ApiLoaded ? t("không nạp được WinHvPlatform.dll", "WinHvPlatform.dll not loadable")
                   : (ApiHr == 0 && ApiHypervisorPresent ? t("OK, QEMU dùng được", "OK, usable by QEMU")
                      : string.Format("hr=0x{0:X8}, present={1}", ApiHr, ApiHypervisorPresent ? 1 : 0))));
            if (!HypervisorPresent)
                sb.AppendLine(t("4. Ảo hóa VT-x/AMD-V trong BIOS: ", "4. VT-x/AMD-V in BIOS/UEFI: ")
                    + (VtxFirmware == 1 ? t("ĐÃ BẬT", "ENABLED") : VtxFirmware == 0 ? t("ĐANG TẮT", "DISABLED") : t("không rõ", "unknown")));
            sb.AppendLine(t("5. bcdedit hypervisorlaunchtype: ", "5. bcdedit hypervisorlaunchtype: ")
                + (LaunchType ?? t("(cần quyền Admin để đọc)", "(needs Admin to read)")));
            if (RebootPending) sb.AppendLine(t("6. Windows đang CHỜ KHỞI ĐỘNG LẠI để hoàn tất cài tính năng.", "6. Windows has a PENDING REBOOT to finish installing features."));
            if (VbsStatus == 2) sb.AppendLine(t("•  VBS / Memory Integrity đang chạy (nếu QEMU vẫn crash thì thử tắt Memory Integrity).",
                                                 "•  VBS / Memory Integrity is running (if QEMU still crashes, try turning Memory Integrity off)."));
            sb.AppendLine(t("=> KẾT LUẬN: ", "=> RESULT: ") + (en ? ShortEn : ShortVi));
            if (!Ready)
            {
                sb.AppendLine(t("   Nguyên nhân: ", "   Cause: ") + (en ? ReasonEn : ReasonVi));
                sb.AppendLine(t("   Cách sửa: ", "   Fix: ") + (en ? FixEn : FixVi));
            }
            return sb.ToString();
        }
    }

    public static class WhpxProbe
    {
        [DllImport("WinHvPlatform.dll", EntryPoint = "WHvGetCapability")]
        private static extern int WHvGetCapability(int code, out long buffer, uint size, out uint written);

        // Gọi thẳng API của WHPX — đây cũng là cách QEMU kiểm tra trước khi chạy.
        public static bool ApiReady(out bool loaded, out int hr)
        {
            loaded = false; hr = -1;
            try
            {
                long val; uint written;
                hr = WHvGetCapability(0, out val, 8, out written);
                loaded = true;
                return hr == 0 && (val & 1) != 0;
            }
            catch { return false; }
        }

        public static WhpxReport Check(bool readBcd)
        {
            var r = new WhpxReport();
            bool loaded; int hr;
            r.ApiHypervisorPresent = ApiReady(out loaded, out hr);
            r.ApiLoaded = loaded; r.ApiHr = hr;

            try
            {
                using (var s = new ManagementObjectSearcher("SELECT InstallState FROM Win32_OptionalFeature WHERE Name='HypervisorPlatform'"))
                    foreach (ManagementObject o in s.Get()) r.FeatureState = Convert.ToInt32(o["InstallState"] ?? 2);
            }
            catch { }
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT HypervisorPresent FROM Win32_ComputerSystem"))
                    foreach (ManagementObject o in s.Get()) r.HypervisorPresent = Convert.ToBoolean(o["HypervisorPresent"] ?? false);
            }
            catch { }
            if (!r.HypervisorPresent)
            {
                try
                {
                    using (var s = new ManagementObjectSearcher("SELECT VirtualizationFirmwareEnabled FROM Win32_Processor"))
                        foreach (ManagementObject o in s.Get())
                        {
                            object v = o["VirtualizationFirmwareEnabled"];
                            if (v != null) r.VtxFirmware = Convert.ToBoolean(v) ? 1 : 0;
                            break;
                        }
                }
                catch { }
            }
            try
            {
                using (var s = new ManagementObjectSearcher(@"root\Microsoft\Windows\DeviceGuard", "SELECT VirtualizationBasedSecurityStatus FROM Win32_DeviceGuard"))
                    foreach (ManagementObject o in s.Get()) r.VbsStatus = Convert.ToInt32(o["VirtualizationBasedSecurityStatus"] ?? -1);
            }
            catch { }
            try
            {
                using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending"))
                    if (k != null) r.RebootPending = true;
            }
            catch { }
            if (readBcd) r.LaunchType = ReadLaunchType();

            Classify(r);
            return r;
        }

        private static string ReadLaunchType()
        {
            try
            {
                var psi = new ProcessStartInfo("bcdedit.exe", "/enum {current}")
                {
                    UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true
                };
                using (var p = Process.Start(psi))
                {
                    var errTask = p.StandardError.ReadToEndAsync();
                    string o = p.StandardOutput.ReadToEnd();
                    if (!p.WaitForExit(5000)) { try { p.Kill(); } catch { } return null; }
                    errTask.Wait(1000);
                    var m = Regex.Match(o, @"hypervisorlaunchtype\s+(\S+)", RegexOptions.IgnoreCase);
                    if (m.Success) return m.Groups[1].Value;
                    // Đọc được bcdedit (có quyền) nhưng không có dòng này = mặc định Auto
                    if (p.ExitCode == 0 && o.IndexOf("identifier", StringComparison.OrdinalIgnoreCase) >= 0) return "(mặc định / default: Auto)";
                }
            }
            catch { }
            return null;
        }

        private static void Classify(WhpxReport r)
        {
            bool launchOff = r.LaunchType != null && r.LaunchType.Equals("Off", StringComparison.OrdinalIgnoreCase);
            if (r.ApiHypervisorPresent)
            {
                r.Level = WhpxLevel.Ready;
                r.ShortVi = "WHPX ĐANG CHẠY — QEMU dùng được.";
                r.ShortEn = "WHPX IS RUNNING — usable by QEMU.";
                return;
            }
            if (r.FeatureState != 1 && !r.ApiLoaded)
            {
                r.Level = WhpxLevel.NotInstalled;
                r.ShortVi = "WHPX CHƯA BẬT.";
                r.ShortEn = "WHPX IS NOT ENABLED.";
                r.ReasonVi = "Tính năng Windows Hypervisor Platform chưa được cài trên Windows.";
                r.ReasonEn = "The Windows Hypervisor Platform feature is not installed.";
                r.FixVi = "Bấm nút '1. Bật WHPX (Admin)', đồng ý cửa sổ UAC, rồi KHỞI ĐỘNG LẠI máy.";
                r.FixEn = "Click '1. Enable WHPX', approve UAC, then RESTART Windows.";
                return;
            }
            r.Level = WhpxLevel.InstalledNotRunning;
            r.ShortVi = "WHPX ĐÃ CÀI NHƯNG CHƯA CHẠY — QEMU sẽ không khởi động được.";
            r.ShortEn = "WHPX INSTALLED BUT NOT RUNNING — QEMU cannot start.";
            // v2.3.1: check real root causes first — VT-x disabled in BIOS and bcdedit=Off beat RebootPending,
            // and never blame "restart needed" when bcdedit was not read (non-admin) and RebootPending is false.
            if (r.VtxFirmware == 0)
            {
                r.ReasonVi = "Máy CHƯA BẬT ẢO HÓA (Intel VT-x / AMD-V SVM) trong BIOS/UEFI.";
                r.ReasonEn = "Hardware virtualization (Intel VT-x / AMD-V SVM) is DISABLED in BIOS/UEFI.";
                r.FixVi = "Vào BIOS/UEFI (thường bấm F2/Del/F10 lúc khởi động), bật 'Intel Virtualization Technology' (VT-x) hoặc 'SVM Mode' (AMD), lưu lại rồi khởi động lại.";
                r.FixEn = "Enter BIOS/UEFI (F2/Del/F10 at boot), enable 'Intel Virtualization Technology' (VT-x) or 'SVM Mode' (AMD), save and restart.";
            }
            else if (launchOff)
            {
                r.ReasonVi = "Hypervisor của Windows bị tắt bằng bcdedit (hypervisorlaunchtype = Off), hay gặp ở máy từng cài VMware/VirtualBox cũ hoặc tool tăng tốc game.";
                r.ReasonEn = "The Windows hypervisor is disabled in bcdedit (hypervisorlaunchtype = Off), common after old VMware/VirtualBox or game-boost tools.";
                r.FixVi = "Bấm nút '1. Bật WHPX (Admin)' (app tự chạy bcdedit /set hypervisorlaunchtype auto) rồi khởi động lại máy.";
                r.FixEn = "Click '1. Enable WHPX' (runs bcdedit /set hypervisorlaunchtype auto) and restart Windows.";
            }
            else if (r.RebootPending)
            {
                r.ReasonVi = "Máy đang chờ khởi động lại sau khi bật WHPX / cập nhật Windows.";
                r.ReasonEn = "Windows has a pending restart after enabling WHPX or updates.";
                r.FixVi = "Khởi động lại Windows (chọn Restart, không phải Shut down nếu đang bật Fast Startup).";
                r.FixEn = "Restart Windows (use Restart, not Shut down, if Fast Startup is on).";
            }
            else
            {
                r.ReasonVi = "Hypervisor chưa chạy — thường do chưa khởi động lại sau khi bật WHPX, hoặc bcdedit hypervisorlaunchtype đang bị đặt Off (chưa đọc được vì app chưa chạy quyền Admin).";
                r.ReasonEn = "The hypervisor is not running — usually no restart yet, or bcdedit hypervisorlaunchtype is Off (cannot be read without Admin).";
                r.FixVi = "1) Bấm '1. Bật WHPX (Admin)' để bật lại WHPX + đặt hypervisorlaunchtype auto. 2) Khởi động lại Windows (Restart). 3) Nếu vẫn báo vàng: vào BIOS kiểm tra VT-x/SVM.";
                r.FixEn = "1) Click '1. Enable WHPX' to enable WHPX + set hypervisorlaunchtype auto. 2) Restart Windows. 3) If still amber: check VT-x/SVM in BIOS.";
            }
        }
    }

    // ===== Gợi ý sửa lỗi từ output của reims-ctl / QEMU =====
    public class ErrorAdvice
    {
        public string Key, TitleVi, TitleEn, FixVi, FixEn;
    }

    public static class ErrorAdvisor
    {
        private class Rule
        {
            public Regex Rx; public ErrorAdvice A;
            public Rule(string key, string pattern, string tVi, string tEn, string fVi, string fEn)
            {
                Rx = new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.Compiled);
                A = new ErrorAdvice { Key = key, TitleVi = tVi, TitleEn = tEn, FixVi = fVi, FixEn = fEn };
            }
        }

        private static readonly Rule[] Rules = new[]
        {
            new Rule("toml", @"TOML parse error|key with no value|expected `?=`?|invalid (?:key|table|string)|duplicate key|vm\.toml.*(?:parse|invalid)",
                "File cấu hình vm.toml của máy ảo bị hỏng (thường do bấm 'Tháo đĩa' ở bản v2.3).",
                "The VM's vm.toml settings file is corrupted (usually from 'Eject' in v2.3).",
                "App sẽ tự sửa khi bấm Khởi động. Nếu vẫn lỗi: vào 'Tinh chỉnh Nâng cao' → bấm '🛠 Sửa vm.toml'.",
                "The app repairs it on Start. If it persists: Advanced Tuning → '🛠 Repair vm.toml'."),
            new Rule("gpu-dup", @"matches several GPUs",
                "Có 2 GPU trùng tên (hay gặp ở laptop), reims-ctl không biết chọn cái nào.",
                "Two GPUs share the same name (common on laptops); reims-ctl cannot choose.",
                "Vào 'Tinh chỉnh Nâng cao' → chọn lại 'Card đồ họa Vulkan' (bản 2.3.1 chọn theo SỐ). Nếu màn hình đen, thử GPU số còn lại.",
                "Advanced Tuning → pick the 'Vulkan GPU' again (v2.3.1 selects by NUMBER). If the screen is black, try the other number."),
            new Rule("gpu-none", @"matches no GPU|no GPU (?:matches|found)|no such GPU|unknown GPU|no Vulkan (?:device|GPU|driver)",
                "Không tìm thấy GPU Vulkan đã chọn.",
                "The selected Vulkan GPU was not found.",
                "Chọn 'Tự động' trong 'Card đồ họa Vulkan', hoặc cài/cập nhật driver card đồ họa (NVIDIA/AMD/Intel) bản mới nhất.",
                "Pick 'Auto' as the Vulkan GPU, or install the latest GPU driver (NVIDIA/AMD/Intel)."),
            new Rule("whpx", @"whpx|No accelerator found|WHvCreatePartition|WHvSetupPartition|accel(?:erator)? .*(?:not|fail)|failed to initialize (?:whpx|accel)",
                "WHPX chưa chạy nên QEMU không khởi động được bộ tăng tốc.",
                "WHPX is not running, so QEMU cannot start its accelerator.",
                "Bấm '🩺 Kiểm tra Doctor' để biết lý do: chưa khởi động lại máy, chưa bật VT-x/SVM trong BIOS, hoặc hypervisorlaunchtype = Off.",
                "Run '🩺 Doctor' to see why: no restart yet, VT-x/SVM off in BIOS, or hypervisorlaunchtype = Off."),
            new Rule("vulkan", @"VK_ERROR|vkCreateInstance|vkCreateDevice|Vulkan.*(?:fail|error|not)|ERROR_INCOMPATIBLE_DRIVER|ERROR_INITIALIZATION_FAILED",
                "Driver Vulkan của card đồ họa bị lỗi hoặc quá cũ.",
                "The GPU's Vulkan driver failed or is too old.",
                "Cập nhật driver card đồ họa bản mới nhất, khởi động lại máy. Laptop: cắm sạc và chọn GPU rời (NVIDIA/AMD).",
                "Update the GPU driver and restart. Laptops: plug in power and pick the discrete GPU."),
            new Rule("lock", @"Failed to get ""?write""? lock|Is another process using the image|lock.*qcow2",
                "Ổ đĩa ảo đang bị khóa: máy ảo đang chạy hoặc QEMU cũ còn treo.",
                "The virtual disk is locked: the VM is still running or an old QEMU is stuck.",
                "Bấm '■ Dừng VM'. Nếu vẫn lỗi: mở Task Manager, kết thúc tiến trình 'qemu-system-x86_64', rồi khởi động lại.",
                "Click '■ Stop VM'. If it persists: end 'qemu-system-x86_64' in Task Manager, then start again."),
            new Rule("running", @"is already running|already runs \(pid|is running: stop it first",
                "Máy ảo đang chạy rồi.",
                "The VM is already running.",
                "Tìm cửa sổ macOS trên thanh Taskbar, hoặc bấm '■ Dừng VM' trước khi làm việc này.",
                "Find the macOS window on the taskbar, or click '■ Stop VM' first."),
            new Rule("space", @"No space left|not enough space|There is not enough space on the disk|os error 112|disk (?:is )?full",
                "Ổ đĩa chứa máy ảo đã đầy.",
                "The drive holding the VM is full.",
                "Giải phóng dung lượng ổ đó (cần trống ít nhất 50 GB), hoặc 'Xóa VM' rồi tạo lại và chọn ổ khác còn trống nhiều.",
                "Free space on that drive (50 GB+), or Delete VM and recreate it on a drive with more space."),
            new Rule("memory", @"Cannot allocate memory|out of memory|failed to allocate|os error 1455|paging file is too small|not enough memory",
                "Không đủ RAM để cấp cho máy ảo.",
                "Not enough RAM for the VM.",
                "Giảm 'Dung lượng RAM' của VM (bấm '✦ Tối ưu'), đóng bớt app nặng trên Windows, hoặc tăng Virtual Memory (pagefile).",
                "Lower the VM RAM (click '✦ Optimal'), close heavy apps, or enlarge the Windows pagefile."),
            new Rule("exfat", @"Incorrect function\.? \(os error 1\)|could not copy .*Incorrect function",
                "Ổ đích không hỗ trợ sparse file trên bản reims-ctl cũ (hoặc ổ FAT32 giới hạn 4 GB).",
                "Target drive rejected sparse copy on an older reims-ctl (or FAT32 4 GB limit).",
                "Chạy lại bộ cài MacVMStudio v2.3.1 mới nhất để cập nhật reims-ctl hỗ trợ exFAT/mọi ổ (> 4 GB), hoặc chọn ổ NTFS/exFAT (không dùng FAT32).",
                "Re-run the latest MacVMStudio v2.3.1 Setup to update reims-ctl for exFAT/any drive (> 4 GB), or pick an NTFS/exFAT drive (not FAT32)."),
            new Rule("access", @"os error 5\b|Access is denied|Permission denied",
                "Windows từ chối quyền truy cập file/thư mục.",
                "Windows denied access to a file/folder.",
                "Tắt app diệt virus quét thư mục VM (hoặc thêm vào ngoại lệ), không đặt VM trong thư mục hệ thống, thử chạy lại app.",
                "Exclude the VM folder from antivirus, do not store the VM in a system folder, and retry."),
            new Rule("inuse", @"os error 32\b|being used by another process",
                "File đang bị chương trình khác mở.",
                "A file is open in another program.",
                "Đóng các chương trình đang mở file của VM (QEMU cũ, app nén, antivirus), rồi thử lại.",
                "Close programs holding the VM files (old QEMU, archivers, antivirus) and retry."),
            new Rule("net", @"error sending request|dns error|failed to lookup address|timed out|connection (?:reset|refused|closed)|\btls\b|certificate|HTTP status (?:4|5)\d\d|swcdn\.apple\.com|osrecovery",
                "Lỗi mạng khi tải bộ cài macOS từ Apple.",
                "Network error while downloading macOS from Apple.",
                "Kiểm tra Internet, tắt VPN/Proxy, rồi bấm tạo lại (bản Full Offline sẽ tải tiếp phần còn dở).",
                "Check the Internet, disable VPN/Proxy, then retry (Full Offline resumes)."),
            new Rule("exists", @"already exists|already holds",
                "Đã có máy ảo hoặc thư mục cùng tên.",
                "A VM or folder with this name already exists.",
                "Đổi tên VM khác, hoặc dùng 'Xóa VM' / 'Cài lại macOS' trong 'Tinh chỉnh Nâng cao'.",
                "Use another name, or 'Delete VM' / 'Reinstall macOS' in Advanced Tuning."),
            new Rule("novm", @"no VM (?:named|called)|unknown VM|is not a VM|holds no vm\.toml",
                "Chưa có máy ảo này (chưa tạo hoặc đã bị xóa).",
                "This VM does not exist (not created yet or deleted).",
                "Bấm '3. Tạo VM & Tải macOS' để tạo máy ảo.",
                "Click '3. Create VM & macOS'."),
            new Rule("engine", @"reims-util is not installed|set REIMS_CTL_QEMU|qemu.*not (?:found|installed)|cargo is not installed",
                "Thiếu thành phần Engine (QEMU / reims-util).",
                "An engine component (QEMU / reims-util) is missing.",
                "Chạy lại bộ cài 'MacVMStudio by HauTranVN Setup.exe' để cài lại Engine.",
                "Re-run 'MacVMStudio by HauTranVN Setup.exe' to reinstall the engine."),
            new Rule("checksum", @"checksum|sha-?256 (?:mismatch|differs)|digest mismatch|corrupt(?:ed)? (?:download|image)",
                "File tải về bị lỗi (sai mã kiểm tra).",
                "The downloaded file is corrupted (checksum mismatch).",
                "Mở 'Thư mục cache', xóa file bộ cài đang tải dở, rồi tạo lại.",
                "Open 'Cache Folder', delete the partial installer, then retry."),
            new Rule("nofile", @"No such file or directory|cannot find the (?:file|path)|os error [23]\b",
                "Không tìm thấy file hoặc thư mục cần dùng.",
                "A required file or folder was not found.",
                "Kiểm tra lại đường dẫn file bộ cài / ổ đĩa đã chọn. Nếu là file của VM thì dùng 'Cài lại macOS'.",
                "Check the chosen installer/disk path. If a VM file is missing, use 'Reinstall macOS'."),
        };

        public static ErrorAdvice Match(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            foreach (var r in Rules) if (r.Rx.IsMatch(text)) return r.A;
            return null;
        }

        public static List<ErrorAdvice> MatchAll(IEnumerable<string> lines)
        {
            var res = new List<ErrorAdvice>();
            foreach (var l in lines)
            {
                var a = Match(l);
                if (a != null && !res.Any(x => x.Key == a.Key)) res.Add(a);
            }
            return res;
        }
    }

    // ===== Sửa vm.toml bị ghi chồng (2 lệnh reims-ctl cùng ghi một lúc) =====
    public static class VmTomlRepair
    {
        private static readonly Regex OkLine = new Regex(@"^\s*($|#|\[|[A-Za-z0-9_.-]+\s*=|""|'|\])");
        private static readonly Regex ArrStart = new Regex(@"^\s*[A-Za-z0-9_.-]+\s*=\s*\[\s*$");
        private static readonly Regex TableRx = new Regex(@"^\s*\[\[?([^\]]+)\]");
        private static readonly Regex KeyRx = new Regex(@"^\s*([A-Za-z0-9_.-]+)\s*=");

        // Trả về số dòng bị cắt (0 = file lành). Lưu bản cũ thành vm.toml.bak.
        public static int TryRepair(string path, out string removedText)
        {
            removedText = "";
            if (!File.Exists(path)) return 0;
            string[] lines = File.ReadAllLines(path);
            int cut = FindCut(lines);
            if (cut < 0) return 0;
            if (cut == 0) return -1; // hỏng từ dòng đầu, không tự sửa được
            removedText = string.Join("\n", lines.Skip(cut).ToArray());
            File.Copy(path, path + ".bak", true);
            var fixedLines = lines.Take(cut).ToArray();
            File.WriteAllText(path, string.Join("\n", fixedLines) + "\n", new UTF8Encoding(false));
            return lines.Length - cut;
        }

        public static int FindCut(string[] lines)
        {
            int cut = -1;
            bool inArr = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string l = lines[i];
                if (inArr) { if (Regex.IsMatch(l, @"^\s*\]")) inArr = false; continue; }
                if (ArrStart.IsMatch(l)) { inArr = true; continue; }
                if (!OkLine.IsMatch(l)) { cut = i; break; }
            }
            var seen = new HashSet<string>();
            string table = "";
            inArr = false;
            for (int i = 0; i < lines.Length && (cut < 0 || i < cut); i++)
            {
                string l = lines[i];
                if (inArr) { if (Regex.IsMatch(l, @"^\s*\]")) inArr = false; continue; }
                var tm = TableRx.Match(l);
                if (tm.Success)
                {
                    string tn = tm.Groups[1].Value.Trim();
                    if (!l.TrimStart().StartsWith("[[") && seen.Contains("[" + tn + "]")) { cut = i; break; }
                    seen.Add("[" + tn + "]");
                    table = tn; continue;
                }
                var km = KeyRx.Match(l);
                if (km.Success)
                {
                    string k = table + "." + km.Groups[1].Value;
                    if (seen.Contains(k)) { cut = i; break; }
                    seen.Add(k);
                    if (ArrStart.IsMatch(l)) inArr = true;
                }
            }
            return cut;
        }
    }

    // ===== GPU theo số thứ tự của `reims-ctl gpus` =====
    public class VkGpu
    {
        public int Number;
        public string Name = "";
        public string PciId = "";
        public int Occurrence = 1; // thứ tự trong các GPU trùng tên
        public bool Duplicate;
        public string Label { get { return Duplicate ? string.Format("{0}  (#{1} · số {2})", Name, Occurrence, Number) : Name; } }
        public string Key { get { return Name + "|" + PciId + "|" + Occurrence; } }
    }

    public static class VkGpuList
    {
        private static readonly Regex Line = new Regex(@"^\s*(\d+)\.\s+(.+?)\s+\[([0-9a-fA-F]{4}:[0-9a-fA-F]{4})\]");

        public static List<VkGpu> Parse(string output)
        {
            var list = new List<VkGpu>();
            foreach (var raw in (output ?? "").Split('\n'))
            {
                var m = Line.Match(raw);
                if (!m.Success) continue;
                list.Add(new VkGpu { Number = int.Parse(m.Groups[1].Value), Name = m.Groups[2].Value.Trim(), PciId = m.Groups[3].Value.ToLowerInvariant() });
            }
            foreach (var g in list.GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
            {
                int i = 1;
                bool dup = g.Count() > 1;
                foreach (var x in g) { x.Occurrence = i++; x.Duplicate = dup; }
            }
            return list;
        }

        // Tìm lại số của GPU đã lưu (số có thể đổi khi cập nhật driver)
        public static VkGpu Resolve(List<VkGpu> list, string key, string name)
        {
            if (list == null || list.Count == 0) return null;
            if (!string.IsNullOrEmpty(key))
            {
                var k = list.FirstOrDefault(x => x.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
                if (k != null) return k;
                string[] parts = key.Split('|');
                if (parts.Length >= 2)
                {
                    var byPci = list.Where(x => x.Name.Equals(parts[0], StringComparison.OrdinalIgnoreCase) && x.PciId == parts[1]).ToList();
                    if (byPci.Count > 0) return byPci[0];
                }
            }
            if (!string.IsNullOrEmpty(name))
            {
                string n = Regex.Replace(name, @"\s+\(#\d+.*$", "");
                var byName = list.FirstOrDefault(x => x.Name.Equals(n, StringComparison.OrdinalIgnoreCase));
                if (byName != null) return byName;
            }
            return null;
        }
    }

    // ===== Thư mục thật của VM (có thể nằm ở ổ khác nhờ create --dir) =====
    public static class VmPaths
    {
        private static readonly object Lk = new object();
        private static DateTime _mtime = DateTime.MinValue;
        private static Dictionary<string, string> _map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static string Home { get { return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } }
        public static string DataDir
        {
            get
            {
                string d = Environment.GetEnvironmentVariable("REIMS_CTL_DATA_DIR");
                return string.IsNullOrEmpty(d) ? Path.Combine(Home, @".local\share\reims-ctl") : d;
            }
        }
        public static string ConfigDir
        {
            get
            {
                string d = Environment.GetEnvironmentVariable("REIMS_CTL_CONFIG_DIR");
                return string.IsNullOrEmpty(d) ? Path.Combine(Home, @".config\reims-ctl") : d;
            }
        }
        public static string DefaultVmDir(string name) { return Path.Combine(DataDir, "vms", name); }
        public static string InstallerCache { get { return Path.Combine(DataDir, "installers"); } }

        // Thu muc luu bo cai (Online/Offline) tren cung o dia voi may ao:
        //  - Neu chon o C (cung o voi DataDir) -> dung InstallerCache mac dinh.
        //  - Neu chon o khac (D:, E:, ...) -> <Drive>:\MacVM-Installers (khong ton o C).
        public static string InstallerDirFor(string targetVmDir)
        {
            if (string.IsNullOrEmpty(targetVmDir)) return InstallerCache;
            try
            {
                string fullTarget = Path.GetFullPath(targetVmDir);
                string tRoot = Path.GetPathRoot(fullTarget);
                string cRoot = Path.GetPathRoot(Path.GetFullPath(DataDir));
                if (string.IsNullOrEmpty(tRoot) || string.Equals(tRoot, cRoot, StringComparison.OrdinalIgnoreCase))
                    return InstallerCache;
                return Path.Combine(tRoot, "MacVM-Installers");
            }
            catch { return InstallerCache; }
        }

        // Kiem tra da co file bo cai Full Offline hoan chinh trong instDir cho phien ban macOS hay chua
        public static long ExistingOfflineInstallerBytes(string instDir, string macOsCode)
        {
            try
            {
                if (string.IsNullOrEmpty(instDir) || !Directory.Exists(instDir)) return 0;
                string key = macOsCode == "15" ? "Sequoia" : (macOsCode == "14" ? "Sonoma" : "Tahoe");
                long maxSz = 0;
                foreach (var f in Directory.EnumerateFiles(instDir, "*offline-installer.img"))
                {
                    string fn = Path.GetFileName(f) ?? "";
                    if (fn.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        long len = new FileInfo(f).Length;
                        if (len > maxSz) maxSz = len;
                    }
                }
                return maxSz;
            }
            catch { return 0; }
        }

        public static string VmDir(string name)
        {
            string reg = Path.Combine(ConfigDir, "vms.toml");
            lock (Lk)
            {
                try
                {
                    if (File.Exists(reg))
                    {
                        DateTime mt = File.GetLastWriteTimeUtc(reg);
                        if (mt != _mtime)
                        {
                            _map = ParseRegistry(File.ReadAllLines(reg));
                            _mtime = mt;
                        }
                        string d;
                        if (_map.TryGetValue(name ?? "", out d) && !string.IsNullOrEmpty(d)) return d;
                    }
                }
                catch { }
            }
            return DefaultVmDir(name);
        }

        private static Dictionary<string, string> ParseRegistry(string[] lines)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string curName = null, curDir = null;
            Action flush = () => { if (!string.IsNullOrEmpty(curName)) map[curName] = curDir; };
            foreach (var l in lines)
            {
                string t = l.Trim();
                if (t.StartsWith("[[vm]]")) { flush(); curName = null; curDir = null; continue; }
                var m = Regex.Match(t, @"^(name|dir)\s*=\s*(?:'([^']*)'|""((?:[^""\\]|\\.)*)"")");
                if (!m.Success) continue;
                string v = m.Groups[2].Success && m.Groups[2].Length > 0 ? m.Groups[2].Value : Regex.Unescape(m.Groups[3].Value);
                if (m.Groups[1].Value == "name") curName = v; else curDir = v;
            }
            flush();
            return map;
        }

        public static bool VmExists(string name)
        {
            string d = VmDir(name);
            return File.Exists(Path.Combine(d, "vm.toml")) || File.Exists(Path.Combine(d, "disk.qcow2"));
        }

        public static long FreeBytes(string anyPath)
        {
            try
            {
                string root = Path.GetPathRoot(Path.GetFullPath(anyPath));
                return new DriveInfo(root).AvailableFreeSpace;
            }
            catch { return -1; }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetVolumePathNameW(string lpszFileName, StringBuilder lpszVolumePathName, uint cchBufferLength);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetVolumeInformationW(
            string lpRootPathName, StringBuilder lpVolumeNameBuffer, uint nVolumeNameSize,
            out uint lpVolumeSerialNumber, out uint lpMaximumComponentLength,
            out uint lpFileSystemFlags, StringBuilder lpFileSystemNameBuffer, uint nFileSystemNameSize);

        // Khop chinh xac crate::os::supports_unix_socket(dir) cua reims-ctl (Windows):
        // AF_UNIX socket tren Windows la NTFS/ReFS reparse point (FILE_SUPPORTS_REPARSE_POINTS = 0x80).
        // O exFAT/FAT32 khong ho tro reparse point -> phai dat QMP socket o %TEMP%\reims-ctl tren o C:.
        public static bool SupportsUnixSocket(string dir)
        {
            const uint FILE_SUPPORTS_REPARSE_POINTS = 0x00000080u;
            try
            {
                if (string.IsNullOrEmpty(dir)) return true;
                string cur = Path.GetFullPath(dir);
                while (!string.IsNullOrEmpty(cur) && !Directory.Exists(cur) && !File.Exists(cur))
                {
                    string parent = Path.GetDirectoryName(cur);
                    if (string.IsNullOrEmpty(parent) || string.Equals(parent, cur, StringComparison.OrdinalIgnoreCase)) break;
                    cur = parent;
                }
                if (string.IsNullOrEmpty(cur) || (!Directory.Exists(cur) && !File.Exists(cur))) return true;
                var vol = new StringBuilder(1024);
                if (!GetVolumePathNameW(cur, vol, (uint)vol.Capacity)) return true;
                uint serial, maxComp, flags;
                if (!GetVolumeInformationW(vol.ToString(), null, 0, out serial, out maxComp, out flags, null, 0))
                    return true;
                return (flags & FILE_SUPPORTS_REPARSE_POINTS) != 0;
            }
            catch { return true; }
        }

        // Khop chinh xac vm::qmp_socket_in cua reims-ctl (Windows):
        //   1) <vmDir>\qmp.sock neu duong dan < 100 ky tu VA o dia ho tro AF_UNIX (NTFS/ReFS);
        //   2) %TEMP%\reims-ctl\<name>.qmp neu <= 103 ky tu (exFAT hoac duong dan dai);
        //   3) %TEMP%\reims-ctl\<fnv1a64(name):x16>.qmp.
        public static string QmpSocketPath(string vmDir, string vmName)
        {
            const int SocketPathMax = 103;
            string name = string.IsNullOrEmpty(vmName) ? "macos-vm" : vmName;
            string own = Path.Combine(vmDir ?? "", "qmp.sock");
            string runtime = Path.Combine(Path.GetTempPath().TrimEnd('\\', '/'), "reims-ctl");
            string named = Path.Combine(runtime, name + ".qmp");
            ulong h = 0xcbf29ce484222325UL;
            foreach (byte b in Encoding.UTF8.GetBytes(name))
            {
                h ^= b;
                h = unchecked(h * 0x0100000001b3UL);
            }
            string hashed = Path.Combine(runtime, h.ToString("x16") + ".qmp");

            // Uu tien dung quy tac cua reims-ctl truoc
            bool canUseOwn = !string.IsNullOrEmpty(vmDir)
                          && Encoding.UTF8.GetByteCount(own) < 100
                          && SupportsUnixSocket(vmDir);
            string primary = canUseOwn ? own
                           : (Encoding.UTF8.GetByteCount(named) <= SocketPathMax) ? named
                           : hashed;
            if (File.Exists(primary)) return primary;
            // Fallback: neu file o vi tri khac dang ton tai (vd duong dan co ky tu Unicode hoac VM dang chay tu ban cu)
            if (File.Exists(named)) return named;
            if (File.Exists(hashed)) return hashed;
            if (File.Exists(own)) return own;
            return primary;
        }
    }
}
