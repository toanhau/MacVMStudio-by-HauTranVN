"""Build the Finder-readable guest tools disc. Requires pycdlib."""
import io
from pathlib import Path
import plistlib
import pycdlib

root = Path(__file__).resolve().parent.parent
volume = "MACVM_SETUP"
disc = pycdlib.PyCdlib()
disc.new(interchange_level=3, joliet=3, rock_ridge="1.09", vol_ident=volume)

def add(short, name, data, mode):
    disc.add_fp(io.BytesIO(data), len(data), iso_path="/" + short + ";1",
                rr_name=name, joliet_path="/" + name, file_mode=mode)

for short, name, src in [
    ("INSTALL.COMMAND", "Cài MacVM Tools.command", "install.command"),
    ("UNINST.COMMAND", "Gỡ MacVM Tools.command", "uninstall.command"),
    ("BOOTSTRA.SH", "bootstrap.sh", "bootstrap.sh"),
    ("OFFLINE.SH", "install-offline.sh", "install-offline.sh"),
]:
    add(short, name, (root / "guest" / src).read_bytes().replace(b"\r\n", b"\n"), 0o100755)

profile = {"name": "Install MacVM Tools", "type": "Window Settings", "ProfileCurrentVersion": 2.07,
           "CommandString": '/bin/bash "/Volumes/' + volume + '/Cài MacVM Tools.command"',
           "RunCommandAsShell": False}
add("SETUP.TERMINAL", "Install MacVM Tools.terminal", plistlib.dumps(profile), 0o100644)
disc.write(str(root / "macvm-tools-clipboard.iso"))
disc.close()
