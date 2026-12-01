# Engine Patches (`v2.3.1`)

This directory contains the unified diffs applied to the upstream open-source engine components bundled in the **MacVMStudio by HauTranVN v2.3.1** release:

1. **`metal2vulkan-blender-f32-predicate.patch`**
   - Upstream base: [`steelbrain/metal2vulkan`](https://github.com/steelbrain/metal2vulkan) commit `fc9c99916d18c502a47df65394274e8531c3d413`
   - Fixes `f32` predicate / shader lowering issues in Metal AIR translation so **Blender, Cinema 4D (C4D), and Photoshop** render reliably over Vulkan without shader compilation crashes.

2. **`reims-vgpu.patch`**
   - Upstream base: [`steelbrain/reims-vgpu`](https://github.com/steelbrain/reims-vgpu) commit `bef77deafdf4d057a06133743fbb872c180395e0`
   - Adds full **HiDPI / Retina (2x)** display mode enumeration, fixes **SDL3 mouse capture / cursor boundary** reporting inside macOS, and optimizes **Vulkan swapchain** presentation & `rt_platform` memory behavior.

3. **`reims-ctl-exfat.patch`** *(New in v2.3.1)*
   - Applied on top of `reims-vgpu` (`crates/reims-ctl`).
   - Checks volume `FILE_SUPPORTS_REPARSE_POINTS` via `GetVolumeInformationW` and automatically redirects QEMU's `AF_UNIX` QMP socket to `%TEMP%\reims-ctl\` when the VM directory sits on an **exFAT** drive (including removable USB/SSD drives).
   - Gracefully ignores `ERROR_INVALID_FUNCTION` / `ERROR_NOT_SUPPORTED` from `FSCTL_SET_SPARSE` on exFAT during disk/OpenCore copy operations.

4. **`qemu.patch`**
   - Upstream base: QEMU submodule vendored in `steelbrain/reims-vgpu` (`vendor/qemu`)
   - Fixes Windows build without Developer Mode (`winerror 1314` fallback copy in `scripts/symlink-install-tree.py`) and improves Windows host main-loop socket polling in `util/main-loop.c`.

> Note: Local Cargo `[patch]` path overrides used during local compilation are intentionally excluded from `reims-vgpu.patch`.
