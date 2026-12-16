#!/usr/bin/env python3
"""Compare defined nm symbols against every current Rust C ABI function."""
import pathlib
import re
import sys

expected = set(re.findall(r'pub (?:unsafe )?extern "C" fn (unimetry_\w+)', pathlib.Path(sys.argv[1]).read_text()))
actual = {line.split()[-1].split("@")[0].removeprefix("_")
          for line in sys.stdin if line.split()}
missing = expected - actual
if not expected or missing:
    sys.exit(f"Missing ABI exports: {', '.join(sorted(missing)) or 'no functions found in source'}")
print(f"Validated all {len(expected)} Rust C ABI exports.")
