#!/bin/sh
# Platform technical validation for the native core (Phase 2 to 3 spike; full platform support
# and distribution are Phase 6). For each platform it builds the library and, where this
# machine can run it, loads it and makes a minimal C ABI round trip (platform/smoke.c).
#
#   platform/check.sh [host|ios-sim|ios-device|android|android-arm64-v8a|android-armeabi-v7a|android-x86_64|windows]...
#   (default: all — android expands to the three ABIs that match the crash helper)
#
# Needs: rustup targets aarch64-apple-ios, aarch64-apple-ios-sim, aarch64-linux-android,
# armv7-linux-androideabi, x86_64-linux-android, x86_64-pc-windows-gnu, x86_64-pc-windows-msvc;
# full Xcode (DEVELOPER_DIR is set below when it is in /Applications); an Android NDK
# (ANDROID_NDK_HOME, or Unity's bundled one). Each step prints PASS, BUILD-ONLY (built and
# inspected but cannot run here), or SKIP with the reason.
# UNIMETRY_REQUIRE_TOOLS=1 makes missing SDKs fail (used by CI).
set -u
here=$(CDPATH= cd -- "$(dirname "$0")" && pwd)
core=$(CDPATH= cd -- "$here/.." && pwd)
cd "$core"
out="${TMPDIR:-/tmp}/unimetry-platform"
mkdir -p "$out"
if [ -z "${DEVELOPER_DIR:-}" ] && [ -d /Applications/Xcode.app/Contents/Developer ]; then
  DEVELOPER_DIR=/Applications/Xcode.app/Contents/Developer
  export DEVELOPER_DIR
fi
expect_abi=$(sed -n 's/^pub const ABI_VERSION: u32 = \([0-9]*\);/\1/p' src/ffi.rs)
cflags="-O2 -Wall -Wextra -DEXPECT_ABI=$expect_abi"
failed=0

report() { printf '%-20s %s\n' "$1" "$2"; }
missing_tool() {
  if [ "${UNIMETRY_REQUIRE_TOOLS:-0}" = 1 ]; then
    report "$1" "FAIL $2"; failed=1
  else
    report "$1" "SKIP $2"
  fi
}

check_exports() {
  # nm output can have a Mach-O leading underscore or an ELF symbol version.
  python3 "$here/check-exports.py" "$core/src/ffi.rs"
}

host() {
  python3 "$core/cargo.py" build --release >/dev/null 2>&1 || { report host "FAIL build"; failed=1; return; }
  arch=x86_64
  case "$(rustc -vV | sed -n 's/^host: //p')" in aarch64-*) arch=arm64 ;; esac
  clang -arch "$arch" $cflags -o "$out/smoke-host" platform/smoke.c &&
    "$out/smoke-host" target/release/libunimetry_core.dylib && report host "PASS dlopen + ABI round trip" ||
    { report host "FAIL"; failed=1; }
}

ios_sim() {
  command -v xcrun >/dev/null && xcrun --sdk iphonesimulator --show-sdk-path >/dev/null 2>&1 || { report ios-sim "SKIP full Xcode not found"; return; }
  python3 "$core/cargo.py" build --release --target aarch64-apple-ios-sim >/dev/null 2>&1 || { report ios-sim "FAIL build"; failed=1; return; }
  sdk=$(xcrun --sdk iphonesimulator --show-sdk-path)
  xcrun --sdk iphonesimulator clang -arch arm64 -mios-simulator-version-min=13.0 -isysroot "$sdk" $cflags -DSTATIC_LINK \
    platform/smoke.c target/aarch64-apple-ios-sim/release/libunimetry_core.a -o "$out/smoke-ios-sim" || { report ios-sim "FAIL link"; failed=1; return; }
  udid=$(xcrun simctl list devices available | sed -n 's/.*iPhone[^(]*(\([0-9A-F-]\{36\}\)).*/\1/p' | head -n 1)
  [ -n "$udid" ] || { report ios-sim "BUILD-ONLY no simulator device"; return; }
  xcrun simctl boot "$udid" >/dev/null 2>&1
  xcrun simctl bootstatus "$udid" >/dev/null 2>&1
  if xcrun simctl spawn "$udid" "$out/smoke-ios-sim"; then
    report ios-sim "PASS static link (__Internal style) + ABI round trip in the iOS simulator"
  else
    report ios-sim "FAIL run"; failed=1
  fi
  xcrun simctl shutdown "$udid" >/dev/null 2>&1
}

ios_device() {
  command -v xcrun >/dev/null && xcrun --sdk iphoneos --show-sdk-path >/dev/null 2>&1 || { missing_tool ios-device "full Xcode not found"; return; }
  python3 "$core/cargo.py" build --locked --release --target aarch64-apple-ios || { report ios-device "FAIL build"; failed=1; return; }
  lib=target/aarch64-apple-ios/release/libunimetry_core.a
  xcrun lipo "$lib" -verify_arch arm64 &&
    xcrun nm --no-llvm-bc --quiet -gU "$lib" > "$out/ios-exports.txt" &&
    check_exports < "$out/ios-exports.txt" || { report ios-device "FAIL architecture or ABI exports"; failed=1; return; }
  sdk=$(xcrun --sdk iphoneos --show-sdk-path)
  xcrun --sdk iphoneos clang -arch arm64 -miphoneos-version-min=13.0 -isysroot "$sdk" $cflags -DSTATIC_LINK \
    platform/smoke.c target/aarch64-apple-ios/release/libunimetry_core.a -o "$out/smoke-ios-device" &&
    report ios-device "BUILD-ONLY static library links into an arm64 iOS executable (needs a device to run)" ||
    { report ios-device "FAIL link"; failed=1; }
}

android_find_ndk() {
  if [ -n "${ANDROID_NDK_HOME:-}" ] && [ -d "${ANDROID_NDK_HOME}" ]; then
    echo "${ANDROID_NDK_HOME}"
    return
  fi
  if [ -n "${ANDROID_NDK_ROOT:-}" ] && [ -d "${ANDROID_NDK_ROOT}" ]; then
    echo "${ANDROID_NDK_ROOT}"
    return
  fi
  # Prefer the newest Unity-bundled NDK that can compile API 30. NDK r21's armv7 BFD ld
  # fails on large Rust links ("out of file descriptors"); r23+ links reliably.
  best=""
  best_rev=0
  for candidate in /Applications/Unity/Hub/Editor/*/PlaybackEngines/AndroidPlayer/NDK; do
    [ -d "$candidate/toolchains/llvm/prebuilt" ] || continue
    ls "$candidate"/toolchains/llvm/prebuilt/*/bin/aarch64-linux-android30-clang >/dev/null 2>&1 || continue
    rev=$(sed -n 's/^Pkg.Revision = \([0-9][0-9]*\).*/\1/p' "$candidate/source.properties" 2>/dev/null || echo 0)
    if [ "$rev" -gt "$best_rev" ]; then
      best_rev=$rev
      best=$candidate
    fi
  done
  echo "$best"
}

# Build one Android ABI. Args: label rust_target clang_triple_prefix elf_class machine_grep
# clang_triple_prefix examples: aarch64-linux-android30, armv7a-linux-androideabi30, x86_64-linux-android30
android_abi() {
  label="$1"
  rust_target="$2"
  clang_triple="$3"
  elf_class="$4"
  machine_grep="$5"
  linker_env="$6"

  ndk=$(android_find_ndk)
  [ -n "$ndk" ] && [ -d "$ndk/toolchains/llvm/prebuilt" ] || { missing_tool "$label" "no NDK (set ANDROID_NDK_HOME)"; return; }
  prebuilt=$(find "$ndk/toolchains/llvm/prebuilt" -mindepth 1 -maxdepth 1 -type d | head -n 1)
  linker="$prebuilt/bin/${clang_triple}-clang"
  [ -x "$linker" ] || { missing_tool "$label" "NDK ${clang_triple} compiler not found"; return; }
  # NDK r21 (Unity 2021.3) has no libunwind.so, which Rust's std asks for; libgcc provides it.
  shim_flags=""
  if grep -q '^Pkg.Revision = 21\.' "$ndk/source.properties"; then
    mkdir -p "$out/ndkshim"
    echo 'INPUT(-lgcc)' > "$out/ndkshim/libunwind.a"
    shim_flags="-L $out/ndkshim"
  fi
  env "$linker_env=$linker" \
  RUSTFLAGS="${RUSTFLAGS:-} -C link-arg=-Wl,-z,max-page-size=16384 $shim_flags" \
    python3 "$core/cargo.py" build --locked --release --target "$rust_target" || { report "$label" "FAIL build"; failed=1; return; }
  so="target/${rust_target}/release/libunimetry_core.so"
  "$prebuilt/bin/llvm-nm" -D --defined-only "$so" > "$out/${label}-exports.txt" &&
    check_exports < "$out/${label}-exports.txt" || { report "$label" "FAIL ABI exports"; failed=1; return; }
  "$prebuilt/bin/llvm-readelf" -h "$so" > "$out/${label}-header.txt" &&
    grep -q "Class:.*${elf_class}" "$out/${label}-header.txt" &&
    grep -q "Machine:.*${machine_grep}" "$out/${label}-header.txt" &&
    grep -q 'Type:.*DYN' "$out/${label}-header.txt" || { report "$label" "FAIL unexpected ELF header"; failed=1; return; }
  "$prebuilt/bin/llvm-readelf" -lW "$so" > "$out/${label}-segments.txt" || { failed=1; return; }
  python3 "$here/check-android-alignment.py" < "$out/${label}-segments.txt" || { report "$label" "FAIL LOAD alignment"; failed=1; return; }
  exports=$("$prebuilt/bin/llvm-nm" -D --defined-only "$so" | grep -c ' T unimetry_')
  align=$("$prebuilt/bin/llvm-readelf" -lW "$so" | awk '/LOAD/ {print $NF}' | sort -u | tr '\n' ' ')
  needed=$("$prebuilt/bin/llvm-readelf" -d "$so" | sed -n 's/.*Shared library: \[\(.*\)\]/\1/p' | tr '\n' ' ')
  report "$label" "BUILD-ONLY $rust_target .so, $exports exported unimetry_ symbols, LOAD align $align, needs: $needed(no device run here)"
}

android_arm64() {
  android_abi android-arm64-v8a aarch64-linux-android aarch64-linux-android30 ELF64 AArch64 \
    CARGO_TARGET_AARCH64_LINUX_ANDROID_LINKER
}

android_armeabi_v7a() {
  android_abi android-armeabi-v7a armv7-linux-androideabi armv7a-linux-androideabi30 ELF32 ARM \
    CARGO_TARGET_ARMV7_LINUX_ANDROIDEABI_LINKER
}

android_x86_64() {
  android_abi android-x86_64 x86_64-linux-android x86_64-linux-android30 ELF64 'X86-64' \
    CARGO_TARGET_X86_64_LINUX_ANDROID_LINKER
}

android() {
  android_arm64
  android_armeabi_v7a
  android_x86_64
}

windows() {
  ok=1
  for target in x86_64-pc-windows-gnu x86_64-pc-windows-msvc; do
    python3 "$core/cargo.py" rustc --release --lib --target "$target" --crate-type staticlib >/dev/null 2>&1 || ok=0
  done
  if [ "$ok" = 1 ]; then
    report windows "BUILD-ONLY both Windows targets compile to static libraries (link and LoadLibrary run in CI: .github/workflows/native-core-platform.yml)"
  else
    report windows "FAIL compile"; failed=1
  fi
}

steps="${*:-host ios-sim ios-device android windows}"
for step in $steps; do
  case "$step" in
    host) host ;;
    ios-sim) ios_sim ;;
    ios-device) ios_device ;;
    android) android ;;
    android-arm64-v8a) android_arm64 ;;
    android-armeabi-v7a) android_armeabi_v7a ;;
    android-x86_64) android_x86_64 ;;
    windows) windows ;;
    *) echo "unknown step: $step" >&2; failed=1 ;;
  esac
done
exit "$failed"
