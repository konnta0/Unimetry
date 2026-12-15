### Editor Mono

runs=5 runtime=Mono unity=2021.3.12f1 rss_source=mach_task_basic

Each cell is the median over the runs, with half of (max - min) / median as the spread.

Verification (record counts and contents checked after each phase):

- run 1: 141 checks, 0 failed
- run 2: 141 checks, 0 failed
- run 3: 141 checks, 0 failed
- run 4: 141 checks, 0 failed
- run 5: 141 checks, 0 failed

| phase | ns/op | GC.Alloc count | GC.Alloc bytes | GC gen0 | GC pause ns | Rust allocs | Rust bytes |
| --- | --- | --- | --- | --- | --- | --- | --- |
| p2_counter_prereg_native | 30 (±22%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_updown_prereg_native | 33 (±15%) | 0 (0) | 0 (0..219) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_gauge_prereg_native | 31 (±16%) | 0 (0) | 0 (0..219) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_histogram_prereg_native | 32 (±20%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs0_dynamic_native | 182 (±4%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_dynamic_native | 1276 (±3%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs20_dynamic_native | 4798 (±34%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_adapter_native | 2000 (±16%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs1_rotating16_native | 497 (±6%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs1_fresh_string_native | 865 (±13%) | 150000 (±0%) | 6.175e+06 (±0%) | 4 (±0%) | 2.97667e+06 (±79%) | 0 (0) | 0 (0) |
| p2_counter_attrs0_csharp | 405 (±6%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs5_csharp | 2032 (±3%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_counter_attrs20_csharp | 14576 (±20%) | 0 (0) | 40 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_native | 151 (±30%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_nested4_native | 130 (±42%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_baggage5_native | 131 (±6%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_explicit_baggage8_native | 190 (±21%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_native | 77 (±12%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_unsampled_ambient_native | 2349 (±9%) | 140000 (±0%) | 1.024e+07 (±0%) | 5 (±10%) | 3.79879e+06 (±45%) | 0 (0) | 0 (0) |
| p2_span_unsampled_child_native | 69 (±19%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_span_ambient_id_native | 2181 (±36%) | 140000 (±0%) | 1.024e+07 (±0%) | 6 (±8%) | 2.93004e+06 (±34%) | 0 (0) | 0 (0) |
| p2_span_ambient_string_native | 2309 (±48%) | 140000 (±0%) | 1.02401e+07 (±0%) | 5 (±10%) | 3.20975e+06 (±309%) | 0 (0) | 0 (0) |
| p2_span_ambient_nested4_native | 2230 (±52%) | 140000 (±0%) | 1.024e+07 (±0%) | 6 (±0%) | 3.35021e+06 (±89%) | 0 (0) | 0 (0) |
| p2_span_csharp_recorder_discard | 17852 (±40%) | 24500 (±0%) | 1.148e+06 (±0%) | 0 (0..1) | 2.98371e+06 (±280%) | 0 (0) | 0 (0) |
| p2_span_csharp_no_recorder | 14762 (±20%) | 22000 (±0%) | 992000 (±0%) | 1 (±50%) | 628209 (±70%) | 0 (0) | 0 (0) |
| p2_span_pair_async_yield_native | 11526 (±75%) | -1 (±0%) | 1.43146e+06 (±0%) | 1 (±0%) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_same_native | 23 (±28%) | -1 (±0%) | 1136 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_different_native | 24 (±33%) | -1 (±0%) | 1136 (±2%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_histogram_same_native | 26 (±19%) | -1 (±0%) | 1136 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_native | 166 (±8%) | -1 (±0%) | 1136 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_unsampled_native | 70 (±6%) | -1 (±0%) | 1136 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_cross_end_native | 171 (±23%) | -1 (±0%) | 1136 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_span_handoff_queue_only | 21 (±5%) | -1 (±0%) | 1136 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads1_counter_during_snapshot_native | 24 (±27%) | -1 (±0%) | 1992 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_same_native | 12 (±29%) | -1 (±0%) | 2144 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_different_native | 12 (±29%) | -1 (±0%) | 2144 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_histogram_same_native | 13 (±27%) | -1 (±0%) | 2144 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_native | 78 (±15%) | -1 (±0%) | 2144 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_unsampled_native | 38 (±16%) | -1 (±0%) | 2144 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_cross_end_native | 158 (±7%) | -1 (±0%) | 2144 (±35%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_span_handoff_queue_only | 23 (±148%) | -1 (±0%) | 2144 (±106%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads2_counter_during_snapshot_native | 13 (±19%) | -1 (±0%) | 3000 (±1%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_same_native | 7 (±36%) | -1 (±0%) | 4128 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_different_native | 6 (±33%) | -1 (±0%) | 4128 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_histogram_same_native | 7 (±29%) | -1 (±0%) | 4128 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_native | 41 (±11%) | -1 (±0%) | 4128 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_unsampled_native | 22 (±18%) | -1 (±0%) | 4128 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_cross_end_native | 159 (±86%) | -1 (±0%) | 8680 (±173%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_span_handoff_queue_only | 28 (±141%) | -1 (±0%) | 4128 (±85%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads4_counter_during_snapshot_native | 7 (±29%) | -1 (±0%) | 4984 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_same_native | 4 (±38%) | -1 (±0%) | 8096 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_different_native | 4 (±38%) | -1 (±0%) | 8096 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_histogram_same_native | 6 (±175%) | -1 (±0%) | 8096 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_native | 26 (±38%) | -1 (±0%) | 8096 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_unsampled_native | 20 (±20%) | -1 (±0%) | 8096 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_cross_end_native | 123 (±19%) | -1 (±0%) | 15152 (±44%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_span_handoff_queue_only | 36 (±21%) | -1 (±0%) | 9576 (±24%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_threads8_counter_during_snapshot_native | 5 (±150%) | -1 (±0%) | 8952 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii16_native | 152 (±23%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii16_native | 197 (±123%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_native | 90 (±131%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii128_native | 259 (±101%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii512_native | 159 (±5%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_ascii512_native | 630 (±25%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_jp128_native | 582 (±5%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf8_jp128_native | 1658 (±7%) | 0 (0) | 0 (0..40) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_clock_native | 102 (±6%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_utf16_ascii128_context_native | 96 (±7%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_forwarder_ascii128_native | 265 (±16%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_noop_writer_csharp | 5 (±20%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| p2_log_emit_pop_ascii128_native | 212 (±8%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| meter_array | 22000 (±261%) | 1 (±0%) | 262176 (±0%) | 0 (0..1) | 0 (0..704709) | 0 (0) | 0 (0) |
| native_nop | 24 (±21%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| native_counter | 33 (±11%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| native_span | 101 (±6%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| csharp_counter | 448 (±7%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| csharp_span | 16669 (±28%) | 44000 (±0%) | 1.984e+06 (±0%) | 1 (±0%) | 683250 (±231%) | 0 (0) | 0 (0) |
| span_attr0_csharp | 15605 (±247%) | 24500 (±0%) | 1.148e+06 (±0%) | 0 (0..1) | 0 (0..1.19421e+06) | 0 (0) | 0 (0) |
| span_attr0_native | 108 (±31%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| span_baggage5_csharp | 19534 (±10%) | 28000 (±0%) | 1.402e+06 (±0%) | 1 (±0%) | 699625 (±583%) | 0 (0) | 0 (0) |
| span_baggage8_csharp | 20194 (±10%) | 29000 (±0%) | 1.542e+06 (±0%) | 1 (±0%) | 693083 (±16%) | 0 (0) | 0 (0) |
| metric_attr0_csharp | 412 (±6%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| metric_attr5_csharp | 2091 (±5%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| metric_attr20_csharp | 15076 (±16%) | 0 (0) | 40 (±50%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| span_flat_csharp | 16344 (±9%) | 24500 (±0%) | 1.148e+06 (±0%) | 1 (±50%) | 727333 (±56%) | 0 (0) | 0 (0) |
| span_nested4_csharp | 10822 (±8%) | 26000 (±0%) | 1.3328e+06 (±0%) | 1 (±50%) | 677666 (±52%) | 0 (0) | 0 (0) |
| span_nested4_native | 91 (±3%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| span_pair_sync_csharp | 25311 (±9%) | -1 (±0%) | 3.76114e+06 (±0%) | 2 (±25%) | 0 (0) | 0 (0) | 0 (0) |
| span_pair_async_yield_csharp | 38730 (±9%) | -1 (±0%) | 4.16166e+06 (±0%) | 2 (±25%) | 0 (0) | 0 (0) | 0 (0) |
| span_recorder_discard_csharp | 16182 (±17%) | 24500 (±0%) | 1.148e+06 (±0%) | 1 (±50%) | 720250 (±53%) | 0 (0) | 0 (0) |
| span_no_recorder_csharp | 14330 (±15%) | 22000 (±0%) | 992000 (±0%) | 1 (±50%) | 657583 (±272%) | 0 (0) | 0 (0) |
| span_public_api_uninitialized_csharp | 14191 (±7%) | 22000 (±0%) | 992000 (±0%) | 1 (±50%) | 716041 (±60%) | 0 (0) | 0 (0) |
| span_public_api_empty_name_csharp | 30 (±28%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads1_span_csharp | 16867 (±5%) | -1 (±0%) | 4.59321e+06 (±0%) | 3 (±17%) | 0 (0) | 0 (0) | 0 (0) |
| threads1_counter_csharp_lock | 424 (±9%) | -1 (±0%) | 1080 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads1_counter_native | 37 (±15%) | -1 (±0%) | 1080 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads1_span_native | 100 (±7%) | -1 (±0%) | 1080 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads4_span_csharp | 15780 (±12%) | -1 (±0%) | 1.83722e+07 (±0%) | 11 (±5%) | 0 (0) | 0 (0) | 0 (0) |
| threads4_counter_csharp_lock | 1446 (±4%) | -1 (±0%) | 3880 (±1%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads4_counter_native | 10 (±10%) | -1 (±0%) | 3880 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| threads4_span_native | 29 (±19%) | -1 (±0%) | 3880 (±0%) | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| export_traces32_csharp | 6739 (±6%) | 113400 (±0%) | 1.33192e+07 (±0%) | 7 (±7%) | 4.11921e+06 (±43%) | 0 (0) | 0 (0) |

| frame series | work p50 us | work p99 us | work max us | work > 16.7 ms | interval max us | GC gen0 |
| --- | --- | --- | --- | --- | --- | --- |
| frames_native2_explicit | 12 (±4%) | 334 (±55%) | 21808 (±79%) | 2 (±50%) | 26422 (±49%) | 0 (0) |
| frames_native2_ambient | 216 (±1%) | 2053 (±33%) | 27718 (±71%) | 1 (±150%) | 39652 (±43%) | 52 (±2%) |
| frames_csharp_span | 1538 (±1%) | 8506 (±20%) | 37834 (±200%) | 4 (±50%) | 37835 (±190%) | 259 (±1%) |
| frames_native_span | 11 (±5%) | 84 (±41%) | 2024 (±78%) | 0 (0) | 20692 (±31%) | 0 (0) |

Rows from the last run (shard use, drops, counts):

```
span_counts name=span_explicit started=800448 unsampled=0 popped=800448 dropped_queue=0 dropped_full=0
span_counts name=span_unsampled started=0 unsampled=840192 popped=0 dropped_queue=0 dropped_full=0
span_counts name=span_ambient started=120384 unsampled=0 popped=120384 dropped_queue=0 dropped_full=0
span_counts name=span_async started=4800 unsampled=0 popped=4800 dropped_queue=0 dropped_full=0
async_context_mismatches_native=0
thread_shards name=p2_threads1_counter_same_native shards=5 distinct=1
pending_records name=p2_threads1_counter_same_native counts=0,0,2000000,2000000,2000000,2000000,0,0 min=0 max=2000000 shards_used=4
histogram_drops name=p2_threads1_histogram_same_native drops=0
span_counts name=p2_threads1_span_native started=800000 unsampled=0 popped=800000 dropped_queue=0 dropped_full=0
shard_started name=p2_threads1_span_native counts=200000,200000,0,0,0,0,200000,200000 min=0 max=200000 shards_used=4
span_counts name=p2_threads1_span_unsampled_native started=0 unsampled=1600000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads1_span_cross_end_native started=800000 unsampled=0 popped=800000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads1_counter_during_snapshot_native count=177
thread_shards name=p2_threads2_counter_same_native shards=0,1 distinct=2
pending_records name=p2_threads2_counter_same_native counts=2000000,2000000,2000000,2000000,2000000,2000000,2000000,2000000 min=2000000 max=2000000 shards_used=8
histogram_drops name=p2_threads2_histogram_same_native drops=0
span_counts name=p2_threads2_span_native started=1600000 unsampled=0 popped=1600000 dropped_queue=0 dropped_full=0
shard_started name=p2_threads2_span_native counts=200000,200000,200000,200000,200000,200000,200000,200000 min=200000 max=200000 shards_used=8
span_counts name=p2_threads2_span_unsampled_native started=0 unsampled=3200000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads2_span_cross_end_native started=1600000 unsampled=0 popped=1600000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads2_counter_during_snapshot_native count=182
thread_shards name=p2_threads4_counter_same_native shards=6,7,0,1 distinct=4
pending_records name=p2_threads4_counter_same_native counts=4000000,4000000,4000000,4000000,4000000,4000000,4000000,4000000 min=4000000 max=4000000 shards_used=8
histogram_drops name=p2_threads4_histogram_same_native drops=0
span_counts name=p2_threads4_span_native started=3200000 unsampled=0 popped=1130055 dropped_queue=2069945 dropped_full=0
shard_started name=p2_threads4_span_native counts=400000,400000,400000,400000,400000,400000,400000,400000 min=400000 max=400000 shards_used=8
span_counts name=p2_threads4_span_unsampled_native started=0 unsampled=6400000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads4_span_cross_end_native started=3200000 unsampled=0 popped=3200000 dropped_queue=0 dropped_full=0
snapshots name=p2_threads4_counter_during_snapshot_native count=353
thread_shards name=p2_threads8_counter_same_native shards=2,3,4,5,6,7,0,1 distinct=8
pending_records name=p2_threads8_counter_same_native counts=8000000,8000000,8000000,8000000,8000000,8000000,8000000,8000000 min=8000000 max=8000000 shards_used=8
histogram_drops name=p2_threads8_histogram_same_native drops=0
span_counts name=p2_threads8_span_native started=6400000 unsampled=0 popped=1434544 dropped_queue=4965456 dropped_full=0
shard_started name=p2_threads8_span_native counts=800000,800000,800000,800000,800000,800000,800000,800000 min=800000 max=800000 shards_used=8
span_counts name=p2_threads8_span_unsampled_native started=0 unsampled=12800000 popped=0 dropped_queue=0 dropped_full=0
span_counts name=p2_threads8_span_cross_end_native started=6400000 unsampled=0 popped=6071003 dropped_queue=328997 dropped_full=0
snapshots name=p2_threads8_counter_during_snapshot_native count=249
span_counts name=frames started=366000 unsampled=0 popped=366000 dropped_queue=0 dropped_full=0
async_context_mismatches=0
```

