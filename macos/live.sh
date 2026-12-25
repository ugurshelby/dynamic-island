#!/bin/bash
# Installs the DMG on this Mac and uses the running app. It changes Isoletta's own settings
# and the pointer, so run it on a test machine such as a GitHub runner.
set -euo pipefail
cd "$(dirname "$0")"
[ "${CI:-}" = "true" ] || { echo "Set CI=true to confirm that this is a test machine."; exit 2; }
out="$(pwd)/../dist/live"
id=io.github.ugurshelby.Isoletta
work="$(mktemp -d)"
app="$work/Isoletta.app"
mkdir -p "$out" "$work/dmg"
trap 'pkill -x Isoletta || true; hdiutil detach "$work/dmg" -quiet || true' EXIT

fail() { echo "FAILED: $1"; "$work/probe" windows; screencapture -x "$out/failure.png" || true; exit 1; }
shot() { screencapture -x "$out/$1.png" || echo "No screenshot: $1"; }
has() { "$work/probe" windows | grep -E "$1" > /dev/null; }
expect() { # description, window pattern "x y width height"
    for _ in $(seq 20); do if has "$2"; then echo "OK: $1"; return; fi; sleep 0.25; done
    fail "$1"
}
start() { open "$app"; for _ in $(seq 40); do pgrep -x Isoletta > /dev/null && return; sleep 0.25; done; fail "start"; }
quit() { pkill -x Isoletta; while pgrep -x Isoletta > /dev/null; do sleep 0.1; done; }

swiftc -O Probe.swift -o "$work/probe"
hdiutil attach ../dist/Isoletta-macOS.dmg -nobrowse -readonly -mountpoint "$work/dmg" -quiet
cp -R "$work/dmg/Isoletta.app" "$app"
xattr -wr com.apple.quarantine "0081;00000000;Safari;" "$app"
echo "Gatekeeper on a downloaded copy: $(spctl --assess --type execute --verbose "$app" 2>&1 || true)"
xattr -dr com.apple.quarantine "$app" || true

defaults delete "$id" 2> /dev/null || true
read -r width height bar left right < <("$work/probe" screen)
echo "Screen ${width}x${height}, menu bar ${bar}"
"$work/probe" move $((width / 2)) $((height * 3 / 4))

start
expect "the first start opens the panel at the left edge" "^$left [0-9]+ 348 484$"
expect "Ada is below the menu bar" "^$((width / 2 - 89)) $((bar + 5)) 178 37$"
shot first-start
quit

start
expect "the next start shows only the handle" "^$left [0-9]+ 20 124$"
open -n "$app"
expect "opening it again shows the panel" "^$left [0-9]+ 348 484$"
for _ in $(seq 20); do [ "$(pgrep -x Isoletta | wc -l | tr -d ' ')" = 1 ] && break; sleep 0.25; done
[ "$(pgrep -x Isoletta | wc -l | tr -d ' ')" = 1 ] || fail "only one copy runs"
shot reopened
quit

defaults write "$id" right -bool true
defaults write "$id" player music
defaults write "$id" note "Isoletta live check"
start
expect "the handle moves to the right edge" "^$((right - 20)) [0-9]+ 20 124$"
osascript -e 'set volume output volume 40' || true
sleep 1; shot volume
pgrep -x Music > /dev/null && fail "a closed player must stay closed"
[ "$(defaults read "$id" note)" = "Isoletta live check" ] || fail "the note is kept"
quit
defaults write "$id" right -bool false

# Pointer and keyboard input depend on permissions of the machine, so these only report.
start; sleep 1
handle="$("$work/probe" windows | awk '$3 == 20 { print $2 + 62 }')"
"$work/probe" move $((left + 40)) "$handle"; sleep 0.2; "$work/probe" move $((left + 6)) "$handle"; sleep 1.2
if has "^$left [0-9]+ 348 484$"; then
    echo "OK: the pointer opens the panel"; shot hover
    "$work/probe" move $((width / 2)) $((height * 3 / 4)); sleep 1.5
    if has "^$left [0-9]+ 20 124$"; then echo "OK: moving away closes it"; else echo "NOTE: the panel stayed open"; fi
else echo "NOTE: this machine did not deliver the pointer movement"; fi
if osascript -e 'tell application "System Events" to key code 0 using {control down, option down}' 2> /dev/null; then
    sleep 1; if has ' 348 220$'; then echo "OK: the shortcut opens Ada"; shot shortcut; else echo "NOTE: the shortcut had no effect"; fi
else echo "NOTE: this machine does not allow simulated keys"; fi

# A longer run shows leaks and a busy loop that a quick start hides.
pid="$(pgrep -x Isoletta)"; before="$(ps -o rss= -p "$pid")"; sleep 20
echo "After 20 s: cpu $(ps -o %cpu= -p "$pid")%, memory ${before} -> $(ps -o rss= -p "$pid") kB"
leaks "$pid" 2> /dev/null | grep 'leaks for' || true
pgrep -x Isoletta > /dev/null || fail "it keeps running"
if ls ~/Library/Logs/DiagnosticReports/Isoletta* 2> /dev/null; then fail "a crash report exists"; fi
echo "Live checks completed."
