#!/usr/bin/env python3
"""Generate ActivitySource vs Unimetry (Rust backend) comparison charts.

Source numbers: Native~/core/results/activity-source/ (IL2CPP, Unity 2021.3.12f1,
DiagnosticSource 8.0.1, median of 5). See BENCHMARKS.md. Chart product label is
Unimetry; path variants use names such as Unimetry explicit AlwaysOn.
"""
from __future__ import annotations

import math
from pathlib import Path

OUT = Path(__file__).resolve().parents[1] / "results" / "activity-source" / "charts"
FOOTER = (
    "IL2CPP · Unity 2021.3.12f1 · DiagnosticSource 8.0.1 · median of 5 · "
    "results/activity-source/"
)

# Palette: ActivitySource = slate, Unimetry (Rust) = teal. Avoid purple / cream tropes.
ACTIVITY = "#334155"
UNIMETRY = "#0F766E"
TARGET = "#B45309"
GRID = "#E2E8F0"
TEXT = "#0F172A"
MUTED = "#64748B"
BG = "#FFFFFF"


def esc(text: str) -> str:
    return (
        text.replace("&", "&amp;")
        .replace("<", "&lt;")
        .replace(">", "&gt;")
        .replace('"', "&quot;")
    )


def bar_chart(
    *,
    path: Path,
    title: str,
    subtitle: str,
    series: list[tuple[str, float, str]],
    ylabel: str,
    width: int = 900,
    height: int = 520,
    value_fmt: str = "{:.0f}",
    target: float | None = None,
    target_label: str | None = None,
    log_y: bool = False,
) -> None:
    margin_l, margin_r, margin_t, margin_b = 90, 40, 78, 110
    plot_w = width - margin_l - margin_r
    plot_h = height - margin_t - margin_b
    values = [v for _, v, _ in series]
    max_v = max(values + ([target] if target is not None else []))
    if log_y:
        min_positive = min(v for v in values if v > 0)
        y_min = 10 ** math.floor(math.log10(min_positive))
        y_max = 10 ** math.ceil(math.log10(max_v * 1.15))
    else:
        y_min = 0.0
        y_max = max_v * 1.18 if max_v > 0 else 1.0

    def y_px(value: float) -> float:
        if log_y:
            t = (math.log10(value) - math.log10(y_min)) / (math.log10(y_max) - math.log10(y_min))
        else:
            t = (value - y_min) / (y_max - y_min) if y_max > y_min else 0.0
        return margin_t + plot_h * (1.0 - t)

    n = len(series)
    gap = plot_w * 0.12 / max(n, 1)
    bar_w = (plot_w - gap * (n + 1)) / max(n, 1)

    parts: list[str] = [
        f'<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" '
        f'viewBox="0 0 {width} {height}" role="img">',
        f"<title>{esc(title)}</title>",
        f'<rect width="100%" height="100%" fill="{BG}"/>',
        f'<text x="{margin_l}" y="28" font-family="IBM Plex Sans, Helvetica, Arial, sans-serif" '
        f'font-size="20" font-weight="700" fill="{TEXT}">{esc(title)}</text>',
        f'<text x="{margin_l}" y="52" font-family="IBM Plex Sans, Helvetica, Arial, sans-serif" '
        f'font-size="13" fill="{MUTED}">{esc(subtitle)}</text>',
    ]

    # Grid / ticks
    if log_y:
        tick_vals = []
        exp = int(math.log10(y_min))
        while 10**exp <= y_max + 1e-9:
            tick_vals.append(float(10**exp))
            exp += 1
    else:
        steps = 4
        tick_vals = [y_min + (y_max - y_min) * i / steps for i in range(steps + 1)]

    for tv in tick_vals:
        y = y_px(tv)
        parts.append(
            f'<line x1="{margin_l}" y1="{y:.1f}" x2="{margin_l + plot_w}" y2="{y:.1f}" '
            f'stroke="{GRID}" stroke-width="1"/>'
        )
        label = value_fmt.format(tv)
        parts.append(
            f'<text x="{margin_l - 10}" y="{y + 4:.1f}" text-anchor="end" '
            f'font-family="IBM Plex Sans, Helvetica, Arial, sans-serif" font-size="11" '
            f'fill="{MUTED}">{esc(label)}</text>'
        )

    parts.append(
        f'<text x="22" y="{margin_t + plot_h / 2:.1f}" text-anchor="middle" '
        f'transform="rotate(-90 22 {margin_t + plot_h / 2:.1f})" '
        f'font-family="IBM Plex Sans, Helvetica, Arial, sans-serif" font-size="12" '
        f'fill="{MUTED}">{esc(ylabel)}</text>'
    )

    if target is not None:
        ty = y_px(target)
        parts.append(
            f'<line x1="{margin_l}" y1="{ty:.1f}" x2="{margin_l + plot_w}" y2="{ty:.1f}" '
            f'stroke="{TARGET}" stroke-width="1.5" stroke-dasharray="6 4"/>'
        )
        if target_label:
            parts.append(
                f'<text x="{margin_l + plot_w - 4}" y="{ty - 6:.1f}" text-anchor="end" '
                f'font-family="IBM Plex Sans, Helvetica, Arial, sans-serif" font-size="11" '
                f'fill="{TARGET}">{esc(target_label)}</text>'
            )

    for index, (label, value, color) in enumerate(series):
        x = margin_l + gap + index * (bar_w + gap)
        y = y_px(value)
        h = margin_t + plot_h - y
        parts.append(
            f'<rect x="{x:.1f}" y="{y:.1f}" width="{bar_w:.1f}" height="{max(h, 0):.1f}" '
            f'fill="{color}" rx="3"/>'
        )
        parts.append(
            f'<text x="{x + bar_w / 2:.1f}" y="{y - 8:.1f}" text-anchor="middle" '
            f'font-family="IBM Plex Sans, Helvetica, Arial, sans-serif" font-size="13" '
            f'font-weight="600" fill="{TEXT}">{esc(value_fmt.format(value))}</text>'
        )
        # Wrap long labels
        lines = label.split("\n")
        for li, line in enumerate(lines):
            parts.append(
                f'<text x="{x + bar_w / 2:.1f}" y="{margin_t + plot_h + 22 + li * 16:.1f}" '
                f'text-anchor="middle" font-family="IBM Plex Sans, Helvetica, Arial, sans-serif" '
                f'font-size="12" fill="{TEXT}">{esc(line)}</text>'
            )

    parts.append(
        f'<text x="{margin_l}" y="{height - 18}" '
        f'font-family="IBM Plex Sans, Helvetica, Arial, sans-serif" font-size="11" '
        f'fill="{MUTED}">{esc(FOOTER)}</text>'
    )
    parts.append("</svg>")
    path.write_text("\n".join(parts) + "\n", encoding="utf-8")


def grouped_bar_chart(
    *,
    path: Path,
    title: str,
    subtitle: str,
    categories: list[str],
    groups: list[tuple[str, list[float], str]],
    ylabel: str,
    width: int = 960,
    height: int = 540,
    value_fmt: str = "{:.0f}",
    log_y: bool = False,
) -> None:
    margin_l, margin_r, margin_t, margin_b = 90, 40, 90, 100
    plot_w = width - margin_l - margin_r
    plot_h = height - margin_t - margin_b
    flat = [v for _, vals, _ in groups for v in vals]
    n_cat = len(categories)
    n_grp = len(groups)
    cluster_gap = plot_w * 0.08 / max(n_cat, 1)
    cluster_w = (plot_w - cluster_gap * (n_cat + 1)) / max(n_cat, 1)
    bar_gap = 6.0
    bar_w = (cluster_w - bar_gap * (n_grp - 1)) / max(n_grp, 1)

    if log_y:
        min_positive = min(v for v in flat if v > 0)
        y_min = 10 ** math.floor(math.log10(min_positive))
        y_max = 10 ** math.ceil(math.log10(max(flat) * 1.15))
    else:
        y_min = 0.0
        y_max = max(flat) * 1.2 if flat else 1.0

    def y_px(value: float) -> float:
        if log_y:
            t = (math.log10(max(value, y_min)) - math.log10(y_min)) / (
                math.log10(y_max) - math.log10(y_min)
            )
        else:
            t = value / y_max if y_max else 0.0
        return margin_t + plot_h * (1.0 - t)

    parts: list[str] = [
        f'<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" '
        f'viewBox="0 0 {width} {height}" role="img">',
        f"<title>{esc(title)}</title>",
        f'<rect width="100%" height="100%" fill="{BG}"/>',
        f'<text x="{margin_l}" y="28" font-family="IBM Plex Sans, Helvetica, Arial, sans-serif" '
        f'font-size="20" font-weight="700" fill="{TEXT}">{esc(title)}</text>',
        f'<text x="{margin_l}" y="52" font-family="IBM Plex Sans, Helvetica, Arial, sans-serif" '
        f'font-size="13" fill="{MUTED}">{esc(subtitle)}</text>',
    ]

    if log_y:
        tick_vals = []
        exp = int(math.log10(y_min))
        while 10**exp <= y_max + 1e-9:
            tick_vals.append(float(10**exp))
            exp += 1
    else:
        tick_vals = [y_max * i / 4 for i in range(5)]

    for tv in tick_vals:
        y = y_px(tv)
        parts.append(
            f'<line x1="{margin_l}" y1="{y:.1f}" x2="{margin_l + plot_w}" y2="{y:.1f}" '
            f'stroke="{GRID}" stroke-width="1"/>'
        )
        parts.append(
            f'<text x="{margin_l - 10}" y="{y + 4:.1f}" text-anchor="end" '
            f'font-family="IBM Plex Sans, Helvetica, Arial, sans-serif" font-size="11" '
            f'fill="{MUTED}">{esc(value_fmt.format(tv))}</text>'
        )

    parts.append(
        f'<text x="22" y="{margin_t + plot_h / 2:.1f}" text-anchor="middle" '
        f'transform="rotate(-90 22 {margin_t + plot_h / 2:.1f})" '
        f'font-family="IBM Plex Sans, Helvetica, Arial, sans-serif" font-size="12" '
        f'fill="{MUTED}">{esc(ylabel)}</text>'
    )

    # Legend
    lx = margin_l
    ly = 68
    for name, _, color in groups:
        parts.append(f'<rect x="{lx}" y="{ly - 10}" width="12" height="12" fill="{color}" rx="2"/>')
        parts.append(
            f'<text x="{lx + 18}" y="{ly}" font-family="IBM Plex Sans, Helvetica, Arial, sans-serif" '
            f'font-size="12" fill="{TEXT}">{esc(name)}</text>'
        )
        lx += 18 + 8 + len(name) * 7.2 + 18

    for ci, cat in enumerate(categories):
        cx = margin_l + cluster_gap + ci * (cluster_w + cluster_gap)
        for gi, (_, vals, color) in enumerate(groups):
            value = vals[ci]
            x = cx + gi * (bar_w + bar_gap)
            y = y_px(value)
            h = margin_t + plot_h - y
            parts.append(
                f'<rect x="{x:.1f}" y="{y:.1f}" width="{bar_w:.1f}" height="{max(h, 0):.1f}" '
                f'fill="{color}" rx="3"/>'
            )
            parts.append(
                f'<text x="{x + bar_w / 2:.1f}" y="{y - 6:.1f}" text-anchor="middle" '
                f'font-family="IBM Plex Sans, Helvetica, Arial, sans-serif" font-size="11" '
                f'font-weight="600" fill="{TEXT}">{esc(value_fmt.format(value))}</text>'
            )
        parts.append(
            f'<text x="{cx + cluster_w / 2:.1f}" y="{margin_t + plot_h + 24:.1f}" text-anchor="middle" '
            f'font-family="IBM Plex Sans, Helvetica, Arial, sans-serif" font-size="12" '
            f'fill="{TEXT}">{esc(cat)}</text>'
        )

    parts.append(
        f'<text x="{margin_l}" y="{height - 18}" '
        f'font-family="IBM Plex Sans, Helvetica, Arial, sans-serif" font-size="11" '
        f'fill="{MUTED}">{esc(FOOTER)}</text>'
    )
    parts.append("</svg>")
    path.write_text("\n".join(parts) + "\n", encoding="utf-8")


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)

    # 1) Fair recording / non-recording cost
    bar_chart(
        path=OUT / "01-ns-per-op.svg",
        title="Span record cost: ActivitySource vs Unimetry",
        subtitle="Lower is better · fair pairs from the same IL2CPP player loops",
        series=[
            ("ActivitySource\nAllData (record)", 1346, ACTIVITY),
            ("Unimetry explicit\nAlwaysOn", 98, UNIMETRY),
            ("ActivitySource\nSample=None", 222, ACTIVITY),
            ("Unimetry\nAlwaysOff", 19, UNIMETRY),
        ],
        ylabel="nanoseconds / operation",
        value_fmt="{:.0f}",
    )

    # 2) Speedup callout chart (same data as ratios)
    bar_chart(
        path=OUT / "02-speedup.svg",
        title="Unimetry speedup over ActivitySource",
        subtitle="Same loops · AllData÷AlwaysOn and Sample=None÷AlwaysOff · Unimetry (Rust backend)",
        series=[
            ("Recording path\nAllData / AlwaysOn", 1346 / 98, UNIMETRY),
            ("Non-recording path\nSample=None / AlwaysOff", 222 / 19, UNIMETRY),
        ],
        ylabel="× faster (Unimetry)",
        value_fmt="{:.1f}×",
        width=720,
        height=480,
    )

    # 3) Frame budget (100 spans/frame)
    bar_chart(
        path=OUT / "03-frame-p99.svg",
        title="Frame work p99 (100 spans / frame)",
        subtitle="60 FPS budget line at 100 µs · lower is better · Unimetry (Rust backend)",
        series=[
            ("ActivitySource\nAllData", 1186, ACTIVITY),
            ("ActivitySource\nSample=None", 643, ACTIVITY),
            ("Unimetry explicit\nAlwaysOn", 57, UNIMETRY),
        ],
        ylabel="work p99 (µs)",
        value_fmt="{:.0f}",
        target=100,
        target_label="100 µs target",
    )

    # 4) Allocation (Development bytes / op)
    bar_chart(
        path=OUT / "04-alloc-bytes.svg",
        title="Managed allocation per span (IL2CPP Development)",
        subtitle="Release timings elsewhere; Development used for byte accounting",
        series=[
            ("ActivitySource\nAllData", 888, ACTIVITY),
            ("Unimetry explicit\nAlwaysOn", 0, UNIMETRY),
            ("ActivitySource\nSample=None", 168, ACTIVITY),
            ("Unimetry\nAlwaysOff", 0, UNIMETRY),
        ],
        ylabel="bytes / operation",
        value_fmt="{:.0f}",
    )

    # 5) Latency p50/p99 grouped
    grouped_bar_chart(
        path=OUT / "05-latency-p50-p99.svg",
        title="Single-thread latency (p50 / p99)",
        subtitle="Recording paths · IL2CPP Release · log scale so p50 stays visible",
        categories=["p50", "p99"],
        groups=[
            ("ActivitySource AllData", [800, 39100], ACTIVITY),
            ("Unimetry explicit AlwaysOn", [100, 200], UNIMETRY),
        ],
        ylabel="nanoseconds (log)",
        value_fmt="{:.0f}",
        log_y=True,
    )

    readme = OUT / "README.md"
    readme.write_text(
        """# ActivitySource vs Unimetry charts

Generated from medians in `../il2cpp-release-summary.md` and
`../il2cpp-development-summary.md` (Unity 2021.3.12f1 IL2CPP, DiagnosticSource 8.0.1,
5 runs, 107 checks / 0 failed each; remeasured 2026-12-16 after sole-Native). Chart labels use **Unimetry** (Rust backend)
for the product; path variants use names such as `Unimetry explicit AlwaysOn`.

| File | Claim |
| --- | --- |
| `01-ns-per-op.svg` | Recording and non-recording per-op cost |
| `02-speedup.svg` | ~13.7× (record) and ~11.7× (non-record) |
| `03-frame-p99.svg` | Frame p99 vs 100 µs target |
| `04-alloc-bytes.svg` | Managed bytes / span (Development) |
| `05-latency-p50-p99.svg` | p50 / p99 latency |

Regenerate:

```
python3 Native~/core/bench/plot-activity-compare.py
# optional PNG:
# for f in Native~/core/results/activity-source/charts/*.svg; do rsvg-convert -o "${f%.svg}.png" "$f"; done
```
""",
        encoding="utf-8",
    )
    print(f"wrote charts to {OUT}")


if __name__ == "__main__":
    main()
