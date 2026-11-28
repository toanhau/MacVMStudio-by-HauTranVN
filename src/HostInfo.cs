// HostInfo: auto-detect real Windows host hardware (CPU, cores/threads, RAM DDR type/speed, GPUs + 64-bit VRAM, display)
using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

public class GpuInfo { public string Name; public long VramBytes; public bool Primary; }

public class HostInfo
{
    public string CpuName = "", BoardName = "", PcModel = "";
    public int CpuBaseMHz, CpuCores, CpuThreads, PCores, PThreads, ECores;
    public ulong PCoreMask;
    public long RamBytes;
    public string RamType = "", RamMaker = "", RamPart = "";
    public int RamMHz, RamSmbiosType, RamSticks;
    public readonly List<string> Modules = new List<string>();
    public List<GpuInfo> Gpus = new List<GpuInfo>();
    public int ScreenW, ScreenH, ScreenPtW, ScreenPtH, ScreenHz, MonitorCount = 1;

    // Suggestions
    public int SugCores, SugRamGB, MaxSafeCores, MaxSafeRamGB, ReservedCores, ReservedRamGB;
    public string SugGpu, SugRes;

    public int TotalRamGB { get { return (int)Math.Max(4, RamBytes >> 30); } }

    public static string MemTypeName(int t)
    {
        switch (t)
        {
            case 18: return "DDR"; case 19: return "DDR2"; case 24: return "DDR3"; case 26: return "DDR4";
            case 27: return "LPDDR"; case 28: return "LPDDR2"; case 29: return "LPDDR3"; case 30: return "LPDDR4";
            case 34: return "DDR5"; case 35: return "LPDDR5"; default: return t > 0 ? "Type " + t : "RAM";
        }
    }

    static string S(object o) { return (o ?? "").ToString().Trim(); }

    static string ShortVendor(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        return s.Replace("Micro-Star International Co., Ltd.", "MSI")
                .Replace("ASUSTeK COMPUTER INC.", "ASUS")
                .Replace("Gigabyte Technology Co., Ltd.", "Gigabyte")
                .Replace("ASRock Incorporation", "ASRock")
                .Replace("G Skill Intl", "G.Skill");
    }

    public static HostInfo Detect()
    {
        var h = new HostInfo();
        try
        {
            foreach (ManagementObject o in new ManagementObjectSearcher("SELECT Name,MaxClockSpeed,NumberOfCores,NumberOfLogicalProcessors FROM Win32_Processor").Get())
            {
                h.CpuName = S(o["Name"]).Replace("(R)", "").Replace("(TM)", "");
                while (h.CpuName.Contains("  ")) h.CpuName = h.CpuName.Replace("  ", " ");
                h.CpuBaseMHz = Convert.ToInt32(o["MaxClockSpeed"] ?? 0);
                h.CpuCores += Convert.ToInt32(o["NumberOfCores"] ?? 0);
                h.CpuThreads += Convert.ToInt32(o["NumberOfLogicalProcessors"] ?? 0);
            }
        }
        catch { }
        if (h.CpuThreads == 0) h.CpuThreads = Environment.ProcessorCount;
        if (h.CpuCores == 0) h.CpuCores = Math.Max(1, h.CpuThreads / 2);
        DetectCoreTypes(h);

        try
        {
            foreach (ManagementObject o in new ManagementObjectSearcher("SELECT Manufacturer,Model FROM Win32_ComputerSystem").Get())
                h.PcModel = ShortVendor((S(o["Manufacturer"]) + " " + S(o["Model"])).Trim());
            foreach (ManagementObject o in new ManagementObjectSearcher("SELECT Manufacturer,Product FROM Win32_BaseBoard").Get())
                h.BoardName = ShortVendor((S(o["Manufacturer"]) + " " + S(o["Product"])).Trim());
        }
        catch { }

        try
        {
            foreach (ManagementObject o in new ManagementObjectSearcher("SELECT Manufacturer,PartNumber,Capacity,Speed,ConfiguredClockSpeed,SMBIOSMemoryType FROM Win32_PhysicalMemory").Get())
            {
                h.RamSticks++;
                h.RamBytes += Convert.ToInt64(o["Capacity"] ?? 0L);
                int cfg = Convert.ToInt32(o["ConfiguredClockSpeed"] ?? 0), sp = Convert.ToInt32(o["Speed"] ?? 0);
                h.RamMHz = Math.Max(h.RamMHz, cfg > 0 ? cfg : sp);
                int t = Convert.ToInt32(o["SMBIOSMemoryType"] ?? 0);
                if (t > 0) h.RamSmbiosType = t;
                string rate = cfg > 0 ? cfg + " MT/s" : sp > 0 ? sp + " MT/s" : "?";
                h.Modules.Add(string.Format("{0} GB {1} · {2} · {3} {4}", Convert.ToInt64(o["Capacity"] ?? 0L) >> 30, MemTypeName(t), rate, S(o["Manufacturer"]), S(o["PartNumber"])).Trim());
                if (h.RamMaker == "") h.RamMaker = ShortVendor(S(o["Manufacturer"]));
                if (h.RamPart == "") h.RamPart = S(o["PartNumber"]);
            }
        }
        catch { }
        h.RamType = MemTypeName(h.RamSmbiosType);

        DetectGpus(h);

        var scr = Screen.PrimaryScreen;
        h.MonitorCount = Math.Max(1, Screen.AllScreens != null ? Screen.AllScreens.Length : 1);
        h.ScreenPtW = scr.Bounds.Width; h.ScreenPtH = scr.Bounds.Height;
        var dm = new DEVMODE(); dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
        if (EnumDisplaySettings(null, -1, ref dm)) { h.ScreenW = dm.dmPelsWidth; h.ScreenH = dm.dmPelsHeight; h.ScreenHz = dm.dmDisplayFrequency; }
        else { h.ScreenW = h.ScreenPtW; h.ScreenH = h.ScreenPtH; }

        // Max Safe profile: leaves just enough CPU/RAM for Windows + Vulkan vGPU driver
        int ramGB = h.TotalRamGB;
        h.ReservedCores = h.CpuThreads >= 16 ? 2 : (h.CpuThreads >= 6 ? 1 : 0);
        h.MaxSafeCores = Math.Max(2, h.CpuThreads - h.ReservedCores);
        h.ReservedRamGB = ramGB >= 48 ? 6 : (ramGB >= 24 ? 4 : (ramGB >= 12 ? 3 : 2));
        h.MaxSafeRamGB = Math.Max(4, ramGB - h.ReservedRamGB);

        // Recommended profile (fast & stable without starving Windows)
        // On Intel hybrid CPUs (P+E cores), use P-core threads; on uniform CPUs (e.g. AMD Ryzen), use half of host threads.
        int pt = (h.ECores > 0 && h.PThreads > 0) ? h.PThreads : Math.Max(4, h.CpuThreads / 2);
        h.SugCores = Math.Max(4, Math.Min(pt, Math.Min(16, h.MaxSafeCores)));
        if (h.SugCores % 2 == 1 && h.SugCores > 4) h.SugCores--;
        h.SugRamGB = ramGB >= 64 ? 32 : ramGB >= 32 ? 16 : ramGB >= 16 ? 8 : 4;

        var bestDiscrete = h.Gpus
            .Where(g => g.Name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0 || g.Name.IndexOf("Radeon", StringComparison.OrdinalIgnoreCase) >= 0)
            .OrderByDescending(g => g.VramBytes)
            .FirstOrDefault();
        var prim = h.Gpus.FirstOrDefault(g => g.Primary);
        h.SugGpu = bestDiscrete != null ? bestDiscrete.Name : (prim != null ? prim.Name : (h.Gpus.Count > 0 ? h.Gpus[0].Name : ""));
        h.SugRes = (h.ScreenW >= 3840 && h.ScreenH >= 2160) ? "3840x2160"
                 : (h.ScreenW >= 2560 && h.ScreenH >= 1440) ? "2560x1440"
                 : "1920x1080";
        return h;
    }

    static Dictionary<string, long> ReadRegistryVram()
    {
        var map = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using (var baseKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\ControlSet001\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
            {
                if (baseKey == null) return map;
                foreach (var sub in baseKey.GetSubKeyNames())
                {
                    if (sub.Length != 4) continue;
                    try
                    {
                        using (var k = baseKey.OpenSubKey(sub))
                        {
                            if (k == null) continue;
                            string desc = S(k.GetValue("DriverDesc"));
                            if (desc.Length == 0) continue;
                            object qw = k.GetValue("HardwareInformation.qwMemorySize");
                            long vram = 0;
                            if (qw is long) vram = (long)qw;
                            else if (qw is byte[] && ((byte[])qw).Length >= 8) vram = BitConverter.ToInt64((byte[])qw, 0);
                            else
                            {
                                object dw = k.GetValue("HardwareInformation.MemorySize");
                                if (dw is int) vram = (uint)(int)dw;
                                else if (dw is byte[] && ((byte[])dw).Length >= 4) vram = BitConverter.ToUInt32((byte[])dw, 0);
                            }
                            if (vram > 0 && (!map.ContainsKey(desc) || vram > map[desc]))
                                map[desc] = vram;
                        }
                    }
                    catch { }
                }
            }
        }
        catch { }
        return map;
    }

    static void DetectGpus(HostInfo h)
    {
        string primary = "";
        var dd = new DISPLAY_DEVICE(); dd.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
        for (int i = 0; EnumDisplayDevices(null, i, ref dd, 0); i++)
        {
            if ((dd.StateFlags & 4) != 0) primary = dd.DeviceString;
            dd.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
        }
        var regVram = ReadRegistryVram();
        try
        {
            using (var query = new ManagementObjectSearcher("SELECT Name,PNPDeviceID,AdapterRAM FROM Win32_VideoController"))
            using (var devices = query.Get())
            {
                foreach (ManagementObject device in devices)
                {
                    string name = S(device["Name"]);
                    if (name.Length == 0 || !S(device["PNPDeviceID"]).StartsWith(@"PCI\", StringComparison.OrdinalIgnoreCase)) continue;
                    long vram = 0;
                    if (regVram.ContainsKey(name)) vram = regVram[name];
                    else
                    {
                        try { vram = Convert.ToInt64(device["AdapterRAM"] ?? 0L); } catch { }
                    }
                    h.Gpus.Add(new GpuInfo { Name = name, VramBytes = vram, Primary = string.Equals(name, primary, StringComparison.OrdinalIgnoreCase) });
                }
            }
        }
        catch { }
    }

    // Intel hybrid P-core / E-core detection via GetLogicalProcessorInformationEx
    static void DetectCoreTypes(HostInfo h)
    {
        try
        {
            int len = 0;
            GetLogicalProcessorInformationEx(0, IntPtr.Zero, ref len);
            IntPtr buf = Marshal.AllocHGlobal(len);
            try
            {
                if (!GetLogicalProcessorInformationEx(0, buf, ref len)) return;
                var cores = new List<Tuple<int, bool, ulong>>();
                int off = 0;
                while (off < len)
                {
                    IntPtr p = buf + off;
                    int size = Marshal.ReadInt32(p, 4);
                    byte flags = Marshal.ReadByte(p, 8), eff = Marshal.ReadByte(p, 9);
                    short groups = Marshal.ReadInt16(p, 30);
                    ulong mask = groups > 0 && Marshal.ReadInt16(p, 40) == 0 ? (ulong)Marshal.ReadInt64(p, 32) : 0;
                    cores.Add(Tuple.Create((int)eff, (flags & 1) != 0, mask));
                    off += size;
                }
                int maxEff = cores.Max(c => c.Item1);
                bool hybrid = cores.Any(c => c.Item1 != maxEff);
                foreach (var c in cores)
                {
                    if (!hybrid || c.Item1 == maxEff) { h.PCores++; h.PThreads += c.Item2 ? 2 : 1; h.PCoreMask |= c.Item3; }
                    else h.ECores++;
                }
            }
            finally { Marshal.FreeHGlobal(buf); }
        }
        catch { }
    }

    public string CpuLine(bool en)
    {
        string name = string.IsNullOrEmpty(CpuName) ? (en ? "Unknown CPU" : "Chưa rõ CPU") : CpuName;
        string clk = CpuBaseMHz > 0 ? " · " + (CpuBaseMHz / 1000.0).ToString("0.##") + " GHz" : "";
        string ct = en
            ? string.Format("{0} Cores / {1} Threads", CpuCores, CpuThreads)
            : string.Format("{0} nhân / {1} luồng", CpuCores, CpuThreads);
        string hyb = ECores > 0 ? string.Format(" ({0}P + {1}E)", PCores, ECores) : "";
        return string.Format("{0} · {1}{2}{3}", name, ct, hyb, clk);
    }

    public string RamLine(int vmRamGB, bool en)
    {
        string spec = RamType;
        if (RamMHz > 0) spec += " " + RamMHz + " MT/s";
        string sticks = RamSticks > 0 ? string.Format(" ({0}×{1} GB{2})", RamSticks, Math.Max(1, TotalRamGB / RamSticks), string.IsNullOrEmpty(RamMaker) ? "" : " " + RamMaker) : "";
        return en
            ? string.Format("{0} GB / {1} GB {2}{3}", vmRamGB, TotalRamGB, spec, sticks)
            : string.Format("{0} GB / {1} GB {2}{3}", vmRamGB, TotalRamGB, spec, sticks);
    }

    public string GpuLine(string selectedGpu, bool en)
    {
        var g = Gpus.FirstOrDefault(x => string.Equals(x.Name, selectedGpu, StringComparison.OrdinalIgnoreCase)) ?? Gpus.FirstOrDefault();
        string name = !string.IsNullOrEmpty(selectedGpu) ? selectedGpu : (g != null ? g.Name : (en ? "Auto Vulkan GPU" : "Tự động chọn GPU"));
        string vram = (g != null && g.VramBytes >= (1L << 30)) ? string.Format(" ({0} GB VRAM)", (long)Math.Round(g.VramBytes / (double)(1L << 30))) : "";
        return name + vram + " · Metal 3 (Vulkan 1.4)";
    }

    public string Report() { return Report(false); }

    public string Report(bool en)
    {
        var sb = new StringBuilder();
        if (en)
        {
            sb.AppendLine("• Windows Host: " + Environment.MachineName + " — " + PcModel + (BoardName != "" && !PcModel.Contains(BoardName) ? " / " + BoardName : ""));
            sb.AppendLine("• CPU: " + CpuLine(true));
            sb.AppendLine(Modules.Count == 0 ? "• RAM: Unable to read SMBIOS" : "• Installed RAM: " + TotalRamGB + " GB " + RamType + (RamMHz > 0 ? " @ " + RamMHz + " MT/s" : ""));
            foreach (var group in Modules.GroupBy(description => description))
                sb.AppendLine("    " + group.Count() + " × " + group.Key);
            foreach (var g in Gpus)
                sb.AppendLine("• GPU: " + g.Name + (g.VramBytes >= (1L << 30) ? " — " + (long)Math.Round(g.VramBytes / (double)(1L << 30)) + " GB VRAM" : "") + (g.Primary ? "  [Primary Display]" : ""));
            sb.AppendLine(string.Format("• Primary Display: {0}×{1} @ {2} Hz (Windows logical: {3}×{4})", ScreenW, ScreenH, ScreenHz, ScreenPtW, ScreenPtH));
        }
        else
        {
            sb.AppendLine("• Máy Windows: " + Environment.MachineName + " — " + PcModel + (BoardName != "" && !PcModel.Contains(BoardName) ? " / " + BoardName : ""));
            sb.AppendLine("• CPU: " + CpuLine(false));
            sb.AppendLine(Modules.Count == 0 ? "• RAM: chưa đọc được SMBIOS" : "• RAM lắp đặt: " + TotalRamGB + " GB " + RamType + (RamMHz > 0 ? " @ " + RamMHz + " MT/s" : ""));
            foreach (var group in Modules.GroupBy(description => description))
                sb.AppendLine("    " + group.Count() + " × " + group.Key);
            foreach (var g in Gpus)
                sb.AppendLine("• GPU: " + g.Name + (g.VramBytes >= (1L << 30) ? " — " + (long)Math.Round(g.VramBytes / (double)(1L << 30)) + " GB VRAM" : "") + (g.Primary ? "  [đang xuất màn hình chính]" : ""));
            sb.AppendLine(string.Format("• Màn hình chính: {0}×{1} @ {2} Hz (scale Windows: {3}×{4})", ScreenW, ScreenH, ScreenHz, ScreenPtW, ScreenPtH));
        }
        return sb.ToString();
    }

    public string SmbiosMemArgs()
    {
        if (RamMHz <= 0) return "";
        int t = RamSmbiosType > 0 ? RamSmbiosType : 26;
        return "-smbios type=17,speed=" + RamMHz + ",memory_type=" + t;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetLogicalProcessorInformationEx(int rel, IntPtr buf, ref int len);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplayDevices(string dev, int i, ref DISPLAY_DEVICE dd, int flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplaySettings(string dev, int mode, ref DEVMODE dm);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }
}
