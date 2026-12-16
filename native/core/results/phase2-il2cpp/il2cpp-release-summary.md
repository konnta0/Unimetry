### IL2CPP Release

runs=5 runtime=IL2CPP unity=2021.3.12f1 rss_source=None

Each cell is the median over the runs, with half of (max - min) / median as the spread.

Verification (record counts and contents checked after each phase):

- run 1: 141 checks, 0 failed
- run 2: 141 checks, 0 failed
- run 3: 141 checks, 0 failed
- run 4: 141 checks, 0 failed
- run 5: 141 checks, 0 failed

| phase | ns/op | GC.Alloc count | GC.Alloc bytes | GC gen0 | GC pause ns | Rust allocs | Rust bytes |
| --- | --- | --- | --- | --- | --- | --- | --- |
| p2_counter_prereg_native | 6 (±8%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_updown_prereg_native | 6 (±8%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_gauge_prereg_native | 5 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_histogram_prereg_native | 7 (±7%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs0_dynamic_native | 129 (±2%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_dynamic_native | 653 (±2%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs20_dynamic_native | 2553 (±14%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_adapter_native | 654 (±3%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs1_rotating16_native | 247 (±3%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs1_fresh_string_native | 392 (±6%) | -1 (±0%) | -1 (±0%) | 109 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs0_csharp | 73 (±1%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_csharp | 314 (±7%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs20_csharp | 2495 (±3%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_native | 138 (±20%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_nested4_native | 112 (±33%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_baggage5_native | 101 (±21%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_baggage8_native | 143 (±35%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_native | 25 (±30%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_ambient_native | 886 (±8%) | -1 (±0%) | -1 (±0%) | 149 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_child_native | 13 (±27%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_id_native | 990 (±119%) | -1 (±0%) | -1 (±0%) | 150 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_string_native | 962 (±12%) | -1 (±0%) | -1 (±0%) | 149 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_nested4_native | 1027 (±11%) | -1 (±0%) | -1 (±0%) | 148 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_csharp_recorder_discard | 6732 (±6%) | -1 (±0%) | -1 (±0%) | 16 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_csharp_no_recorder | 5804 (±7%) | -1 (±0%) | -1 (±0%) | 14 (±4%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_pair_async_yield_native | 35024 (±119%) | -1 (±0%) | -1 (±0%) | 18 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_same_native | 5 (±10%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_different_native | 5 (±10%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_histogram_same_native | 7 (±7%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_native | 120 (±35%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_unsampled_native | 28 (±27%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_cross_end_native | 119 (±27%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_handoff_queue_only | 15 (±23%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_during_snapshot_native | 6 (±17%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_same_native | 2 (±25%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_different_native | 2 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_histogram_same_native | 3 (±17%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_native | 54 (±14%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_unsampled_native | 15 (±40%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_cross_end_native | 174 (±29%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_handoff_queue_only | 99 (±25%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_during_snapshot_native | 3 (±17%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_same_native | 1 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_different_native | 1 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_histogram_same_native | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_native | 33 (±39%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_unsampled_native | 8 (±188%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_cross_end_native | 203 (±9%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_handoff_queue_only | 88 (±46%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_during_snapshot_native | 1 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_same_native | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_different_native | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_histogram_same_native | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_native | 21 (±10%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_unsampled_native | 8 (±25%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_cross_end_native | 167 (±7%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_handoff_queue_only | 93 (±30%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_during_snapshot_native | 1 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii16_native | 83 (±164%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii16_native | 86 (±109%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_native | 64 (±130%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii128_native | 90 (±19%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii512_native | 123 (±36%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii512_native | 199 (±92%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_jp128_native | 561 (±35%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_jp128_native | 469 (±9%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_clock_native | 84 (±90%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_context_native | 72 (±272%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_forwarder_ascii128_native | 77 (±79%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_noop_writer_csharp | 1 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_emit_pop_ascii128_native | 143 (±36%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |

| frame series | work p50 us | work p99 us | work max us | work > 16.7 ms | interval max us | GC gen0 |
| --- | --- | --- | --- | --- | --- | --- |
| frames_native2_explicit | 9 (±0%) | 488 (±55%) | 7552 (±236%) | 0 (0..1) | 33895 (±28%) | 0 (0) |
| frames_native2_ambient | 208 (±3%) | 1178 (±24%) | 25078 (±174%) | 1 (±50%) | 31305 (±106%) | 1215 (±0%) |

Rows from the last run (shard use, drops, counts):

```
span_counts name=span_explicit started=800448 unsampled=0 popped=800448 dropped_queue=0 dropped_full=0
span_counts name=span_unsampled started=0 unsampled=840192 popped=0 dropped_queue=0 dropped_full=0
span_counts name=span_ambient started=120384 unsampled=0 popped=120384 dropped_queue=0 dropped_full=0
span_counts name=span_async started=4800 unsampled=0 popped=4800 dropped_queue=0 dropped_full=0
async_context_mismatches_native=0
thread_shards name=p2_threads1_counter_same_native shards=4 distinct=1
pending_records name=p2_threads1_counter_same_native counts=0,2000000,2000000,2000000,2000000,0,0,0 min=0 max=2000000 shards_used=4
histogram_drops name=p2_threads1_histogram_same_native drops=0
span_counts name=p2_threads1_span_native started=800000 unsampled=0 popped=800000 dropped_queue=0 dropped_full=0
shard_started name=p2_threads1_span_native counts=200000,0,0,0,0,200000,200000,200000 min=0 max=200000 shards_used=4
span_counts name=p2_threads1_span_unsampled_native started=0 unsampled=1600000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads1_span_cross_end_native started=800000 unsampled=0 popped=800000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads1_counter_during_snapshot_native count=45
thread_shards name=p2_threads2_counter_same_native shards=7,0 distinct=2
pending_records name=p2_threads2_counter_same_native counts=2000000,2000000,2000000,2000000,2000000,2000000,2000000,2000000 min=2000000 max=2000000 shards_used=8
histogram_drops name=p2_threads2_histogram_same_native drops=0
span_counts name=p2_threads2_span_native started=1600000 unsampled=0 popped=1395257 dropped_queue=204743 dropped_full=0
shard_started name=p2_threads2_span_native counts=200000,200000,200000,200000,200000,200000,200000,200000 min=200000 max=200000 shards_used=8
span_counts name=p2_threads2_span_unsampled_native started=0 unsampled=3200000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads2_span_cross_end_native started=1600000 unsampled=0 popped=1600000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads2_counter_during_snapshot_native count=32
thread_shards name=p2_threads4_counter_same_native shards=5,6,7,0 distinct=4
pending_records name=p2_threads4_counter_same_native counts=4000000,4000000,4000000,4000000,4000000,4000000,4000000,4000000 min=4000000 max=4000000 shards_used=8
histogram_drops name=p2_threads4_histogram_same_native drops=0
span_counts name=p2_threads4_span_native started=3200000 unsampled=0 popped=1192722 dropped_queue=2007278 dropped_full=0
shard_started name=p2_threads4_span_native counts=400000,400000,400000,400000,400000,400000,400000,400000 min=400000 max=400000 shards_used=8
span_counts name=p2_threads4_span_unsampled_native started=0 unsampled=6400000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads4_span_cross_end_native started=3200000 unsampled=0 popped=3200000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads4_counter_during_snapshot_native count=34
thread_shards name=p2_threads8_counter_same_native shards=1,2,3,4,5,6,7,0 distinct=8
pending_records name=p2_threads8_counter_same_native counts=8000000,8000000,8000000,8000000,8000000,8000000,8000000,8000000 min=8000000 max=8000000 shards_used=8
histogram_drops name=p2_threads8_histogram_same_native drops=0
span_counts name=p2_threads8_span_native started=6400000 unsampled=0 popped=1314637 dropped_queue=5085363 dropped_full=0
shard_started name=p2_threads8_span_native counts=800000,800000,800000,800000,800000,800000,800000,800000 min=800000 max=800000 shards_used=8
span_counts name=p2_threads8_span_unsampled_native started=0 unsampled=12800000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads8_span_cross_end_native started=6400000 unsampled=0 popped=6400000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads8_counter_during_snapshot_native count=63
span_counts name=frames started=366000 unsampled=0 popped=366000 dropped_queue=0 dropped_full=0
```

