# ActivitySource vs Unimetry charts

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
