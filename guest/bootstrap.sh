#!/bin/bash
# MacVM Tools bootstrap: chay nen qua LaunchAgent. Luon lay ban loop.sh moi nhat tu MacVM Studio (Windows).
export LANG=en_US.UTF-8 LC_ALL=en_US.UTF-8
S=http://10.0.2.2:18765
D="$HOME/Library/Application Support/MacVMTools"
mkdir -p "$D"
while true; do
  if curl -sf -m 5 "$S/tools/loop.sh" -o "$D/loop.sh.new" && [ -s "$D/loop.sh.new" ]; then
    mv -f "$D/loop.sh.new" "$D/loop.sh"
  fi
  [ -f "$D/loop.sh" ] && /bin/bash "$D/loop.sh"
  sleep 5
done
