   Compiling unimetry-compare v0.1.0 (<home>/ghq/github.com/konnta0/unimetry/native/core/compare)
    Finished `release` profile [optimized] target(s) in 10.78s
     Running `target/release/unimetry-compare`
# OpenTelemetry Rust SDK versus unimetry-core hot path

opentelemetry_sdk 0.33.1, release build, median of 5 runs. Both sides are called as Rust, with no FFI.

## Heap after setup (default settings)

| | live heap bytes |
| --- | ---: |
| SDK meter + tracer provider (batch processor queue 2048) | 1079612 |
| unimetry-core default engine (8 shards) | 1791616 |

## Metrics, one thread

| case | SDK ns | SDK allocs/op | ours ns | ours allocs/op | SDK/ours |
| --- | ---: | ---: | ---: | ---: | ---: |
| counter, no attributes | 4 | 0.00 | 5 | 0.00 | 0.8x |
| counter, 5 attributes (prebuilt) | 122 | 0.00 | 369 | 0.00 | 0.3x |
| counter, 5 attributes (built each call) | 134 | 0.00 | 392 | 0.00 | 0.3x |
| counter, 5 attributes (series id from registration) | 122 | 0.00 | 6 | 0.00 | 22.2x |
| histogram, 5 attributes (looked up each call) | 130 | 0.00 | 368 | 0.00 | 0.4x |
| histogram, 5 attributes (series id from registration) | 128 | 0.00 | 6 | 0.00 | 21.2x |

`ours` rows: "series id" rows record into a series resolved once at registration (the preregistered path); "looked up" and "built" rows hash and sort the attribute set on every call. The SDK always resolves the attribute set on every call.

## Spans, one thread (start + end)

| case | SDK ns | SDK allocs/op | ours ns | ours allocs/op | SDK/ours |
| --- | ---: | ---: | ---: | ---: | ---: |
| sampled span | 100 | 0.00 | 104 | 0.00 | 1.0x |
| unsampled span (AlwaysOff) | 42 | 0.00 | 20 | 0.00 | 2.0x |

## Threads, wall nanoseconds per operation over all threads (lower is better)

| case | threads | SDK ns/op | ours ns/op | SDK/ours |
| --- | ---: | ---: | ---: | ---: |
| counter, no attributes | 1 | 5.2 | 6.4 | 0.8x |
| counter, no attributes | 2 | 33.6 | 2.8 | 12.2x |
| counter, no attributes | 4 | 57.0 | 5.3 | 10.8x |
| counter, no attributes | 8 | 52.0 | 1.1 | 47.3x |
| counter, 5 attributes | 1 | 133.2 | 399.8 | 0.3x |
| counter, 5 attributes | 2 | 103.6 | 184.9 | 0.6x |
| counter, 5 attributes | 4 | 155.9 | 92.7 | 1.7x |
| counter, 5 attributes | 8 | 299.7 | 67.9 | 4.4x |
| sampled span | 1 | 104.4 | 128.9 | 0.8x |
| sampled span | 2 | 207.0 | 60.5 | 3.4x |
| sampled span | 4 | 235.1 | 34.2 | 6.9x |
| sampled span | 8 | 228.3 | 27.7 | 8.2x |

## Spans that actually arrived

The throughput rows above are only fair if both sides keep the data. Each thread starts 200000 spans in each of the 5 runs, then waits for the pipeline to finish.

| threads | started | SDK exported | SDK lost | ours popped | ours dropped (queue+slots) |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 1000000 | 1000000 | 0 | 1000000 | 0 |
| 4 | 4000000 | 3999556 | 444 | 1397465 | 2602535 |

## Memory for many attribute sets (counter)

| distinct attribute sets | SDK live heap bytes | ours live heap bytes |
| ---: | ---: | ---: |
| 100 | 150037 | 3793813 |
| 1000 | 236437 | 3776172 |
