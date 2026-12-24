#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
out="$(pwd)/../dist"
work="$(mktemp -d)"
app="$work/image/Kenar.app"
mkdir -p "$out" "$app/Contents/MacOS" "$app/Contents/Resources"
for arch in arm64 x86_64; do
    swift build -c release --arch "$arch"
    cp "$(swift build -c release --arch "$arch" --show-bin-path)/Kenar" "$work/$arch"
done
bin="$app/Contents/MacOS/Kenar"
lipo -create "$work/arm64" "$work/x86_64" -output "$bin"
lipo -archs "$bin"
lipo "$bin" -verify_arch arm64 x86_64
cp Info.plist "$app/Contents/"
cp ../LICENSE "$app/Contents/Resources/"
cp Icon.swift "$work/"
cd "$work"
mkdir Kenar.iconset
swift Icon.swift
iconutil -c icns Kenar.iconset -o "$app/Contents/Resources/Kenar.icns"
plutil -lint "$app/Contents/Info.plist"
codesign --force --sign - "$app"
codesign --verify --deep --strict --verbose=2 "$app"
ln -s /Applications image/Applications
for attempt in 1 2 3; do
    if hdiutil create -volname Kenar -srcfolder image -format UDZO -ov "$out/Kenar-macOS.dmg"; then break; fi
    if [ "$attempt" -eq 3 ]; then exit 1; fi
    sleep 3
done
hdiutil verify "$out/Kenar-macOS.dmg"
mkdir -p "$out/previews"
cd "$out/previews"
"$bin" --capture
"$bin" --smoke
