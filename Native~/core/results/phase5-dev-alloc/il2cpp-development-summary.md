### IL2CPP Development

runs=5 runtime=IL2CPP unity=2021.3.12f1 rss_source=None

Each cell is the median over the runs, with half of (max - min) / median as the spread.

Verification (record counts and contents checked after each phase):

- run 1: 15 checks, 0 failed
- run 2: 15 checks, 0 failed
- run 3: 15 checks, 0 failed
- run 4: 15 checks, 0 failed
- run 5: 15 checks, 0 failed

| frame series | work p50 us | work p99 us | work p99.9 us | work max us | work > 16.7 ms | interval max us | GC gen0 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| p5_frames_native_span_export_off | 22 (±2%) | 34 (±12%) | 37 (±18%) | 37 (±18%) | 0 (0) | n/a | 0 (0) |
| p5_frames_native_span_export_on | 36 (±4%) | 94 (±2%) | 105 (±18%) | 105 (±18%) | 0 (0) | n/a | 0 (0) |

Latency per operation (p50 / p99 / p99.9 / max are medians over the runs; a batch row times a few operations at once and divides). A lossy run dropped records, and its numbers do not count towards a target.

| row | p50 ns | p99 ns | p99.9 ns | max ns | attempted | recorded | dropped | lossy runs |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| p5_lat_span_export_on | 100 (±0%) | 300 (±50%) | n/a | n/a | n/a | n/a | n/a | 0/5 |
| p5_lat_span_unsampled_export_on | 0 (0) | 100 (±0%) | n/a | n/a | n/a | n/a | n/a | 0/5 |

