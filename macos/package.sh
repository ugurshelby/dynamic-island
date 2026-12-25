#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
out="$(pwd)/../dist"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
app="$work/image/Isoletta.app"
mkdir -p "$out" "$app/Contents/MacOS" "$app/Contents/Resources"
for arch in arm64 x86_64; do
    swift build -c release --arch "$arch"
    cp "$(swift build -c release --arch "$arch" --show-bin-path)/Isoletta" "$work/$arch"
done
bin="$app/Contents/MacOS/Isoletta"
lipo -create "$work/arm64" "$work/x86_64" -output "$bin"
lipo -archs "$bin"
lipo "$bin" -verify_arch arm64 x86_64
cp Info.plist "$app/Contents/"
cp ../LICENSE "$app/Contents/Resources/"
cp -R Resources/en.lproj Resources/tr.lproj "$app/Contents/Resources/"
plutil -lint "$app"/Contents/Resources/*.lproj/InfoPlist.strings
cp Icon.swift "$work/"
cd "$work"
mkdir Isoletta.iconset
swift Icon.swift
iconutil -c icns Isoletta.iconset -o "$app/Contents/Resources/Isoletta.icns"
plutil -lint "$app/Contents/Info.plist"
codesign --force --sign - "$app"
codesign --verify --deep --strict --verbose=2 "$app"
ln -s /Applications image/Applications
for attempt in 1 2 3; do
    if hdiutil create -volname Isoletta -srcfolder image -format UDZO -ov "$out/Isoletta-macOS.dmg"; then break; fi
    if [ "$attempt" -eq 3 ]; then exit 1; fi
    sleep 3
done
hdiutil verify "$out/Isoletta-macOS.dmg"
for lang in tr en; do
    mkdir -p "$out/previews/$lang"
    (cd "$out/previews/$lang" && "$bin" --capture --lang "$lang")
done
"$bin" --smoke
