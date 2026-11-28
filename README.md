# MacVMStudio by HauTranVN (v2.3)

[![Download Latest Release](https://img.shields.io/badge/Download-v2.3%20Full%20Package-brightgreen?style=for-the-badge)](https://github.com/toanhau/MacVMStudio-by-HauTranVN/releases/latest)
[![Donate via PayPal](https://img.shields.io/badge/Donate-PayPal-00457C?style=for-the-badge&logo=paypal&logoColor=white)](https://paypal.me/hautranvn)

Run macOS on Windows with **Metal 3 GPU acceleration** (`Reims-vGPU` / `metal2vulkan` over Vulkan), **HiDPI Retina (1:1)** scaling, **offline/local macOS image import**, **live download & install progress monitor**, and **two-way clipboard & file sharing** (`MacVM Tools`).

> **Download / Tải về:** Go to [**Releases**](https://github.com/toanhau/MacVMStudio-by-HauTranVN/releases/latest) and download `MacVMStudio-by-HauTranVN-v2.3-Full.zip` (132.69 MB, includes offline patched engine + VN/EN PDF guides).  
> **SHA-256:** `2632780DBF8507028CFF85F88605B8B3AB86599BFEE6D84E86F0DE81420E4EFF`

---

## What's New in v2.3
- **4 macOS Install Sources in `3. Create VM & macOS` (plus Advanced Tuning):**
  1. **Online Recovery (~1 GB)** — default Apple Recovery download.
  2. **Full Offline Installer (13–20 GB)** — resumable download on Windows, cached in `~\.local\share\reims-ctl\installers\` so you can reuse or copy it across PCs.
  3. **Local Installer File (`.dmg` zlib / `.img` / `.iso`)** — browse to a pre-downloaded macOS installer and skip downloading.
  4. **Pre-installed macOS Disk (`.qcow2` / `.img`)** — import an existing macOS disk (`copy` or `in-place`) and boot straight to Desktop in under a minute.
- **Live ProgressBar & Install Monitor:**
  - Parses real-time `%` progress from `reims-ctl` during macOS download, DMG conversion, and disk copy.
  - While macOS Recovery is installing inside QEMU, monitors live `disk.qcow2` growth (+MB/s), CPU%, I/O throughput, and logs a 60-second heartbeat so you always know it is progressing and not frozen.
- **Auto Network Re-enable on Eject:** VMs installed offline (`--network false`) automatically re-enable networking and upgrade to NVMe once you click **Eject Installer**.

---

## English Overview

### What you get
- **All-in-one offline installer (`MacVMStudio by HauTranVN Setup.exe`):** Includes the pre-patched QEMU + Reims-vGPU engine (no MSYS2, Rust, or manual building required) with a `VN | EN` language toggle.
- **Real GPU Acceleration (Metal via Vulkan):** Supports Metal-accelerated graphics apps such as **Photoshop, Blender, Cinema 4D (C4D)**, etc., plus crisp **HiDPI Retina** display scaling.
- **Flexible macOS Sources:** Download Online Recovery, download resumable Full Offline installers, browse for a local `.dmg`/`.img` installer, or import a pre-installed `.qcow2` disk.
- **Two-way Integration (`MacVM Tools`):** Copy/paste text, images, and files between Windows and macOS (`Ctrl+C` ↔ `Cmd+V`), plus automatic folder sync (`C:\MacVM-Share` ↔ `~/MacVM-Share`) and WebDAV.
- **Hardware Auto-Detection:** Automatically detects CPU, RAM, GPU, and display resolution on first launch for optimal settings.
- *(Note: Multi-monitor is disabled in v2.3; single-display mode is enforced for stability.)*

### Requirements & Performance
- **GPU:** Vulkan-capable GPU (AMD / NVIDIA / Intel) with up-to-date drivers.
- **CPU & RAM:** Windows Hypervisor Platform (**WHPX**) enabled (the installer can enable it automatically).
- **Storage:** SSD / NVMe recommended (remember to click **Eject Installer** after macOS setup completes to unlock full NVMe speed).
- **Internet:** Required only if downloading macOS from Apple's servers (can be skipped by using a local offline installer or pre-installed disk).

### Support / Issues
- If you encounter any errors, please open an **Issue** and attach/copy the log output.

---

## Giới thiệu Tiếng Việt

### Tính năng chính (v2.3)
- **Bộ cài 1 file duy nhất (`MacVMStudio by HauTranVN Setup.exe`):** Đóng gói sẵn toàn bộ Engine đã vá (offline, không cần MSYS2/Rust hay tự build), có nút chuyển ngôn ngữ **`VN | EN`** khi cài.
- **4 nguồn cài macOS linh hoạt (Mới ở v2.3):** Tải Online Recovery (~1 GB), tải **Full Offline Installer có Resume (13–20 GB)**, **chọn đường dẫn file bộ cài có sẵn (`.dmg`/`.img`)**, hoặc **nhập thẳng ổ cứng `.qcow2` đã cài sẵn** để vào Desktop trong 1 phút.
- **Thanh ProgressBar & Theo dõi cài đặt trực tiếp (Live Monitor):** Hiện đúng `%` lúc tải / chuyển đổi DMG / copy ổ; khi đang cài trong macOS Recovery thì tự đo dung lượng `disk.qcow2` tăng thực tế (+MB/s), CPU%, tốc độ I/O và ghi nhịp tim vào log mỗi phút để chắc chắn không bị treo.
- **Tăng tốc đồ họa thật (Metal qua Vulkan):** Chạy mượt giao diện macOS, hỗ trợ **HiDPI Retina (1:1)** và các phần mềm đồ họa nặng cần Metal như **Photoshop, Blender, Cinema 4D (C4D)**...
- **Trao đổi dữ liệu 2 chiều (`MacVM Tools`):** Copy/paste chữ, ảnh, file qua lại giữa Windows và macOS (`Ctrl+C ↔ Cmd+V`), tự đồng bộ thư mục `C:\MacVM-Share ↔ ~/MacVM-Share` và hỗ trợ WebDAV.
- *(Lưu ý: Bản v2.3 cố định chạy 1 màn hình để đảm bảo ổn định nhất.)*

### Hướng dẫn nhanh
1. Tải `MacVMStudio-by-HauTranVN-v2.3-Full.zip` tại mục [**Releases**](https://github.com/toanhau/MacVMStudio-by-HauTranVN/releases/latest) và giải nén.
2. Chạy **`MacVMStudio by HauTranVN Setup.exe`** → bấm **Cài đặt ngay** (khởi động lại Windows 1 lần nếu mới bật WHPX).
3. Mở **MacVMStudio by HauTranVN** → bấm **3. Tạo VM & Tải macOS** (chọn tải mới hoặc chọn file macOS có sẵn) → **Khởi động macOS**.
4. Sau khi cài xong, vào tab **Tinh chỉnh Nâng cao** bấm **Tháo đĩa cài (Eject)** để mở tốc độ NVMe (và tự bật lại mạng nếu cài offline).
5. Trong macOS, mở đĩa `MACVM_SETUP` ngoài Desktop → bấm đúp `Install MacVM Tools.terminal` (1 lần duy nhất).
6. Xem hướng dẫn chi tiết (kèm ảnh chụp & bảng thời gian chờ) trong 2 file PDF đi kèm trong gói Zip.

---

## Repository Structure & Build from Source

```text
├── src/           # C# WinForms app (MacVMStudio, HostInfo, ClipBridge, MacVMDrop) + Tools ISO builder
├── installer/     # Bilingual VN/EN self-extracting Windows GUI installer (SetupWizard.cs + app.ico)
├── guest/         # macOS guest agent scripts (two-way clipboard & C:\MacVM-Share sync)
├── scripts/       # PowerShell engine helper & uninstaller scripts
├── patches/       # Unified diffs applied to upstream metal2vulkan, reims-vgpu, and QEMU
├── docs/          # Quickstart text & engine build manifest
└── build.ps1      # One-command build using built-in Windows .NET Framework 4.x csc.exe
```

### Build the Windows GUI & Installer (no Visual Studio needed)
```powershell
git clone https://github.com/toanhau/MacVMStudio-by-HauTranVN.git
cd MacVMStudio-by-HauTranVN
.\build.ps1
```
Compiled executables (`MacVMStudio.exe`, `MacVMDrop.exe`, `SetupStub.exe`) are output to `dist/`.  
Pre-compiled binaries and the offline patched QEMU + Reims-vGPU engine are distributed in [**Releases**](https://github.com/toanhau/MacVMStudio-by-HauTranVN/releases/latest) (excluded from Git to keep the repository lightweight).

---

## Donate / Ủng hộ tác giả

Nếu dự án này giúp ích cho công việc của bạn, bạn có thể ủng hộ mình qua PayPal:  
👉 **[https://paypal.me/hautranvn](https://paypal.me/hautranvn)**

---

## Credits & Acknowledgements

This project builds upon and bundles work from the following open-source projects and authors:
- **[reims-vgpu](https://github.com/steelbrain/reims-vgpu) & [metal2vulkan](https://github.com/steelbrain/metal2vulkan)** by **[@steelbrain](https://github.com/steelbrain)** — Reims virtual GPU, `reims-ctl`, and Metal-to-Vulkan translation layer.
- **[QEMU](https://www.qemu.org/)** — Open-source machine emulator and virtualizer.
- **[OpenCore](https://github.com/acidanthera/OpenCorePkg), [Lilu](https://github.com/acidanthera/Lilu), & [RestrictEvents](https://github.com/acidanthera/RestrictEvents)** by **Acidanthera** — macOS bootloader and kernel extensions.
- **[SDL3](https://github.com/libsdl-org/SDL)** — Cross-platform windowing and input layer.
- **MacVMStudio packaging, patches & bilingual guides** by **HauTranVN**.
