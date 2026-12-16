### Editor Mono

runs=5 runtime=Mono unity=None rss_source=None

Each cell is the median over the runs, with half of (max - min) / median as the spread.

| phase | ns/op | GC.Alloc count | GC.Alloc bytes | GC gen0 | GC pause ns | Rust allocs | Rust bytes |
| --- | --- | --- | --- | --- | --- | --- | --- |
| managed_span_recorder_discard | 15285 (±9%) | 262144 (±0%) | 4.59206e+07 (±0%) | 30 (±2%) | 2.10279e+07 (±22%) | 0 (0) | 0 (0) |
| managed_span_no_recorder | 12809 (±9%) | 262144 (±0%) | 3.96801e+07 (±0%) | 26 (±2%) | 1.72276e+07 (±13%) | 0 (0) | 0 (0) |

Latency per operation (p50 / p99 / p99.9 / max are medians over the runs; a batch row times a few operations at once and divides). A lossy run dropped records, and its numbers do not count towards a target.

| row | p50 ns | p99 ns | p99.9 ns | max ns | attempted | recorded | dropped | lossy runs |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| managed_span_recorder_discard_latency | 13100 (±6%) | 17700 (±23%) | 846700 (±12%) | 3.0387e+06 (±8%) | 20000 (±0%) | 20000 (±0%) | 0 (0) | 0/5 |
| managed_span_no_recorder_latency | 12000 (±7%) | 15400 (±8%) | 850800 (±6%) | 2.9833e+06 (±6%) | 20000 (±0%) | 20000 (±0%) | 0 (0) | 0/5 |

