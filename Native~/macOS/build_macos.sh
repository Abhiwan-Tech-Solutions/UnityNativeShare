#!/usr/bin/env bash
# Builds Plugins/macOS/OpenNativeShare.bundle (universal arm64 + x86_64). Run on a Mac with Xcode CLI tools.
set -euo pipefail
cd "$(dirname "$0")"
PKG="$(cd ../.. && pwd)"
OUT="$PKG/Plugins/macOS/OpenNativeShare.bundle"

rm -rf "$OUT"
mkdir -p "$OUT/Contents/MacOS"
cp Info.plist "$OUT/Contents/Info.plist"

clang++ -x objective-c++ -std=c++17 -fobjc-arc -bundle \
  -arch arm64 -arch x86_64 -mmacosx-version-min=10.13 \
  -framework Cocoa -O2 \
  OpenNativeShare.mm -o "$OUT/Contents/MacOS/OpenNativeShare"

codesign --force --sign - "$OUT"      # ad-hoc sign (required to load on Apple Silicon)
cp ../Meta/OpenNativeShare.bundle.meta "$PKG/Plugins/macOS/OpenNativeShare.bundle.meta"
echo "Built $OUT"
