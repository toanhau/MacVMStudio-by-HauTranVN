=====================================================================
  MacVMStudio by HauTranVN (v2.3.1) — Huong dan nhanh / Quick Start
=====================================================================

[TIENG VIET]
Trong goi Zip nay gom:
  1. MacVMStudio by HauTranVN Setup.exe
     -> Bo cai dat day du (gom san app + Engine Reims-vGPU/QEMU da va).
  2. Huong-dan-cai-dat-va-su-dung-MacVMStudio-by-HauTranVN.pdf (3 trang, ngan gon)
  3. MacVMStudio-by-HauTranVN-User-Guide-EN.pdf (3 trang, Tieng Anh)
  4. HUONG-DAN-CAI-OFFLINE.txt -> huong dan ngan cai ban Full Offline.
  5. kiem-tra-whpx.ps1 / sua-vm-toml.ps1 -> cong cu kiem tra WHPX & sua vm.toml.

Cai dat nhanh (4 buoc):
  Buoc 1: Chay Setup.exe -> bam Cai dat. Mo app, neu den WHPX chua xanh
          thi bam "1. Bat WHPX (Admin)" -> Khoi dong lai Windows.
  Buoc 2: Bam "3. Tao VM & Tai macOS" -> chon Online (~1 GB), Full Offline
          (13-20 GB), hoac file co san -> chon o dia NTFS / exFAT (D:, E:, o roi...).
          Ca may ao lan bo cai tai moi deu luu thang ve o ban chon (khong dung FAT32).
  Buoc 3: Bam "Khoi dong macOS" -> Disk Utility -> Erase o "QEMU HARDDISK
          Media" lon nhat thanh APFS ten "Macintosh HD" -> thoat Disk Utility.
          - Ban Online: bam "Reinstall macOS" (can mang).
          - Ban Full Offline / file Offline: KHONG bam "Reinstall macOS"!
            Mo Utilities -> Terminal, quay ra app bam nut vang
            "4. Go lenh cai Offline" -> OK (app tu go trong ~4 giay).
  Buoc 4: Cai xong vao Desktop -> app tu thao dia cai & bat lai mang.
          Mo dia MACVM_SETUP -> nhap dup "Install MacVM Tools.terminal".

---------------------------------------------------------------------

[ENGLISH]
Package contents:
  1. MacVMStudio by HauTranVN Setup.exe (all-in-one app + patched engine)
  2. MacVMStudio-by-HauTranVN-User-Guide-EN.pdf (concise 3-page guide)
  3. Huong-dan-cai-dat-va-su-dung-MacVMStudio-by-HauTranVN.pdf (3-page VN)
  4. HUONG-DAN-CAI-OFFLINE.txt, kiem-tra-whpx.ps1, sua-vm-toml.ps1

Quick Start (4 steps):
  Step 1: Run Setup.exe -> Install. Open app; if WHPX is not green,
          click "1. Enable WHPX" and Restart Windows.
  Step 2: Click "3. Create VM & macOS" -> pick Online (~1 GB), Full Offline
          (13-20 GB), or a local file -> pick any NTFS / exFAT drive (D:, E:, USB SSD...).
          Both the VM and downloaded installer save straight to that drive (not FAT32).
  Step 3: Click "Start macOS" -> Disk Utility -> Erase the largest
          "QEMU HARDDISK Media" as APFS named "Macintosh HD" -> quit.
          - Online: click "Reinstall macOS" (network needed).
          - Full Offline / local offline file: Do NOT click "Reinstall macOS"!
            Open Utilities -> Terminal, then click the amber button
            "4. Type offline install" in MacVMStudio -> OK (~4 sec).
  Step 4: Once on Desktop (installer auto-ejects & network turns back on),
          open MACVM_SETUP -> double-click "Install MacVM Tools.terminal".
=====================================================================
