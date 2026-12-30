#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PKG_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
OUT_DIR="$PKG_ROOT/Editor/Plugins/macOS"
OUT_DYLIB="$OUT_DIR/libMacGraphTrackpad.dylib"

mkdir -p "$OUT_DIR"

clang \
  -arch arm64 \
  -arch x86_64 \
  -mmacosx-version-min=12.0 \
  -dynamiclib \
  -fobjc-arc \
  -O2 \
  -Wall \
  -Wextra \
  -framework AppKit \
  -framework Foundation \
  -install_name "@rpath/libMacGraphTrackpad.dylib" \
  -o "$OUT_DYLIB" \
  "$SCRIPT_DIR/MacGraphTrackpad.m"

lipo -info "$OUT_DYLIB"
nm -gU "$OUT_DYLIB" | grep MacGraphTrackpad_
