#!/usr/bin/env bash
# Copy unimetry_core build outputs into the UPM package Plugins/ tree.
# Preserves existing Unity GUIDs; Windows uses its own x64 importer metadata.
#
# Usage:
#   native/core/package-plugins.sh              # host library into Packages/.../Plugins/
#   native/core/package-plugins.sh --build      # cargo build --release (host) first
#   native/core/package-plugins.sh --cross      # also install iOS/Android/(Windows if present)
#   native/core/package-plugins.sh --windows    # install only a Windows host/MSVC/GNU output
#   native/core/package-plugins.sh --sample     # also copy host lib into samples/UnitySample/Assets/Plugins
set -euo pipefail

root="$(CDPATH= cd -- "$(dirname "$0")" && pwd)"
repo="$(CDPATH= cd -- "$root/../.." && pwd)"
plugins="$repo/Packages/com.konnta0.unimetry/Plugins"
do_build=0
do_sample=0
do_cross=0
windows_only=0

for arg in "$@"; do
  case "$arg" in
    --build) do_build=1 ;;
    --sample) do_sample=1 ;;
    --cross) do_cross=1 ;;
    --windows) windows_only=1 ;;
    -h|--help)
      sed -n '2,12p' "$0"
      exit 0
      ;;
    *)
      echo "Unknown argument: $arg" >&2
      exit 1
      ;;
  esac
done

if [[ "$do_build" -eq 1 ]]; then
  (cd "$root" && python3 "$root/cargo.py" build --release)
fi

new_guid() {
  if command -v uuidgen >/dev/null 2>&1; then
    uuidgen | tr '[:upper:]' '[:lower:]' | tr -d '-'
  else
    python3 -c 'import uuid; print(uuid.uuid4().hex)'
  fi
}

write_meta_from_template() {
  local template="$1"
  local dest="$2"
  local guid
  guid="$(new_guid)"
  if [[ ! -f "$template" ]]; then
    echo "Missing meta template: $template" >&2
    exit 1
  fi
  awk -v g="$guid" '
    BEGIN { done=0 }
    /^guid: / && !done { print "guid: " g; done=1; next }
    { print }
  ' "$template" >"$dest"
}

install_file() {
  local src="$1"
  local dest_dir="$2"
  local dest_name="$3"
  local meta_template="$4"
  if [[ ! -f "$src" ]]; then
    echo "Skip (missing build output): $src" >&2
    return 1
  fi
  mkdir -p "$dest_dir"
  cp -f "$src" "$dest_dir/$dest_name"
  if [[ "$(uname -s)" == "Darwin" ]] && [[ "$dest_name" == *.dylib ]]; then
    strip -x "$dest_dir/$dest_name" 2>/dev/null || true
    codesign --force --sign - "$dest_dir/$dest_name"
  fi
  if [[ ! -f "$dest_dir/$dest_name.meta" ]]; then
    write_meta_from_template "$meta_template" "$dest_dir/$dest_name.meta"
  fi
  echo "Installed $dest_dir/$dest_name ($(wc -c <"$dest_dir/$dest_name") bytes)"
  return 0
}

host="$(uname -s)"
installed=0

install_windows() {
  local src
  for src in \
    "$root/target/release/unimetry_core.dll" \
    "$root/target/x86_64-pc-windows-msvc/release/unimetry_core.dll" \
    "$root/target/x86_64-pc-windows-gnullvm/release/unimetry_core.dll" \
    "$root/target/x86_64-pc-windows-gnu/release/unimetry_core.dll"; do
    if [[ -f "$src" ]]; then
      python3 "$root/platform/validate-windows.py" "$src" --meta "$plugins/Windows/unimetry_core.dll.meta" || return 1
      install_file "$src" "$plugins/Windows" "unimetry_core.dll" "$plugins/Windows/unimetry_core.dll.meta" || return 1
      python3 "$root/platform/validate-windows.py" "$plugins/Windows/unimetry_core.dll" --meta "$plugins/Windows/unimetry_core.dll.meta"
      return
    fi
  done
  echo "No Windows DLL build output found" >&2
  return 1
}

if [[ "$windows_only" -eq 1 ]]; then
  install_windows
  exit
fi

case "$host" in
  Darwin)
    if install_file \
      "$root/target/release/libunimetry_core.dylib" \
      "$plugins/macOS" \
      "libunimetry_core.dylib" \
      "$plugins/macOS/libunimetry_crash.dylib.meta"; then
      installed=1
    fi
    ;;
  Linux)
    mkdir -p "$plugins/Linux"
    if [[ -f "$plugins/macOS/libunimetry_crash.dylib.meta" ]]; then
      if install_file \
        "$root/target/release/libunimetry_core.so" \
        "$plugins/Linux" \
        "libunimetry_core.so" \
        "$plugins/macOS/libunimetry_crash.dylib.meta"; then
        installed=1
      fi
    fi
    ;;
  MINGW*|MSYS*|CYGWIN*|Windows_NT)
    if install_windows; then
      installed=1
    fi
    ;;
  *)
    echo "Unsupported host for package-plugins: $host" >&2
    exit 1
    ;;
esac

if [[ "$do_cross" -eq 1 ]]; then
  # iOS device static library (C# uses __Internal).
  if install_file \
    "$root/target/aarch64-apple-ios/release/libunimetry_core.a" \
    "$plugins/iOS" \
    "libunimetry_core.a" \
    "$plugins/iOS/libunimetry_crash.a.meta"; then
    installed=1
  fi

  # Android shared libraries (same ABIs as libunimetry_crash).
  if install_file \
    "$root/target/aarch64-linux-android/release/libunimetry_core.so" \
    "$plugins/Android/libs/arm64-v8a" \
    "libunimetry_core.so" \
    "$plugins/Android/libs/arm64-v8a/libunimetry_crash.so.meta"; then
    installed=1
  fi
  if install_file \
    "$root/target/armv7-linux-androideabi/release/libunimetry_core.so" \
    "$plugins/Android/libs/armeabi-v7a" \
    "libunimetry_core.so" \
    "$plugins/Android/libs/armeabi-v7a/libunimetry_crash.so.meta"; then
    installed=1
  fi
  if install_file \
    "$root/target/x86_64-linux-android/release/libunimetry_core.so" \
    "$plugins/Android/libs/x86_64" \
    "libunimetry_core.so" \
    "$plugins/Android/libs/x86_64/libunimetry_crash.so.meta"; then
    installed=1
  fi

  # Windows DLL when a host or cross build produced one (CI / mingw).
  if install_windows; then
    installed=1
  fi
fi

if [[ "$installed" -ne 1 ]]; then
  echo "No unimetry_core library was installed. Run with --build after a successful cargo build --release." >&2
  exit 1
fi

if [[ "$do_sample" -eq 1 ]]; then
  sample_plugins="$repo/samples/UnitySample/Assets/Plugins"
  case "$host" in
    Darwin)
      mkdir -p "$sample_plugins/macOS"
      cp -f "$plugins/macOS/libunimetry_core.dylib" "$sample_plugins/macOS/"
      ;;
  esac
  echo "Also copied into sample Plugins (gitignored)."
fi

echo "Done. Open the Unity project once so PluginImporter settings can be refined if needed."
