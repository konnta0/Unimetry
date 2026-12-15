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
| p2_counter_prereg_native | 6 (±33%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_updown_prereg_native | 6 (±33%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_gauge_prereg_native | 5 (±30%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_histogram_prereg_native | 8 (±44%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs0_dynamic_native | 126 (±66%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_dynamic_native | 640 (±2%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs20_dynamic_native | 2578 (±1%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_adapter_native | 665 (±2%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs1_rotating16_native | 240 (±2%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs1_fresh_string_native | 395 (±9%) | -1 (±0%) | -1 (±0%) | 109 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs0_csharp | 72 (±6%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_csharp | 304 (±3%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs20_csharp | 2419 (±2%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_native | 98 (±44%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_nested4_native | 133 (±35%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_baggage5_native | 96 (±57%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_baggage8_native | 98 (±61%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_native | 23 (±13%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_ambient_native | 93 (±21%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_child_native | 12 (±17%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_id_native | 301 (±31%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_async_native | 1711 (±8%) | -1 (±0%) | -1 (±0%) | 286 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_string_native | 244 (±37%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_nested4_native | 173 (±48%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_csharp_recorder_discard | 6260 (±9%) | -1 (±0%) | -1 (±0%) | 16 (±3%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_csharp_no_recorder | 5180 (±4%) | -1 (±0%) | -1 (±0%) | 15 (±3%) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_pair_async_yield_native | 1.01341e+06 (±10%) | -1 (±0%) | -1 (±0%) | 20 (±5%) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_same_native | 5 (±10%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_different_native | 5 (±10%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_histogram_same_native | 6 (±8%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_native | 103 (±17%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_singlepop_native | 120 (±20%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_unsampled_native | 21 (±7%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_cross_end_native | 125 (±14%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_handoff_queue_only | 15 (±37%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_during_snapshot_native | 6 (±17%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_same_native | 2 (±25%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_different_native | 2 (±25%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_histogram_same_native | 3 (±17%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_native | 56 (±21%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_singlepop_native | 62 (±393%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_unsampled_native | 11 (±9%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_cross_end_native | 160 (±16%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_handoff_queue_only | 94 (±47%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_during_snapshot_native | 3 (±100%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_same_native | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_different_native | 1 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_histogram_same_native | 1 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_native | 30 (±42%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_singlepop_native | 32 (±20%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_unsampled_native | 6 (±8%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_cross_end_native | 161 (±21%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_handoff_queue_only | 78 (±40%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_during_snapshot_native | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_same_native | 0 (0..1) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_different_native | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_histogram_same_native | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_native | 20 (±25%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_singlepop_native | 22 (±66%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_unsampled_native | 4 (±62%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_cross_end_native | 174 (±10%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_handoff_queue_only | 81 (±15%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_during_snapshot_native | 1 (±50%) | -1 (±0%) | -1 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii16_native | 58 (±28%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii16_native | 100 (±142%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_native | 73 (±29%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii128_native | 99 (±25%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii512_native | 133 (±12%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii512_native | 216 (±6%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_jp128_native | 610 (±4%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_jp128_native | 485 (±5%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_clock_native | 82 (±40%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_context_native | 70 (±4%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_forwarder_ascii128_native | 79 (±6%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_noop_writer_csharp | 1 (±0%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_emit_pop_ascii128_native | 136 (±6%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |

| frame series | work p50 us | work p99 us | work p99.9 us | work max us | work > 16.7 ms | interval max us | GC gen0 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| frames_native2_explicit | 9 (±0%) | 20 (±15%) | 275 (±7581%) | 4263 (±853%) | 0 (0..2) | 68520 (±9%) | 0 (0) |
| frames_native2_ambient | 21 (±0%) | 52 (±21%) | 383 (±2807%) | 14591 (±99%) | 0 (0..3) | 53404 (±7%) | 0 (0) |

Latency per operation (p50 / p99 / p99.9 / max are medians over the runs; a batch row times a few operations at once and divides). A lossy run dropped records, and its numbers do not count towards a target.

| row | p50 ns | p99 ns | p99.9 ns | max ns | attempted | recorded | dropped | lossy runs |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| p2_lat_counter_t1 | 6 (±0%) | 9 (±0%) | 9 (±22%) | 109 (±123%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t1 | 100 (±50%) | 200 (±50%) | 300 (±33%) | 9900 (±45%) | 40000 (±0%) | 40000 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_unsampled_t1 | 25 (±0%) | 38 (±17%) | 38 (±16%) | 650 (±35%) | 320000 (±0%) | 320000 (±0%) | 0 (0) | 0/5 |
| p2_lat_counter_t2 | 6 (±0%) | 9 (±0%) | 9 (±22%) | 134 (±118%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t2 | 100 (±0%) | 300 (±33%) | 400 (±25%) | 10800 (±125%) | 80000 (±0%) | 80000 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_unsampled_t2 | 25 (±0%) | 38 (±0%) | 50 (±12%) | 1950 (±79%) | 640000 (±0%) | 640000 (±0%) | 0 (0) | 0/5 |
| p2_lat_counter_t4 | 6 (±0%) | 9 (±56%) | 13 (±35%) | 550 (±330%) | 5.12e+06 (±0%) | 5.12e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t4 | 100 (±0%) | 300 (±50%) | 500 (±100%) | 71200 (±914%) | 160000 (±0%) | 160000 (±2%) | 0 (0..5320) | 1/5 |
| p2_lat_span_unsampled_t4 | 25 (±0%) | 63 (±29%) | 75 (±25%) | 3338 (±2101%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_counter_t8 | 6 (±0%) | 19 (±0%) | 22 (±334%) | 6509 (±511%) | 1.024e+07 (±0%) | 1.024e+07 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t8 | 100 (±0%) | 400 (±62%) | 500 (±60%) | 60100 (±116%) | 320000 (±0%) | 276282 (±13%) | 43718 (±80%) | 5/5 |
| p2_lat_span_unsampled_t8 | 25 (±0%) | 75 (±41%) | 88 (±50%) | 21388 (±115%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |

Rows from the last run (shard use, drops, counts):

```
span_counts name=span_explicit started=800448 unsampled=0 popped=800448 dropped_queue=0 dropped_full=0
span_counts name=span_unsampled started=0 unsampled=840192 popped=0 dropped_queue=0 dropped_full=0
span_counts name=span_ambient started=160448 unsampled=0 popped=160448 dropped_queue=0 dropped_full=0
span_counts name=span_async started=4800 unsampled=0 popped=4800 dropped_queue=0 dropped_full=0
async_context_mismatches_native=0
thread_shards name=p2_threads1_counter_same_native shards=6 distinct=1
pending_records name=p2_threads1_counter_same_native counts=0,0,0,2000000,2000000,2000000,2000000,0 min=0 max=2000000 shards_used=4
histogram_drops name=p2_threads1_histogram_same_native drops=0
span_counts name=p2_threads1_span_native started=800000 unsampled=0 popped=800000 dropped_queue=0 dropped_full=0
shard_started name=p2_threads1_span_native counts=200000,200000,200000,0,0,0,0,200000 min=0 max=200000 shards_used=4
span_counts name=p2_threads1_span_singlepop_native started=800000 unsampled=0 popped=800000 dropped_queue=0 dropped_full=0
span_counts name=p2_threads1_span_unsampled_native started=0 unsampled=1600000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads1_span_cross_end_native started=800000 unsampled=0 popped=800000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads1_counter_during_snapshot_native count=33
thread_shards name=p2_threads2_counter_same_native shards=5,6 distinct=2
pending_records name=p2_threads2_counter_same_native counts=2000000,2000000,2000000,2000000,2000000,2000000,2000000,2000000 min=2000000 max=2000000 shards_used=8
histogram_drops name=p2_threads2_histogram_same_native drops=0
span_counts name=p2_threads2_span_native started=1600000 unsampled=0 popped=1587199 dropped_queue=12801 dropped_full=0
shard_started name=p2_threads2_span_native counts=200000,200000,200000,200000,200000,200000,200000,200000 min=200000 max=200000 shards_used=8
span_counts name=p2_threads2_span_singlepop_native started=1600000 unsampled=0 popped=1599868 dropped_queue=132 dropped_full=0
span_counts name=p2_threads2_span_unsampled_native started=0 unsampled=3200000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads2_span_cross_end_native started=1600000 unsampled=0 popped=1600000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads2_counter_during_snapshot_native count=33
thread_shards name=p2_threads4_counter_same_native shards=3,4,5,6 distinct=4
pending_records name=p2_threads4_counter_same_native counts=4000000,4000000,4000000,4000000,4000000,4000000,4000000,4000000 min=4000000 max=4000000 shards_used=8
histogram_drops name=p2_threads4_histogram_same_native drops=0
span_counts name=p2_threads4_span_native started=3200000 unsampled=0 popped=1963014 dropped_queue=1236986 dropped_full=0
shard_started name=p2_threads4_span_native counts=400000,400000,400000,400000,400000,400000,400000,400000 min=400000 max=400000 shards_used=8
span_counts name=p2_threads4_span_singlepop_native started=3200000 unsampled=0 popped=1104611 dropped_queue=2095389 dropped_full=0
span_counts name=p2_threads4_span_unsampled_native started=0 unsampled=6400000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads4_span_cross_end_native started=3200000 unsampled=0 popped=3194113 dropped_queue=5887 dropped_full=0
snapshots name=p2_threads4_counter_during_snapshot_native count=33
thread_shards name=p2_threads8_counter_same_native shards=7,0,1,2,3,4,5,6 distinct=8
pending_records name=p2_threads8_counter_same_native counts=8000000,8000000,8000000,8000000,8000000,8000000,8000000,8000000 min=8000000 max=8000000 shards_used=8
histogram_drops name=p2_threads8_histogram_same_native drops=0
span_counts name=p2_threads8_span_native started=6400000 unsampled=0 popped=1414807 dropped_queue=4985193 dropped_full=0
shard_started name=p2_threads8_span_native counts=800000,800000,800000,800000,800000,800000,800000,800000 min=800000 max=800000 shards_used=8
span_counts name=p2_threads8_span_singlepop_native started=6400000 unsampled=0 popped=1228254 dropped_queue=5171746 dropped_full=0
span_counts name=p2_threads8_span_unsampled_native started=0 unsampled=12800000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads8_span_cross_end_native started=6400000 unsampled=0 popped=6387498 dropped_queue=12502 dropped_full=0
snapshots name=p2_threads8_counter_during_snapshot_native count=45
span_counts name=p2_lat_span_t1 started=40000 unsampled=0 popped=40000 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_unsampled_t1 started=0 unsampled=320000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_t2 started=80000 unsampled=0 popped=80000 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_unsampled_t2 started=0 unsampled=640000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_t4 started=160000 unsampled=0 popped=160000 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_unsampled_t4 started=0 unsampled=1280000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_t8 started=320000 unsampled=0 popped=297183 dropped_queue=22817 dropped_full=0
span_counts name=p2_lat_span_unsampled_t8 started=0 unsampled=2560000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=frames started=366000 unsampled=0 popped=366000 dropped_queue=0 dropped_full=0
```

