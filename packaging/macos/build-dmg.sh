#!/usr/bin/env bash
# Builds PainT.app and PainT-<version>-<arch>.dmg for macOS (self-contained, no .NET needed on the target).
#   ./packaging/macos/build-dmg.sh [osx-arm64|osx-x64] [version]
#
# Optional signing / notarisation (credentials come from the environment, never from the repo):
#   MACOS_SIGN_IDENTITY   e.g. "Developer ID Application: Name (TEAMID)"
#   NOTARY_PROFILE        keychain profile created with `xcrun notarytool store-credentials`
set -euo pipefail

RID="${1:-osx-arm64}"
VERSION="${2:-1.0.0}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
OUT="$ROOT/artifacts/macos-$RID"
APP="$OUT/PainT.app"
DMG="$ROOT/artifacts/PainT-$VERSION-$RID.dmg"

rm -rf "$OUT" "$DMG"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"

dotnet publish "$ROOT/src/PainT.App/PainT.App.csproj" -c Release -r "$RID" --self-contained true \
  -p:PublishSingleFile=false -p:DebugType=none -o "$OUT/publish"
cp -R "$OUT/publish/." "$APP/Contents/MacOS/"
chmod +x "$APP/Contents/MacOS/PainT"
sed "s/@VERSION@/$VERSION/g" "$ROOT/packaging/macos/Info.plist.template" > "$APP/Contents/Info.plist"

# Icon: build an .icns from the 1024px master when the macOS tools are available.
if command -v iconutil >/dev/null && command -v sips >/dev/null; then
  ICONSET="$OUT/PainT.iconset"
  mkdir -p "$ICONSET"
  for s in 16 32 128 256 512; do
    sips -z $s $s "$ROOT/packaging/assets/icon-1024.png" --out "$ICONSET/icon_${s}x${s}.png" >/dev/null
    sips -z $((s*2)) $((s*2)) "$ROOT/packaging/assets/icon-1024.png" --out "$ICONSET/icon_${s}x${s}@2x.png" >/dev/null
  done
  iconutil -c icns "$ICONSET" -o "$APP/Contents/Resources/PainT.icns"
fi

if [[ -n "${MACOS_SIGN_IDENTITY:-}" ]]; then
  codesign --force --deep --options runtime --timestamp \
    --entitlements "$ROOT/packaging/macos/entitlements.plist" \
    --sign "$MACOS_SIGN_IDENTITY" "$APP"
  codesign --verify --deep --strict "$APP"
else
  echo "MACOS_SIGN_IDENTITY not set: the app is NOT signed (fine for local testing only)."
fi

STAGE="$OUT/dmg"
mkdir -p "$STAGE"
cp -R "$APP" "$STAGE/"
ln -s /Applications "$STAGE/Applications"
hdiutil create -volname "PainT" -srcfolder "$STAGE" -ov -format UDZO "$DMG"

if [[ -n "${MACOS_SIGN_IDENTITY:-}" ]]; then
  codesign --force --sign "$MACOS_SIGN_IDENTITY" "$DMG"
  if [[ -n "${NOTARY_PROFILE:-}" ]]; then
    xcrun notarytool submit "$DMG" --keychain-profile "$NOTARY_PROFILE" --wait
    xcrun stapler staple "$DMG"
  else
    echo "NOTARY_PROFILE not set: the disk image is signed but NOT notarised."
  fi
fi

echo "Created $DMG"
