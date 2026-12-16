### IL2CPP Development

runs=5 runtime=IL2CPP unity=None rss_source=None

Each cell is the median over the runs, with half of (max - min) / median as the spread.

| phase | ns/op | GC.Alloc count | GC.Alloc bytes | GC gen0 | GC pause ns | Rust allocs | Rust bytes |
| --- | --- | --- | --- | --- | --- | --- | --- |
| managed_span_recorder_discard | 6883 (±5%) | 262144 (±0%) | 4.248e+07 (±0%) | 716 (±0%) | 4.08344e+07 (±21%) | 0 (0) | 0 (0) |
| managed_span_no_recorder | 6486 (±5%) | 262144 (±0%) | 4.248e+07 (±0%) | 711 (±0%) | 2.49573e+07 (±20%) | 0 (0) | 0 (0) |

Latency per operation (p50 / p99 / p99.9 / max are medians over the runs; a batch row times a few operations at once and divides). A lossy run dropped records, and its numbers do not count towards a target.

| row | p50 ns | p99 ns | p99.9 ns | max ns | attempted | recorded | dropped | lossy runs |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| managed_span_recorder_discard_latency | 5000 (±3%) | 55000 (±27%) | 80300 (±72%) | 160000 (±79%) | 20000 (±0%) | 20000 (±0%) | 0 (0) | 0/5 |
| managed_span_no_recorder_latency | 4700 (±1%) | 46700 (±5%) | 57600 (±3%) | 67800 (±10%) | 20000 (±0%) | 20000 (±0%) | 0 (0) | 0/5 |

