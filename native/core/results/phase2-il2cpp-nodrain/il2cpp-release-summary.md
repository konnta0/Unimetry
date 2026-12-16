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
| p2_counter_prereg_native | 6 (±17%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_updown_prereg_native | 6 (±8%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_gauge_prereg_native | 5 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_histogram_prereg_native | 7 (±7%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs0_dynamic_native | 129 (±3%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_dynamic_native | 617 (±3%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs20_dynamic_native | 2547 (±8%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_adapter_native | 676 (±21%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs1_rotating16_native | 253 (±7%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs1_fresh_string_native | 409 (±4%) | -1 (±0%) | -1 (±0%) | 109 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs0_csharp | 77 (±8%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_csharp | 317 (±4%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs20_csharp | 2412 (±3%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_native | 73 (±10%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_nested4_native | 70 (±10%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_baggage5_native | 70 (±6%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_baggage8_native | 71 (±4%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_native | 21 (±10%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_ambient_native | 741 (±8%) | -1 (±0%) | -1 (±0%) | 150 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_child_native | 12 (±8%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_id_native | 801 (±11%) | -1 (±0%) | -1 (±0%) | 150 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_string_native | 874 (±6%) | -1 (±0%) | -1 (±0%) | 150 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_nested4_native | 795 (±6%) | -1 (±0%) | -1 (±0%) | 150 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_csharp_recorder_discard | 6127 (±5%) | -1 (±0%) | -1 (±0%) | 17 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_csharp_no_recorder | 5260 (±3%) | -1 (±0%) | -1 (±0%) | 15 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_pair_async_yield_native | 30184 (±179%) | -1 (±0%) | -1 (±0%) | 19 (±3%) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_same_native | 6 (±150%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_different_native | 6 (±8%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_histogram_same_native | 7 (±29%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_native | 81 (±12%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_unsampled_native | 21 (±19%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_cross_end_native | 80 (±8%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_handoff_queue_only | 15 (±13%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_during_snapshot_native | 6 (±8%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_same_native | 2 (±25%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_different_native | 2 (±25%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_histogram_same_native | 3 (±67%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_native | 36 (±21%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_unsampled_native | 10 (±245%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_cross_end_native | 112 (±18%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_handoff_queue_only | 70 (±31%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_during_snapshot_native | 3 (±17%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_same_native | 1 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_different_native | 1 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_histogram_same_native | 1 (±150%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_native | 21 (±26%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_unsampled_native | 5 (±40%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_cross_end_native | 155 (±12%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_handoff_queue_only | 83 (±26%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_during_snapshot_native | 1 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_same_native | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_different_native | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_histogram_same_native | 1 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_native | 14 (±25%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_unsampled_native | 4 (±38%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_cross_end_native | 131 (±5%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_handoff_queue_only | 81 (±25%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_during_snapshot_native | 1 (±250%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii16_native | 71 (±42%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii16_native | 87 (±46%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_native | 62 (±40%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii128_native | 97 (±39%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii512_native | 130 (±7%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii512_native | 206 (±5%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_jp128_native | 578 (±11%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_jp128_native | 467 (±6%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_clock_native | 84 (±10%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_context_native | 74 (±16%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_forwarder_ascii128_native | 82 (±14%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_noop_writer_csharp | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_emit_pop_ascii128_native | 142 (±4%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |

| frame series | work p50 us | work p99 us | work max us | work > 16.7 ms | interval max us | GC gen0 |
| --- | --- | --- | --- | --- | --- | --- |
| frames_native2_explicit | 9 (±0%) | 60 (±39%) | 1260 (±48%) | 0 (0) | 24926 (±31%) | 0 (0) |
| frames_native2_ambient | 195 (±3%) | 995 (±35%) | 6388 (±144%) | 0 (0..1) | 26534 (±28%) | 1213 (±1%) |

Rows from the last run (shard use, drops, counts):

```
span_counts name=span_explicit started=800448 unsampled=0 popped=16384 dropped_queue=784064 dropped_full=0
span_counts name=span_unsampled started=0 unsampled=840192 popped=0 dropped_queue=0 dropped_full=0
span_counts name=span_ambient started=120384 unsampled=0 popped=16384 dropped_queue=104000 dropped_full=0
span_counts name=span_async started=4800 unsampled=0 popped=4800 dropped_queue=0 dropped_full=0
async_context_mismatches_native=0
thread_shards name=p2_threads1_counter_same_native shards=4 distinct=1
pending_records name=p2_threads1_counter_same_native counts=0,2000000,2000000,2000000,2000000,0,0,0 min=0 max=2000000 shards_used=4
histogram_drops name=p2_threads1_histogram_same_native drops=0
span_counts name=p2_threads1_span_native started=800000 unsampled=0 popped=65536 dropped_queue=734464 dropped_full=0
shard_started name=p2_threads1_span_native counts=200000,0,0,0,0,200000,200000,200000 min=0 max=200000 shards_used=4
span_counts name=p2_threads1_span_unsampled_native started=0 unsampled=1600000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads1_span_cross_end_native started=800000 unsampled=0 popped=65536 dropped_queue=734464 dropped_full=0
snapshots name=p2_threads1_counter_during_snapshot_native count=36
thread_shards name=p2_threads2_counter_same_native shards=7,0 distinct=2
pending_records name=p2_threads2_counter_same_native counts=2000000,2000000,2000000,2000000,2000000,2000000,2000000,2000000 min=2000000 max=2000000 shards_used=8
histogram_drops name=p2_threads2_histogram_same_native drops=0
span_counts name=p2_threads2_span_native started=1600000 unsampled=0 popped=131072 dropped_queue=1468928 dropped_full=0
shard_started name=p2_threads2_span_native counts=200000,200000,200000,200000,200000,200000,200000,200000 min=200000 max=200000 shards_used=8
span_counts name=p2_threads2_span_unsampled_native started=0 unsampled=3200000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads2_span_cross_end_native started=1600000 unsampled=0 popped=131072 dropped_queue=1468928 dropped_full=0
snapshots name=p2_threads2_counter_during_snapshot_native count=34
thread_shards name=p2_threads4_counter_same_native shards=5,6,7,0 distinct=4
pending_records name=p2_threads4_counter_same_native counts=4000000,4000000,4000000,4000000,4000000,4000000,4000000,4000000 min=4000000 max=4000000 shards_used=8
histogram_drops name=p2_threads4_histogram_same_native drops=0
span_counts name=p2_threads4_span_native started=3200000 unsampled=0 popped=131072 dropped_queue=3068928 dropped_full=0
shard_started name=p2_threads4_span_native counts=400000,400000,400000,400000,400000,400000,400000,400000 min=400000 max=400000 shards_used=8
span_counts name=p2_threads4_span_unsampled_native started=0 unsampled=6400000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads4_span_cross_end_native started=3200000 unsampled=0 popped=131072 dropped_queue=3068928 dropped_full=0
snapshots name=p2_threads4_counter_during_snapshot_native count=32
thread_shards name=p2_threads8_counter_same_native shards=1,2,3,4,5,6,7,0 distinct=8
pending_records name=p2_threads8_counter_same_native counts=8000000,8000000,8000000,8000000,8000000,8000000,8000000,8000000 min=8000000 max=8000000 shards_used=8
histogram_drops name=p2_threads8_histogram_same_native drops=0
span_counts name=p2_threads8_span_native started=6400000 unsampled=0 popped=131072 dropped_queue=6268928 dropped_full=0
shard_started name=p2_threads8_span_native counts=800000,800000,800000,800000,800000,800000,800000,800000 min=800000 max=800000 shards_used=8
span_counts name=p2_threads8_span_unsampled_native started=0 unsampled=12800000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads8_span_cross_end_native started=6400000 unsampled=0 popped=131072 dropped_queue=6268928 dropped_full=0
snapshots name=p2_threads8_counter_during_snapshot_native count=59
span_counts name=frames started=366000 unsampled=0 popped=16384 dropped_queue=349616 dropped_full=0
```

