#!/usr/bin/env python3
"""Require every ELF LOAD segment to be compatible with 16 KiB pages."""
import sys

loads = [line.split() for line in sys.stdin if line.strip().startswith("LOAD ")]
if not loads:
    sys.exit("No ELF LOAD segments found")
for fields in loads:
    offset, address, alignment = int(fields[1], 16), int(fields[2], 16), int(fields[-1], 16)
    if alignment < 16384 or alignment & (alignment - 1) or (address - offset) % 16384:
        sys.exit(f"LOAD segment is not 16 KiB aligned: {' '.join(fields)}")
print(f"Validated 16 KiB alignment of {len(loads)} LOAD segments.")
