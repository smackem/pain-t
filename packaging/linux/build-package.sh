#!/usr/bin/env bash
# Builds a self-contained Linux x64 tarball with a desktop entry (works on Ubuntu LTS and Fedora).
#   ./packaging/linux/build-package.sh [version]
set -euo pipefail

VERSION="${1:-1.0.0}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
STAGE="$ROOT/artifacts/linux-x64/painT-$VERSION"
TARBALL="$ROOT/artifacts/PainT-$VERSION-linux-x64.tar.gz"

rm -rf "$ROOT/artifacts/linux-x64" "$TARBALL"
mkdir -p "$STAGE/app"

dotnet publish "$ROOT/src/PainT.App/PainT.App.csproj" -c Release -r linux-x64 --self-contained true \
  -p:DebugType=none -o "$STAGE/app"
chmod +x "$STAGE/app/PainT"
cp "$ROOT/packaging/assets/icon-1024.png" "$STAGE/painT.png"
cp "$ROOT/packaging/linux/painT.desktop" "$STAGE/painT.desktop"
cp "$ROOT/packaging/linux/install.sh" "$STAGE/install.sh"
chmod +x "$STAGE/install.sh"

tar -C "$ROOT/artifacts/linux-x64" -czf "$TARBALL" "painT-$VERSION"
echo "Created $TARBALL"
