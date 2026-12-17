# Native platform builds and packaging

CI and Release call `.github/workflows/native-core-mobile.yml` in addition to the existing Linux, macOS, and Windows host builds. It installs the Rust target and runs `platform/check.sh` with `UNIMETRY_REQUIRE_TOOLS=1`, so a missing SDK/NDK fails instead of skipping.

- iOS device: `aarch64-apple-ios`, release `libunimetry_core.a`; verify arm64, every current Rust C ABI symbol, and a static link of `smoke.c` into an iOS device executable. `nm --no-llvm-bc` reads native symbols without depending on Xcode understanding Rust's embedded LLVM bitcode.
- Android: `arm64-v8a` (`aarch64-linux-android`), `armeabi-v7a` (`armv7-linux-androideabi`), and `x86_64` (`x86_64-linux-android`) release `libunimetry_core.so`; use the runner's `ANDROID_NDK_HOME`, API 30, and 16 KiB page alignment. Check ELF class/machine/DYN, every ABI export, and every LOAD segment's alignment. Local Unity NDK r21 needs the existing libgcc unwind shim; newer NDKs use their own unwind library. `check.sh android` builds all three; CI matrix jobs call each ABI step.
- Windows: the platform workflow builds and runs the C ABI smoke against both a fresh MSVC DLL and the packaged DLL. These workflow runs are pending; configuring them does not establish runtime compatibility.

Release uploads fail for missing artifacts. `stage-native-release.sh` requires all nine shipped files (Linux shared/static, macOS shared/static, Windows DLL, iOS static, Android arm64/armeabi-v7a/x86_64 shared), rejects an occupied destination, and prefixes each filename with its platform. Desktop and mobile libraries with the same basename remain distinct. `test-native-packaging.py` exercises collisions, missing/empty mobile outputs, and invalid Windows architecture, exports, and importer settings.

## Rebuild the packaged Windows DLL from macOS

Use an LLVM-MinGW distribution with the UCRT toolchain. The `gnullvm` target matches LLVM-MinGW; `+crt-static` avoids an additional `libunwind.dll` dependency while preserving Rust's unwind panic behavior.

```sh
rustup target add x86_64-pc-windows-gnullvm
cd native/core
CARGO_TARGET_X86_64_PC_WINDOWS_GNULLVM_LINKER=/path/to/llvm-mingw/bin/x86_64-w64-mingw32-clang \
  RUSTFLAGS='-C target-feature=+crt-static' \
  python3 cargo.py build --locked --release --target x86_64-pc-windows-gnullvm
./package-plugins.sh --windows
cd ../..
.github/scripts/validate-package.sh
python3 .github/scripts/test-native-packaging.py
```

`--windows` installs only the DLL and keeps its Unity GUID. Host, MSVC, gnullvm, and GNU build paths are supported. The validator checks PE32+ AMD64, all C ABI names in `src/ffi.rs`, toolchain runtime dependencies, and the importer (Any disabled, Windows x64 Editor and Win64 enabled).

## Local verification, 2026-12-16

Source base: local HEAD `05ffa06`, with its existing unpushed work retained. No Rust source changes were needed.

- `cargo test --locked --lib`: 94 passed.
- Strict `platform/check.sh ios-device`: release arm64 archive, all 45 C ABI symbols, and static device executable link passed with Xcode 26.3. No device execution.
- Strict `platform/check.sh android`: passed with Unity NDK r21 and r23. Both produced ELF64 AArch64 shared libraries with all 45 ABI symbols and 0x4000 LOAD alignment; dependencies were `libdl.so` and `libc.so`. No Android execution. These checks do not replace the existing packaged mobile binaries.
- Windows build: Rust 1.93.0, LLVM-MinGW release 20261215 (LLVM 23.1.8), `x86_64-pc-windows-gnullvm`, `+crt-static`. Packaged DLL: 627200 bytes; SHA-256 `a216f279ec29d46e4adcc1a1aefc171bda0cba69462b5b31e4002c6925dedad2`. `file`, LLVM inspection, and the package validator agree on AMD64; all 45 ABI exports are present. Disassembly of `unimetry_abi_version` returns 7, matching `src/ffi.rs`. No additional MinGW runtime DLL imports remain.
- UPM package validation, native packaging regression checks, actionlint 1.7.12, shell syntax checks, and `git diff --check` passed.

Windows LoadLibrary/Unity import, iOS/Android device execution, and GitHub Actions execution remain untested locally. The existing Windows C smoke workflow now also loads the packaged DLL when CI runs. No commit, push, tag, workflow dispatch, release, or PR was performed.
