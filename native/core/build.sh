#!/bin/sh
set -eu
root=$(CDPATH= cd -- "$(dirname "$0")" && pwd)
cd "$root"
python3 "$root/cargo.py" test --offline
python3 "$root/cargo.py" build --release --offline
dest="$root/../../samples/UnitySample/Assets/Plugins/macOS"
mkdir -p "$dest"
cp -f "$root/target/release/libunimetry_core.dylib" "$dest/libunimetry_core.dylib"
strip -x "$dest/libunimetry_core.dylib"
codesign --force --sign - "$dest/libunimetry_core.dylib"
echo "Copied $(wc -c < "$dest/libunimetry_core.dylib") bytes to $dest/libunimetry_core.dylib"
