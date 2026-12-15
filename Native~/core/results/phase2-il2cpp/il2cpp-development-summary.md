### IL2CPP Development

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
| p2_counter_prereg_native | 6 (±17%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_updown_prereg_native | 6 (±92%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_gauge_prereg_native | 5 (±20%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_histogram_prereg_native | 7 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs0_dynamic_native | 133 (±2%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_dynamic_native | 627 (±3%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs20_dynamic_native | 2652 (±15%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_adapter_native | 658 (±5%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs1_rotating16_native | 234 (±1%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs1_fresh_string_native | 401 (±4%) | 150000 (±0%) | 6.575e+06 (±0%) | 109 (±0%) | 4.11788e+06 (±16%) | 0 (0) | 0 (0) |
| p2_counter_attrs0_csharp | 75 (±4%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_csharp | 313 (±6%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs20_csharp | 2479 (±2%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_native | 180 (±29%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_nested4_native | 140 (±26%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_baggage5_native | 183 (±28%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_baggage8_native | 120 (±20%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_native | 24 (±8%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_ambient_native | 897 (±6%) | 140000 (±0%) | 1.024e+07 (±0%) | 148 (±0%) | 8.45729e+06 (±11%) | 0 (0) | 0 (0) |
| p2_span_unsampled_child_native | 19 (±55%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_id_native | 968 (±6%) | 140000 (±0%) | 1.024e+07 (±0%) | 148 (±0%) | 7.38165e+06 (±21%) | 0 (0) | 0 (0) |
| p2_span_ambient_string_native | 983 (±6%) | 140000 (±0%) | 1.024e+07 (±0%) | 148 (±0%) | 7.306e+06 (±15%) | 0 (0) | 0 (0) |
| p2_span_ambient_nested4_native | 934 (±8%) | 140000 (±0%) | 1.024e+07 (±0%) | 148 (±1%) | 7.23642e+06 (±16%) | 0 (0) | 0 (0) |
| p2_span_csharp_recorder_discard | 6471 (±5%) | 22500 (±0%) | 1.062e+06 (±0%) | 17 (±3%) | 680287 (±26%) | 0 (0) | 0 (0) |
| p2_span_csharp_no_recorder | 5549 (±4%) | 21000 (±0%) | 922000 (±0%) | 14 (±4%) | 581666 (±20%) | 0 (0) | 0 (0) |
| p2_span_pair_async_yield_native | 34487 (±13%) | -1 (±0%) | 1.43362e+06 (±0%) | 18 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_same_native | 5 (±0%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_different_native | 5 (±10%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_histogram_same_native | 7 (±29%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_native | 120 (±14%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_unsampled_native | 20 (±10%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_cross_end_native | 116 (±19%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_handoff_queue_only | 14 (±4%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_during_snapshot_native | 6 (±8%) | -1 (±0%) | 1832 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_same_native | 3 (±17%) | -1 (±0%) | 1968 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_different_native | 2 (±75%) | -1 (±0%) | 1968 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_histogram_same_native | 4 (±12%) | -1 (±0%) | 1968 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_native | 59 (±9%) | -1 (±0%) | 1968 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_unsampled_native | 15 (±23%) | -1 (±0%) | 1968 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_cross_end_native | 184 (±26%) | -1 (±0%) | 1968 (±38%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_handoff_queue_only | 104 (±42%) | -1 (±0%) | 1968 (±844%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_during_snapshot_native | 3 (±33%) | -1 (±0%) | 2744 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_same_native | 1 (±0%) | -1 (±0%) | 3792 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_different_native | 1 (±0%) | -1 (±0%) | 3808 (±0%) | 0 (0..1) | 0 (0..183750) | 0 (0) | 0 (0) |
| p2_threads4_histogram_same_native | 1 (±50%) | -1 (±0%) | 3808 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_native | 35 (±11%) | -1 (±0%) | 3808 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_unsampled_native | 10 (±50%) | -1 (±0%) | 3792 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_cross_end_native | 195 (±16%) | -1 (±0%) | 3808 (±335%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_handoff_queue_only | 114 (±17%) | -1 (±0%) | 8360 (±1570%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_during_snapshot_native | 1 (±150%) | -1 (±0%) | 4584 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_same_native | 1 (±150%) | -1 (±0%) | 7456 (±0%) | 0 (0..1) | 0 (0..197625) | 0 (0) | 0 (0) |
| p2_threads8_counter_different_native | 1 (±100%) | -1 (±0%) | 7456 (±0%) | 0 (0..1) | 0 (0..386000) | 0 (0) | 0 (0) |
| p2_threads8_histogram_same_native | 1 (±50%) | -1 (±0%) | 7456 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_native | 21 (±17%) | -1 (±0%) | 7456 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_unsampled_native | 7 (±57%) | -1 (±0%) | 7456 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_cross_end_native | 190 (±19%) | -1 (±0%) | 7456 (±113%) | 0 (0..1) | 0 (0..186500) | 0 (0) | 0 (0) |
| p2_threads8_span_handoff_queue_only | 81 (±17%) | -1 (±0%) | 12024 (±1092%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_during_snapshot_native | 1 (±50%) | -1 (±0%) | 8232 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii16_native | 61 (±22%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii16_native | 102 (±19%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_native | 67 (±16%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii128_native | 101 (±10%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii512_native | 131 (±3%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii512_native | 208 (±12%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_jp128_native | 558 (±11%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_jp128_native | 473 (±9%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_clock_native | 78 (±6%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_context_native | 67 (±11%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_forwarder_ascii128_native | 77 (±7%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_noop_writer_csharp | 1 (±50%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_emit_pop_ascii128_native | 134 (±13%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |

| frame series | work p50 us | work p99 us | work max us | work > 16.7 ms | interval max us | GC gen0 |
| --- | --- | --- | --- | --- | --- | --- |
| frames_native2_explicit | 9 (±0%) | 294 (±47%) | 14301 (±117%) | 0 (0..1) | 28001 (±44%) | 0 (0) |
| frames_native2_ambient | 212 (±3%) | 1181 (±17%) | 8904 (±72%) | 0 (0..1) | 26765 (±36%) | 1210 (±1%) |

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
snapshots name=p2_threads1_counter_during_snapshot_native count=32
thread_shards name=p2_threads2_counter_same_native shards=7,0 distinct=2
pending_records name=p2_threads2_counter_same_native counts=2000000,2000000,2000000,2000000,2000000,2000000,2000000,2000000 min=2000000 max=2000000 shards_used=8
histogram_drops name=p2_threads2_histogram_same_native drops=0
span_counts name=p2_threads2_span_native started=1600000 unsampled=0 popped=1488712 dropped_queue=111288 dropped_full=0
shard_started name=p2_threads2_span_native counts=200000,200000,200000,200000,200000,200000,200000,200000 min=200000 max=200000 shards_used=8
span_counts name=p2_threads2_span_unsampled_native started=0 unsampled=3200000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads2_span_cross_end_native started=1600000 unsampled=0 popped=1600000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads2_counter_during_snapshot_native count=32
thread_shards name=p2_threads4_counter_same_native shards=5,6,7,0 distinct=4
pending_records name=p2_threads4_counter_same_native counts=4000000,4000000,4000000,4000000,4000000,4000000,4000000,4000000 min=4000000 max=4000000 shards_used=8
histogram_drops name=p2_threads4_histogram_same_native drops=0
span_counts name=p2_threads4_span_native started=3200000 unsampled=0 popped=1050842 dropped_queue=2149158 dropped_full=0
shard_started name=p2_threads4_span_native counts=400000,400000,400000,400000,400000,400000,400000,400000 min=400000 max=400000 shards_used=8
span_counts name=p2_threads4_span_unsampled_native started=0 unsampled=6400000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads4_span_cross_end_native started=3200000 unsampled=0 popped=3200000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads4_counter_during_snapshot_native count=34
thread_shards name=p2_threads8_counter_same_native shards=1,2,3,4,5,6,7,0 distinct=8
pending_records name=p2_threads8_counter_same_native counts=8000000,8000000,8000000,8000000,8000000,8000000,8000000,8000000 min=8000000 max=8000000 shards_used=8
histogram_drops name=p2_threads8_histogram_same_native drops=0
span_counts name=p2_threads8_span_native started=6400000 unsampled=0 popped=1186088 dropped_queue=5213912 dropped_full=0
shard_started name=p2_threads8_span_native counts=800000,800000,800000,800000,800000,800000,800000,800000 min=800000 max=800000 shards_used=8
span_counts name=p2_threads8_span_unsampled_native started=0 unsampled=12800000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads8_span_cross_end_native started=6400000 unsampled=0 popped=6400000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads8_counter_during_snapshot_native count=45
span_counts name=frames started=366000 unsampled=0 popped=366000 dropped_queue=0 dropped_full=0
```

