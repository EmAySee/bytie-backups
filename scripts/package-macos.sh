#!/usr/bin/env bash
set -euo pipefail

# Usage:
#   ./scripts/package-macos.sh osx-x64     # For macOS Sonoma x86_64 VM testing
#   ./scripts/package-macos.sh osx-arm64   # For Apple Silicon MacBook

RID="${1:-osx-x64}"
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
PROJECT="$REPO_ROOT/src/PeytonVault.Mac/PeytonVault.Mac.csproj"
PUBLISH_DIR="$REPO_ROOT/artifacts/publish/$RID"
APP_BUNDLE="$REPO_ROOT/artifacts/PeytonVault-$RID.app"

export PATH="$HOME/.dotnet:/usr/local/share/dotnet:$PATH"
if ! command -v dotnet >/dev/null 2>&1; then
  echo "Error: 'dotnet' SDK not found on PATH (checked \$HOME/.dotnet and /usr/local/share/dotnet)." >&2
  echo "Install .NET 10 SDK (x64) inside the macOS VM with:" >&2
  echo "  curl -sSL https://dot.net/v1/dotnet-install.sh | bash /dev/stdin --channel 10.0 --architecture x64" >&2
  exit 1
fi

echo "Publishing PeytonVault for $RID..."
rm -rf "$PUBLISH_DIR" "$APP_BUNDLE"

dotnet publish "$PROJECT" \
  -c Release \
  -r "$RID" \
  --self-contained true \
  -p:PublishSingleFile=false \
  -o "$PUBLISH_DIR"

echo "Assembling .app bundle at $APP_BUNDLE..."
mkdir -p "$APP_BUNDLE/Contents/MacOS"
mkdir -p "$APP_BUNDLE/Contents/Resources"

cp -R "$PUBLISH_DIR/"* "$APP_BUNDLE/Contents/MacOS/"
chmod +x "$APP_BUNDLE/Contents/MacOS/PeytonVault"

ICON_ICNS="$REPO_ROOT/src/PeytonVault.Mac/Assets/PeytonVault.icns"
ICON_PNG="$REPO_ROOT/src/PeytonVault.Mac/Assets/PeytonVault.png"
ICON_PLIST_ENTRY=""
if [[ -f "$ICON_ICNS" ]]; then
  cp "$ICON_ICNS" "$APP_BUNDLE/Contents/Resources/PeytonVault.icns"
  ICON_PLIST_ENTRY=$'    <key>CFBundleIconFile</key>\n    <string>PeytonVault</string>'
elif [[ "$(uname -s)" == "Darwin" ]] && [[ -f "$ICON_PNG" ]] && command -v iconutil >/dev/null 2>&1; then
  echo "Generating PeytonVault.icns for macOS Dock & Finder..."
  ICONSET="$REPO_ROOT/artifacts/PeytonVault.iconset"
  rm -rf "$ICONSET"
  mkdir -p "$ICONSET"
  for sz in 16 32 128 256 512; do
    sips -z "$sz" "$sz" "$ICON_PNG" --out "$ICONSET/icon_${sz}x${sz}.png" >/dev/null
    sz2=$((sz * 2))
    sips -z "$sz2" "$sz2" "$ICON_PNG" --out "$ICONSET/icon_${sz}x${sz}@2x.png" >/dev/null
  done
  iconutil -c icns "$ICONSET" -o "$APP_BUNDLE/Contents/Resources/PeytonVault.icns"
  rm -rf "$ICONSET"
  ICON_PLIST_ENTRY=$'    <key>CFBundleIconFile</key>\n    <string>PeytonVault</string>'
fi

cat > "$APP_BUNDLE/Contents/Info.plist" << EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleName</key>
    <string>PeytonVault</string>
    <key>CFBundleDisplayName</key>
    <string>PeytonVault</string>
    <key>CFBundleIdentifier</key>
    <string>com.peytonvault.app</string>
    <key>CFBundleVersion</key>
    <string>1.0.0</string>
    <key>CFBundleShortVersionString</key>
    <string>1.0.0</string>
    <key>CFBundleExecutable</key>
    <string>PeytonVault</string>
    <key>CFBundlePackageType</key>
    <string>APPL</string>
${ICON_PLIST_ENTRY}
    <key>LSMinimumSystemVersion</key>
    <string>13.0</string>
    <key>NSHighResolutionCapable</key>
    <true/>
</dict>
</plist>
EOF

if [[ "$(uname -s)" == "Darwin" ]]; then
  echo "Applying ad-hoc signature..."
  codesign --force --deep --sign - "$APP_BUNDLE"
  echo "Signed: $APP_BUNDLE"

  DMG_PATH="$REPO_ROOT/artifacts/PeytonVault-$RID.dmg"
  PKG_PATH="$REPO_ROOT/artifacts/PeytonVault-$RID.pkg"
  DMG_STAGE="$REPO_ROOT/artifacts/dmg-stage-$RID"
  PKG_STAGE="$REPO_ROOT/artifacts/pkg-stage-$RID"

  rm -rf "$DMG_STAGE" "$PKG_STAGE" "$DMG_PATH" "$PKG_PATH"
  mkdir -p "$DMG_STAGE" "$PKG_STAGE"

  # Stage clean PeytonVault.app name so Finder drag-to-Applications & pkgbuild install /Applications/PeytonVault.app
  ditto "$APP_BUNDLE" "$DMG_STAGE/PeytonVault.app"
  ln -s /Applications "$DMG_STAGE/Applications"

  echo "Creating drag-and-drop DMG installer at $DMG_PATH..."
  hdiutil create \
    -volname "PeytonVault" \
    -srcfolder "$DMG_STAGE" \
    -ov \
    -format UDZO \
    "$DMG_PATH" >/dev/null

  ditto "$APP_BUNDLE" "$PKG_STAGE/PeytonVault.app"
  echo "Creating clickable PKG installer at $PKG_PATH..."
  pkgbuild \
    --root "$PKG_STAGE" \
    --install-location /Applications \
    --identifier com.peytonvault.app \
    --version "1.0.0" \
    "$PKG_PATH" >/dev/null

  rm -rf "$DMG_STAGE" "$PKG_STAGE"
  echo "Done! Clickable installers ready:"
  echo "  DMG (drag to Applications): $DMG_PATH"
  echo "  PKG (double-click wizard):  $PKG_PATH"
else
  echo "Built on $(uname -s); run 'codesign --force --deep --sign - \"$APP_BUNDLE\"' on macOS to ad-hoc sign and build .dmg/.pkg."
fi
