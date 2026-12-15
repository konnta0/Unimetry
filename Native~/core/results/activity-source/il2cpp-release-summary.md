### IL2CPP Release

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
| activity_no_listener | 9 (±6%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| activity_sampled_out | 267 (±3%) | -1 (±0%) | -1 (±0%) | 527 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| activity_propagation_only | 1461 (±17%) | -1 (±0%) | -1 (±0%) | 2632 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| activity_all_data | 1470 (±6%) | -1 (±0%) | -1 (±0%) | 2606 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| activity_all_data_nested4 | 5643 (±11%) | -1 (±0%) | -1 (±0%) | 10596 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| native_span_explicit | 89 (±16%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| native_span_ambient | 819 (±5%) | -1 (±0%) | -1 (±0%) | 1479 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| native_span_unsampled | 20 (±2%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| unimetry_csharp_recorder_discard_with_diagsource | 6223 (±5%) | -1 (±0%) | -1 (±0%) | 667 (±1%) | 0 (0) | 0 (0) | 0 (0) |
| unimetry_csharp_no_recorder_with_diagsource | 5320 (±6%) | -1 (±0%) | -1 (±0%) | 591 (±0%) | 0 (0) | 0 (0) | 0 (0) |

| frame series | work p50 us | work p99 us | work p99.9 us | work max us | work > 16.7 ms | interval max us | GC gen0 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| frames_activity_all_data | 239 (±1%) | 604 (±52%) | 12845 (±61%) | 26209 (±105%) | 1 (±50%) | 64547 (±17%) | 941 (±0%) |
| frames_activity_sampled_out | 33 (±15%) | 243 (±7%) | 2348 (±204%) | 14678 (±167%) | 0 (0..1) | 51641 (±26%) | 186 (±0%) |
| frames_native_explicit | 9 (±0%) | 26 (±15%) | 1159 (±154%) | 33960 (±76%) | 1 (±50%) | 53187 (±16%) | 0 (0) |

Latency per operation (p50 / p99 / p99.9 / max are medians over the runs; a batch row times a few operations at once and divides). A lossy run dropped records, and its numbers do not count towards a target.

| row | p50 ns | p99 ns | p99.9 ns | max ns | attempted | recorded | dropped | lossy runs |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| act_lat_no_listener_t1 | 6 (±25%) | 9 (±22%) | 13 (±23%) | 488 (±63%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_sampled_out_t1 | 163 (±3%) | 1644 (±10%) | 2172 (±27%) | 5234 (±8661%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_all_data_t1 | 800 (±0%) | 46000 (±4%) | 57200 (±53%) | 166900 (±65%) | 40000 (±0%) | 40000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_explicit_t1 | 100 (±50%) | 200 (±50%) | 4200 (±135%) | 15100 (±9110%) | 40000 (±0%) | 40000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_ambient_t1 | 500 (±0%) | 2200 (±36%) | 72400 (±45%) | 183000 (±64%) | 40000 (±0%) | 40000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_unsampled_t1 | 25 (±0%) | 38 (±17%) | 38 (±49%) | 663 (±359%) | 320000 (±0%) | 320000 (±0%) | 0 (0) | 0/5 |
| act_lat_no_listener_t2 | 9 (±0%) | 13 (±50%) | 13 (±58%) | 466 (±184%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_sampled_out_t2 | 541 (±35%) | 4453 (±40%) | 18166 (±78%) | 1.42269e+06 (±78%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_all_data_t2 | 2700 (±4%) | 72000 (±28%) | 137200 (±31%) | 908800 (±173%) | 80000 (±0%) | 80000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_explicit_t2 | 100 (±0%) | 300 (±0%) | 6300 (±18%) | 19300 (±500%) | 80000 (±0%) | 80000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_ambient_t2 | 1500 (±7%) | 20900 (±31%) | 124400 (±24%) | 937300 (±165%) | 80000 (±0%) | 80000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_unsampled_t2 | 25 (±0%) | 38 (±0%) | 38 (±16%) | 788 (±68%) | 640000 (±0%) | 640000 (±0%) | 0 (0) | 0/5 |
| act_lat_no_listener_t4 | 9 (±0%) | 13 (±15%) | 13 (±12%) | 438 (±7%) | 5.12e+06 (±0%) | 5.12e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_sampled_out_t4 | 884 (±10%) | 10250 (±27%) | 59288 (±67%) | 5.75027e+06 (±8%) | 5.12e+06 (±0%) | 5.12e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_all_data_t4 | 10700 (±15%) | 122300 (±28%) | 192000 (±90%) | 1.7033e+06 (±351%) | 160000 (±0%) | 160000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_explicit_t4 | 100 (±0%) | 300 (±0%) | 400 (±162%) | 22000 (±60%) | 160000 (±0%) | 159138 (±1%) | 862 (±125%) | 3/5 |
| act_lat_native_ambient_t4 | 1900 (±53%) | 69200 (±66%) | 242600 (±20%) | 7.082e+07 (±50%) | 160000 (±0%) | 160000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_unsampled_t4 | 25 (±0%) | 38 (±49%) | 50 (±38%) | 2075 (±659%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_no_listener_t8 | 9 (±0%) | 22 (±27%) | 25 (±6%) | 2328 (±1888%) | 1.024e+07 (±0%) | 1.024e+07 (±0%) | 0 (0) | 0/5 |
| act_lat_sampled_out_t8 | 1534 (±17%) | 25750 (±14%) | 382513 (±28%) | 1.03276e+07 (±32%) | 1.024e+07 (±0%) | 1.024e+07 (±0%) | 0 (0) | 0/5 |
| act_lat_all_data_t8 | 22200 (±29%) | 200100 (±14%) | 395500 (±48%) | 1.05089e+07 (±322%) | 320000 (±0%) | 320000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_explicit_t8 | 100 (±0%) | 500 (±10%) | 600 (±142%) | 1.4656e+06 (±158%) | 320000 (±0%) | 301305 (±4%) | 18695 (±70%) | 5/5 |
| act_lat_native_ambient_t8 | 6300 (±41%) | 157700 (±32%) | 590100 (±34%) | 2.00149e+08 (±31%) | 320000 (±0%) | 320000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_unsampled_t8 | 25 (±0%) | 75 (±33%) | 88 (±43%) | 63763 (±472%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |

Rows from the last run (shard use, drops, counts):

```
span_counts name=act_native_explicit started=404000 unsampled=0 popped=361309 dropped_queue=42691 dropped_full=0
span_counts name=act_native_ambient started=404000 unsampled=0 popped=404000 dropped_queue=0 dropped_full=0
span_counts name=act_native_unsampled started=0 unsampled=404000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_explicit_t1 started=40000 unsampled=0 popped=40000 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_ambient_t1 started=40000 unsampled=0 popped=40000 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_unsampled_t1 started=0 unsampled=320000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_explicit_t2 started=80000 unsampled=0 popped=80000 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_ambient_t2 started=80000 unsampled=0 popped=80000 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_unsampled_t2 started=0 unsampled=640000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_explicit_t4 started=160000 unsampled=0 popped=159122 dropped_queue=878 dropped_full=0
span_counts name=act_lat_native_ambient_t4 started=160000 unsampled=0 popped=160000 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_unsampled_t4 started=0 unsampled=1280000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_explicit_t8 started=320000 unsampled=0 popped=318554 dropped_queue=1446 dropped_full=0
span_counts name=act_lat_native_ambient_t8 started=320000 unsampled=0 popped=320000 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_unsampled_t8 started=0 unsampled=2560000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=act_frames_native started=183000 unsampled=0 popped=183000 dropped_queue=0 dropped_full=0
```

