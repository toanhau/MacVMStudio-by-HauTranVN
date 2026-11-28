#!/bin/bash
# Cai MacVM Tools: chi can bam dup 1 lan. Khong can mat khau.
set -e
echo "=== Cai MacVM Tools ==="
SRC="$(cd "$(dirname "$0")" && pwd)"
D="$HOME/Library/Application Support/MacVMTools"
PL="$HOME/Library/LaunchAgents/com.macvm.tools.plist"
mkdir -p "$D" "$HOME/Library/LaunchAgents" "$HOME/Library/Logs"
cp -f "$SRC/bootstrap.sh" "$D/bootstrap.sh" && chmod 755 "$D/bootstrap.sh"
cat > "$PL" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>Label</key><string>com.macvm.tools</string>
  <key>ProgramArguments</key><array><string>/bin/bash</string><string>$D/bootstrap.sh</string></array>
  <key>RunAtLoad</key><true/>
  <key>KeepAlive</key><true/>
  <key>ProcessType</key><string>Interactive</string>
  <key>EnvironmentVariables</key><dict><key>LANG</key><string>en_US.UTF-8</string></dict>
  <key>StandardOutPath</key><string>$HOME/Library/Logs/macvm-tools.log</string>
  <key>StandardErrorPath</key><string>$HOME/Library/Logs/macvm-tools.log</string>
</dict></plist>
PLIST
launchctl bootout "gui/$(id -u)/com.macvm.tools" 2>/dev/null || true
launchctl bootstrap "gui/$(id -u)" "$PL" 2>/dev/null || launchctl load -w "$PL"
sleep 3
if curl -fsS -m 5 http://10.0.2.2:18765/agent.js -o /dev/null; then
  echo "XONG. Da ket noi voi MacVM Studio ben Windows."
else
  echo "XONG. (MacVM Studio ben Windows chua mo - mo len la tu ket noi.)"
fi
echo
echo " - Copy file: Ctrl+C trong Explorer, Cmd+V trong Finder; chieu nguoc lai Cmd+C, Ctrl+V."
echo " - Thu muc chung: ~/MacVM-Share (co loi tat tren Desktop) <-> C:\MacVM-Share"
echo " - Man hinh khong con tu tat/den."
echo "Tu khoi dong cung macOS. Dong cua so nay duoc roi."
