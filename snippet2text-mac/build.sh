#!/bin/zsh
set -euo pipefail

ROOT="$(cd "$(dirname "$0")" && pwd)"
DIST="$ROOT/dist"
APP="$DIST/Snippet2Text.app"
MACOS="$APP/Contents/MacOS"

rm -rf "$DIST"
mkdir -p "$MACOS"
mkdir -p "$APP/Contents/Resources"

echo "Compiling Snippet2Text (AppKit + Vision)…"
swiftc -parse-as-library \
  -O \
  -whole-module-optimization \
  -target arm64-apple-macos13 \
  -sdk "$(xcrun --show-sdk-path)" \
  -framework AppKit \
  -framework Vision \
  -framework UserNotifications \
  -framework ServiceManagement \
  -o "$MACOS/Snippet2Text" \
  "$ROOT/Sources/"*.swift

cp "$ROOT/Info.plist" "$APP/Contents/Info.plist"
if [[ -f "$ROOT/Assets/AppIcon.icns" ]]; then
  cp "$ROOT/Assets/AppIcon.icns" "$APP/Contents/Resources/AppIcon.icns"
fi
codesign --force --sign - "$APP"

echo
echo "Built $APP"
echo "Launch with:  open \"$APP\""
echo "Left-click the viewfinder icon in the menu bar to OCR the clipboard."
echo "Right-click the icon for Run at Startup and Quit."
