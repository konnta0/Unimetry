#!/usr/bin/env bash
# Copy staged multi-OS release libraries into Packages/com.konnta0.unimetry/Plugins.
# Expects the layout produced by stage-native-release.sh (platform-prefixed filenames).
set -euo pipefail
staged="${1:?Usage: install-release-plugins.sh STAGED_DIR}"
repo="$(CDPATH= cd -- "$(dirname "$0")/../.." && pwd)"
plugins="$repo/Packages/com.konnta0.unimetry/Plugins"

install() {
  local src="$1"
  local dest="$2"
  [[ -s "$src" ]] || { echo "Missing $src" >&2; exit 1; }
  mkdir -p "$(dirname "$dest")"
  cp -f "$src" "$dest"
  echo "Installed $dest ($(wc -c <"$dest" | tr -d ' ') bytes)"
}

install "$staged/macos-latest-libunimetry_core.dylib" "$plugins/macOS/libunimetry_core.dylib"
install "$staged/windows-latest-unimetry_core.dll" "$plugins/Windows/unimetry_core.dll"
install "$staged/android-arm64-v8a-libunimetry_core.so" "$plugins/Android/libs/arm64-v8a/libunimetry_core.so"
install "$staged/android-armeabi-v7a-libunimetry_core.so" "$plugins/Android/libs/armeabi-v7a/libunimetry_core.so"
install "$staged/android-x86_64-libunimetry_core.so" "$plugins/Android/libs/x86_64/libunimetry_core.so"
install "$staged/ios-arm64-libunimetry_core.a" "$plugins/iOS/libunimetry_core.a"

python3 "$repo/native/core/platform/validate-windows.py" \
  "$plugins/Windows/unimetry_core.dll" \
  --meta "$plugins/Windows/unimetry_core.dll.meta"

echo "UPM Plugins updated from $staged"
