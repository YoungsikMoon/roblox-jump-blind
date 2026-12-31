#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
build="$(mktemp -d)"
trap 'rm -rf "$build"' EXIT
app="$build/RobloxTools.app"
mkdir -p "$app/Contents/MacOS"
plutil -lint macos/Info.plist
cp macos/Info.plist "$app/Contents/"
for arch in arm64 x86_64; do
  xcrun swiftc -swift-version 5 -parse-as-library -O -target "$arch-apple-macos12.0" \
    macos/RobloxTools.swift -o "$build/$arch"
done
bin="$app/Contents/MacOS/RobloxTools"
xcrun lipo -create "$build/arm64" "$build/x86_64" -output "$bin"
xcrun lipo -verify_arch arm64 x86_64 "$bin"
codesign --force --sign - "$app"
codesign --verify --strict --verbose "$app"
"$bin" --self-test
ditto -c -k --keepParent "$app" RobloxTools-macOS.zip
