### IL2CPP Release

runs=5 runtime=IL2CPP unity=2021.3.12f1 rss_source=mach_task_basic

Each cell is the median over the runs, with half of (max - min) / median as the spread.

Verification (record counts and contents checked after each phase):

- run 1: 209 checks, 0 failed
- run 2: 209 checks, 0 failed
- run 3: 209 checks, 0 failed
- run 4: 209 checks, 0 failed
- run 5: 209 checks, 0 failed

| phase | ns/op | GC.Alloc count | GC.Alloc bytes | GC gen0 | GC pause ns | Rust allocs | Rust bytes |
| --- | --- | --- | --- | --- | --- | --- | --- |
| meter_array | 3000 (±8%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| native_nop | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| native_counter | 6 (±25%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| native_span | 73 (±4%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| csharp_counter | 76 (±5%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| csharp_span | 5789 (±8%) | -1 (±0%) | -1 (±0%) | 30 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| span_attr0_csharp | 6663 (±6%) | -1 (±0%) | -1 (±0%) | 18 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| span_attr0_native | 69 (±70%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| span_baggage5_csharp | 7010 (±7%) | -1 (±0%) | -1 (±0%) | 21 (±2%) | 0 (0) | 0 (0) | 0 (0) |
| span_baggage8_csharp | 7624 (±6%) | -1 (±0%) | -1 (±0%) | 23 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| metric_attr0_csharp | 74 (±7%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| metric_attr5_csharp | 306 (±15%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| metric_attr20_csharp | 2410 (±2%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| span_flat_csharp | 6343 (±20%) | -1 (±0%) | -1 (±0%) | 18 (±3%) | 0 (0) | 0 (0) | 0 (0) |
| span_nested4_csharp | 4344 (±6%) | -1 (±0%) | -1 (±0%) | 20 (±2%) | 0 (0) | 0 (0) | 0 (0) |
| span_nested4_native | 64 (±3%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| span_pair_sync_csharp | 10749 (±15%) | -1 (±0%) | -1 (±0%) | 52 (±1%) | 0 (0) | 0 (0) | 0 (0) |
| span_pair_async_yield_csharp | 21280 (±23%) | -1 (±0%) | -1 (±0%) | 54 (±2%) | 0 (0) | 0 (0) | 0 (0) |
| span_recorder_discard_csharp | 7014 (±7%) | -1 (±0%) | -1 (±0%) | 15 (±3%) | 0 (0) | 0 (0) | 0 (0) |
| span_no_recorder_csharp | 5857 (±6%) | -1 (±0%) | -1 (±0%) | 13 (±4%) | 0 (0) | 0 (0) | 0 (0) |
| span_public_api_uninitialized_csharp | 5590 (±7%) | -1 (±0%) | -1 (±0%) | 14 (±4%) | 0 (0) | 0 (0) | 0 (0) |
| span_public_api_empty_name_csharp | 8 (±6%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads1_span_csharp | 6724 (±7%) | -1 (±0%) | -1 (±0%) | 62 (±4%) | 0 (0) | 0 (0) | 0 (0) |
| threads1_counter_csharp_lock | 72 (±3%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads1_counter_native | 6 (±8%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads1_span_native | 70 (±2%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads4_span_csharp | 12905 (±14%) | -1 (±0%) | -1 (±0%) | 230 (±2%) | 0 (0) | 0 (0) | 0 (0) |
| threads4_counter_csharp_lock | 217 (±5%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads4_counter_native | 1 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads4_span_native | 17 (±3%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| export_traces32_csharp | 3072 (±4%) | -1 (±0%) | -1 (±0%) | 134 (±1%) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_prereg_native | 6 (±8%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_updown_prereg_native | 5 (±10%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_gauge_prereg_native | 5 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_histogram_prereg_native | 7 (±7%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs0_dynamic_native | 125 (±2%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_dynamic_native | 625 (±3%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs20_dynamic_native | 2586 (±1%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_adapter_native | 666 (±3%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs1_rotating16_native | 238 (±4%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs1_fresh_string_native | 376 (±23%) | -1 (±0%) | -1 (±0%) | 96 (±3%) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs0_csharp | 73 (±3%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_csharp | 301 (±142%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs20_csharp | 2390 (±5%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_native | 113 (±37%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_nested4_native | 137 (±17%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_baggage5_native | 126 (±43%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_baggage8_native | 117 (±45%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_native | 20 (±12%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_ambient_native | 816 (±9%) | -1 (±0%) | -1 (±0%) | 129 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_child_native | 13 (±15%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_id_native | 901 (±9%) | -1 (±0%) | -1 (±0%) | 128 (±1%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_string_native | 882 (±17%) | -1 (±0%) | -1 (±0%) | 128 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_nested4_native | 895 (±9%) | -1 (±0%) | -1 (±0%) | 128 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_csharp_recorder_discard | 5923 (±113%) | -1 (±0%) | -1 (±0%) | 14 (±4%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_csharp_no_recorder | 5126 (±3%) | -1 (±0%) | -1 (±0%) | 13 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_pair_async_yield_native | 30929 (±27%) | -1 (±0%) | -1 (±0%) | 16 (±6%) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_same_native | 5 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_different_native | 5 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_histogram_same_native | 7 (±629%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_native | 110 (±14%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_singlepop_native | 149 (±130%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_unsampled_native | 21 (±24%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_cross_end_native | 152 (±20%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_handoff_queue_only | 14 (±18%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_during_snapshot_native | 6 (±8%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_same_native | 2 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_different_native | 2 (±125%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_histogram_same_native | 3 (±17%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_native | 60 (±24%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_singlepop_native | 55 (±21%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_unsampled_native | 10 (±10%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_cross_end_native | 154 (±13%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_handoff_queue_only | 110 (±15%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_during_snapshot_native | 3 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_same_native | 1 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_different_native | 1 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_histogram_same_native | 2 (±25%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_native | 31 (±15%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_singlepop_native | 33 (±24%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_unsampled_native | 8 (±31%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_cross_end_native | 180 (±11%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_handoff_queue_only | 73 (±49%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_during_snapshot_native | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_same_native | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_different_native | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_histogram_same_native | 1 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_native | 20 (±40%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_singlepop_native | 21 (±31%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_unsampled_native | 6 (±25%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_cross_end_native | 143 (±24%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_handoff_queue_only | 71 (±24%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_during_snapshot_native | 1 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii16_native | 68 (±20%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii16_native | 98 (±26%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_native | 60 (±9%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii128_native | 94 (±20%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii512_native | 132 (±7%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii512_native | 196 (±6%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_jp128_native | 596 (±3%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_jp128_native | 467 (±4%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_clock_native | 78 (±6%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_context_native | 69 (±12%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_forwarder_ascii128_native | 78 (±6%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_noop_writer_csharp | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_emit_pop_ascii128_native | 144 (±11%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |

| frame series | work p50 us | work p99 us | work p99.9 us | work max us | work > 16.7 ms | interval max us | GC gen0 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| frames_csharp_span | 841 (±2%) | 2794 (±42%) | 27128 (±37%) | 30739 (±80%) | 3 (±50%) | 48636 (±43%) | 5340 (±2%) |
| frames_native_span | 9 (±0%) | 17 (±35%) | 4294 (±57%) | 9906 (±67%) | 0 (0) | 56252 (±26%) | 0 (0) |
| frames_native2_explicit | 9 (±0%) | 21 (±64%) | 6064 (±101%) | 20918 (±108%) | 1 (±50%) | 59105 (±23%) | 0 (0) |
| frames_native2_ambient | 67 (±4%) | 390 (±43%) | 13825 (±110%) | 32989 (±49%) | 1 (±100%) | 52452 (±26%) | 509 (±1%) |

Latency per operation (p50 / p99 / p99.9 / max are medians over the runs; a batch row times a few operations at once and divides). A lossy run dropped records, and its numbers do not count towards a target.

| row | p50 ns | p99 ns | p99.9 ns | max ns | attempted | recorded | dropped | lossy runs |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| p2_lat_counter_t1 | 6 (±0%) | 9 (±0%) | 13 (±0%) | 19 (±1966%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t1 | 100 (±0%) | 200 (±25%) | 300 (±33%) | 11200 (±62%) | 40000 (±0%) | 40000 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_unsampled_t1 | 25 (±0%) | 38 (±0%) | 38 (±16%) | 513 (±127%) | 320000 (±0%) | 320000 (±0%) | 0 (0) | 0/5 |
| p2_lat_counter_t2 | 6 (±0%) | 9 (±0%) | 13 (±38%) | 169 (±2453%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t2 | 100 (±0%) | 400 (±12%) | 400 (±25%) | 17600 (±162%) | 80000 (±0%) | 80000 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_unsampled_t2 | 25 (±0%) | 38 (±50%) | 38 (±66%) | 1825 (±2080%) | 640000 (±0%) | 640000 (±0%) | 0 (0) | 0/5 |
| p2_lat_counter_t4 | 6 (±0%) | 9 (±56%) | 19 (±34%) | 800 (±538%) | 5.12e+06 (±0%) | 5.12e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t4 | 100 (±0%) | 300 (±17%) | 400 (±12%) | 17400 (±8604%) | 160000 (±0%) | 160000 (±0%) | 0 (0..1327) | 2/5 |
| p2_lat_span_unsampled_t4 | 25 (±0%) | 63 (±29%) | 75 (±4867%) | 3288 (±77381%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_counter_t8 | 6 (±0%) | 19 (±8%) | 19 (±395%) | 3681 (±2335%) | 1.024e+07 (±0%) | 1.024e+07 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t8 | 100 (±0%) | 400 (±25%) | 600 (±25%) | 169000 (±3019%) | 320000 (±0%) | 291968 (±9%) | 28032 (±90%) | 4/5 |
| p2_lat_span_unsampled_t8 | 25 (±0%) | 75 (±50%) | 125 (±245%) | 22900 (±3294%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |

Rows from the last run (shard use, drops, counts):

```
async_context_mismatches=0
span_counts name=span_explicit started=800448 unsampled=0 popped=742211 dropped_queue=58237 dropped_full=0
span_counts name=span_unsampled started=0 unsampled=840192 popped=0 dropped_queue=0 dropped_full=0
span_counts name=span_ambient started=120384 unsampled=0 popped=120384 dropped_queue=0 dropped_full=0
span_counts name=span_async started=4800 unsampled=0 popped=4800 dropped_queue=0 dropped_full=0
async_context_mismatches_native=0
thread_shards name=p2_threads1_counter_same_native shards=3 distinct=1
pending_records name=p2_threads1_counter_same_native counts=2000000,2000000,2000000,2000000,0,0,0,0 min=0 max=2000000 shards_used=4
histogram_drops name=p2_threads1_histogram_same_native drops=0
span_counts name=p2_threads1_span_native started=800000 unsampled=0 popped=800000 dropped_queue=0 dropped_full=0
shard_started name=p2_threads1_span_native counts=0,0,0,0,200000,200000,200000,200000 min=0 max=200000 shards_used=4
span_counts name=p2_threads1_span_singlepop_native started=800000 unsampled=0 popped=800000 dropped_queue=0 dropped_full=0
span_counts name=p2_threads1_span_unsampled_native started=0 unsampled=1600000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads1_span_cross_end_native started=800000 unsampled=0 popped=800000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads1_counter_during_snapshot_native count=35
thread_shards name=p2_threads2_counter_same_native shards=2,3 distinct=2
pending_records name=p2_threads2_counter_same_native counts=2000000,2000000,2000000,2000000,2000000,2000000,2000000,2000000 min=2000000 max=2000000 shards_used=8
histogram_drops name=p2_threads2_histogram_same_native drops=0
span_counts name=p2_threads2_span_native started=1600000 unsampled=0 popped=1568040 dropped_queue=31960 dropped_full=0
shard_started name=p2_threads2_span_native counts=200000,200000,200000,200000,200000,200000,200000,200000 min=200000 max=200000 shards_used=8
span_counts name=p2_threads2_span_singlepop_native started=1600000 unsampled=0 popped=1542632 dropped_queue=57368 dropped_full=0
span_counts name=p2_threads2_span_unsampled_native started=0 unsampled=3200000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads2_span_cross_end_native started=1600000 unsampled=0 popped=1500240 dropped_queue=99760 dropped_full=0
snapshots name=p2_threads2_counter_during_snapshot_native count=35
thread_shards name=p2_threads4_counter_same_native shards=0,1,2,3 distinct=4
pending_records name=p2_threads4_counter_same_native counts=4000000,4000000,4000000,4000000,4000000,4000000,4000000,4000000 min=4000000 max=4000000 shards_used=8
histogram_drops name=p2_threads4_histogram_same_native drops=0
span_counts name=p2_threads4_span_native started=3200000 unsampled=0 popped=1832940 dropped_queue=1367060 dropped_full=0
shard_started name=p2_threads4_span_native counts=400000,400000,400000,400000,400000,400000,400000,400000 min=400000 max=400000 shards_used=8
span_counts name=p2_threads4_span_singlepop_native started=3200000 unsampled=0 popped=1029207 dropped_queue=2170793 dropped_full=0
span_counts name=p2_threads4_span_unsampled_native started=0 unsampled=6400000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads4_span_cross_end_native started=3200000 unsampled=0 popped=3200000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads4_counter_during_snapshot_native count=33
thread_shards name=p2_threads8_counter_same_native shards=4,5,6,7,0,1,2,3 distinct=8
pending_records name=p2_threads8_counter_same_native counts=8000000,8000000,8000000,8000000,8000000,8000000,8000000,8000000 min=8000000 max=8000000 shards_used=8
histogram_drops name=p2_threads8_histogram_same_native drops=0
span_counts name=p2_threads8_span_native started=6400000 unsampled=0 popped=1806172 dropped_queue=4593828 dropped_full=0
shard_started name=p2_threads8_span_native counts=800000,800000,800000,800000,800000,800000,800000,800000 min=800000 max=800000 shards_used=8
span_counts name=p2_threads8_span_singlepop_native started=6400000 unsampled=0 popped=1166850 dropped_queue=5233150 dropped_full=0
span_counts name=p2_threads8_span_unsampled_native started=0 unsampled=12800000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads8_span_cross_end_native started=6400000 unsampled=0 popped=6400000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads8_counter_during_snapshot_native count=51
span_counts name=p2_lat_span_t1 started=40000 unsampled=0 popped=40000 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_unsampled_t1 started=0 unsampled=320000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_t2 started=80000 unsampled=0 popped=80000 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_unsampled_t2 started=0 unsampled=640000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_t4 started=160000 unsampled=0 popped=158673 dropped_queue=1327 dropped_full=0
span_counts name=p2_lat_span_unsampled_t4 started=0 unsampled=1280000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_t8 started=320000 unsampled=0 popped=282783 dropped_queue=37217 dropped_full=0
span_counts name=p2_lat_span_unsampled_t8 started=0 unsampled=2560000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=frames started=366000 unsampled=0 popped=366000 dropped_queue=0 dropped_full=0
```

