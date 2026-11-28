#!/usr/bin/env bash
set -euo pipefail

# Cross-packages Olympium for Windows (win-x64, win-x86, win-arm64) directly from Linux/macOS!

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
VERSION="${OLYMPIUM_VERSION:-1.0.0}"
OUT_DIR="$SCRIPT_DIR/dist"
DOTNET="${DOTNET_BIN:-$(command -v dotnet || echo "$HOME/.dotnet/dotnet")}"

if [ ! -x "$DOTNET" ]; then
  echo "ERROR: dotnet 8 SDK not found." >&2
  exit 1
fi

mkdir -p "$OUT_DIR"

build_rid() {
  local rid="$1"
  local stage="$OUT_DIR/Olympium-Windows-${VERSION}-${rid}"
  rm -rf "$stage"
  echo "==> Publishing Olympium for Windows ($rid)..."
  "$DOTNET" publish "$SCRIPT_DIR/OlympiumWindows.vbproj" \
    -c Release -r "$rid" --self-contained true \
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
    -o "$stage"

  cp "$SCRIPT_DIR/LICENSE" "$SCRIPT_DIR/NOTICE" "$SCRIPT_DIR/THIRD_PARTY_NOTICES.md" "$stage/"
  local archive="Olympium-Windows-${VERSION}-${rid}.zip"
  rm -f "$OUT_DIR/$archive"
  (cd "$OUT_DIR" && zip -qr "$archive" "Olympium-Windows-${VERSION}-${rid}")
}

TARGET="${1:-all}"
case "$TARGET" in
  x64|win-x64)     build_rid win-x64 ;;
  x86|win-x86)     build_rid win-x86 ;;
  arm64|win-arm64) build_rid win-arm64 ;;
  all)
    build_rid win-x64
    build_rid win-x86
    build_rid win-arm64
    ;;
  *)
    echo "Usage: $0 [all|win-x64|win-x86|win-arm64]" >&2
    exit 2
    ;;
esac

echo "Done. Windows packages written to: $OUT_DIR"
ls -lh "$OUT_DIR"/*.zip
