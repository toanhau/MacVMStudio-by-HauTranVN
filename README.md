# MacVMStudio by HauTranVN (v2.3.1)

[![Download Latest Release](https://img.shields.io/badge/Download-v2.3.1%20Full%20Package-brightgreen?style=for-the-badge)](https://github.com/toanhau/MacVMStudio-by-HauTranVN/releases/latest)
[![Donate via PayPal](https://img.shields.io/badge/Donate-PayPal-00457C?style=for-the-badge&logo=paypal&logoColor=white)](https://paypal.me/hautranvn)

Run macOS on Windows with **Metal 3 GPU acceleration** (`Reims-vGPU` / `metal2vulkan` over Vulkan), **HiDPI Retina (1:1)** scaling, **any NTFS / exFAT / USB SSD drive support**, **1-click 4-second Offline Recovery install**, **live download & install progress monitor**, and **two-way clipboard & file sharing** (`MacVM Tools`).

> **Download / Tải về:** Go to [**Releases**](https://github.com/toanhau/MacVMStudio-by-HauTranVN/releases/latest) and download `MacVMStudio-by-HauTranVN-v2.3.1-Full.zip` (122.80 MB, includes offline patched engine + concise 3-page VN/EN PDF guides).  
> **SHA-256 (Full Zip):** `F79E71D8285B926E8B577C4287D9B1BB67A14D8608382321013C422186E0DA63`  
> **SHA-256 (Setup.exe):** `04A78726F75913E79D6032113991F342939933EB122F9182FA1BAECB64C11E1D`

---

## What's New in v2.3.1
- **Install & Run VMs on Any Drive (NTFS, ReFS & exFAT — including external USB/SSD drives):**
  - Patched `reims-ctl` (`patches/reims-ctl-exfat.patch`) to automatically relocate QEMU's `qmp.sock` to `%TEMP%\reims-ctl\` when the VM resides on an **exFAT** drive (which lacks NTFS reparse points for `AF_UNIX`), and gracefully skip `FSCTL_SET_SPARSE` on exFAT during disk/OpenCore copies.
  - Both the VM (`<Drive>:\MacVM-VMs\`) **and** newly downloaded Online/Full Offline installers (`<Drive>:\MacVM-Installers\`) now save directly to the drive you choose — zero C: drive bloat. (Only FAT/FAT32 is blocked due to its 4 GB file limit.)
- **1-Click Offline Installer Fix (~4 seconds via QMP + Tools ISO):**
  - Fixes the macOS Tahoe `InstallAssistant.pkg` `relocatable="true"` failure in Recovery (`can't create the folder "//Install.xxx"`).
  - Bundles `guest/install-offline.sh` directly inside `macvm-tools-clipboard.iso` (`MACVM_SETUP`), so the **"⌨ 4. Type offline install"** button sends a single short command via QMP (~4 seconds, immune to Windows IMEs like Unikey/EVKey and macOS Recovery copy-paste limits).
  - Prioritizes `pkgutil --expand-full` from the offline `.pkg` for exact build match before running `startosinstall`, and auto-detects custom APFS volume names.
- **Redesigned Modern Dark UI (Compact & Responsive):**
  - Deep macOS-style dark palette (`#101115` / `#181A20` / `#0C0D11`), underline tab switcher, pill-shaped CPU/RAM steppers, compact window height with bottom-aligned action rows and no wasted bottom whitespace.
  - Updated concise **3-page** Vietnamese & English PDF User Guides.
- **Stability & Security Fixes:**
  - Serializes `reims-ctl` calls + repairs `vm.toml` atomically to eliminate config corruption races.
  - Fixes auto-eject threshold for Offline installs (38 GB vs 22 GB Online) so `installer.img` is never deleted prematurely if `startosinstall` is retried.
  - Supports long VM paths (≥ 100 bytes) for QMP typing and 1-second VM Pause.
  - Selects GPU by index from `reims-ctl gpus` instead of hardcoded name; removes hardcoded GPU/4K defaults from shipped config.
  - Probes WHPX directly via `WHvGetCapability` with proper priority (`VT-x BIOS` / `bcdedit Off` checked before `RebootPending`).
  - Auto-regenerates unique macOS identity (`serial`/`MLB`/`UUID`/`MAC`) **including clean `OVMF_VARS.fd`** for VMs upgrading from v2.3; keeps **SIP enabled by default** (with an optional toggle in Advanced Tuning).
  - Hardens local ClipBridge (`127.0.0.1:18765`) against cross-origin browser requests (`Host`/`Origin`/`Sec-Fetch-Site`) and caps zip transfers at 4 GB.
  - Properly detects pre-downloaded offline `.img`/`.dmg` installers (by size ≥ 4 GB) in status bar, network toggle, and live install monitor.
  - Wires up the `OpenCore boot-args` field in Advanced Tuning to real OpenCore configuration.

---

## Điểm mới & Sửa lỗi trên v2.3.1 (Tiếng Việt)
- **Hỗ trợ cài đặt & chạy máy ảo trên mọi ổ đĩa (NTFS, ReFS và cả exFAT / ổ cứng di động USB SSD):**
  - Vá trực tiếp engine `reims-ctl` (`patches/reims-ctl-exfat.patch`) tự dời socket `qmp.sock` về `%TEMP%\reims-ctl\` khi ổ chứa VM là **exFAT** và bỏ lỗi `FSCTL_SET_SPARSE`, giúp tạo và boot VM mượt mà trên ổ ngoài exFAT mà không cần format sang NTFS *(chỉ chặn FAT/FAT32 do giới hạn 4 GB/file)*.
  - Chọn ổ nào (D:, E:, ổ rời...) thì **cả máy ảo lẫn bộ cài tải mới (Online & Full Offline 13–20 GB)** đều lưu thẳng về ổ đó (`<Ổ>:\MacVM-VMs\` và `<Ổ>:\MacVM-Installers\`), không chiếm dung lượng ổ C:.
- **Sửa triệt để lỗi cài Offline macOS Tahoe & gõ lệnh tự động 1 chạm (~4 giây):**
  - Xử lý dứt lỗi `can't create the folder "//Install.xxx"` của gói `InstallAssistant.pkg` có cờ `relocatable="true"` trong Recovery.
  - Đóng gói sẵn `install-offline.sh` vào đĩa `MACVM_SETUP`; bấm nút vàng **⌨ 4. Gõ lệnh cài Offline**, app tự gửi 1 dòng lệnh thẳng vào QEMU qua QMP trong ~4 giây — không sợ Unikey/EVKey mất chữ, không cần copy-paste, tự lấy đúng bản app khớp build và hỗ trợ mọi tên ổ APFS.
- **Giao diện tối (Dark Mode) hoàn toàn mới + PDF hướng dẫn rút gọn còn 3 trang:**
  - Thiết kế lại tông tối kiểu macOS gọn gàng, căn đều đáy 2 cột không dư khoảng trống, đồng bộ cả App và trình cài đặt Setup Wizard.
  - Rút gọn 2 bản PDF hướng dẫn (Việt / Anh) còn **3 trang** ngắn gọn, dễ làm theo.
- **Loạt vá lỗi lõi & bảo mật quan trọng:**
  - Chống hỏng `vm.toml` khi ghi song song; chống bẫy tự tháo/xóa `installer.img` sớm khi cài Offline (nâng ngưỡng Auto-Eject Offline lên 38 GB).
  - Sửa nhận diện bộ cài Offline có sẵn trên máy (không còn báo nhầm *"Đang tải bộ cài từ Apple"* trên thanh trạng thái); sửa lỗi QMP/Tạm dừng 1s khi đường dẫn VM dài ≥ 100 ký tự.
  - Kiểm tra WHPX thật bằng `WHvGetCapability` và sửa thứ tự báo lỗi (không báo nhầm *"Cần khởi động lại"* khi đang tắt VT-x hoặc `bcdedit Off`).
  - Tự tạo lại danh tính Mac riêng kèm **reset sạch `OVMF_VARS.fd`** cho máy nâng cấp từ v2.3; giữ **bật SIP mặc định** (an toàn hơn cho iCloud/iMessage, có công tắc tắt ở tab Nâng cao).
  - Chọn GPU theo chỉ số `reims-ctl gpus` (bỏ tên GPU dính sẵn trong config); khóa bảo mật cổng ClipBridge `18765` chống trang web lạ đọc clipboard; nối thật ô `OpenCore boot-args` trên UI.

---

## Previous Release Highlights (v2.3)
- **4 macOS Install Sources in `3. Create VM & macOS` (plus Advanced Tuning):**
  1. **Online Recovery (~1 GB)** — default Apple Recovery download.
  2. **Full Offline Installer (13–20 GB)** — resumable download on Windows, reusable across PCs.
  3. **Local Installer File (`.dmg` zlib / `.img` / `.iso`)** — browse to a pre-downloaded macOS installer and skip downloading.
  4. **Pre-installed macOS Disk (`.qcow2` / `.img`)** — import an existing macOS disk (`copy` or `in-place`) and boot straight to Desktop in under a minute.
- **Live ProgressBar & Install Monitor:** Real-time `%` progress during download/convert/copy, plus live `disk.qcow2` growth (+MB/s), CPU%, I/O throughput, and 60-second heartbeat during macOS Recovery setup.
- **Auto Network Re-enable on Eject:** Offline-installed VMs (`--network false`) automatically re-enable networking and upgrade to NVMe once installation finishes.

---

## English Overview

### What you get
- **All-in-one offline installer (`MacVMStudio by HauTranVN Setup.exe`):** Includes the pre-patched QEMU + Reims-vGPU engine (no MSYS2, Rust, or manual building required) with a `VN | EN` language toggle.
- **Real GPU Acceleration (Metal via Vulkan):** Supports Metal-accelerated graphics apps such as **Photoshop, Blender, Cinema 4D (C4D)**, etc., plus crisp **HiDPI Retina** display scaling.
- **Flexible macOS Sources:** Download Online Recovery, download resumable Full Offline installers, browse for a local `.dmg`/`.img` installer, or import a pre-installed `.qcow2` disk.
- **Two-way Integration (`MacVM Tools`):** Copy/paste text, images, and files between Windows and macOS (`Ctrl+C` ↔ `Cmd+V`), plus automatic folder sync (`C:\MacVM-Share` ↔ `~/MacVM-Share`) and WebDAV.
- **Hardware Auto-Detection:** Automatically detects CPU, RAM, GPU, and display resolution on first launch for optimal settings.
- *(Note: Multi-monitor is disabled in v2.3.1; single-display mode is enforced for stability.)*

### Requirements & Performance
- **GPU:** Vulkan-capable GPU (AMD / NVIDIA / Intel) with up-to-date drivers.
- **CPU & RAM:** Windows Hypervisor Platform (**WHPX**) enabled (the installer can enable it automatically).
- **Storage:** SSD / NVMe recommended (the installer is ejected automatically after macOS setup completes, unlocking full NVMe speed).
- **Internet:** Required only if downloading macOS from Apple's servers (can be skipped by using a local offline installer or pre-installed disk).

### Support / Issues
- If you encounter any errors, please open an **Issue** and attach/copy the log output.

---

## Giới thiệu Tiếng Việt

### Tính năng chính (v2.3.1)
- **Bộ cài 1 file duy nhất (`MacVMStudio by HauTranVN Setup.exe`):** Đóng gói sẵn toàn bộ Engine đã vá (offline, không cần MSYS2/Rust hay tự build), có nút chuyển ngôn ngữ **`VN | EN`** khi cài.
- **Chạy trên mọi ổ đĩa NTFS / ReFS / exFAT (kể cả ổ rời USB SSD):** Chọn ổ nào thì cả máy ảo lẫn bộ cài tải mới đều lưu thẳng vào ổ đó, không tốn dung lượng ổ C:.
- **4 nguồn cài macOS linh hoạt:** Tải Online Recovery (~1 GB), tải **Full Offline Installer có Resume (13–20 GB)**, **chọn file bộ cài có sẵn (`.dmg`/`.img`)**, hoặc **nhập thẳng ổ cứng `.qcow2` đã cài sẵn** để vào Desktop trong 1 phút.
- **Thanh ProgressBar & Theo dõi cài đặt trực tiếp (Live Monitor):** Hiện đúng `%` lúc tải / chuyển đổi DMG / copy ổ; khi đang cài trong macOS Recovery thì tự đo dung lượng `disk.qcow2` tăng thực tế (+MB/s), CPU%, tốc độ I/O và ghi nhịp tim vào log mỗi phút.
- **Tăng tốc đồ họa thật (Metal qua Vulkan):** Chạy mượt giao diện macOS, hỗ trợ **HiDPI Retina (1:1)** và các phần mềm đồ họa nặng cần Metal như **Photoshop, Blender, Cinema 4D (C4D)**...
- **Trao đổi dữ liệu 2 chiều (`MacVM Tools`):** Copy/paste chữ, ảnh, file qua lại giữa Windows và macOS (`Ctrl+C ↔ Cmd+V`), tự đồng bộ thư mục `C:\MacVM-Share ↔ ~/MacVM-Share` và hỗ trợ WebDAV.
- *(Lưu ý: Bản v2.3.1 cố định chạy 1 màn hình để đảm bảo ổn định nhất.)*

### Hướng dẫn nhanh
1. Tải `MacVMStudio-by-HauTranVN-v2.3.1-Full.zip` tại mục [**Releases**](https://github.com/toanhau/MacVMStudio-by-HauTranVN/releases/latest) và giải nén.
2. Chạy **`MacVMStudio by HauTranVN Setup.exe`** → bấm **Cài đặt ngay** (khởi động lại Windows 1 lần nếu mới bật WHPX).
3. Mở **MacVMStudio by HauTranVN** → bấm **3. Tạo VM & Tải macOS** (chọn tải mới hoặc chọn file macOS có sẵn) → **Khởi động macOS**.
   - **Cài bằng bộ cài Full Offline:** trong macOS Recovery **KHÔNG bấm "Reinstall macOS"** (nút đó luôn tải macOS từ Apple, bắt phải có mạng). Vào Disk Utility → Erase ổ QEMU HARDDISK Media lớn nhất, tên `Macintosh HD`, APFS → thoát → menu **Utilities → Terminal** → quay về app bấm **⌨ 4. Gõ lệnh cài Offline**: app tự gõ lệnh ngắn `sh /Volumes/MACVM_SETUP/install-offline.sh` (~4 giây, không cần gõ tay). Script giải nén app khớp phiên bản từ gói cài và chép gói vào ổ rồi chạy `startosinstall`, tránh lỗi `relocatable` của gói Tahoe trong Recovery.
4. Cài xong thì tắt macOS (Shut Down). App tự tháo đĩa cài, lần khởi động sau tự chuyển sang NVMe và bật lại mạng nếu cài offline. Không cần bấm gì.
5. Trong macOS, mở đĩa `MACVM_SETUP` ngoài Desktop → bấm đúp `Install MacVM Tools.terminal` (1 lần duy nhất).
6. Xem hướng dẫn chi tiết (kèm ảnh chụp & bảng thời gian chờ) trong 2 file PDF đi kèm trong gói Zip.

---

## Repository Structure & Build from Source

```text
├── src/           # C# WinForms app (MacVMStudio, Diagnostics, QmpTyper, HostInfo, ClipBridge, MacVMDrop) + Tools ISO builder
├── installer/     # Bilingual VN/EN self-extracting Windows GUI installer (SetupWizard.cs + app.ico)
├── guest/         # macOS guest agent scripts (clipboard/share sync + install-offline.sh)
├── scripts/       # PowerShell engine helper, WHPX check, vm.toml repair & uninstaller scripts
├── patches/       # Unified diffs applied to upstream metal2vulkan, reims-vgpu (incl. exFAT), and QEMU
├── docs/          # Quickstart & offline install guides + engine build manifest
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
