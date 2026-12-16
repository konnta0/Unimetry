### Editor Mono

runs=5 runtime=Mono unity=None rss_source=None

Each cell is the median over the runs, with half of (max - min) / median as the spread.

| phase | ns/op | GC.Alloc count | GC.Alloc bytes | GC gen0 | GC pause ns | Rust allocs | Rust bytes |
| --- | --- | --- | --- | --- | --- | --- | --- |
| managed_span_recorder_discard | 15229 (±3%) | 262144 (±0%) | 4.59205e+07 (±0%) | 30 (±3%) | 2.2985e+07 (±7%) | 0 (0) | 0 (0) |
| managed_span_no_recorder | 15269 (±47%) | 262144 (±0%) | 4.59203e+07 (±0%) | 30 (±2%) | 2.18385e+07 (±4%) | 0 (0) | 0 (0) |

Latency per operation (p50 / p99 / p99.9 / max are medians over the runs; a batch row times a few operations at once and divides). A lossy run dropped records, and its numbers do not count towards a target.

| row | p50 ns | p99 ns | p99.9 ns | max ns | attempted | recorded | dropped | lossy runs |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| managed_span_recorder_discard_latency | 13500 (±2%) | 17100 (±4%) | 845100 (±6%) | 3.0447e+06 (±7%) | 20000 (±0%) | 20000 (±0%) | 0 (0) | 0/5 |
| managed_span_no_recorder_latency | 13500 (±2%) | 17600 (±59%) | 845600 (±11%) | 3.0973e+06 (±219%) | 20000 (±0%) | 20000 (±0%) | 0 (0) | 0/5 |

