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
| activity_sampled_out | 272 (±2%) | 262144 (±0%) | 3.36e+07 (±0%) | 527 (±0%) | 1.84595e+07 (±3%) | 0 (0) | 0 (0) |
| activity_propagation_only | 1394 (±4%) | 262144 (±0%) | 1.776e+08 (±0%) | 2602 (±1%) | 8.81218e+07 (±11%) | 0 (0) | 0 (0) |
| activity_all_data | 1458 (±6%) | 262144 (±0%) | 1.776e+08 (±0%) | 2595 (±1%) | 8.59497e+07 (±10%) | 0 (0) | 0 (0) |
| activity_all_data_nested4 | 5629 (±3%) | 262144 (±0%) | 7.344e+08 (±0%) | 10572 (±1%) | 1.35851e+08 (±8%) | 0 (0) | 0 (0) |
| native_span_explicit | 110 (±15%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| native_span_ambient | 818 (±5%) | 262144 (±0%) | 1.024e+08 (±0%) | 1470 (±0%) | 5.16626e+07 (±5%) | 0 (0) | 0 (0) |
| native_span_unsampled | 20 (±5%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| unimetry_csharp_recorder_discard_with_diagsource | 6462 (±3%) | 262144 (±0%) | 4.312e+07 (±0%) | 663 (±0%) | 2.13873e+07 (±11%) | 0 (0) | 0 (0) |
| unimetry_csharp_no_recorder_with_diagsource | 5652 (±4%) | 262144 (±0%) | 3.752e+07 (±0%) | 586 (±0%) | 1.89492e+07 (±18%) | 0 (0) | 0 (0) |

| frame series | work p50 us | work p99 us | work p99.9 us | work max us | work > 16.7 ms | interval max us | GC gen0 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| frames_activity_all_data | 250 (±3%) | 688 (±75%) | 18374 (±69%) | 23428 (±117%) | 2 (±75%) | 55562 (±25%) | 945 (±1%) |
| frames_activity_sampled_out | 39 (±17%) | 243 (±11%) | 10340 (±170%) | 11263 (±170%) | 0 (0..4) | 60354 (±20%) | 186 (±0%) |
| frames_native_explicit | 9 (±6%) | 22 (±341%) | 952 (±670%) | 3890 (±250%) | 0 (0..1) | 53133 (±23%) | 0 (0) |

Latency per operation (p50 / p99 / p99.9 / max are medians over the runs; a batch row times a few operations at once and divides). A lossy run dropped records, and its numbers do not count towards a target.

| row | p50 ns | p99 ns | p99.9 ns | max ns | attempted | recorded | dropped | lossy runs |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| act_lat_no_listener_t1 | 9 (±17%) | 9 (±22%) | 13 (±12%) | 222 (±125%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_sampled_out_t1 | 175 (±3%) | 1775 (±6%) | 2591 (±16%) | 5697 (±148%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_all_data_t1 | 900 (±0%) | 46300 (±7%) | 59100 (±7%) | 100000 (±41%) | 40000 (±0%) | 40000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_explicit_t1 | 100 (±0%) | 200 (±25%) | 3600 (±114%) | 16900 (±8228%) | 40000 (±0%) | 40000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_ambient_t1 | 500 (±0%) | 2100 (±21%) | 67400 (±5%) | 180500 (±17%) | 40000 (±0%) | 40000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_unsampled_t1 | 25 (±0%) | 25 (±26%) | 38 (±16%) | 638 (±92%) | 320000 (±0%) | 320000 (±0%) | 0 (0) | 0/5 |
| act_lat_no_listener_t2 | 9 (±17%) | 9 (±0%) | 13 (±0%) | 134 (±131%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_sampled_out_t2 | 628 (±8%) | 5463 (±19%) | 18819 (±30%) | 2.24151e+06 (±71%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_all_data_t2 | 3000 (±35%) | 91000 (±23%) | 167500 (±9%) | 3.474e+06 (±635%) | 80000 (±0%) | 80000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_explicit_t2 | 100 (±0%) | 300 (±17%) | 6700 (±163%) | 29200 (±380%) | 80000 (±0%) | 80000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_ambient_t2 | 1400 (±32%) | 12500 (±128%) | 173500 (±23%) | 1.29059e+07 (±38%) | 80000 (±0%) | 80000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_unsampled_t2 | 25 (±0%) | 38 (±33%) | 50 (±37%) | 1963 (±31%) | 640000 (±0%) | 640000 (±0%) | 0 (0) | 0/5 |
| act_lat_no_listener_t4 | 9 (±0%) | 13 (±50%) | 22 (±27%) | 2381 (±94%) | 5.12e+06 (±0%) | 5.12e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_sampled_out_t4 | 1081 (±32%) | 12516 (±10%) | 101866 (±7%) | 5.65689e+06 (±24%) | 5.12e+06 (±0%) | 5.12e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_all_data_t4 | 10400 (±2%) | 116000 (±5%) | 186600 (±9%) | 1.0019e+06 (±236%) | 160000 (±0%) | 160000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_explicit_t4 | 100 (±0%) | 300 (±0%) | 400 (±12%) | 19300 (±254%) | 160000 (±0%) | 159844 (±0%) | 156 (±267%) | 4/5 |
| act_lat_native_ambient_t4 | 4700 (±38%) | 106700 (±17%) | 257200 (±10%) | 6.36042e+07 (±30%) | 160000 (±0%) | 160000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_unsampled_t4 | 25 (±0%) | 38 (±0%) | 50 (±12%) | 1663 (±35%) | 1.28e+06 (±0%) | 1.28e+06 (±0%) | 0 (0) | 0/5 |
| act_lat_no_listener_t8 | 9 (±0%) | 22 (±20%) | 25 (±0%) | 1181 (±983%) | 1.024e+07 (±0%) | 1.024e+07 (±0%) | 0 (0) | 0/5 |
| act_lat_sampled_out_t8 | 1341 (±46%) | 28572 (±29%) | 589059 (±25%) | 9.86687e+06 (±32%) | 1.024e+07 (±0%) | 1.024e+07 (±0%) | 0 (0) | 0/5 |
| act_lat_all_data_t8 | 22300 (±4%) | 184500 (±13%) | 289000 (±120%) | 8.6764e+06 (±240%) | 320000 (±0%) | 320000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_explicit_t8 | 100 (±0%) | 400 (±25%) | 1800 (±131%) | 739800 (±271%) | 320000 (±0%) | 286920 (±14%) | 33080 (±125%) | 4/5 |
| act_lat_native_ambient_t8 | 7700 (±20%) | 174800 (±16%) | 645800 (±20%) | 1.83935e+08 (±22%) | 320000 (±0%) | 320000 (±0%) | 0 (0) | 0/5 |
| act_lat_native_unsampled_t8 | 25 (±0%) | 75 (±33%) | 88 (±28%) | 19750 (±617%) | 2.56e+06 (±0%) | 2.56e+06 (±0%) | 0 (0) | 0/5 |

Rows from the last run (shard use, drops, counts):

```
span_counts name=act_native_explicit started=404000 unsampled=0 popped=368408 dropped_queue=35592 dropped_full=0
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
span_counts name=act_lat_native_explicit_t8 started=320000 unsampled=0 popped=286920 dropped_queue=33080 dropped_full=0
span_counts name=act_lat_native_ambient_t8 started=320000 unsampled=0 popped=320000 dropped_queue=0 dropped_full=0
span_counts name=act_lat_native_unsampled_t8 started=0 unsampled=2560000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=act_frames_native started=183000 unsampled=0 popped=183000 dropped_queue=0 dropped_full=0
```

