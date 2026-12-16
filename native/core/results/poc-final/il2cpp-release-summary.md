### IL2CPP Release

runs=5 runtime=IL2CPP unity=2021.3.12f1 rss_source=mach_task_basic

Each cell is the median over the runs, with half of (max - min) / median as the spread.

| phase | ns/op | GC.Alloc count | GC.Alloc bytes | GC gen0 | GC pause ns | Rust allocs | Rust bytes |
| --- | --- | --- | --- | --- | --- | --- | --- |
| meter_array | 4200 (±38%) | -1 (±0%) | -1 (±0%) | 1 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| native_nop | 2 (±25%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| native_counter | 7 (±36%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| native_span | 43 (±31%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| csharp_counter | 95 (±33%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| csharp_span | 7003 (±72%) | -1 (±0%) | -1 (±0%) | 36 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| span_attr0_csharp | 6294 (±79%) | -1 (±0%) | -1 (±0%) | 18 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| span_attr0_native | 37 (±18%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| span_baggage5_csharp | 7325 (±29%) | -1 (±0%) | -1 (±0%) | 22 (±2%) | 0 (0) | 0 (0) | 0 (0) |
| span_baggage8_csharp | 7206 (±13%) | -1 (±0%) | -1 (±0%) | 23 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| metric_attr0_csharp | 73 (±14%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| metric_attr5_csharp | 308 (±5%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| metric_attr20_csharp | 2428 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| span_flat_csharp | 6613 (±7%) | -1 (±0%) | -1 (±0%) | 17 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| span_nested4_csharp | 4471 (±3%) | -1 (±0%) | -1 (±0%) | 19 (±3%) | 0 (0) | 0 (0) | 0 (0) |
| span_nested4_native | 33 (±2%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| span_pair_sync_csharp | 10835 (±7%) | -1 (±0%) | -1 (±0%) | 52 (±1%) | 0 (0) | 0 (0) | 0 (0) |
| span_pair_async_yield_csharp | 25310 (±14%) | -1 (±0%) | -1 (±0%) | 55 (±1%) | 0 (0) | 0 (0) | 0 (0) |
| span_recorder_discard_csharp | 6885 (±8%) | -1 (±0%) | -1 (±0%) | 15 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| span_no_recorder_csharp | 6751 (±3%) | -1 (±0%) | -1 (±0%) | 16 (±6%) | 0 (0) | 0 (0) | 0 (0) |
| span_public_api_uninitialized_csharp | 6584 (±4%) | -1 (±0%) | -1 (±0%) | 16 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| span_public_api_empty_name_csharp | 8 (±12%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads1_span_csharp | 6933 (±4%) | -1 (±0%) | -1 (±0%) | 62 (±3%) | 0 (0) | 0 (0) | 0 (0) |
| threads1_counter_csharp_lock | 73 (±97%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads1_counter_native | 5 (±110%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads1_span_native | 37 (±3%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads4_span_csharp | 14955 (±40%) | -1 (±0%) | -1 (±0%) | 231 (±1%) | 0 (0) | 0 (0) | 0 (0) |
| threads4_counter_csharp_lock | 236 (±38%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads4_counter_native | 43 (±12%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads4_span_native | 126 (±36%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| export_traces32_csharp | 3060 (±83%) | -1 (±0%) | -1 (±0%) | 136 (±1%) | 0 (0) | 0 (0) | 0 (0) |

| frame series | work p50 us | work p99 us | work max us | work > 16.7 ms | interval max us | GC gen0 |
| --- | --- | --- | --- | --- | --- | --- |
| frames_csharp_span | 857 (±1%) | 5433 (±29%) | 44021 (±77%) | 5 (±60%) | 44022 (±76%) | 5457 (±3%) |
| frames_native_span | 5 (±0%) | 11 (±159%) | 6338 (±101%) | 0 (0) | 37112 (±26%) | 0 (0) |

