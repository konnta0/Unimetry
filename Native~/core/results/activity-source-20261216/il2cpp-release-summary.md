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
| activity_no_listener | 9 (±11%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| activity_sampled_out | 222 (±6%) | -1 (±0%) | -1 (±0%) | 473 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| activity_propagation_only | 1377 (±3%) | -1 (±0%) | -1 (±0%) | 2436 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| activity_all_data | 1346 (±2%) | -1 (±0%) | -1 (±0%) | 2455 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| activity_all_data_nested4 | 5304 (±2%) | -1 (±0%) | -1 (±0%) | 10025 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| native_span_explicit | 98 (±8%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| native_span_ambient | 170 (±15%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| native_span_unsampled | 19 (±3%) | -1 (±0%) | -1 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| unimetry_csharp_recorder_discard_with_diagsource | 5879 (±2%) | -1 (±0%) | -1 (±0%) | 621 (±1%) | 0 (0) | 0 (0) | 0 (0) |
| unimetry_csharp_no_recorder_with_diagsource | 5064 (±1%) | -1 (±0%) | -1 (±0%) | 540 (±0%) | 0 (0) | 0 (0) | 0 (0) |

| frame series | work p50 us | work p99 us | work p99.9 us | work max us | work > 16.7 ms | interval max us | GC gen0 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| frames_activity_all_data | 443 (±11%) | 1186 (±7%) | 1358 (±9%) | 1477 (±43%) | 0 (0) | 16705 (±1%) | 923 (±1%) |
| frames_activity_sampled_out | 72 (±22%) | 643 (±15%) | 822 (±19%) | 962 (±33%) | 0 (0) | 16697 (±4%) | 178 (±0%) |
| frames_native_explicit | 22 (±9%) | 57 (±14%) | 81 (±23%) | 98 (±32%) | 0 (0) | 16704 (±0%) | 0 (0) |

Latency per operation (p50 / p99 / p99.9 / max are medians over the runs; a batch row times a few operations at once and divides). A lossy run dropped records, and its numbers do not count towards a target.

| row | p50 ns | p99 ns | p99.9 ns | max ns | attempted | recorded | dropped | lossy runs |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| act_lat_no_listener_t1 | 6 (±0%) | 9 (±22%) | 13 (±0%) | 525 (±68%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_sampled_out_t1 | 156 (±0%) | 1578 (±7%) | 2319 (±11%) | 6675 (±174%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_all_data_t1 | 800 (±0%) | 39100 (±32%) | 51900 (±10%) | 86600 (±38%) | 40000 (±0%) | 40000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_explicit_t1 | 100 (±0%) | 200 (±0%) | 1000 (±880%) | 16800 (±2608%) | 40000 (±0%) | 40000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_ambient_t1 | 200 (±25%) | 300 (±33%) | 1600 (±116%) | 10400 (±54%) | 40000 (±0%) | 40000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_unsampled_t1 | 25 (±0%) | 25 (±26%) | 38 (±0%) | 1738 (±55%) | 320000 (±0%) | 320000 (±0%) | 0 (0) | 0/5 |
| act_lat_no_listener_t2 | 9 (±17%) | 9 (±22%) | 13 (±12%) | 475 (±22%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_sampled_out_t2 | 641 (±6%) | 3591 (±10%) | 8231 (±4%) | 399819 (±55%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_all_data_t2 | 2900 (±5%) | 65800 (±6%) | 100400 (±11%) | 535500 (±1170%) | 80000 (±0%) | 80000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_explicit_t2 | 100 (±50%) | 200 (±0%) | 3500 (±66%) | 12700 (±149%) | 80000 (±0%) | 80000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_ambient_t2 | 300 (±17%) | 500 (±170%) | 4000 (±82%) | 13100 (±27%) | 80000 (±0%) | 80000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_unsampled_t2 | 25 (±0%) | 25 (±150%) | 38 (±147%) | 2125 (±119%) | 640000 (±0%) | 640000 (±0%) | 0 (0) | 0/5 |
| act_lat_no_listener_t4 | 9 (±0%) | 9 (±72%) | 13 (±46%) | 553 (±5476%) | 5.12e+06 (±0%) | 5.12e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_sampled_out_t4 | 1075 (±4%) | 7194 (±16%) | 27603 (±11%) | 5.78162e+06 (±57%) | 5.12e+06 (±0%) | 5.12e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_all_data_t4 | 10300 (±2%) | 97500 (±3%) | 166000 (±12%) | 1.5633e+06 (±732%) | 160000 (±0%) | 160000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_explicit_t4 | 200 (±0%) | 4300 (±53%) | 17200 (±30%) | 750300 (±35%) | 160000 (±0%) | 160000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_ambient_t4 | 1400 (±7%) | 3000 (±2%) | 5700 (±37%) | 309000 (±159%) | 160000 (±0%) | 160000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_unsampled_t4 | 25 (±0%) | 38 (±33%) | 38 (±33%) | 2025 (±636%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_no_listener_t8 | 9 (±0%) | 9 (±72%) | 22 (±27%) | 969 (±789%) | 1.024e+07 (±0%) | 1.024e+07 (±0%) | 0 (0) | 0/5 |
| act_lat_sampled_out_t8 | 1241 (±11%) | 14138 (±23%) | 306525 (±24%) | 1.13513e+07 (±20%) | 1.024e+07 (±0%) | 1.024e+07 (±0%) | 0 (0) | 0/5 |
| act_lat_all_data_t8 | 21100 (±1%) | 147700 (±4%) | 219700 (±9%) | 1.4155e+06 (±100%) | 320000 (±0%) | 320000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_explicit_t8 | 200 (±0%) | 34700 (±4%) | 65500 (±2%) | 156800 (±14%) | 320000 (±0%) | 320000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_ambient_t8 | 4300 (±2%) | 8000 (±5%) | 26500 (±15%) | 1.7123e+06 (±39%) | 320000 (±0%) | 320000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_unsampled_t8 | 25 (±0%) | 75 (±8%) | 75 (±0%) | 2588 (±13679%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |

Rows from the last run (shard use, drops, counts):

```
span_counts name=act_native_explicit started=404000 unsampled=0 popped=371089 dropped_queue=32911 dropped_full=0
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

