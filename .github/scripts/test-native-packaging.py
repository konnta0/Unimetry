#!/usr/bin/env python3
"""Exercise release collisions/omissions and the shipped Windows binary validator."""
import pathlib
import struct
import subprocess
import sys
import tempfile

repo = pathlib.Path(__file__).resolve().parents[2]
stage = repo / ".github/scripts/stage-native-release.sh"
validator = repo / "native/core/platform/validate-windows.py"
dll = repo / "Packages/com.konnta0.unimetry/Plugins/Windows/unimetry_core.dll"
meta = repo / "Packages/com.konnta0.unimetry/Plugins/Windows/unimetry_core.dll.meta"


def run(args, success=True):
    result = subprocess.run([str(arg) for arg in args], capture_output=True, text=True)
    assert (result.returncode == 0) == success, result.stdout + result.stderr


with tempfile.TemporaryDirectory(prefix="unimetry-packaging-") as temp:
    root = pathlib.Path(temp)
    artifacts, staged = root / "artifacts", root / "staged"
    libraries = (
        ("ubuntu-latest", "libunimetry_core.so"),
        ("ubuntu-latest", "libunimetry_core.a"),
        ("macos-latest", "libunimetry_core.dylib"),
        ("macos-latest", "libunimetry_core.a"),
        ("windows-latest", "unimetry_core.dll"),
        ("ios-arm64", "libunimetry_core.a"),
        ("android-arm64-v8a", "libunimetry_core.so"),
        ("android-armeabi-v7a", "libunimetry_core.so"),
        ("android-x86_64", "libunimetry_core.so"),
    )
    for platform, name in libraries:
        source = artifacts / f"unimetry-core-release-{platform}" / name
        source.parent.mkdir(parents=True, exist_ok=True)
        source.write_text(f"{platform} {name}")
    run(["bash", stage, artifacts, staged])
    assert len(list(staged.iterdir())) == 9
    for platform, name in libraries:
        assert (staged / f"{platform}-{name}").read_text() == f"{platform} {name}"
    run(["bash", stage, artifacts, staged], success=False)
    for platform, name in libraries[-3:]:
        source = artifacts / f"unimetry-core-release-{platform}" / name
        contents = source.read_bytes()
        source.unlink()
        dest = root / f"missing-{platform}"
        run(["bash", stage, artifacts, dest], success=False)
        assert not dest.exists(), "An incomplete release was partially staged"
        source.touch()
        run(["bash", stage, artifacts, dest], success=False)
        source.write_bytes(contents)

    run([sys.executable, validator, dll, "--meta", meta])
    data = dll.read_bytes()
    corrupt = root / "bad.dll"
    bad_arch = bytearray(data)
    pe = struct.unpack_from("<I", data, 0x3C)[0]
    struct.pack_into("<H", bad_arch, pe + 4, 0x14C)
    corrupt.write_bytes(bad_arch)
    run([sys.executable, validator, corrupt], success=False)
    assert b"unimetry_nop\0" in data
    corrupt.write_bytes(data.replace(b"unimetry_nop\0", b"unimetry_bad\0"))
    run([sys.executable, validator, corrupt], success=False)
    bad_meta = root / "bad.meta"
    bad_meta.write_text(meta.read_text().replace("OS: Windows", "OS: OSX"))
    run([sys.executable, validator, dll, "--meta", bad_meta], success=False)

print("Native packaging checks passed: nine distinct assets; missing/empty mobile libraries, reused staging, wrong PE architecture, missing ABI export and wrong importer rejected.")
