#!/usr/bin/env python3
"""Run Cargo with portable source paths in native artifacts.

Use this entry point for builds whose output will be published. Cargo diagnostics
still contain local paths; pass saved output through bench/bench_tool.py sanitize.
"""

import os
from pathlib import Path
import subprocess
import sys


def main():
    env = os.environ.copy()
    separator = "\x1f"
    if "CARGO_ENCODED_RUSTFLAGS" in env:
        flags = [flag for flag in env["CARGO_ENCODED_RUSTFLAGS"].split(separator) if flag]
    else:
        flags = env.get("RUSTFLAGS", "").split()
    mappings = [(Path.home(), "/redacted")]
    for variable in ("CARGO_HOME", "RUSTUP_HOME"):
        if env.get(variable):
            mappings.append((Path(env[variable]).resolve(), "/toolchain"))
    mappings.append((Path(__file__).resolve().parents[2], "."))
    flags.extend("--remap-path-prefix={}={}".format(path, replacement)
                 for path, replacement in mappings)
    env["CARGO_ENCODED_RUSTFLAGS"] = separator.join(flags)
    return subprocess.call(["cargo", *sys.argv[1:]], env=env)


if __name__ == "__main__":
    sys.exit(main())
