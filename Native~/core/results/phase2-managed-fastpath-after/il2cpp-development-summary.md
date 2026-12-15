### IL2CPP Development

runs=5 runtime=IL2CPP unity=None rss_source=None

Each cell is the median over the runs, with half of (max - min) / median as the spread.

| phase | ns/op | GC.Alloc count | GC.Alloc bytes | GC gen0 | GC pause ns | Rust allocs | Rust bytes |
| --- | --- | --- | --- | --- | --- | --- | --- |
| managed_span_recorder_discard | 6998 (±7%) | 262144 (±0%) | 4.248e+07 (±0%) | 716 (±0%) | 3.31459e+07 (±41%) | 0 (0) | 0 (0) |
| managed_span_no_recorder | 5672 (±8%) | 262144 (±0%) | 3.688e+07 (±0%) | 610 (±0%) | 2.51664e+07 (±52%) | 0 (0) | 0 (0) |

Latency per operation (p50 / p99 / p99.9 / max are medians over the runs; a batch row times a few operations at once and divides). A lossy run dropped records, and its numbers do not count towards a target.

| row | p50 ns | p99 ns | p99.9 ns | max ns | attempted | recorded | dropped | lossy runs |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| managed_span_recorder_discard_latency | 5000 (±3%) | 55200 (±12%) | 79000 (±25%) | 206000 (±125%) | 20000 (±0%) | 20000 (±0%) | 0 (0) | 0/5 |
| managed_span_no_recorder_latency | 4100 (±5%) | 48700 (±5%) | 59900 (±7%) | 71600 (±137%) | 20000 (±0%) | 20000 (±0%) | 0 (0) | 0/5 |

