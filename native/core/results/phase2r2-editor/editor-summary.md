### Editor Mono

runs=5 runtime=Mono unity=2021.3.12f1 rss_source=mach_task_basic

Each cell is the median over the runs, with half of (max - min) / median as the spread.

Verification (record counts and contents checked after each phase):

- run 1: 209 checks, 0 failed
- run 2: 209 checks, 0 failed
- run 3: 209 checks, 0 failed
- run 4: 209 checks, 0 failed
- run 5: 209 checks, 0 failed

| phase | ns/op | GC.Alloc count | GC.Alloc bytes | GC gen0 | GC pause ns | Rust allocs | Rust bytes |
| --- | --- | --- | --- | --- | --- | --- | --- |
| p2_counter_prereg_native | 31 (±8%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_updown_prereg_native | 32 (±6%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_gauge_prereg_native | 34 (±12%) | 0 (0) | 34 (±428%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_histogram_prereg_native | 34 (±6%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs0_dynamic_native | 186 (±3%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_dynamic_native | 1265 (±4%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs20_dynamic_native | 4775 (±14%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_adapter_native | 1900 (±2%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs1_rotating16_native | 486 (±1%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs1_fresh_string_native | 838 (±44%) | 150000 (±0%) | 6.175e+06 (±0%) | 4 (±0%) | 2.58858e+06 (±10%) | 0 (0) | 0 (0) |
| p2_counter_attrs0_csharp | 379 (±3%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_csharp | 2157 (±63%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs20_csharp | 14716 (±6%) | 0 (0) | 40 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_native | 134 (±26%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_nested4_native | 121 (±12%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_baggage5_native | 134 (±53%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_baggage8_native | 147 (±51%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_native | 67 (±12%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_ambient_native | 2083 (±8%) | 140000 (±0%) | 1.024e+07 (±0%) | 6 (±0%) | 3.34021e+06 (±62%) | 0 (0) | 0 (0) |
| p2_span_unsampled_child_native | 64 (±7%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_id_native | 2086 (±5%) | 140000 (±0%) | 1.024e+07 (±0%) | 6 (±8%) | 2.96271e+06 (±41%) | 0 (0) | 0 (0) |
| p2_span_ambient_string_native | 2106 (±7%) | 140000 (±0%) | 1.02401e+07 (±0%) | 6 (±8%) | 2.77383e+06 (±17%) | 0 (0) | 0 (0) |
| p2_span_ambient_nested4_native | 2082 (±6%) | 140000 (±0%) | 1.024e+07 (±0%) | 6 (±8%) | 2.38792e+06 (±13%) | 0 (0) | 0 (0) |
| p2_span_csharp_recorder_discard | 16477 (±18%) | 24500 (±0%) | 1.148e+06 (±0%) | 1 (±50%) | 585833 (±55%) | 0 (0) | 0 (0) |
| p2_span_csharp_no_recorder | 12532 (±18%) | 22000 (±0%) | 992000 (±0%) | 1 (±50%) | 626459 (±194%) | 0 (0) | 0 (0) |
| p2_span_pair_async_yield_native | 10691 (±7%) | -1 (±0%) | 1.43255e+06 (±0%) | 1 (±50%) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_same_native | 24 (±17%) | -1 (±0%) | 1136 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_different_native | 24 (±62%) | -1 (±0%) | 1136 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_histogram_same_native | 28 (±14%) | -1 (±0%) | 1136 (±2%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_native | 146 (±20%) | -1 (±0%) | 1136 (±2%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_singlepop_native | 151 (±24%) | -1 (±0%) | 1136 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_unsampled_native | 63 (±8%) | -1 (±0%) | 1136 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_cross_end_native | 174 (±17%) | -1 (±0%) | 1136 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_handoff_queue_only | 21 (±5%) | -1 (±0%) | 1136 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_during_snapshot_native | 26 (±17%) | -1 (±0%) | 1992 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_same_native | 12 (±21%) | -1 (±0%) | 2144 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_different_native | 13 (±15%) | -1 (±0%) | 2144 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_histogram_same_native | 14 (±18%) | -1 (±0%) | 2144 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_native | 77 (±10%) | -1 (±0%) | 2144 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_singlepop_native | 77 (±10%) | -1 (±0%) | 2144 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_unsampled_native | 33 (±8%) | -1 (±0%) | 2144 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_cross_end_native | 151 (±15%) | -1 (±0%) | 2144 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_handoff_queue_only | 24 (±38%) | -1 (±0%) | 2144 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_during_snapshot_native | 13 (±15%) | -1 (±0%) | 3000 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_same_native | 7 (±21%) | -1 (±0%) | 4128 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_different_native | 7 (±21%) | -1 (±0%) | 4128 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_histogram_same_native | 7 (±21%) | -1 (±0%) | 4128 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_native | 40 (±41%) | -1 (±0%) | 4128 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_singlepop_native | 39 (±9%) | -1 (±0%) | 4128 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_unsampled_native | 17 (±26%) | -1 (±0%) | 4128 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_cross_end_native | 131 (±88%) | -1 (±0%) | 4168 (±306%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_handoff_queue_only | 26 (±46%) | -1 (±0%) | 4128 (±86%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_during_snapshot_native | 7 (±21%) | -1 (±0%) | 4984 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_same_native | 4 (±25%) | -1 (±0%) | 8096 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_different_native | 4 (±25%) | -1 (±0%) | 8096 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_histogram_same_native | 4 (±38%) | -1 (±0%) | 8096 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_native | 29 (±9%) | -1 (±0%) | 8096 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_singlepop_native | 24 (±6%) | -1 (±0%) | 8096 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_unsampled_native | 13 (±46%) | -1 (±0%) | 8096 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_cross_end_native | 124 (±30%) | -1 (±0%) | 9616 (±45%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_handoff_queue_only | 33 (±29%) | -1 (±0%) | 8128 (±15%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_during_snapshot_native | 4 (±38%) | -1 (±0%) | 8952 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii16_native | 131 (±23%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii16_native | 177 (±23%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_native | 92 (±14%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii128_native | 275 (±9%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii512_native | 164 (±5%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii512_native | 634 (±3%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_jp128_native | 623 (±2%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_jp128_native | 1575 (±2%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_clock_native | 98 (±6%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_context_native | 87 (±13%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_forwarder_ascii128_native | 250 (±9%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_noop_writer_csharp | 4 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_emit_pop_ascii128_native | 210 (±5%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| meter_array | 23600 (±28%) | 1 (±0%) | 262176 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| native_nop | 30 (±7%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| native_counter | 36 (±11%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| native_span | 95 (±5%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| csharp_counter | 390 (±5%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| csharp_span | 13215 (±9%) | 44000 (±0%) | 1.984e+06 (±0%) | 1 (±50%) | 775917 (±62%) | 0 (0) | 0 (0) |
| span_attr0_csharp | 15943 (±22%) | 24500 (±0%) | 1.148e+06 (±0%) | 0 (0..1) | 0 (0..1.44908e+06) | 0 (0) | 0 (0) |
| span_attr0_native | 95 (±9%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| span_baggage5_csharp | 17364 (±10%) | 28000 (±0%) | 1.402e+06 (±0%) | 1 (±50%) | 760042 (±55%) | 0 (0) | 0 (0) |
| span_baggage8_csharp | 17044 (±29%) | 29000 (±0%) | 1.542e+06 (±0%) | 1 (±50%) | 696833 (±69%) | 0 (0) | 0 (0) |
| metric_attr0_csharp | 402 (±11%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| metric_attr5_csharp | 2056 (±3%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| metric_attr20_csharp | 14781 (±3%) | 0 (0) | 40 (±50%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| span_flat_csharp | 15176 (±6%) | 24500 (±0%) | 1.148e+06 (±0%) | 1 (±0%) | 813833 (±24%) | 0 (0) | 0 (0) |
| span_nested4_csharp | 11017 (±38%) | 26000 (±0%) | 1.3328e+06 (±0%) | 1 (±50%) | 616000 (±61%) | 0 (0) | 0 (0) |
| span_nested4_native | 92 (±6%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| span_pair_sync_csharp | 25820 (±13%) | -1 (±0%) | 3.76114e+06 (±0%) | 2 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| span_pair_async_yield_csharp | 31745 (±7%) | -1 (±0%) | 4.15941e+06 (±0%) | 2 (±25%) | 0 (0) | 0 (0) | 0 (0) |
| span_recorder_discard_csharp | 15381 (±20%) | 24500 (±0%) | 1.148e+06 (±0%) | 1 (±0%) | 768958 (±211%) | 0 (0) | 0 (0) |
| span_no_recorder_csharp | 14875 (±30%) | 22000 (±0%) | 992000 (±0%) | 0 (0..1) | 0 (0..762333) | 0 (0) | 0 (0) |
| span_public_api_uninitialized_csharp | 14758 (±14%) | 22000 (±0%) | 992000 (±0%) | 0 (0..1) | 0 (0..699958) | 0 (0) | 0 (0) |
| span_public_api_empty_name_csharp | 30 (±10%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads1_span_csharp | 15576 (±9%) | -1 (±0%) | 4.59321e+06 (±0%) | 3 (±17%) | 0 (0) | 0 (0) | 0 (0) |
| threads1_counter_csharp_lock | 380 (±2%) | -1 (±0%) | 1080 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads1_counter_native | 37 (±12%) | -1 (±0%) | 1080 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads1_span_native | 96 (±6%) | -1 (±0%) | 1080 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads4_span_csharp | 13588 (±35%) | -1 (±0%) | 1.8372e+07 (±0%) | 10 (±10%) | 0 (0) | 0 (0) | 0 (0) |
| threads4_counter_csharp_lock | 1217 (±13%) | -1 (±0%) | 3880 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads4_counter_native | 11 (±18%) | -1 (±0%) | 3880 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads4_span_native | 30 (±12%) | -1 (±0%) | 3880 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| export_traces32_csharp | 6807 (±6%) | 113400 (±0%) | 1.33193e+07 (±0%) | 6 (±8%) | 6.15075e+06 (±45%) | 0 (0) | 0 (0) |

| frame series | work p50 us | work p99 us | work p99.9 us | work max us | work > 16.7 ms | interval max us | GC gen0 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| frames_native2_explicit | 12 (±4%) | 66 (±82%) | 2768 (±108%) | 5953 (±34%) | 0 (0) | 51115 (±29%) | 0 (0) |
| frames_native2_ambient | 213 (±1%) | 1832 (±38%) | 17807 (±53%) | 34889 (±68%) | 2 (±75%) | 54201 (±21%) | 46 (±10%) |
| frames_csharp_span | 1515 (±1%) | 6532 (±11%) | 37607 (±43%) | 61894 (±29%) | 4 (±50%) | 69637 (±26%) | 222 (±10%) |
| frames_native_span | 12 (±4%) | 35 (±86%) | 1495 (±249%) | 4918 (±267%) | 0 (0..1) | 55474 (±57%) | 0 (0) |

Latency per operation (p50 / p99 / p99.9 / max are medians over the runs; a batch row times a few operations at once and divides). A lossy run dropped records, and its numbers do not count towards a target.

| row | p50 ns | p99 ns | p99.9 ns | max ns | attempted | recorded | dropped | lossy runs |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| p2_lat_counter_t1 | 28 (±11%) | 34 (±15%) | 41 (±16%) | 209 (±254%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t1 | 100 (±100%) | 200 (±50%) | 300 (±33%) | 8900 (±49%) | 40000 (±0%) | 40000 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_unsampled_t1 | 63 (±0%) | 75 (±17%) | 88 (±14%) | 850 (±102%) | 320000 (±0%) | 320000 (±0%) | 0 (0) | 0/5 |
| p2_lat_counter_t2 | 28 (±23%) | 34 (±19%) | 41 (±22%) | 638 (±927%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t2 | 200 (±50%) | 400 (±25%) | 400 (±25%) | 19100 (±1829%) | 80000 (±0%) | 80000 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_unsampled_t2 | 63 (±0%) | 88 (±28%) | 100 (±31%) | 2350 (±116%) | 640000 (±0%) | 640000 (±0%) | 0 (0) | 0/5 |
| p2_lat_counter_t4 | 31 (±21%) | 41 (±39%) | 59 (±313%) | 841 (±303%) | 5.12e+06 (±0%) | 5.12e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t4 | 200 (±25%) | 400 (±25%) | 500 (±30%) | 17700 (±397%) | 160000 (±0%) | 160000 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_unsampled_t4 | 75 (±8%) | 175 (±29%) | 200 (±144%) | 11463 (±394%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_counter_t8 | 38 (±29%) | 72 (±610%) | 225 (±6249%) | 55563 (±426%) | 1.024e+07 (±0%) | 1.024e+07 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t8 | 200 (±0%) | 600 (±8%) | 700 (±2071%) | 986700 (±568%) | 320000 (±0%) | 320000 (±7%) | 0 (0..47423) | 1/5 |
| p2_lat_span_unsampled_t8 | 88 (±21%) | 238 (±16%) | 275 (±279%) | 217488 (±139%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |

Rows from the last run (shard use, drops, counts):

```
span_counts name=span_explicit started=800448 unsampled=0 popped=800448 dropped_queue=0 dropped_full=0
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
snapshots name=p2_threads1_counter_during_snapshot_native count=168
thread_shards name=p2_threads2_counter_same_native shards=2,3 distinct=2
pending_records name=p2_threads2_counter_same_native counts=2000000,2000000,2000000,2000000,2000000,2000000,2000000,2000000 min=2000000 max=2000000 shards_used=8
histogram_drops name=p2_threads2_histogram_same_native drops=0
span_counts name=p2_threads2_span_native started=1600000 unsampled=0 popped=1600000 dropped_queue=0 dropped_full=0
shard_started name=p2_threads2_span_native counts=200000,200000,200000,200000,200000,200000,200000,200000 min=200000 max=200000 shards_used=8
span_counts name=p2_threads2_span_singlepop_native started=1600000 unsampled=0 popped=1129001 dropped_queue=470999 dropped_full=0
span_counts name=p2_threads2_span_unsampled_native started=0 unsampled=3200000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads2_span_cross_end_native started=1600000 unsampled=0 popped=1600000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads2_counter_during_snapshot_native count=187
thread_shards name=p2_threads4_counter_same_native shards=0,1,2,3 distinct=4
pending_records name=p2_threads4_counter_same_native counts=4000000,4000000,4000000,4000000,4000000,4000000,4000000,4000000 min=4000000 max=4000000 shards_used=8
histogram_drops name=p2_threads4_histogram_same_native drops=0
span_counts name=p2_threads4_span_native started=3200000 unsampled=0 popped=3033682 dropped_queue=166318 dropped_full=0
shard_started name=p2_threads4_span_native counts=400000,400000,400000,400000,400000,400000,400000,400000 min=400000 max=400000 shards_used=8
span_counts name=p2_threads4_span_singlepop_native started=3200000 unsampled=0 popped=923857 dropped_queue=2276143 dropped_full=0
span_counts name=p2_threads4_span_unsampled_native started=0 unsampled=6400000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads4_span_cross_end_native started=3200000 unsampled=0 popped=3200000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads4_counter_during_snapshot_native count=197
thread_shards name=p2_threads8_counter_same_native shards=4,5,6,7,0,1,2,3 distinct=8
pending_records name=p2_threads8_counter_same_native counts=8000000,8000000,8000000,8000000,8000000,8000000,8000000,8000000 min=8000000 max=8000000 shards_used=8
histogram_drops name=p2_threads8_histogram_same_native drops=0
span_counts name=p2_threads8_span_native started=6400000 unsampled=0 popped=2273265 dropped_queue=4126735 dropped_full=0
shard_started name=p2_threads8_span_native counts=800000,800000,800000,800000,800000,800000,800000,800000 min=800000 max=800000 shards_used=8
span_counts name=p2_threads8_span_singlepop_native started=6400000 unsampled=0 popped=1005487 dropped_queue=5394513 dropped_full=0
span_counts name=p2_threads8_span_unsampled_native started=0 unsampled=12800000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads8_span_cross_end_native started=6400000 unsampled=0 popped=6400000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads8_counter_during_snapshot_native count=248
span_counts name=p2_lat_span_t1 started=40000 unsampled=0 popped=40000 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_unsampled_t1 started=0 unsampled=320000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_t2 started=80000 unsampled=0 popped=80000 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_unsampled_t2 started=0 unsampled=640000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_t4 started=160000 unsampled=0 popped=160000 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_unsampled_t4 started=0 unsampled=1280000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_t8 started=320000 unsampled=0 popped=320000 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_unsampled_t8 started=0 unsampled=2560000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=frames started=366000 unsampled=0 popped=366000 dropped_queue=0 dropped_full=0
async_context_mismatches=0
```

