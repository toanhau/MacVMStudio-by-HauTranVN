#!/bin/bash
# MacVM Tools loop (phat tu MacVM Studio). Thoat khi mat ket noi lau hoac co ban moi -> bootstrap tai lai.
VERSION=__VERSION__
export LANG=en_US.UTF-8 LC_ALL=en_US.UTF-8
S=http://10.0.2.2:18765
D="$HOME/Library/Application Support/MacVMTools"
SHARE="$HOME/MacVM-Share"
ST="$D/sync.state"
mkdir -p "$D" "$SHARE"
[ -e "$HOME/Desktop/MacVM-Share" ] || ln -s "$SHARE" "$HOME/Desktop/MacVM-Share" 2>/dev/null
touch "$ST"

log() { echo "$(date '+%H:%M:%S') $*"; printf '%s' "$*" | curl -s -m 3 -X POST --data-binary @- "$S/tools/log" >/dev/null 2>&1; }
b64() { printf '%s' "$1" | base64 | tr '+/' '-_' | tr -d '=\n'; }

# 1. Giu man hinh khong tat (khong can mat khau)
caffeinate -di -w $$ &
defaults -currentHost write com.apple.screensaver idleTime 0 2>/dev/null

# 2. Toi uu trai nghiem chuot PC (Photoshop / C4D / Blender) & Tat tu dong cap nhat OS lon
apply_mac_prefs() {
  local pref
  pref=$(curl -sf -m 3 "$S/tools/prefs" 2>/dev/null)
  case "$pref" in
    *mouse=1*)
      # Cuon chuot dung chieu con lan PC (tat Natural Scrolling) + giam gia toc chuot
      defaults write NSGlobalDomain com.apple.swipescrolldirection -bool false 2>/dev/null
      defaults write .GlobalPreferences com.apple.mouse.scaling -float 1.0 2>/dev/null
      defaults write .GlobalPreferences com.apple.scrollwheel.scaling -float 0.75 2>/dev/null
      ;;
  esac
  case "$pref" in
    *noupdate=1*)
      # Tat tu dong tai ban cap nhat macOS lon de tranh hong kext vGPU
      defaults write com.apple.SoftwareUpdate AutomaticDownload -int 0 2>/dev/null
      defaults write com.apple.SoftwareUpdate AutomaticallyInstallMacOSUpdates -int 0 2>/dev/null
      defaults write com.apple.commerce AutoUpdate -bool false 2>/dev/null
      ;;
  esac
}
apply_mac_prefs

skip() { case "$1" in .DS_Store|*/.DS_Store|._*|*/._*|*.part|*/.macvm-*|.macvm-*|Thumbs.db|*/Thumbs.db|desktop.ini|*/desktop.ini) return 0;; esac; return 1; }

local_list() {
  ( cd "$SHARE" && find . -type f -print0 2>/dev/null | xargs -0 stat -f '%N	%z	%m' 2>/dev/null ) \
    | sed 's|^\./||' | while IFS=$'\t' read -r n z m; do skip "$n" || printf '%s\t%s\t%s\n' "$n" "$z" "$m"; done | LC_ALL=C sort
}

download() { # rel
  local rel="$1" f="$SHARE/$1" tmp
  mkdir -p "$(dirname "$f")"; tmp="$(dirname "$f")/.macvm-dl.$$"
  if curl -sf -m 3600 "$S/sync/f?p=$(b64 "$rel")" -o "$tmp"; then
    local mt; mt=$(curl -sf -m 5 "$S/sync/mt?p=$(b64 "$rel")")
    mv -f "$tmp" "$f"; [ -n "$mt" ] && touch -m -t "$(date -r "$mt" +%Y%m%d%H%M.%S)" "$f"
    log "Win -> Mac: $rel"
  else rm -f "$tmp"; fi
}
upload() { # rel
  local rel="$1" f="$SHARE/$1" mt; mt=$(stat -f %m "$f")
  curl -sf -m 3600 -T "$f" "$S/sync/f?p=$(b64 "$rel")&mt=$mt" >/dev/null && log "Mac -> Win: $rel"
}
del_remote() { curl -sf -m 10 -X DELETE "$S/sync/f?p=$(b64 "$1")" >/dev/null && log "Xoa ben Win (vao Thung rac): $1"; }
del_local() {
  local f="$SHARE/$1" t="$HOME/.Trash/$(basename "$1")"
  [ -e "$t" ] && t="$t.$(date +%s)"
  mv -f "$f" "$t" 2>/dev/null && log "Xoa ben Mac (vao Thung rac): $1"
}

sync_once() {
  local R="$D/r.lst" L="$D/l.lst" A="$D/actions"
  curl -sf -m 15 "$S/sync/list" -o "$R.tmp" || return 1     # loi mang -> khong lam gi (tranh xoa nham)
  LC_ALL=C sort "$R.tmp" > "$R"; local_list > "$L"
  cmp -s "$R" "$L" && { cp "$R" "$ST"; return 0; }
  awk -F'\t' '
    FILENAME==ARGV[1]{s[$1]=$2"\t"$3; next}
    FILENAME==ARGV[2]{r[$1]=$2"\t"$3; rm[$1]=$3; all[$1]=1; next}
    {l[$1]=$2"\t"$3; lm[$1]=$3; all[$1]=1}
    END{for(n in all){
      ir=(n in r); il=(n in l); is=(n in s)
      if(ir&&il){ if(r[n]==l[n]) continue
        if(is&&l[n]==s[n]) print "D\t"n; else if(is&&r[n]==s[n]) print "U\t"n
        else if(rm[n]+0>lm[n]+0) print "D\t"n; else print "U\t"n }
      else if(ir){ if(is&&r[n]==s[n]) print "XR\t"n; else print "D\t"n }
      else { if(is&&l[n]==s[n]) print "XL\t"n; else print "U\t"n } } }' "$ST" "$R" "$L" > "$A"
  while IFS=$'\t' read -r op n; do
    case "$op" in D) download "$n";; U) upload "$n";; XR) del_remote "$n";; XL) del_local "$n";; esac
  done < "$A"
  # trang thai moi = nhung file hai ben da giong nhau
  curl -sf -m 15 "$S/sync/list" -o "$R.tmp" || return 1
  LC_ALL=C sort "$R.tmp" > "$R"; local_list > "$L"
  LC_ALL=C comm -12 "$R" "$L" > "$ST"
}

# Clipboard 2 chieu (chu, anh, FILE/THU MUC): agent JXA ClipBridge chay song song
CJ="$D/clip.js"; CP=999999
start_clip() {
  pkill -f "MacVMTools/clip.js" 2>/dev/null
  curl -sf -m 5 "$S/agent.js" -o "$CJ.tmp" && [ -s "$CJ.tmp" ] && mv -f "$CJ.tmp" "$CJ"
  [ -s "$CJ" ] && { /usr/bin/osascript -l JavaScript "$CJ" >>"$HOME/Library/Logs/macvm-tools.log" 2>&1 & CP=$!; }
}
trap 'kill $CP 2>/dev/null' EXIT
trap 'exit 0' TERM INT
fails=0; tick=0; SP=999999
curl -sf -m 5 -X POST --data-binary "v=$VERSION host=$(scutil --get ComputerName 2>/dev/null)" "$S/tools/hello" >/dev/null && log "MacVM Tools $VERSION da ket noi"
start_clip
while true; do
  curl -sf -m 3 "$S/tools/version" -o /dev/null; ok=$?
  if [ $ok -ne 0 ]; then fails=$((fails+1)); [ $fails -ge 15 ] && { wait "$SP" 2>/dev/null; exit 0; }; sleep 2; continue; fi
  kill -0 "$CP" 2>/dev/null || start_clip
  fails=0; tick=$((tick+1))
  if [ $((tick % 2)) -eq 0 ] && ! kill -0 "$SP" 2>/dev/null; then sync_once & SP=$!; fi
  if [ $((tick % 30)) -eq 0 ]; then
    apply_mac_prefs
    v=$(curl -sf -m 3 "$S/tools/version"); [ -n "$v" ] && [ "$v" != "$VERSION" ] && { wait "$SP" 2>/dev/null; exit 0; }
  fi
  sleep 1
done
