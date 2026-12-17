#!/usr/bin/env bash
# Installs PainT for the current user (no root needed): ./install.sh [prefix]
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
PREFIX="${1:-$HOME/.local/opt}"
mkdir -p "$PREFIX/painT" "$HOME/.local/share/applications"
cp -R "$HERE/app" "$HERE/painT.png" "$PREFIX/painT/"
sed "s|@PREFIX@|$PREFIX|g" "$HERE/painT.desktop" > "$HOME/.local/share/applications/painT.desktop"
echo "Installed to $PREFIX/painT. Launch PainT from your application menu."
