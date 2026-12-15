### IL2CPP Development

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
| p2_counter_prereg_native | 6 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_updown_prereg_native | 6 (±8%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_gauge_prereg_native | 5 (±10%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_histogram_prereg_native | 7 (±7%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs0_dynamic_native | 127 (±7%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_dynamic_native | 638 (±4%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs20_dynamic_native | 2601 (±2%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_adapter_native | 680 (±2%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs1_rotating16_native | 244 (±2%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs1_fresh_string_native | 389 (±4%) | 150000 (±0%) | 6.575e+06 (±0%) | 109 (±0%) | 3.77488e+06 (±8%) | 0 (0) | 0 (0) |
| p2_counter_attrs0_csharp | 71 (±6%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_csharp | 295 (±2%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs20_csharp | 2288 (±2%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_native | 97 (±1%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_nested4_native | 96 (±26%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_baggage5_native | 98 (±40%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_baggage8_native | 124 (±22%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_native | 21 (±12%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_ambient_native | 94 (±5%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_child_native | 12 (±25%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_id_native | 230 (±31%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_async_native | 1803 (±5%) | 262144 (±0%) | 2.016e+07 (±0%) | 286 (±0%) | 1.47774e+07 (±8%) | 0 (0) | 0 (0) |
| p2_span_ambient_string_native | 294 (±28%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_nested4_native | 186 (±40%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_csharp_recorder_discard | 6363 (±9%) | 22500 (±0%) | 1.062e+06 (±0%) | 16 (±3%) | 628957 (±26%) | 0 (0) | 0 (0) |
| p2_span_csharp_no_recorder | 5497 (±8%) | 21000 (±0%) | 922000 (±0%) | 14 (±0%) | 586459 (±12%) | 0 (0) | 0 (0) |
| p2_span_pair_async_yield_native | 1.01344e+06 (±0%) | -1 (±0%) | 1.77855e+06 (±0%) | 21 (±2%) | 98750 (±76%) | 0 (0) | 0 (0) |
| p2_threads1_counter_same_native | 5 (±0%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_different_native | 5 (±0%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_histogram_same_native | 7 (±7%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_native | 123 (±54%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_singlepop_native | 97 (±21%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_unsampled_native | 21 (±7%) | -1 (±0%) | 1056 (±0%) | 0 (0..1) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_cross_end_native | 122 (±9%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_handoff_queue_only | 14 (±4%) | -1 (±0%) | 1056 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_during_snapshot_native | 6 (±8%) | -1 (±0%) | 1832 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_same_native | 2 (±25%) | -1 (±0%) | 1968 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_different_native | 2 (±25%) | -1 (±0%) | 1968 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_histogram_same_native | 3 (±0%) | -1 (±0%) | 1968 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_native | 60 (±16%) | -1 (±0%) | 1968 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_singlepop_native | 50 (±7%) | -1 (±0%) | 1968 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_unsampled_native | 10 (±10%) | -1 (±0%) | 1968 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_cross_end_native | 136 (±28%) | -1 (±0%) | 1968 (±64%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_handoff_queue_only | 77 (±12%) | -1 (±0%) | 1968 (±179%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_during_snapshot_native | 3 (±0%) | -1 (±0%) | 2744 (±0%) | 0 (0..1) | 0 (0..150667) | 0 (0) | 0 (0) |
| p2_threads4_counter_same_native | 1 (±0%) | -1 (±0%) | 3808 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_different_native | 1 (±0%) | -1 (±0%) | 3808 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_histogram_same_native | 1 (±50%) | -1 (±0%) | 3808 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_native | 31 (±15%) | -1 (±0%) | 3808 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_singlepop_native | 29 (±24%) | -1 (±0%) | 3808 (±0%) | 0 (0..1) | 0 (0..163375) | 0 (0) | 0 (0) |
| p2_threads4_span_unsampled_native | 6 (±33%) | -1 (±0%) | 3808 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_cross_end_native | 168 (±16%) | -1 (±0%) | 6296 (±239%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_handoff_queue_only | 80 (±26%) | -1 (±0%) | 8344 (±1536%) | 1 (±50%) | 0 (0..139250) | 0 (0) | 0 (0) |
| p2_threads4_counter_during_snapshot_native | 1 (±350%) | -1 (±0%) | 4584 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_same_native | 1 (±50%) | -1 (±0%) | 7456 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_different_native | 1 (±50%) | -1 (±0%) | 7456 (±0%) | 0 (0..1) | 0 (0..134750) | 0 (0) | 0 (0) |
| p2_threads8_histogram_same_native | 1 (±0%) | -1 (±0%) | 7456 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_native | 23 (±15%) | -1 (±0%) | 7456 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_singlepop_native | 20 (±25%) | -1 (±0%) | 7456 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_unsampled_native | 6 (±25%) | -1 (±0%) | 7456 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_cross_end_native | 189 (±12%) | -1 (±0%) | 40680 (±1124%) | 0 (0..2) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_handoff_queue_only | 74 (±40%) | -1 (±0%) | 139000 (±166%) | 0 (0..1) | 0 (0..135209) | 0 (0) | 0 (0) |
| p2_threads8_counter_during_snapshot_native | 1 (±0%) | -1 (±0%) | 8232 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii16_native | 74 (±24%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii16_native | 96 (±17%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_native | 67 (±14%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii128_native | 87 (±11%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii512_native | 127 (±111%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii512_native | 201 (±72%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_jp128_native | 575 (±45%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_jp128_native | 484 (±4%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_clock_native | 82 (±21%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_context_native | 72 (±23%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_forwarder_ascii128_native | 75 (±9%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_noop_writer_csharp | 1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_emit_pop_ascii128_native | 139 (±10%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |

| frame series | work p50 us | work p99 us | work p99.9 us | work max us | work > 16.7 ms | interval max us | GC gen0 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| frames_native2_explicit | 9 (±0%) | 21 (±10%) | 5039 (±72%) | 9872 (±232%) | 0 (0..1) | 75930 (±28%) | 0 (0) |
| frames_native2_ambient | 22 (±2%) | 50 (±19%) | 1283 (±344%) | 1881 (±557%) | 0 (0..1) | 54126 (±21%) | 0 (0) |

Latency per operation (p50 / p99 / p99.9 / max are medians over the runs; a batch row times a few operations at once and divides). A lossy run dropped records, and its numbers do not count towards a target.

| row | p50 ns | p99 ns | p99.9 ns | max ns | attempted | recorded | dropped | lossy runs |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| p2_lat_counter_t1 | 6 (±0%) | 9 (±0%) | 13 (±58%) | 453 (±273%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t1 | 100 (±0%) | 200 (±25%) | 400 (±200%) | 8700 (±3336%) | 40000 (±0%) | 40000 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_unsampled_t1 | 25 (±0%) | 38 (±17%) | 63 (±40%) | 4638 (±228%) | 320000 (±0%) | 320000 (±0%) | 0 (0) | 0/5 |
| p2_lat_counter_t2 | 6 (±0%) | 9 (±56%) | 13 (±2296%) | 947 (±1688%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t2 | 100 (±0%) | 200 (±50%) | 300 (±33%) | 12100 (±1270%) | 80000 (±0%) | 80000 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_unsampled_t2 | 25 (±0%) | 38 (±66%) | 50 (±1237%) | 2138 (±2596%) | 640000 (±0%) | 640000 (±0%) | 0 (0) | 0/5 |
| p2_lat_counter_t4 | 6 (±0%) | 9 (±56%) | 13 (±62%) | 3025 (±1337%) | 5.12e+06 (±0%) | 5.12e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t4 | 100 (±0%) | 300 (±17%) | 500 (±490%) | 97800 (±972%) | 160000 (±0%) | 160000 (±2%) | 0 (0..5129) | 2/5 |
| p2_lat_span_unsampled_t4 | 25 (±0%) | 38 (±50%) | 50 (±62%) | 4150 (±1654%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| p2_lat_counter_t8 | 6 (±0%) | 19 (±0%) | 22 (±852%) | 4331 (±1690%) | 1.024e+07 (±0%) | 1.024e+07 (±0%) | 0 (0) | 0/5 |
| p2_lat_span_t8 | 100 (±0%) | 500 (±20%) | 600 (±25%) | 172200 (±260%) | 320000 (±0%) | 289912 (±5%) | 30088 (±43%) | 5/5 |
| p2_lat_span_unsampled_t8 | 25 (±0%) | 113 (±39%) | 150 (±38%) | 56650 (±106%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |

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
snapshots name=p2_threads1_counter_during_snapshot_native count=35
thread_shards name=p2_threads2_counter_same_native shards=5,6 distinct=2
pending_records name=p2_threads2_counter_same_native counts=2000000,2000000,2000000,2000000,2000000,2000000,2000000,2000000 min=2000000 max=2000000 shards_used=8
histogram_drops name=p2_threads2_histogram_same_native drops=0
span_counts name=p2_threads2_span_native started=1600000 unsampled=0 popped=1564126 dropped_queue=35874 dropped_full=0
shard_started name=p2_threads2_span_native counts=200000,200000,200000,200000,200000,200000,200000,200000 min=200000 max=200000 shards_used=8
span_counts name=p2_threads2_span_singlepop_native started=1600000 unsampled=0 popped=1551019 dropped_queue=48981 dropped_full=0
span_counts name=p2_threads2_span_unsampled_native started=0 unsampled=3200000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads2_span_cross_end_native started=1600000 unsampled=0 popped=1600000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads2_counter_during_snapshot_native count=32
thread_shards name=p2_threads4_counter_same_native shards=3,4,5,6 distinct=4
pending_records name=p2_threads4_counter_same_native counts=4000000,4000000,4000000,4000000,4000000,4000000,4000000,4000000 min=4000000 max=4000000 shards_used=8
histogram_drops name=p2_threads4_histogram_same_native drops=0
span_counts name=p2_threads4_span_native started=3200000 unsampled=0 popped=1877992 dropped_queue=1322008 dropped_full=0
shard_started name=p2_threads4_span_native counts=400000,400000,400000,400000,400000,400000,400000,400000 min=400000 max=400000 shards_used=8
span_counts name=p2_threads4_span_singlepop_native started=3200000 unsampled=0 popped=1188197 dropped_queue=2011803 dropped_full=0
span_counts name=p2_threads4_span_unsampled_native started=0 unsampled=6400000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads4_span_cross_end_native started=3200000 unsampled=0 popped=3200000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads4_counter_during_snapshot_native count=35
thread_shards name=p2_threads8_counter_same_native shards=7,0,1,2,3,4,5,6 distinct=8
pending_records name=p2_threads8_counter_same_native counts=8000000,8000000,8000000,8000000,8000000,8000000,8000000,8000000 min=8000000 max=8000000 shards_used=8
histogram_drops name=p2_threads8_histogram_same_native drops=0
span_counts name=p2_threads8_span_native started=6400000 unsampled=0 popped=2120883 dropped_queue=4279117 dropped_full=0
shard_started name=p2_threads8_span_native counts=800000,800000,800000,800000,800000,800000,800000,800000 min=800000 max=800000 shards_used=8
span_counts name=p2_threads8_span_singlepop_native started=6400000 unsampled=0 popped=1178871 dropped_queue=5221129 dropped_full=0
span_counts name=p2_threads8_span_unsampled_native started=0 unsampled=12800000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads8_span_cross_end_native started=6400000 unsampled=0 popped=6395999 dropped_queue=4001 dropped_full=0
snapshots name=p2_threads8_counter_during_snapshot_native count=46
span_counts name=p2_lat_span_t1 started=40000 unsampled=0 popped=40000 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_unsampled_t1 started=0 unsampled=320000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_t2 started=80000 unsampled=0 popped=80000 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_unsampled_t2 started=0 unsampled=640000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_t4 started=160000 unsampled=0 popped=160000 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_unsampled_t4 started=0 unsampled=1280000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_lat_span_t8 started=320000 unsampled=0 popped=295498 dropped_queue=24502 dropped_full=0
span_counts name=p2_lat_span_unsampled_t8 started=0 unsampled=2560000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=frames started=366000 unsampled=0 popped=366000 dropped_queue=0 dropped_full=0
```

