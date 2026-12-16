### IL2CPP Release

runs=5 runtime=IL2CPP unity=2021.3.12f1 rss_source=None

Each cell is the median over the runs, with half of (max - min) / median as the spread.

Verification (record counts and contents checked after each phase):

- run 1: 209 checks, 0 failed
- run 2: 209 checks, 0 failed
- run 3: 209 checks, 0 failed
- run 4: 209 checks, 0 failed
- run 5: 209 checks, 0 failed

| phase | ns/op | GC.Alloc count | GC.Alloc bytes | GC gen0 | GC pause ns | Rust allocs | Rust bytes |
| --- | --- | --- | --- | --- | --- | --- | --- |
| p2_counter_prereg_native | 6 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_updown_prereg_native | 6 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_gauge_prereg_native | 5 (±10%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_histogram_prereg_native | 7 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs0_dynamic_native | 137 (±1%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_dynamic_native | 629 (±2%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs20_dynamic_native | 2600 (±4%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_adapter_native | 657 (±6%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs1_rotating16_native | 239 (±2%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs1_fresh_string_native | 371 (±2%) | -1 (±0%) | -1 (±0%) | 109 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs0_csharp | 72 (±7%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_csharp | 300 (±3%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs20_csharp | 2424 (±2%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_native | 71 (±6%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_nested4_native | 69 (±2%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_baggage5_native | 72 (±199%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_baggage8_native | 73 (±29%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_native | 22 (±9%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_ambient_native | 724 (±5%) | -1 (±0%) | -1 (±0%) | 149 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_child_native | 12 (±4%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_id_native | 757 (±7%) | -1 (±0%) | -1 (±0%) | 149 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_string_native | 814 (±10%) | -1 (±0%) | -1 (±0%) | 149 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_nested4_native | 769 (±6%) | -1 (±0%) | -1 (±0%) | 148 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_csharp_recorder_discard | 6093 (±1%) | -1 (±0%) | -1 (±0%) | 17 (±3%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_csharp_no_recorder | 5602 (±6%) | -1 (±0%) | -1 (±0%) | 14 (±4%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_pair_async_yield_native | 23226 (±17%) | -1 (±0%) | -1 (±0%) | 18 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_same_native | 5 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_different_native | 5 (±10%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_histogram_same_native | 6 (±17%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_native | 73 (±4%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_singlepop_native | 72 (±5%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_unsampled_native | 20 (±2%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_cross_end_native | 82 (±2%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_handoff_queue_only | 14 (±4%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_during_snapshot_native | 6 (±8%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_same_native | 2 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_different_native | 2 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_histogram_same_native | 3 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_native | 36 (±3%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_singlepop_native | 36 (±4%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_unsampled_native | 10 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_cross_end_native | 98 (±30%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_handoff_queue_only | 99 (±31%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_during_snapshot_native | 3 (±150%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_same_native | 1 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_different_native | 1 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_histogram_same_native | 2 (±25%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_native | 25 (±24%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_singlepop_native | 18 (±19%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_unsampled_native | 7 (±21%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_cross_end_native | 128 (±24%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_handoff_queue_only | 84 (±10%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_during_snapshot_native | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_same_native | 0 (0..1) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_different_native | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_histogram_same_native | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_native | 13 (±35%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_singlepop_native | 14 (±11%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_unsampled_native | 4 (±25%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_cross_end_native | 127 (±13%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_handoff_queue_only | 85 (±26%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_during_snapshot_native | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii16_native | 70 (±11%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii16_native | 87 (±13%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_native | 61 (±40%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii128_native | 104 (±28%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii512_native | 131 (±10%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii512_native | 202 (±5%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_jp128_native | 589 (±8%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_jp128_native | 484 (±8%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_clock_native | 78 (±13%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_context_native | 71 (±15%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_forwarder_ascii128_native | 76 (±12%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_noop_writer_csharp | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_emit_pop_ascii128_native | 140 (±5%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |

| frame series | work p50 us | work p99 us | work p99.9 us | work max us | work > 16.7 ms | interval max us | GC gen0 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| frames_native2_explicit | 9 (±6%) | 23 (±54%) | 3243 (±83%) | 8177 (±83%) | 0 (0) | 63051 (±28%) | 0 (0) |
| frames_native2_ambient | 68 (±1%) | 375 (±19%) | 7516 (±180%) | 36597 (±53%) | 1 (±100%) | 48666 (±43%) | 528 (±2%) |

Latency per operation (p50 / p99 / p99.9 / max are medians over the runs; a batch row times a few operations at once and divides). A lossy run dropped records, and its numbers do not count towards a target.

| row | p50 ns | p99 ns | p99.9 ns | max ns | attempted | recorded | dropped | lossy runs |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| p2_lat_counter_t1 | 6 (±0%) | 9 (±39%) | 13 (±50%) | 47 (±1682%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t1 | 100 (±0%) | 200 (±0%) | 200 (±0%) | 5900 (±8%) | 40000 (±0%) | 16384 (±0%) | 23616 (±0%) | 5/5 |
| p2_lat_span_unsampled_t1 | 25 (±0%) | 38 (±0%) | 38 (±16%) | 538 (±191%) | 320000 (±0%) | 320000 (±0%) | 0 (0) | 0/5 |
| p2_lat_counter_t2 | 6 (±0%) | 9 (±0%) | 13 (±12%) | 434 (±99%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t2 | 100 (±0%) | 100 (±50%) | 200 (±25%) | 5200 (±190%) | 80000 (±0%) | 32768 (±0%) | 47232 (±0%) | 5/5 |
| p2_lat_span_unsampled_t2 | 25 (±0%) | 38 (±50%) | 38 (±99%) | 463 (±12607%) | 640000 (±0%) | 640000 (±0%) | 0 (0) | 0/5 |
| p2_lat_counter_t4 | 6 (±0%) | 9 (±72%) | 13 (±62%) | 525 (±4370%) | 5.12e+06 (±0%) | 5.12e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t4 | 100 (±0%) | 100 (±50%) | 200 (±25%) | 15000 (±95%) | 160000 (±0%) | 65536 (±0%) | 94464 (±0%) | 5/5 |
| p2_lat_span_unsampled_t4 | 25 (±0%) | 38 (±33%) | 38 (±49%) | 1500 (±515%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_counter_t8 | 6 (±0%) | 19 (±0%) | 19 (±8%) | 1659 (±273%) | 1.024e+07 (±0%) | 1.024e+07 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t8 | 100 (±0%) | 200 (±0%) | 200 (±25%) | 58200 (±102%) | 320000 (±0%) | 131072 (±0%) | 188928 (±0%) | 5/5 |
| p2_lat_span_unsampled_t8 | 25 (±0%) | 63 (±40%) | 63 (±49%) | 5263 (±190%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |

Rows from the last run (shard use, drops, counts):

```
span_counts name=span_explicit started=800448 unsampled=0 popped=16384 dropped_queue=784064 dropped_full=0
span_counts name=span_unsampled started=0 unsampled=840192 popped=0 dropped_queue=0 dropped_full=0
span_counts name=span_ambient started=120384 unsampled=0 popped=16384 dropped_queue=104000 dropped_full=0
span_counts name=span_async started=4800 unsampled=0 popped=4800 dropped_queue=0 dropped_full=0
async_context_mismatches_native=0
thread_shards name=p2_threads1_counter_same_native shards=3 distinct=1
pending_records name=p2_threads1_counter_same_native counts=2000000,2000000,2000000,2000000,0,0,0,0 min=0 max=2000000 shards_used=4
histogram_drops name=p2_threads1_histogram_same_native drops=0
span_counts name=p2_threads1_span_native started=800000 unsampled=0 popped=65536 dropped_queue=734464 dropped_full=0
shard_started name=p2_threads1_span_native counts=0,0,0,0,200000,200000,200000,200000 min=0 max=200000 shards_used=4
span_counts name=p2_threads1_span_singlepop_native started=800000 unsampled=0 popped=65536 dropped_queue=734464 dropped_full=0
span_counts name=p2_threads1_span_unsampled_native started=0 unsampled=1600000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads1_span_cross_end_native started=800000 unsampled=0 popped=65536 dropped_queue=734464 dropped_full=0
snapshots name=p2_threads1_counter_during_snapshot_native count=34
thread_shards name=p2_threads2_counter_same_native shards=2,3 distinct=2
pending_records name=p2_threads2_counter_same_native counts=2000000,2000000,2000000,2000000,2000000,2000000,2000000,2000000 min=2000000 max=2000000 shards_used=8
histogram_drops name=p2_threads2_histogram_same_native drops=0
span_counts name=p2_threads2_span_native started=1600000 unsampled=0 popped=131072 dropped_queue=1468928 dropped_full=0
shard_started name=p2_threads2_span_native counts=200000,200000,200000,200000,200000,200000,200000,200000 min=200000 max=200000 shards_used=8
span_counts name=p2_threads2_span_singlepop_native started=1600000 unsampled=0 popped=131072 dropped_queue=1468928 dropped_full=0
span_counts name=p2_threads2_span_unsampled_native started=0 unsampled=3200000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads2_span_cross_end_native started=1600000 unsampled=0 popped=131072 dropped_queue=1468928 dropped_full=0
snapshots name=p2_threads2_counter_during_snapshot_native count=32
thread_shards name=p2_threads4_counter_same_native shards=0,1,2,3 distinct=4
pending_records name=p2_threads4_counter_same_native counts=4000000,4000000,4000000,4000000,4000000,4000000,4000000,4000000 min=4000000 max=4000000 shards_used=8
histogram_drops name=p2_threads4_histogram_same_native drops=0
span_counts name=p2_threads4_span_native started=3200000 unsampled=0 popped=131072 dropped_queue=3068928 dropped_full=0
shard_started name=p2_threads4_span_native counts=400000,400000,400000,400000,400000,400000,400000,400000 min=400000 max=400000 shards_used=8
span_counts name=p2_threads4_span_singlepop_native started=3200000 unsampled=0 popped=131072 dropped_queue=3068928 dropped_full=0
span_counts name=p2_threads4_span_unsampled_native started=0 unsampled=6400000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads4_span_cross_end_native started=3200000 unsampled=0 popped=131072 dropped_queue=3068928 dropped_full=0
snapshots name=p2_threads4_counter_during_snapshot_native count=33
thread_shards name=p2_threads8_counter_same_native shards=4,5,6,7,0,1,2,3 distinct=8
pending_records name=p2_threads8_counter_same_native counts=8000000,8000000,8000000,8000000,8000000,8000000,8000000,8000000 min=8000000 max=8000000 shards_used=8
histogram_drops name=p2_threads8_histogram_same_native drops=0
span_counts name=p2_threads8_span_native started=6400000 unsampled=0 popped=131072 dropped_queue=6268928 dropped_full=0
shard_started name=p2_threads8_span_native counts=800000,800000,800000,800000,800000,800000,800000,800000 min=800000 max=800000 shards_used=8
span_counts name=p2_threads8_span_singlepop_native started=6400000 unsampled=0 popped=131072 dropped_queue=6268928 dropped_full=0
span_counts name=p2_threads8_span_unsampled_native started=0 unsampled=12800000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads8_span_cross_end_native started=6400000 unsampled=0 popped=131072 dropped_queue=6268928 dropped_full=0
snapshots name=p2_threads8_counter_during_snapshot_native count=50
span_counts name=p2_lat_span_t1 started=40000 unsampled=0 popped=16384 dropped_queue=23616 dropped_full=0
span_counts name=p2_lat_span_unsampled_t1 started=0 unsampled=320000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_t2 started=80000 unsampled=0 popped=32768 dropped_queue=47232 dropped_full=0
span_counts name=p2_lat_span_unsampled_t2 started=0 unsampled=640000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_t4 started=160000 unsampled=0 popped=65536 dropped_queue=94464 dropped_full=0
span_counts name=p2_lat_span_unsampled_t4 started=0 unsampled=1280000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_t8 started=320000 unsampled=0 popped=131072 dropped_queue=188928 dropped_full=0
span_counts name=p2_lat_span_unsampled_t8 started=0 unsampled=2560000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=frames started=366000 unsampled=0 popped=16384 dropped_queue=349616 dropped_full=0
```

