### IL2CPP Release

runs=1 runtime=IL2CPP unity=2021.3.12f1 rss_source=None

Each cell is the median over the runs, with half of (max - min) / median as the spread.

| phase | ns/op | GC.Alloc count | GC.Alloc bytes | GC gen0 | GC pause ns | Rust allocs | Rust bytes |
| --- | --- | --- | --- | --- | --- | --- | --- |
| span_attr0_csharp | 6596 (±0%) | -1 (±0%) | -1 (±0%) | 16 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| span_attr0_native | 77 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| span_baggage5_csharp | 7331 (±0%) | -1 (±0%) | -1 (±0%) | 20 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| span_baggage8_csharp | 8038 (±0%) | -1 (±0%) | -1 (±0%) | 21 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| metric_attr0_csharp | 76 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| metric_attr5_csharp | 289 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| metric_attr20_csharp | 2335 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| span_flat_csharp | 5824 (±0%) | -1 (±0%) | -1 (±0%) | 15 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| span_nested4_csharp | 4034 (±0%) | -1 (±0%) | -1 (±0%) | 19 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| span_nested4_native | 69 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| span_pair_sync_csharp | 10578 (±0%) | -1 (±0%) | -1 (±0%) | 48 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| span_pair_async_yield_csharp | 23004 (±0%) | -1 (±0%) | -1 (±0%) | 51 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| span_recorder_discard_csharp | 6908 (±0%) | -1 (±0%) | -1 (±0%) | 14 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| span_no_recorder_csharp | 5567 (±0%) | -1 (±0%) | -1 (±0%) | 13 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| span_public_api_uninitialized_csharp | 5087 (±0%) | -1 (±0%) | -1 (±0%) | 13 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| span_public_api_empty_name_csharp | 8 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads1_span_csharp | 6140 (±0%) | -1 (±0%) | -1 (±0%) | 56 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| threads1_counter_csharp_lock | 71 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads1_counter_native | 6 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads1_span_native | 69 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads4_span_csharp | 11851 (±0%) | -1 (±0%) | -1 (±0%) | 217 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| threads4_counter_csharp_lock | 213 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads4_counter_native | 1 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads4_span_native | 103 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| export_traces32_csharp | 2690 (±0%) | -1 (±0%) | -1 (±0%) | 133 (±0%) | 0 (0) | 0 (0) | 0 (0) |

| frame series | work p50 us | work p99 us | work p99.9 us | work max us | work > 16.7 ms | interval max us | GC gen0 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| frames_csharp_span | 1364 (±0%) | 2331 (±0%) | 3437 (±0%) | 3644 (±0%) | 0 (0) | 16670 (±0%) | 5105 (±0%) |
| frames_native_span | 21 (±0%) | 55 (±0%) | 313 (±0%) | 384 (±0%) | 0 (0) | 17031 (±0%) | 0 (0) |

Rows from the last run (shard use, drops, counts):

```
async_context_mismatches=0
```

