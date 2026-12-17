#!/usr/bin/env python3
"""Helpers for the native-core benchmark results.

extract   Print the benchmark text a Unity EditMode test wrote into a test-results XML file.
summarize Print a Markdown table with the median and spread of several runs.
sanitize  Remove local home/repository paths from saved text files in place.
"""

import re
from pathlib import Path
import statistics
import sys

PHASE_KEYS = [
    ("ns", "ns/op"),
    ("gc_alloc_count", "GC.Alloc count"),
    ("gc_alloc_bytes", "GC.Alloc bytes"),
    ("gc0", "GC gen0"),
    ("gc_pause_ns", "GC pause ns"),
    ("rust_alloc_count", "Rust allocs"),
    ("rust_alloc_bytes", "Rust bytes"),
]

FRAME_KEYS = [
    ("work_p50_us", "work p50 us"),
    ("work_p99_us", "work p99 us"),
    ("work_p999_us", "work p99.9 us"),
    ("work_max_us", "work max us"),
    ("work_over_16667us", "work > 16.7 ms"),
    ("interval_max_us", "interval max us"),
    ("gc0", "GC gen0"),
]


def sanitize_text(text):
    # Replace the checkout first so useful repository-relative suffixes survive.
    for path, replacement in ((Path(__file__).resolve().parents[3], "."),
                              (Path.home(), "<home>")):
        value = str(path)
        for variant in (value, value.replace("\\", "/"),
                        value.replace("\\", "\\\\"), value.replace("/", "\\/")):
            text = text.replace(variant, replacement)
    # Saved logs can come from another machine or an earlier checkout.
    slash = r"\\?/"
    home = slash + r"(?:Users|home)" + slash + r"[^/\\\s<>\"']+"
    checkout = home + slash + "ghq" + slash + r"github\.com" + slash + r"[^/\\\s<>\"']+" + slash + "[Uu]nimetry"
    text = re.sub(checkout, ".", text)
    text = re.sub(home, "<home>", text)
    text = re.sub(r"(?i)[a-z]:[\\/]+Users[\\/]+[^\\/\s<>\"']+", "<home>", text)
    return text


def extract(path):
    text = open(path, encoding="utf-8").read()
    outputs = re.findall(r"<output><!\[CDATA\[(.*?)\]\]></output>", text, re.S)
    if not outputs:
        raise SystemExit("no <output> block in " + path)
    sys.stdout.write(sanitize_text("\n".join(outputs)))


EXTRA_PREFIXES = (
    "span_counts ",
    "histogram_drops ",
    "shard_started ",
    "pending_records ",
    "thread_shards ",
    "snapshots ",
    "async_context_mismatches",
)

LATENCY_KEYS = [
    ("p50_ns", "p50 ns"),
    ("p99_ns", "p99 ns"),
    ("p999_ns", "p99.9 ns"),
    ("max_ns", "max ns"),
    ("attempted", "attempted"),
    ("recorded", "recorded"),
    ("dropped", "dropped"),
]


def parse_rows(path):
    phases = {}
    frames = {}
    header = {}
    verify = []
    extras = []
    latency = {}
    for line in open(path, encoding="utf-8").read().splitlines():
        if line.startswith("verify "):
            fields = dict(item.split("=", 1) for item in line.split() if "=" in item)
            verify.append(fields)
        elif line.startswith("latency "):
            fields = dict(item.split("=", 1) for item in line.split() if "=" in item)
            latency[fields["name"]] = fields
        elif line.startswith(EXTRA_PREFIXES):
            extras.append(line)
        elif line.startswith("phase="):
            fields = dict(item.split("=", 1) for item in line.split() if "=" in item)
            phases[fields["phase"]] = fields
        elif line.startswith("frame_series="):
            fields = dict(item.split("=", 1) for item in line.split() if "=" in item)
            frames[fields["frame_series"]] = fields
        elif line.startswith(("runtime=", "unity=", "rss_source=")):
            key, value = line.split("=", 1)
            header.setdefault(key, value)
    header["_verify"] = verify
    header["_extras"] = extras
    header["_latency"] = latency
    return header, phases, frames


def cell(values):
    numbers = [float(v) for v in values if v is not None]
    if not numbers:
        return "n/a"
    median = statistics.median(numbers)
    low, high = min(numbers), max(numbers)
    if median == 0:
        spread = "0" if high == low else "{:g}..{:g}".format(low, high)
        return "{:g} ({})".format(median, spread)
    spread = (high - low) / abs(median) * 100.0
    return "{:g} (±{:.0f}%)".format(median, spread / 2.0)


def print_verification(runs):
    checks = [run[0]["_verify"] for run in runs]
    if not any(checks):
        return
    print("Verification (record counts and contents checked after each phase):")
    print()
    for index, rows in enumerate(checks, start=1):
        bad = [row["name"] for row in rows if row.get("ok") != "1"]
        print("- run {}: {} checks, {} failed{}".format(
            index, len(rows), len(bad), (": " + ", ".join(bad)) if bad else ""))
    print()


def print_extras(runs):
    extras = runs[-1][0]["_extras"]
    if not extras:
        return
    print("Rows from the last run (shard use, drops, counts):")
    print()
    print("```")
    for line in extras:
        print(sanitize_text(line))
    print("```")
    print()


def summarize(label, paths):
    runs = [parse_rows(path) for path in paths]
    header = runs[0][0]
    print("### {}".format(sanitize_text(label)))
    print()
    print("runs={} runtime={} unity={} rss_source={}".format(
        len(runs), header.get("runtime"), header.get("unity"), header.get("rss_source")))
    print()
    print("Each cell is the median over the runs, with half of (max - min) / median as the spread.")
    print()
    print_verification(runs)
    names = []
    for _, phases, _ in runs:
        for name in phases:
            if name not in names:
                names.append(name)
    if names:
        print("| phase | " + " | ".join(title for _, title in PHASE_KEYS) + " |")
        print("| --- |" + " --- |" * len(PHASE_KEYS))
        for name in names:
            cells = [cell([run[1].get(name, {}).get(key) for run in runs]) for key, _ in PHASE_KEYS]
            print("| {} | {} |".format(name, " | ".join(cells)))
        print()
    frame_names = []
    for _, _, frames in runs:
        for name in frames:
            if name not in frame_names:
                frame_names.append(name)
    if frame_names:
        print("| frame series | " + " | ".join(title for _, title in FRAME_KEYS) + " |")
        print("| --- |" + " --- |" * len(FRAME_KEYS))
        for name in frame_names:
            cells = [cell([run[2].get(name, {}).get(key) for run in runs]) for key, _ in FRAME_KEYS]
            print("| {} | {} |".format(name, " | ".join(cells)))
        print()
    print_latency(runs)
    print_extras(runs)


def print_latency(runs):
    names = []
    for run in runs:
        for name in run[0]["_latency"]:
            if name not in names:
                names.append(name)
    if not names:
        return
    print("Latency per operation (p50 / p99 / p99.9 / max are medians over the runs; a batch row times a few operations at once and divides). A lossy run dropped records, and its numbers do not count towards a target.")
    print()
    print("| row | " + " | ".join(title for _, title in LATENCY_KEYS) + " | lossy runs |")
    print("| --- |" + " --- |" * (len(LATENCY_KEYS) + 1))
    for name in names:
        rows = [run[0]["_latency"].get(name, {}) for run in runs]
        cells = [cell([row.get(key) for row in rows]) for key, _ in LATENCY_KEYS]
        lossy = sum(1 for row in rows if row.get("lossy") == "1")
        print("| {} | {} | {}/{} |".format(name, " | ".join(cells), lossy, len(runs)))
    print()


def main():
    if len(sys.argv) >= 3 and sys.argv[1] == "sanitize":
        for name in sys.argv[2:]:
            path = Path(name)
            path.write_text(sanitize_text(path.read_text(encoding="utf-8")), encoding="utf-8")
    elif len(sys.argv) >= 3 and sys.argv[1] == "extract":
        extract(sys.argv[2])
    elif len(sys.argv) >= 4 and sys.argv[1] == "summarize":
        summarize(sys.argv[2], sys.argv[3:])
    else:
        raise SystemExit(__doc__)


if __name__ == "__main__":
    main()
