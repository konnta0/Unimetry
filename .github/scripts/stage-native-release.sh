#!/usr/bin/env bash
# Keep platform identity in release filenames; never flatten same-named libraries.
set -euo pipefail
source_dir="${1:?Usage: stage-native-release.sh ARTIFACTS_DIR STAGED_DIR}"
dest="${2:?Usage: stage-native-release.sh ARTIFACTS_DIR STAGED_DIR}"

# Validate the complete manifest before copying anything, including desktop static
# archives that used to overwrite one another (and the iOS archive).
manifest=(
  'ubuntu-latest libunimetry_core.so'
  'ubuntu-latest libunimetry_core.a'
  'macos-latest libunimetry_core.dylib'
  'macos-latest libunimetry_core.a'
  'windows-latest unimetry_core.dll'
  'ios-arm64 libunimetry_core.a'
  'android-arm64-v8a libunimetry_core.so'
  'android-armeabi-v7a libunimetry_core.so'
  'android-x86_64 libunimetry_core.so'
)
for entry in "${manifest[@]}"; do
  platform="${entry%% *}"
  library="${entry#* }"
  path="$source_dir/unimetry-core-release-$platform/$library"
  [[ -s "$path" ]] || { echo "Missing or empty release library: $path" >&2; exit 1; }
done

mkdir -p "$dest"
[[ -z "$(ls -A "$dest")" ]] || { echo "Staging directory must be empty: $dest" >&2; exit 1; }
for entry in "${manifest[@]}"; do
  platform="${entry%% *}"
  library="${entry#* }"
  cp "$source_dir/unimetry-core-release-$platform/$library" "$dest/$platform-$library"
done
ls -l "$dest"
