#!/usr/bin/env bash
set -euo pipefail

# Сборка .dmg образа для macOS (запускается на Mac после билда Builds/macOS/UtilCat.app)
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
ROOT_DIR="$(cd "$SCRIPT_DIR/../.." && pwd)"
APP_PATH="$ROOT_DIR/Builds/macOS/UtilCat.app"
OUT_DIR="$ROOT_DIR/Installers/Output"
DMG_PATH="$OUT_DIR/UtilCat_macOS.dmg"
STAGE_DIR="$OUT_DIR/.dmg_stage"

if [ ! -d "$APP_PATH" ]; then
  echo "Не найден $APP_PATH. Сначала соберите проект в Unity: Tools -> RhythmSort -> Build -> Build macOS (Universal)."
  exit 1
fi

mkdir -p "$OUT_DIR"
rm -rf "$STAGE_DIR" "$DMG_PATH"
mkdir -p "$STAGE_DIR"

cp -R "$APP_PATH" "$STAGE_DIR/UtilCat.app"
ln -s /Applications "$STAGE_DIR/Applications"

hdiutil create -volname "UtilCat" -srcfolder "$STAGE_DIR" -ov -format UDZO "$DMG_PATH"
rm -rf "$STAGE_DIR"

echo "Готово: $DMG_PATH"
