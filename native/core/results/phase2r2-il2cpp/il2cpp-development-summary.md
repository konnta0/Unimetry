### IL2CPP Development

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
| meter_array | 26900 (±49%) | 1 (±0%) | 262176 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| native_nop | 1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| native_counter | 6 (±17%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| native_span | 75 (±5%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| csharp_counter | 76 (±6%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| csharp_span | 5848 (±21%) | 42000 (±0%) | 1.844e+06 (±0%) | 29 (±0%) | 1.45571e+06 (±34%) | 0 (0) | 0 (0) |
| span_attr0_csharp | 6734 (±10%) | 22500 (±0%) | 1.062e+06 (±0%) | 18 (±0%) | 797664 (±22%) | 0 (0) | 0 (0) |
| span_attr0_native | 70 (±1%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| span_baggage5_csharp | 7640 (±130%) | 26000 (±0%) | 1.318e+06 (±0%) | 21 (±0%) | 927626 (±36%) | 0 (0) | 0 (0) |
| span_baggage8_csharp | 7846 (±6%) | 27000 (±0%) | 1.458e+06 (±0%) | 23 (±2%) | 1.06042e+06 (±23%) | 0 (0) | 0 (0) |
| metric_attr0_csharp | 78 (±4%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| metric_attr5_csharp | 331 (±62%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| metric_attr20_csharp | 2339 (±10%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| span_flat_csharp | 6957 (±10%) | 22500 (±0%) | 1.062e+06 (±0%) | 17 (±0%) | 721707 (±7%) | 0 (0) | 0 (0) |
| span_nested4_csharp | 4621 (±9%) | 23400 (±0%) | 1.2276e+06 (±0%) | 19 (±3%) | 933376 (±18%) | 0 (0) | 0 (0) |
| span_nested4_native | 68 (±5%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| span_pair_sync_csharp | 12364 (±13%) | -1 (±0%) | 3.47122e+06 (±0%) | 52 (±1%) | 82250 (±84%) | 0 (0) | 0 (0) |
| span_pair_async_yield_csharp | 25758 (±23%) | -1 (±0%) | 3.86855e+06 (±0%) | 54 (±1%) | 0 (0..98792) | 0 (0) | 0 (0) |
| span_recorder_discard_csharp | 6906 (±7%) | 22500 (±0%) | 1.062e+06 (±0%) | 15 (±3%) | 830039 (±7%) | 0 (0) | 0 (0) |
| span_no_recorder_csharp | 5980 (±3%) | 21000 (±0%) | 922000 (±0%) | 13 (±0%) | 773000 (±28%) | 0 (0) | 0 (0) |
| span_public_api_uninitialized_csharp | 5893 (±5%) | 21000 (±0%) | 922000 (±0%) | 13 (±8%) | 773540 (±21%) | 0 (0) | 0 (0) |
| span_public_api_empty_name_csharp | 8 (±6%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads1_span_csharp | 7196 (±6%) | -1 (±0%) | 4.24913e+06 (±0%) | 61 (±2%) | 0 (0) | 0 (0) | 0 (0) |
| threads1_counter_csharp_lock | 77 (±8%) | -1 (±0%) | 1000 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads1_counter_native | 7 (±7%) | -1 (±0%) | 1000 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads1_span_native | 70 (±4%) | -1 (±0%) | 1000 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads4_span_csharp | 15217 (±9%) | -1 (±0%) | 1.69957e+07 (±0%) | 226 (±1%) | 0 (0) | 0 (0) | 0 (0) |
| threads4_counter_csharp_lock | 231 (±9%) | -1 (±0%) | 3544 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads4_counter_native | 1 (±50%) | -1 (±0%) | 3560 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads4_span_native | 17 (±21%) | -1 (±0%) | 3560 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| export_traces32_csharp | 2997 (±15%) | 113400 (±0%) | 1.37043e+07 (±0%) | 134 (±0%) | 6.58274e+06 (±26%) | 0 (0) | 0 (0) |
| p2_counter_prereg_native | 6 (±17%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_updown_prereg_native | 6 (±17%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_gauge_prereg_native | 5 (±10%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_histogram_prereg_native | 7 (±14%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs0_dynamic_native | 126 (±4%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_dynamic_native | 653 (±29%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs20_dynamic_native | 2597 (±1%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_adapter_native | 700 (±16%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs1_rotating16_native | 247 (±2%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs1_fresh_string_native | 391 (±12%) | 150000 (±0%) | 6.57519e+06 (±0%) | 96 (±4%) | 3.46025e+06 (±48%) | 0 (0) | 0 (0) |
| p2_counter_attrs0_csharp | 73 (±1%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_csharp | 301 (±9%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs20_csharp | 2335 (±30%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_native | 99 (±10%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_nested4_native | 98 (±5%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_baggage5_native | 101 (±45%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_baggage8_native | 101 (±70%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_native | 22 (±18%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_ambient_native | 925 (±20%) | 140000 (±0%) | 1.02403e+07 (±0%) | 126 (±0%) | 8.267e+06 (±35%) | 0 (0) | 0 (0) |
| p2_span_unsampled_child_native | 16 (±16%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_id_native | 967 (±17%) | 140000 (±0%) | 1.02403e+07 (±0%) | 127 (±1%) | 8.66887e+06 (±27%) | 0 (0) | 0 (0) |
| p2_span_ambient_string_native | 950 (±7%) | 140000 (±0%) | 1.02403e+07 (±0%) | 127 (±0%) | 6.97587e+06 (±29%) | 0 (0) | 0 (0) |
| p2_span_ambient_nested4_native | 960 (±11%) | 140000 (±0%) | 1.02403e+07 (±0%) | 127 (±0%) | 6.44192e+06 (±25%) | 0 (0) | 0 (0) |
| p2_span_csharp_recorder_discard | 6405 (±7%) | 22500 (±0%) | 1.06205e+06 (±0%) | 15 (±3%) | 646707 (±28%) | 0 (0) | 0 (0) |
| p2_span_csharp_no_recorder | 5592 (±7%) | 21000 (±0%) | 922000 (±0%) | 13 (±0%) | 498123 (±21%) | 0 (0) | 0 (0) |
| p2_span_pair_async_yield_native | 31429 (±21%) | -1 (±0%) | 1.43176e+06 (±0%) | 16 (±3%) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_same_native | 5 (±10%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_different_native | 5 (±10%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_histogram_same_native | 7 (±7%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_native | 114 (±30%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_singlepop_native | 122 (±7%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_unsampled_native | 20 (±5%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_cross_end_native | 165 (±23%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_handoff_queue_only | 15 (±3%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_during_snapshot_native | 6 (±0%) | -1 (±0%) | 1832 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_same_native | 2 (±0%) | -1 (±0%) | 1968 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_different_native | 2 (±0%) | -1 (±0%) | 1968 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_histogram_same_native | 3 (±17%) | -1 (±0%) | 1968 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_native | 56 (±17%) | -1 (±0%) | 1968 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_singlepop_native | 49 (±11%) | -1 (±0%) | 1968 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_unsampled_native | 11 (±9%) | -1 (±0%) | 1968 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_cross_end_native | 179 (±26%) | -1 (±0%) | 1968 (±64%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_handoff_queue_only | 79 (±34%) | -1 (±0%) | 3448 (±191%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_during_snapshot_native | 3 (±17%) | -1 (±0%) | 2744 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_same_native | 1 (±50%) | -1 (±0%) | 3808 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_different_native | 1 (±0%) | -1 (±0%) | 3792 (±0%) | 0 (0..1) | 0 (0..156542) | 0 (0) | 0 (0) |
| p2_threads4_histogram_same_native | 1 (±100%) | -1 (±0%) | 3808 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_native | 31 (±21%) | -1 (±0%) | 3808 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_singlepop_native | 30 (±10%) | -1 (±0%) | 3808 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_unsampled_native | 6 (±33%) | -1 (±0%) | 3808 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_cross_end_native | 157 (±11%) | -1 (±0%) | 3792 (±33%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_handoff_queue_only | 83 (±46%) | -1 (±0%) | 5288 (±598%) | 0 (0..1) | 0 (0..415375) | 0 (0) | 0 (0) |
| p2_threads4_counter_during_snapshot_native | 1 (±0%) | -1 (±0%) | 4584 (±1%) | 0 (0..1) | 0 (0..134792) | 0 (0) | 0 (0) |
| p2_threads8_counter_same_native | 1 (±50%) | -1 (±0%) | 7456 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_different_native | 0 (0..1) | -1 (±0%) | 7456 (±0%) | 0 (0..1) | 0 (0..264291) | 0 (0) | 0 (0) |
| p2_threads8_histogram_same_native | 1 (±0%) | -1 (±0%) | 7456 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_native | 23 (±7%) | -1 (±0%) | 7456 (±0%) | 0 (0..1) | 0 (0..165125) | 0 (0) | 0 (0) |
| p2_threads8_span_singlepop_native | 19 (±24%) | -1 (±0%) | 7456 (±0%) | 0 (0..1) | 0 (0..38000) | 0 (0) | 0 (0) |
| p2_threads8_span_unsampled_native | 6 (±17%) | -1 (±0%) | 7456 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_cross_end_native | 166 (±8%) | -1 (±0%) | 12008 (±106%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_handoff_queue_only | 75 (±21%) | -1 (±0%) | 12008 (±483%) | 0 (0..1) | 0 (0..179125) | 0 (0) | 0 (0) |
| p2_threads8_counter_during_snapshot_native | 1 (±50%) | -1 (±0%) | 8232 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii16_native | 60 (±13%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii16_native | 90 (±16%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_native | 66 (±22%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii128_native | 89 (±19%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii512_native | 133 (±15%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii512_native | 208 (±23%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_jp128_native | 612 (±4%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_jp128_native | 481 (±4%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_clock_native | 76 (±9%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_context_native | 71 (±13%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_forwarder_ascii128_native | 81 (±14%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_noop_writer_csharp | 1 (±50%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_emit_pop_ascii128_native | 134 (±5%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |

| frame series | work p50 us | work p99 us | work p99.9 us | work max us | work > 16.7 ms | interval max us | GC gen0 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| frames_csharp_span | 857 (±2%) | 3348 (±33%) | 26006 (±50%) | 47727 (±41%) | 3 (±83%) | 51683 (±36%) | 5215 (±2%) |
| frames_native_span | 9 (±0%) | 19 (±434%) | 13064 (±120%) | 21696 (±86%) | 1 (±150%) | 49419 (±36%) | 0 (0) |
| frames_native2_explicit | 9 (±0%) | 19 (±13%) | 1211 (±243%) | 9373 (±197%) | 0 (0..1) | 60392 (±16%) | 0 (0) |
| frames_native2_ambient | 73 (±1%) | 380 (±7%) | 5573 (±125%) | 12444 (±127%) | 0 (0..2) | 58106 (±68%) | 509 (±1%) |

Latency per operation (p50 / p99 / p99.9 / max are medians over the runs; a batch row times a few operations at once and divides). A lossy run dropped records, and its numbers do not count towards a target.

| row | p50 ns | p99 ns | p99.9 ns | max ns | attempted | recorded | dropped | lossy runs |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| p2_lat_counter_t1 | 6 (±0%) | 9 (±0%) | 9 (±22%) | 13 (±3977%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t1 | 100 (±0%) | 200 (±25%) | 300 (±33%) | 5500 (±352%) | 40000 (±0%) | 40000 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_unsampled_t1 | 25 (±0%) | 38 (±17%) | 38 (±16%) | 513 (±130%) | 320000 (±0%) | 320000 (±0%) | 0 (0) | 0/5 |
| p2_lat_counter_t2 | 6 (±0%) | 9 (±0%) | 13 (±15%) | 147 (±392%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t2 | 100 (±0%) | 200 (±50%) | 200 (±75%) | 5600 (±743%) | 80000 (±0%) | 80000 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_unsampled_t2 | 25 (±0%) | 38 (±50%) | 38 (±66%) | 1413 (±926%) | 640000 (±0%) | 640000 (±0%) | 0 (0) | 0/5 |
| p2_lat_counter_t4 | 6 (±0%) | 9 (±56%) | 9 (±72%) | 509 (±165%) | 5.12e+06 (±0%) | 5.12e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t4 | 100 (±0%) | 300 (±17%) | 400 (±25%) | 15000 (±186%) | 160000 (±0%) | 160000 (±0%) | 0 (0..105) | 1/5 |
| p2_lat_span_unsampled_t4 | 25 (±0%) | 38 (±33%) | 50 (±38%) | 2075 (±2458%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_counter_t8 | 6 (±0%) | 19 (±26%) | 19 (±8%) | 1759 (±1176%) | 1.024e+07 (±0%) | 1.024e+07 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t8 | 100 (±0%) | 400 (±12%) | 500 (±20%) | 98300 (±245%) | 320000 (±0%) | 278341 (±6%) | 41659 (±41%) | 5/5 |
| p2_lat_span_unsampled_t8 | 25 (±0%) | 125 (±35%) | 175 (±25%) | 12938 (±801%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |

Rows from the last run (shard use, drops, counts):

```
async_context_mismatches=0
span_counts name=span_explicit started=800448 unsampled=0 popped=713109 dropped_queue=87339 dropped_full=0
span_counts name=span_unsampled started=0 unsampled=840192 popped=0 dropped_queue=0 dropped_full=0
span_counts name=span_ambient started=120384 unsampled=0 popped=120384 dropped_queue=0 dropped_full=0
span_counts name=span_async started=4800 unsampled=0 popped=4800 dropped_queue=0 dropped_full=0
async_context_mismatches_native=0
thread_shards name=p2_threads1_counter_same_native shards=3 distinct=1
pending_records name=p2_threads1_counter_same_native counts=2000000,2000000,2000000,2000000,0,0,0,0 min=0 max=2000000 shards_used=4
histogram_drops name=p2_threads1_histogram_same_native drops=0
span_counts name=p2_threads1_span_native started=800000 unsampled=0 popped=800000 dropped_queue=0 dropped_full=0
shard_started name=p2_threads1_span_native counts=0,0,0,0,200000,200000,200000,200000 min=0 max=200000 shards_used=4
span_counts name=p2_threads1_span_singlepop_native started=800000 unsampled=0 popped=795083 dropped_queue=4917 dropped_full=0
span_counts name=p2_threads1_span_unsampled_native started=0 unsampled=1600000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads1_span_cross_end_native started=800000 unsampled=0 popped=800000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads1_counter_during_snapshot_native count=36
thread_shards name=p2_threads2_counter_same_native shards=2,3 distinct=2
pending_records name=p2_threads2_counter_same_native counts=2000000,2000000,2000000,2000000,2000000,2000000,2000000,2000000 min=2000000 max=2000000 shards_used=8
histogram_drops name=p2_threads2_histogram_same_native drops=0
span_counts name=p2_threads2_span_native started=1600000 unsampled=0 popped=1591625 dropped_queue=8375 dropped_full=0
shard_started name=p2_threads2_span_native counts=200000,200000,200000,200000,200000,200000,200000,200000 min=200000 max=200000 shards_used=8
span_counts name=p2_threads2_span_singlepop_native started=1600000 unsampled=0 popped=1599911 dropped_queue=89 dropped_full=0
span_counts name=p2_threads2_span_unsampled_native started=0 unsampled=3200000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads2_span_cross_end_native started=1600000 unsampled=0 popped=1600000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads2_counter_during_snapshot_native count=33
thread_shards name=p2_threads4_counter_same_native shards=0,1,2,3 distinct=4
pending_records name=p2_threads4_counter_same_native counts=4000000,4000000,4000000,4000000,4000000,4000000,4000000,4000000 min=4000000 max=4000000 shards_used=8
histogram_drops name=p2_threads4_histogram_same_native drops=0
span_counts name=p2_threads4_span_native started=3200000 unsampled=0 popped=1614867 dropped_queue=1585133 dropped_full=0
shard_started name=p2_threads4_span_native counts=400000,400000,400000,400000,400000,400000,400000,400000 min=400000 max=400000 shards_used=8
span_counts name=p2_threads4_span_singlepop_native started=3200000 unsampled=0 popped=1076157 dropped_queue=2123843 dropped_full=0
span_counts name=p2_threads4_span_unsampled_native started=0 unsampled=6400000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads4_span_cross_end_native started=3200000 unsampled=0 popped=3200000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads4_counter_during_snapshot_native count=34
thread_shards name=p2_threads8_counter_same_native shards=4,5,6,7,0,1,2,3 distinct=8
pending_records name=p2_threads8_counter_same_native counts=8000000,8000000,8000000,8000000,8000000,8000000,8000000,8000000 min=8000000 max=8000000 shards_used=8
histogram_drops name=p2_threads8_histogram_same_native drops=0
span_counts name=p2_threads8_span_native started=6400000 unsampled=0 popped=1795732 dropped_queue=4604268 dropped_full=0
shard_started name=p2_threads8_span_native counts=800000,800000,800000,800000,800000,800000,800000,800000 min=800000 max=800000 shards_used=8
span_counts name=p2_threads8_span_singlepop_native started=6400000 unsampled=0 popped=1248446 dropped_queue=5151554 dropped_full=0
span_counts name=p2_threads8_span_unsampled_native started=0 unsampled=12800000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads8_span_cross_end_native started=6400000 unsampled=0 popped=6400000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads8_counter_during_snapshot_native count=39
span_counts name=p2_lat_span_t1 started=40000 unsampled=0 popped=40000 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_unsampled_t1 started=0 unsampled=320000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_t2 started=80000 unsampled=0 popped=80000 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_unsampled_t2 started=0 unsampled=640000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_t4 started=160000 unsampled=0 popped=160000 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_unsampled_t4 started=0 unsampled=1280000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_t8 started=320000 unsampled=0 popped=279698 dropped_queue=40302 dropped_full=0
span_counts name=p2_lat_span_unsampled_t8 started=0 unsampled=2560000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=frames started=366000 unsampled=0 popped=366000 dropped_queue=0 dropped_full=0
```

