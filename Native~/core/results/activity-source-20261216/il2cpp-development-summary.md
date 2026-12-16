### IL2CPP Development

runs=5 runtime=IL2CPP unity=2021.3.12f1 rss_source=None

Each cell is the median over the runs, with half of (max - min) / median as the spread.

Verification (record counts and contents checked after each phase):

- run 1: 107 checks, 0 failed
- run 2: 107 checks, 0 failed
- run 3: 107 checks, 0 failed
- run 4: 107 checks, 0 failed
- run 5: 107 checks, 0 failed

| phase | ns/op | GC.Alloc count | GC.Alloc bytes | GC gen0 | GC pause ns | Rust allocs | Rust bytes |
| --- | --- | --- | --- | --- | --- | --- | --- |
| activity_no_listener | 9 (±6%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| activity_sampled_out | 224 (±9%) | 262144 (±0%) | 3.36e+07 (±0%) | 473 (±0%) | 1.36886e+07 (±14%) | 0 (0) | 0 (0) |
| activity_propagation_only | 1413 (±3%) | 262144 (±0%) | 1.776e+08 (±0%) | 2451 (±1%) | 7.49161e+07 (±4%) | 0 (0) | 0 (0) |
| activity_all_data | 1402 (±3%) | 262144 (±0%) | 1.776e+08 (±0%) | 2452 (±0%) | 7.47599e+07 (±6%) | 0 (0) | 0 (0) |
| activity_all_data_nested4 | 5465 (±1%) | 262144 (±0%) | 7.344e+08 (±0%) | 9973 (±0%) | 1.28242e+08 (±5%) | 0 (0) | 0 (0) |
| native_span_explicit | 88 (±12%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| native_span_ambient | 169 (±5%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| native_span_unsampled | 19 (±3%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| unimetry_csharp_recorder_discard_with_diagsource | 5995 (±4%) | 262144 (±0%) | 4.344e+07 (±0%) | 616 (±0%) | 1.8467e+07 (±4%) | 0 (0) | 0 (0) |
| unimetry_csharp_no_recorder_with_diagsource | 5245 (±3%) | 262144 (±0%) | 3.784e+07 (±0%) | 539 (±0%) | 1.60125e+07 (±5%) | 0 (0) | 0 (0) |

| frame series | work p50 us | work p99 us | work p99.9 us | work max us | work > 16.7 ms | interval max us | GC gen0 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| frames_activity_all_data | 487 (±3%) | 1264 (±2%) | 1447 (±2%) | 1486 (±4%) | 0 (0) | 16751 (±1%) | 921 (±1%) |
| frames_activity_sampled_out | 82 (±5%) | 657 (±4%) | 802 (±14%) | 950 (±6%) | 0 (0) | 16695 (±0%) | 178 (±0%) |
| frames_native_explicit | 22 (±9%) | 60 (±4%) | 79 (±25%) | 92 (±31%) | 0 (0) | 16682 (±0%) | 0 (0) |

Latency per operation (p50 / p99 / p99.9 / max are medians over the runs; a batch row times a few operations at once and divides). A lossy run dropped records, and its numbers do not count towards a target.

| row | p50 ns | p99 ns | p99.9 ns | max ns | attempted | recorded | dropped | lossy runs |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| act_lat_no_listener_t1 | 6 (±25%) | 9 (±22%) | 13 (±0%) | 478 (±38%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_sampled_out_t1 | 166 (±1%) | 1481 (±7%) | 2022 (±9%) | 4381 (±52%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_all_data_t1 | 900 (±0%) | 40300 (±4%) | 49300 (±7%) | 81300 (±62%) | 40000 (±0%) | 40000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_explicit_t1 | 100 (±0%) | 200 (±0%) | 1100 (±177%) | 12700 (±14%) | 40000 (±0%) | 40000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_ambient_t1 | 200 (±0%) | 300 (±0%) | 1300 (±127%) | 6100 (±84%) | 40000 (±0%) | 40000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_unsampled_t1 | 25 (±0%) | 25 (±26%) | 38 (±0%) | 613 (±110%) | 320000 (±0%) | 320000 (±0%) | 0 (0) | 0/5 |
| act_lat_no_listener_t2 | 9 (±17%) | 9 (±22%) | 13 (±154%) | 497 (±862%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_sampled_out_t2 | 572 (±10%) | 3463 (±1%) | 7413 (±11%) | 30263 (±1267%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_all_data_t2 | 2600 (±4%) | 65100 (±2%) | 96400 (±7%) | 471500 (±313%) | 80000 (±0%) | 80000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_explicit_t2 | 100 (±50%) | 200 (±75%) | 1200 (±262%) | 16200 (±4862%) | 80000 (±0%) | 80000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_ambient_t2 | 300 (±17%) | 700 (±114%) | 1500 (±433%) | 15900 (±1942%) | 80000 (±0%) | 80000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_unsampled_t2 | 25 (±0%) | 25 (±0%) | 38 (±0%) | 838 (±107%) | 640000 (±0%) | 640000 (±0%) | 0 (0) | 0/5 |
| act_lat_no_listener_t4 | 9 (±0%) | 9 (±0%) | 13 (±12%) | 516 (±26%) | 5.12e+06 (±0%) | 5.12e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_sampled_out_t4 | 900 (±3%) | 6166 (±10%) | 22803 (±17%) | 6.75578e+06 (±34%) | 5.12e+06 (±0%) | 5.12e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_all_data_t4 | 10600 (±4%) | 101800 (±10%) | 159100 (±13%) | 1.3393e+06 (±442%) | 160000 (±0%) | 160000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_explicit_t4 | 200 (±0%) | 3400 (±71%) | 15700 (±17%) | 1.0422e+06 (±49%) | 160000 (±0%) | 160000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_ambient_t4 | 1100 (±14%) | 2900 (±5%) | 3800 (±46%) | 394600 (±80%) | 160000 (±0%) | 160000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_unsampled_t4 | 25 (±0%) | 38 (±17%) | 38 (±16%) | 1638 (±46%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_no_listener_t8 | 9 (±0%) | 9 (±22%) | 22 (±27%) | 863 (±1986%) | 1.024e+07 (±0%) | 1.024e+07 (±0%) | 0 (0) | 0/5 |
| act_lat_sampled_out_t8 | 931 (±4%) | 10022 (±10%) | 182316 (±9%) | 1.21951e+07 (±20%) | 1.024e+07 (±0%) | 1.024e+07 (±0%) | 0 (0) | 0/5 |
| act_lat_all_data_t8 | 21100 (±0%) | 147200 (±2%) | 204600 (±4%) | 1.7063e+06 (±67%) | 320000 (±0%) | 320000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_explicit_t8 | 200 (±0%) | 34500 (±3%) | 65100 (±2%) | 167200 (±14%) | 320000 (±0%) | 320000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_ambient_t8 | 4300 (±3%) | 7800 (±3%) | 18600 (±16%) | 1.0912e+06 (±101%) | 320000 (±0%) | 320000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_unsampled_t8 | 25 (±0%) | 63 (±29%) | 75 (±33%) | 3250 (±102%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |

Rows from the last run (shard use, drops, counts):

```
span_counts name=act_native_explicit started=404000 unsampled=0 popped=362717 dropped_queue=41283 dropped_full=0
span_counts name=act_native_ambient started=404000 unsampled=0 popped=404000 dropped_queue=0 dropped_full=0
span_counts name=act_native_unsampled started=0 unsampled=404000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_explicit_t1 started=40000 unsampled=0 popped=40000 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_ambient_t1 started=40000 unsampled=0 popped=40000 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_unsampled_t1 started=0 unsampled=320000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_explicit_t2 started=80000 unsampled=0 popped=80000 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_ambient_t2 started=80000 unsampled=0 popped=80000 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_unsampled_t2 started=0 unsampled=640000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_explicit_t4 started=160000 unsampled=0 popped=160000 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_ambient_t4 started=160000 unsampled=0 popped=160000 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_unsampled_t4 started=0 unsampled=1280000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_explicit_t8 started=320000 unsampled=0 popped=320000 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_ambient_t8 started=320000 unsampled=0 popped=320000 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_unsampled_t8 started=0 unsampled=2560000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=act_frames_native started=183000 unsampled=0 popped=183000 dropped_queue=0 dropped_full=0
```

