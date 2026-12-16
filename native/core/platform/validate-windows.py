#!/usr/bin/env python3
"""Validate a Windows x64 plugin and all current C ABI exports without loading it."""
import argparse
import pathlib
import re
import struct
import sys


def validate(dll, meta):
    data = dll.read_bytes()

    def u16(offset):
        return struct.unpack_from("<H", data, offset)[0]

    def u32(offset):
        return struct.unpack_from("<I", data, offset)[0]

    if data[:2] != b"MZ":
        raise ValueError("Not a PE image (missing MZ header)")
    pe = u32(0x3C)
    if data[pe:pe + 4] != b"PE\0\0" or u16(pe + 4) != 0x8664:
        raise ValueError("Expected PE AMD64 (machine 0x8664)")
    optional = pe + 24
    if u16(optional) != 0x20B or not u16(pe + 22) & 0x2000:
        raise ValueError("Expected a PE32+ DLL")
    sections = optional + u16(pe + 20)

    def file_offset(rva):
        for index in range(u16(pe + 6)):
            section = sections + index * 40
            size, start, raw_size, raw_offset = struct.unpack_from("<IIII", data, section + 8)
            if start <= rva < start + max(size, raw_size):
                if rva - start >= raw_size:
                    raise ValueError("RVA points outside file-backed section")
                return raw_offset + rva - start
        raise ValueError(f"Invalid PE RVA: {rva:#x}")

    def string(rva):
        offset = file_offset(rva)
        return data[offset:data.index(b"\0", offset)].decode("ascii")

    exports = file_offset(u32(optional + 112))
    names = file_offset(u32(exports + 32))
    actual = {string(u32(names + 4 * index)) for index in range(u32(exports + 24))}
    ffi = pathlib.Path(__file__).resolve().parents[1] / "src/ffi.rs"
    expected = set(re.findall(r'pub (?:unsafe )?extern "C" fn (unimetry_\w+)', ffi.read_text()))
    if not expected or expected - actual:
        raise ValueError(f"Missing ABI exports: {sorted(expected - actual)}")

    dependencies = []
    import_rva = u32(optional + 120)
    if import_rva:
        imports = file_offset(import_rva)
        while any(data[imports:imports + 20]):
            dependencies.append(string(u32(imports + 12)))
            imports += 20
    # A shipped plugin must not depend on an unstaged MinGW runtime DLL.
    if any(name.lower().startswith(("libgcc", "libstdc++", "libwinpthread", "libunwind")) for name in dependencies):
        raise ValueError(f"Unpackaged toolchain runtime dependency: {dependencies}")

    if meta:
        text = meta.read_text()
        if "PluginImporter:" not in text or not re.search(r"^guid: [0-9a-f]{32}$", text, re.M):
            raise ValueError("Invalid PluginImporter metadata/GUID")
        entries = re.findall(r"  - first:\n(.*?)(?=  - first:|  userData:|\Z)", text, re.S)
        by_platform = {}
        for entry in entries:
            key, body = entry.split("    second:\n", 1)
            by_platform[key.strip()] = body
        for key, enabled, settings in (
            ("Any:", 0, ()),
            ("Editor: Editor", 1, ("CPU: x86_64", "OS: Windows")),
            ("Standalone: Win64", 1, ("CPU: x86_64",)),
        ):
            body = by_platform.get(key, "")
            if f"enabled: {enabled}" not in body or any(setting not in body for setting in settings):
                raise ValueError(f"Incorrect Windows importer settings for {key}")
        if set(by_platform) != {"Any:", "Editor: Editor", "Standalone: Win64"}:
            raise ValueError("Unexpected platform entries in Windows importer")
    print(f"Validated {dll}: PE32+ AMD64 DLL, all {len(expected)} ABI exports; imports: {', '.join(dependencies)}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("dll", type=pathlib.Path)
    parser.add_argument("--meta", type=pathlib.Path)
    args = parser.parse_args()
    try:
        validate(args.dll, args.meta)
    except (ValueError, OSError, struct.error, IndexError) as error:
        sys.exit(f"Windows plugin validation failed: {error}")
