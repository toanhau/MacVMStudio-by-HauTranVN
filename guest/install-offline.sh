#!/bin/sh
# MacVMStudio v2.3.1 — Cai macOS Full Offline trong Recovery (khong dung lenh installer bi relocatable="/")
# Chay tu dia MACVM_SETUP: sh /Volumes/MACVM_SETUP/install-offline.sh
P="/Volumes/Installer/InstallAssistant.pkg"
if [ ! -f "$P" ]; then
  echo "LOI: khong thay $P - may ao khong gan bo cai Offline"
  ls /Volumes
  exit 1
fi

# Tim o dich APFS da Erase: uu tien Macintosh HD, Untitled, roi toi bat ky o ghi duoc nao trong /Volumes
T=""
for v in "/Volumes/Macintosh HD" "/Volumes/Untitled"; do
  if [ -d "$v" ] && touch "$v/.mvm_wtest" 2>/dev/null; then
    rm -f "$v/.mvm_wtest"
    T="$v"
    break
  fi
done
if [ -z "$T" ]; then
  for v in /Volumes/*; do
    [ -d "$v" ] || continue
    bn="${v##*/}"
    case "$bn" in
      Installer|MACVM_SETUP|"macOS Base System"|"OS X Base System"|Update|Preboot|VM|Recovery|Install*) continue ;;
    esac
    if touch "$v/.mvm_wtest" 2>/dev/null; then
      rm -f "$v/.mvm_wtest"
      T="$v"
      break
    fi
  done
fi
if [ -z "$T" ]; then
  echo "LOI: chua Erase o dia. Vao Disk Utility -> Erase o lon nhat thanh APFS ten Macintosh HD"
  ls /Volumes
  exit 1
fi
echo "O dich: $T"

# 1/3: Uu tien bung khung app tu chinh InstallAssistant.pkg de khop 100% build voi SharedSupport.dmg;
# chi fallback sang app co san trong Recovery neu pkgutil loi.
S=""
FROM_PKG=0
echo "1/3 Giai nen khung app tu goi cai offline..."
rm -rf "$T/.mx"
if pkgutil --expand-full "$P" "$T/.mx" 2>/dev/null; then
  S=$(find "$T/.mx" -maxdepth 5 -name "Install macOS*.app" -type d 2>/dev/null | head -n 1)
  if [ -n "$S" ] && [ -f "$S/Contents/Resources/startosinstall" ]; then
    FROM_PKG=1
  else
    S=""
  fi
fi

if [ -z "$S" ]; then
  echo "  (pkgutil khong ra app, thu dung app co san trong Recovery...)"
  for a in /Install\ macOS*.app /Applications/Install\ macOS*.app; do
    if [ -f "$a/Contents/Resources/startosinstall" ]; then
      S="$a"
      break
    fi
  done
fi

if [ -z "$S" ]; then
  echo "LOI: khong tim thay app Install macOS (startosinstall)"
  rm -rf "$T/.mx"
  exit 1
fi

A="$T/Applications/${S##*/}"
mkdir -p "$T/Applications"
rm -rf "$A"
if [ "$FROM_PKG" = "1" ]; then
  echo "  Di chuyen app vao $A..."
  mv "$S" "$A" || { cp -R "$S" "$A" || exit 1; }
else
  echo "  Chep app tu Recovery: $S -> $A..."
  cp -R "$S" "$A" || exit 1
fi
rm -rf "$T/.mx"

# 2/3: Dat InstallAssistant.pkg lam SharedSupport.dmg (dung viec postinstall cua Apple lam)
mkdir -p "$A/Contents/SharedSupport"
SS="$A/Contents/SharedSupport/SharedSupport.dmg"
if [ ! -f "$SS" ] || [ "$(wc -c < "$SS" 2>/dev/null || echo 0)" -lt 1000000000 ]; then
  echo "2/3 Chep goi cai vao o (10-20 GB, vai phut, dung tat may)..."
  cp "$P" "$SS" || { echo "LOI: chep that bai (o ao day? Hay dung Cai lai macOS voi o lon hon)"; exit 1; }
else
  echo "2/3 SharedSupport.dmg da san sang."
fi

chmod -R 755 "$A" 2>/dev/null || true

# 3/3: Chay trinh cai dat offline
echo "3/3 Chay trinh cai macOS. May ao se tu khoi dong lai vao trinh cai..."
exec "$A/Contents/Resources/startosinstall" --agreetolicense --volume "$T"
