=====================================================================
  MacVMStudio by HauTranVN (v2.3 - Offline Full Patch Edition)
  Huong dan nhanh (VN) / Quick Start Guide (EN)
=====================================================================

[TIENG VIET]
Ben trong goi Zip nay gom:
  1. MacVMStudio by HauTranVN Setup.exe
     -> Bo cai dat offline da tich hop san Engine Reims-vGPU + QEMU
        da va loi (Blender/C4D Metal 3, HiDPI Retina, sua chuot,
        chong dung cong sata.4 -> sata.5). Co nut doi ngon ngu VN/EN.
  2. Huong-dan-cai-dat-va-su-dung-MacVMStudio-by-HauTranVN.pdf
     -> Tai lieu huong dan chi tiet 6 trang (Tieng Viet, co anh chup).
  3. MacVMStudio-by-HauTranVN-User-Guide-EN.pdf
     -> Tai lieu huong dan chi tiet 6 trang (Tieng Anh, co anh chup).

Diem moi o ban v2.3:
  - Ho tro chon 4 nguon cai macOS khi bam "3. Tao VM & Tai macOS":
    (1) Recovery Online (~1 GB)
    (2) Tai Full Offline Installer tren Windows (13-20 GB, co Resume)
    (3) Chon file bo cai co san (.dmg zlib / .img / .iso)
    (4) Nhap o dia macOS da cai san (.qcow2 / .img -> vao thang Desktop)
  - Thanh ProgressBar + Live Monitor doc truc tiep % tai/convert/copy
    va theo doi disk.qcow2 (+MB/s), CPU%, I/O + nhip tim trong log
    khi dang cai macOS Recovery de chac chan khong bi treo.

Thu tu cai dat nhanh:
  Buoc 1: Chay "MacVMStudio by HauTranVN Setup.exe" -> bam "Cai dat ngay"
          (Neu may moi vua bat WHPX lan dau -> Khoi dong lai Windows 1 lan).
  Buoc 2: Mo "MacVMStudio by HauTranVN" -> bam "3. Tao VM & Tai macOS"
          -> chon tai truc tiep hoac chon file macOS co san.
  Buoc 3: Bam "Khoi dong macOS" -> cai macOS (hoac vao thang Desktop neu
          nhap o dia .qcow2). Xong vao tab Tinh chinh Nang cao bam
          "Thao dia cai (Eject)" de mo toc do NVMe & tu bat lai mang.
  Buoc 4: Trong macOS mo dia MACVM_SETUP ngoai Desktop -> bam dup
          "Install MacVM Tools.terminal" de copy/paste 2 chieu.

---------------------------------------------------------------------

[ENGLISH]
Files included in this package:
  1. MacVMStudio by HauTranVN Setup.exe
     -> Offline all-in-one installer bundling the pre-patched
        Reims-vGPU + QEMU engine (VN/EN toggle included).
  2. MacVMStudio-by-HauTranVN-User-Guide-EN.pdf
     -> Complete 6-page illustrated English user guide.
  3. Huong-dan-cai-dat-va-su-dung-MacVMStudio-by-HauTranVN.pdf
     -> Complete 6-page illustrated Vietnamese user guide.

What's new in v2.3:
  - 4 macOS Install Sources in "3. Create VM & macOS":
    (1) Online Recovery (~1 GB)
    (2) Full Offline Download on Windows (13-20 GB, resumable & cached)
    (3) Local Installer File (.dmg zlib / .img / .iso)
    (4) Pre-installed macOS Disk (.qcow2 / .img -> instant Desktop)
  - Live ProgressBar & Recovery Install Monitor showing exact % during
    download/convert/copy and live disk.qcow2 growth, CPU%, I/O MB/s +
    console heartbeats during macOS Recovery so it never looks frozen.

Quick Start:
  Step 1: Run "MacVMStudio by HauTranVN Setup.exe" -> switch to EN if
          desired -> click "Install Now" (reboot once if WHPX was just enabled).
  Step 2: Open "MacVMStudio by HauTranVN" -> click "3. Create VM & macOS"
          -> download or browse for a local macOS installer/disk.
  Step 3: Click "Start macOS" -> finish macOS setup -> click "Eject Installer"
          in Advanced Tuning to unlock full NVMe speed & re-enable networking.
  Step 4: Inside macOS, open MACVM_SETUP on Desktop and double-click
          "Install MacVM Tools.terminal" for 2-way copy/paste & folder sync.
=====================================================================
