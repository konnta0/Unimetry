### IL2CPP Release

runs=5 runtime=IL2CPP unity=None rss_source=None

Each cell is the median over the runs, with half of (max - min) / median as the spread.

| phase | ns/op | GC.Alloc count | GC.Alloc bytes | GC gen0 | GC pause ns | Rust allocs | Rust bytes |
| --- | --- | --- | --- | --- | --- | --- | --- |
| managed_span_recorder_discard | 6731 (±6%) | -1 (±0%) | -1 (±0%) | 720 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| managed_span_no_recorder | 5657 (±30%) | -1 (±0%) | -1 (±0%) | 612 (±1%) | 0 (0) | 0 (0) | 0 (0) |

Latency per operation (p50 / p99 / p99.9 / max are medians over the runs; a batch row times a few operations at once and divides). A lossy run dropped records, and its numbers do not count towards a target.

| row | p50 ns | p99 ns | p99.9 ns | max ns | attempted | recorded | dropped | lossy runs |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| managed_span_recorder_discard_latency | 4600 (±3%) | 54500 (±8%) | 80500 (±31%) | 162000 (±30%) | 20000 (±0%) | 20000 (±0%) | 0 (0) | 0/5 |
| managed_span_no_recorder_latency | 3900 (±5%) | 54600 (±5%) | 71800 (±17%) | 161600 (±248%) | 20000 (±0%) | 20000 (±0%) | 0 (0) | 0/5 |

