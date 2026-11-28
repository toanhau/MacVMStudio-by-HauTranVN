# MacVMStudio-by-HauTranVN
Run macOS on Windows with Metal 3 GPU acceleration (Reims-vGPU / Vulkan), HiDPI Retina &amp; two-way file sharing.# MacVMStudio by HauTranVN (v2.2)

[![Download Latest Release](https://img.shields.io/badge/Download-v2.2%20Full%20Package-brightgreen?style=for-the-badge)](https://github.com/toanhau/MacVMStudio-by-HauTranVN/releases/latest)
[![Donate via PayPal](https://img.shields.io/badge/Donate-PayPal-00457C?style=for-the-badge&logo=paypal&logoColor=white)](https://paypal.me/hautranvn)

Run macOS on Windows with **Metal 3 GPU acceleration** (`Reims-vGPU` / `metal2vulkan` over Vulkan), **HiDPI Retina (1:1)** scaling, and **two-way clipboard & file sharing** (`MacVM Tools`).

> **Download / Tải về:** Go to [**Releases**](https://github.com/toanhau/MacVMStudio-by-HauTranVN/releases/latest) and download `MacVMStudio-by-HauTranVN-v2.2-Full.zip` (134.34 MB, includes offline patched engine + VN/EN PDF guides).  
> **SHA-256:** `E2FF99967710556C90C107C92B8E657AC2C073B30B00EF7DD0868E279528157E`

---

## English Overview

### What you get
- **All-in-one offline installer (`MacVMStudio by HauTranVN Setup.exe`):** Includes the pre-patched QEMU + Reims-vGPU engine (no MSYS2, Rust, or manual building required) with a `VN | EN` language toggle.
- **Real GPU Acceleration (Metal via Vulkan):** Supports Metal-accelerated graphics apps such as **Photoshop, Blender, Cinema 4D (C4D)**, etc., plus crisp **HiDPI Retina** display scaling.
- **Two-way Integration (`MacVM Tools`):** Copy/paste text, images, and files between Windows and macOS (`Ctrl+C` ↔ `Cmd+V`), plus automatic folder sync (`C:\MacVM-Share` ↔ `~/MacVM-Share`) and WebDAV.
- **Hardware Auto-Detection:** Automatically detects CPU, RAM, GPU, and display resolution on first launch for optimal settings.
- *(Note: Multi-monitor is disabled in v2.2; single-display mode is enforced for stability.)*

### Requirements & Performance
- **GPU:** Vulkan-capable GPU (AMD / NVIDIA / Intel) with up-to-date drivers.
- **CPU & RAM:** Windows Hypervisor Platform (**WHPX**) enabled (the installer can enable it automatically).
- **Storage:** SSD / NVMe recommended (remember to click **Eject Installer** after macOS setup completes to unlock full NVMe speed).
- **Internet:** Required during VM setup to download macOS directly from Apple's servers (~25–55 minutes depending on connection).

### Support / Issues
- If you encounter any errors, please open an **Issue** and attach/copy the log output.

---

## Giới thiệu Tiếng Việt

### Tính năng chính
- **Bộ cài 1 file duy nhất (`MacVMStudio by HauTranVN Setup.exe`):** Đóng gói sẵn toàn bộ Engine đã vá (offline, không cần MSYS2/Rust hay tự build), có nút chuyển ngôn ngữ **`VN | EN`** khi cài.
- **Tăng tốc đồ họa thật (Metal qua Vulkan):** Chạy mượt giao diện macOS, hỗ trợ **HiDPI Retina (1:1)** và các phần mềm đồ họa nặng cần Metal như **Photoshop, Blender, Cinema 4D (C4D)**...
- **Trao đổi dữ liệu 2 chiều (`MacVM Tools`):** Copy/paste chữ, ảnh, file qua lại giữa Windows và macOS (`Ctrl+C ↔ Cmd+V`), tự đồng bộ thư mục `C:\MacVM-Share ↔ ~/MacVM-Share` và hỗ trợ WebDAV.
- **Tự nhận phần cứng:** Tự đo CPU/RAM/GPU khi mở lần đầu trên máy mới để áp cấu hình tối ưu.
- *(Lưu ý: Bản v2.2 cố định chạy 1 màn hình để đảm bảo ổn định nhất.)*

### Hướng dẫn nhanh
1. Tải `MacVMStudio-by-HauTranVN-v2.2-Full.zip` tại mục [**Releases**](https://github.com/toanhau/MacVMStudio-by-HauTranVN/releases/latest) và giải nén.
2. Chạy **`MacVMStudio by HauTranVN Setup.exe`** → bấm **Cài đặt ngay** (khởi động lại Windows 1 lần nếu mới bật WHPX).
3. Mở **MacVMStudio by HauTranVN** → bấm **3. Tạo VM & Tải macOS** → **Khởi động macOS**.
4. Sau khi vào macOS, mở đĩa `MACVM_SETUP` ngoài Desktop → bấm đúp `Install MacVM Tools.terminal` (1 lần duy nhất).
5. Xem hướng dẫn chi tiết (kèm ảnh chụp & bảng thời gian chờ) trong 2 file PDF đi kèm trong gói Zip.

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
