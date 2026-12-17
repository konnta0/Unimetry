   Compiling unimetry-core v0.1.0 (<home>/ghq/github.com/konnta0/unimetry/native/core)
    Finished `release` profile [optimized] target(s) in 8.23s
     Running `target/release/examples/contention`
ns per operation as seen by the slowest thread (median of 5 runs, 2000000 ops per thread)

### Counter add, one shared id: cell layout

| variant | 1 thread | 2 threads | 4 threads | 8 threads |
|---|---:|---:|---:|---:|
| one shared atomic (phase 1) | 5.3 | 14.2 | 141.2 | 446.7 |
| 8 shards, adjacent in memory (false sharing) | 5.4 | 20.7 | 72.9 | 347.6 |
| 8 shards, 128-byte padded | 5.3 | 5.3 | 5.4 | 6.1 |

### Counter add through the engine

| variant | 1 thread | 2 threads | 4 threads | 8 threads |
|---|---:|---:|---:|---:|
| 1 shard, same id | 5.7 | 28.3 | 215.6 | 548.5 |
| 8 shards, same id | 5.8 | 5.9 | 5.8 | 8.8 |
| 8 shards, different ids | 5.8 | 5.8 | 5.8 | 8.5 |

### Histogram record through the engine

| variant | 1 thread | 2 threads | 4 threads | 8 threads |
|---|---:|---:|---:|---:|
| 1 shard, same id | 6.0 | 140.5 | 567.7 | 1862.5 |
| 8 shards, same id | 6.0 | 6.0 | 6.2 | 12.1 |
| 8 shards, different ids | 6.0 | 6.0 | 6.0 | 9.7 |

### Span start + end through the engine (a consumer drains the queues)

| variant | 1 thread | 2 threads | 4 threads | 8 threads |
|---|---:|---:|---:|---:|
| 1 shard | 117.4 | 438.6 | 1160.7 | 2820.5 |
| 8 shards | 136.2 | 144.0 | 136.5 | 170.6 |

### Span start + end, not sampled

| variant | 1 thread | 2 threads | 4 threads | 8 threads |
|---|---:|---:|---:|---:|
| 8 shards, always off | 24.0 | 29.9 | 42.5 | 60.4 |
