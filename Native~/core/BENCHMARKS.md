# Native core: benchmark record

The first part of this file closes the Phase 1 proof of concept. Phase 2 starts at the heading "Phase 2: feature-equivalent native core".

Phase 1 closes the proof of concept. It records what was measured, how, on what, and what the numbers do not show. The shipping runtime still runs entirely on the managed code. Nothing here is linked into the package.

Raw runs and per-run tables are in `results/poc-final/`. Median and spread tables are in `results/poc-final/*-summary.md`.

## Environment

| Item | Value |
| --- | --- |
| Machine | Apple M2 Pro, macOS 26.5 (Darwin 25.5.0), arm64 |
| Unity | 2021.3.12f1, Apple silicon Editor |
| Rust | rustc 1.93.0, `aarch64-apple-darwin`, release profile with LTO, `codegen-units = 1`, `panic = "unwind"` |
| Native library | `libunimetry_core.dylib`, arm64, stripped with `strip -x`, 319,560 bytes |
| Mono | Unity Editor (Mono), batch mode, `-nographics` |
| IL2CPP Release | macOS arm64 player, `Il2CppCompilerConfiguration.Release`, non-development |
| IL2CPP Development | The same player built with `BuildOptions.Development`. The compiler configuration stays Release. It exists to read the Profiler's `GC.Alloc` counters |
| Runs | 5 per configuration, run one after another on an otherwise idle machine |

Each cell in the summaries is the median of 5 runs. The spread is half of (max - min) divided by the median.

## What is measured

Every row comes from the same code, `NativeCoreBench` (memory-focused rows) and `NativeCoreScenarios` (span scenarios), so Editor and players are directly comparable.

| Metric | Source |
| --- | --- |
| Time per operation | `Stopwatch` over a separate loop after warm-up, with return values accumulated so IL2CPP cannot remove the calls |
| GC.Alloc count | `ProfilerRecorder` on the `GC.Alloc` marker, calling thread only |
| GC.Alloc bytes | The `GC Allocated In Frame` counter. It is frame-wide, so it can include a few hundred bytes from other threads. The marker's own sample value is nanoseconds, not bytes |
| GC counts | `GC.CollectionCount(0/1/2)` |
| GC pause | Sum of `GC.Collect` marker samples |
| Rust allocations | A counting `#[global_allocator]` inside the dylib. Unity's own malloc is not included |
| Process memory | `task_info(MACH_TASK_BASIC_INFO)` resident size |
| Managed heap | `Profiler.GetMonoUsedSizeLong()` |

The scenario set is: span with 0, 5, and 8 baggage entries; metric attributes 0, 5, and 20; flat and 4-deep nested spans; spans across `Task.Yield`; no recorder; 1 and 4 threads; building a 32-span OTLP JSON payload in memory; and a 30 second 60 FPS loop with 100 spans per frame.

## Constraints on reading the numbers

- **IL2CPP Release has no managed allocation counters.** The `GC.Alloc` recorder is invalid there, so those cells read `-1`. Allocation counts and bytes come from the Editor and from the IL2CPP Development player. Time and GC counts come from the Release player.
- **Development player timings are not the headline.** Use it for allocation counts, bytes, and GC pause. Use the Release player for time.
- **GC pause** is measured only where the `GC.Collect` marker is available: the Editor and the Development player.
- **Frame-loop intervals include host scheduling noise.** The loop sleeps and spins toward each 16.667 ms deadline and runs in batch mode without vsync. In the native series the work per frame is about 5 µs, yet the longest interval was 20 to 43 ms in the IL2CPP runs and up to 270 ms once in the Editor. That is the machine, not telemetry. Compare `work_*` columns between series. Treat `interval_*` maxima as an upper bound on environment noise.
- **C# span timings are noisy on IL2CPP** because the cost is dominated by allocation and the garbage collector. The same code can differ by tens of percent between rows and runs. Use the allocation counts for conclusions about cost.
- **Shared counter id is the worst case.** The 4-thread counter rows all hit one counter id. Different ids and sharded counters were not measured yet.
- **Export is CPU only.** `export_traces32` builds the OTLP JSON in memory. It excludes sockets, the persistent queue, retry, and compression.
- **No sampling mechanism exists in the managed runtime.** The "no recorder" rows show that skipping the recorder does not avoid the `PendingExport` allocation.
- **Thread rows carry thread creation cost.** About 1 to 4 KB of managed allocation in the thread rows is `Thread` objects.
- **Not measured:** WebGL, iOS, Android, Windows, opentelemetry-rust, tokio, real network export, and a real game workload.

## Results (median of 5)

### Native versus managed, single thread, per operation

| Path | Editor Mono | IL2CPP Release |
| --- | --- | --- |
| native nop (FFI call) | 28 ns | 2 ns |
| native counter | 32 ns | 7 ns |
| C# counter | 424 ns | 95 ns |
| native span begin+end | 75 ns | 43 ns |
| C# span, no attributes | 15.5 to 22.1 µs depending on the row | 6.3 to 7.0 µs depending on the row |
| Empty-name `UnimetryTrace.Start` | 29 ns | 8 ns |

Rust allocations on every native row: 0 allocations, 0 bytes. Managed allocation on native rows: 0.

### Managed allocation per span (Editor Mono and IL2CPP Development)

| Scenario | Editor Mono | IL2CPP Development |
| --- | --- | --- |
| Span, no attributes | 49 allocs, 2,296 B | 45 allocs, 2,124 B |
| Baggage 5 | 56 allocs, 2,804 B | 52 allocs, 2,636 B |
| Baggage 8 | 58 allocs, 3,084 B | 54 allocs, 2,916 B |
| 4-deep nested, per span | 32.5 allocs, 1,666 B | 29.3 allocs, 1,535 B |
| No recorder | 49 allocs, 2,296 B | 45 allocs, 2,124 B |
| Recorder discards | 49 allocs, 2,296 B | 45 allocs, 2,124 B |
| Not initialized, public API | 49 allocs, 2,296 B | 45 allocs, 2,124 B |
| Empty name | 0 | 0 |
| Sync span pair (2 spans) | 3,761 B | 3,471 B |
| Async span pair (`Task.Yield`) | 4,159 B | 3,869 B |
| 32-span OTLP JSON batch | 567 allocs, 66.6 KB | 567 allocs, 68.5 KB |

Async context mismatches (wrong trace id or parent after `await`): 0 in every run.

### Metric attributes, per `AddCounter`, no managed allocation

| Attributes | Editor Mono | IL2CPP Release |
| --- | --- | --- |
| 0 | 412 ns | 73 ns |
| 5 | 1,993 ns | 308 ns |
| 20 | 15,030 ns | 2,428 ns |

### Threads, wall time divided by total operations

| Row | Editor 1 thread | Editor 4 threads | IL2CPP 1 thread | IL2CPP 4 threads |
| --- | --- | --- | --- | --- |
| C# span | 15,955 ns | 18,978 ns | 6,933 ns | 14,955 ns |
| C# counter, locked | 386 ns | 1,360 ns | 73 ns | 236 ns |
| native counter, one id | 31 ns | 124 ns | 5 ns | 43 ns |
| native span | 71 ns | 144 ns | 37 ns | 126 ns |

For every row the 4-thread time per operation is higher than the 1-thread time, so total throughput with 4 threads is lower than with 1 thread.

### 60 FPS, 30 seconds, 100 spans per frame (IL2CPP Release, 5 runs)

| Series | work p50 | work p99 | Frames over 16.7 ms of work | GC gen0 in 30 s |
| --- | --- | --- | --- | --- |
| C# spans | 857 µs | 5,433 µs (4.4 to 7.6 ms across runs) | 1 to 7 per run | 5,149 to 5,498 per run |
| Native spans | 5 µs | 11 µs (10 to 45 µs across runs) | 0 | 0 |

Memory during the long runs, checked in all 30 series: Rust live bytes stayed at 27,868 (27,869 in the Editor), which is the registration data. The managed heap ended within about 1 MB of where it started in the Editor and within 20 KB in the players, and the resident size fell over each series. There was no upward trend.

## Position against the Phase 5 targets (IL2CPP Release)

| Target | Native PoC | Current C# path |
| --- | --- | --- |
| Counter at most 50 ns | 7 ns, met | 95 ns, not met |
| Span at most 500 ns | 43 ns, met | 6.6 µs, not met |
| Unrecorded span at most 50 ns | not built (empty-name call is 8 ns) | 6.8 µs, not met |
| 100 spans/frame p99 at most 100 µs | 11 µs, met | 5.4 ms, not met |
| Hot path managed allocation 0 | 0, met | 2.1 KB per span, not met |
| Hot path native allocation 0 | 0, met | not applicable |
| 4-thread throughput at least 1-thread | not met (shared counter 8.6x slower per op, span 3.4x) | not met |

The PoC does not store span attributes, events, status, or a name table beyond the registered id, and it has no exporter. The numbers above are for the record path only.

## Rerunning

Prerequisites: the dylib from `Native~/core/build.sh`, Unity 2021.3.12f1 (override with `UNITY` or `UNITY_VERSION`), and `python3`. For IL2CPP, the Mac IL2CPP module. Close any Unity instance that has the sample project open. Leave the machine idle while a run is in progress.

```
Native~/core/build.sh
Native~/core/bench/run-editor.sh 5 my-label
Native~/core/bench/build-il2cpp.sh
Native~/core/bench/run-player.sh 5 my-label
Native~/core/bench/build-il2cpp.sh --development
Native~/core/bench/run-player.sh 5 my-label --development
```

Each script writes one raw text file per run and a `*-summary.md` with the median and spread under `Native~/core/results/my-label/`. `build-il2cpp.sh` restores `ProjectSettings.asset` after the build because Unity leaves the scripting backend set there.

### macOS 26 SDK and Unity 2021.3 IL2CPP

With the macOS 26 SDK, IL2CPP's bundled zlib fails to compile because `zutil.h` defines `fdopen(fd, mode)` as `NULL` on Apple targets, which breaks the SDK's `stdio.h`. The numbers here were built with a temporary one-line change in the Unity installation, in `Unity.app/Contents/il2cpp/external/zlib/zutil.h`: wrap the `#define fdopen(fd,mode) NULL` that sits under `defined(MACOS) || defined(TARGET_OS_MAC)` in `#if !defined(__APPLE__)`. Back the file up first and restore it right after the build, otherwise the next build recompiles zlib against the patched header. The scripts do not edit the Unity installation.

---

# Phase 2: feature-equivalent native core

Phase 2 builds the metrics, spans, tracing, sampling, baggage, and log paths that the managed runtime has, behind the same C# shapes, and fixes the multithread contention that Phase 1 showed. The shipping runtime is still not switched to the native core. The exporter, the persistent queue, and the network code are out of scope.

Raw runs and per-run tables are in `results/phase2-il2cpp/` (Release and Development), `results/phase2-il2cpp-nodrain/`, `results/phase2-editor/`, and the Rust-only studies in `results/phase2/`. Every `*-summary.md` is the median of 5 runs with the spread.

## How the numbers were checked

An optimization that drops records would look fast. Each Phase 2 run therefore verifies its own output: 141 checks per run. Per metric row: counter, up/down, gauge last value, histogram count, buckets, bucket total and sum, and the dynamic-attribute rows, each against the expected value after summing all shards. Per span group: started equals ended, no live slots left, popped plus dropped equals ended, no invalid ends. Counter totals during concurrent snapshots, and `async_context_mismatches_native=0`. All 20 runs (5 each of Editor, IL2CPP Release, IL2CPP Development, and the no-drain variant) report 0 failed checks. `NativeCore_Phase2Benchmark` asserts `verify_failures=0`.

Where a row can legitimately lose data it says so: spans dropped because a queue was full are counted (`dropped_queue`), and the checks require `popped + dropped = ended`. Histogram records dropped on cell contention are counted too (`histogram_drops`, 0 in every run).

## What each target measures

Steady hot path means: after initialization and registration, with preregistered ids or explicit span contexts. Dynamic strings, unregistered attributes, init, and registration are separate rows.

## Results against the targets (IL2CPP Release, median of 5, Apple M2 Pro)

| Target | Result | Status |
| --- | --- | --- |
| Counter at most 50 ns | 6 ns (preregistered id); up/down 6, gauge 5, histogram 7 | met |
| Span at most 500 ns | explicit-context API 101 to 143 ns (plain, nested 4, baggage 5 and 8); ambient (`AsyncLocal`) API about 1.0 µs | met for the explicit API, not met for the ambient API |
| Unsampled span at most 50 ns | 25 ns (explicit); child of an unsampled parent 13 ns; ambient API 886 ns | met for the explicit API, not met for the ambient API |
| 100 spans per frame p99 at most 100 µs | no concurrent consumer: p50 9 µs, p99 60 µs; with a consumer thread polling every 1 ms: p50 9 µs, p99 488 µs (294 µs in Development) | met without a consumer, not met with one |
| Managed allocation 0 in steady hot path | 0 for preregistered metrics, explicit spans, unsampled explicit spans, logs; the ambient span API allocates 7 times and 512 B per span | met for those paths, not met for the ambient API |
| Native allocation 0 in steady hot path | 0 allocations, 0 bytes on every row | met |
| 4-thread total throughput at least 1 thread | counter 5 to 1 ns/op, histogram 7 to 1, span 120 to 33, unsampled 28 to 8; cross-thread end 119 to 203 ns/op | met, except cross-thread end |

For reference, the managed path on the same player: counter 73 ns, span about 5.8 to 6.7 µs, 21,000 to 22,500 allocations per 1,000 spans.

### Metrics, per call, IL2CPP Release

| Case | Native | C# `MetricBuffer` |
| --- | --- | --- |
| Preregistered id | 5 to 7 ns, 0 allocations | not available |
| Dynamic, 0 attributes | 129 ns | 73 ns |
| Dynamic, 5 attributes | 653 ns | 314 ns |
| Dynamic, 20 attributes | 2.55 µs | 2.50 µs |
| 5 attributes through `NativeMetricAdapter` | 654 ns | |
| 1 attribute, 16 rotating values | 247 ns | |
| 1 attribute, a new string each call | 392 ns plus the string (109 gen0 collections in the run) | |

The dynamic-attribute path is slower than the C# path for 0 and 5 attributes. It hashes and sorts on every call and crosses the FFI with UTF-8 conversion. Callers on hot paths should resolve the series once and record by id. The cardinality limit and the attribute rules (trim, blank key dropped, last duplicate wins, sorted by key) are the same as `MetricBuffer`; `NativeCoreEquivalenceTests` compares results from both sides over randomized inputs.

### Threads, wall time per operation over all threads, IL2CPP Release

| Row | 1 | 2 | 4 | 8 |
| --- | --- | --- | --- | --- |
| counter, same id | 5 | 2 | 1 | 1 |
| counter, different ids | 5 | 2 | 1 | 1 |
| histogram, same id | 7 | 3 | 1 | 1 |
| counter while another thread takes snapshots | 6 | 3 | 1 | 1 |
| span start and end | 120 | 54 | 33 | 21 |
| unsampled span | 28 | 15 | 8 | 8 |
| cross-thread end (includes the harness handoff queue: 15, 114, 87, 83) | 119 | 174 | 203 | 167 |

Rows at 1 ns are at the timer's resolution. Phase 1 had the 4-thread counter at 43 ns/op and the span at 126 ns/op, both slower than one thread.

### Logs, IL2CPP Release

| Row | Time |
| --- | --- |
| UTF-16 ASCII 16 / 128 / 512 chars | 83 / 64 / 123 ns (spread up to ±160% on the short rows) |
| UTF-8 ASCII 16 / 128 / 512 bytes | 86 / 90 / 199 ns |
| Japanese 128 chars, UTF-16 / UTF-8 | 561 / 469 ns |
| `NativeLogForwarder` ASCII 128 (clock, severity, trace and span ids) | 77 ns |
| emit then pop, ASCII 128 | 143 ns |

All log rows allocate 0 managed bytes and 0 native bytes. Messages longer than `LogMaxMessageBytes` are truncated at a character boundary and counted in `logs_truncated`; a full ring drops the record and counts it. Capture of Unity logs and exceptions stays in C#.

### Editor Mono, for the record

Counter 30 ns, explicit span 151 ns, unsampled 77 ns, ambient span 2.2 µs, C# span 14.8 to 17.9 µs. Mono's timings are not the headline; see the IL2CPP rows. `GC.GetAllocatedBytesForCurrentThread` returns 0 in this Mono, so the managed allocation probe uses the Profiler's `GC.Alloc` marker.

## Phase 1 to Phase 2

| Area | Phase 1 | Phase 2 |
| --- | --- | --- |
| Counter storage | one atomic per id | sharded cells, 128-byte padded, shard picked from a per-thread ordinal; aggregated at collect with no loss or double count |
| Counter, 4 threads, one id | 43 ns/op (8.6x one thread) | 1 ns/op |
| Counter shared-atomic study (Rust only) | 141 ns at 4 threads, 447 ns at 8 | 5.4 and 6.1 ns with padding; adjacent shards without padding 73 and 348 ns (false sharing) |
| Histograms | none | 15 OTel bounds, 16 buckets, try-lock cell with a counted drop |
| Attributes | none | interned series, keyed 128-bit hash, cardinality limit, same rules as C# |
| Span slots | one table of 1024 | per-shard preallocated slots, handle = epoch, shard, slot, generation; stale, double, and invalid ends are rejected; slot exhaustion returns an error and never blocks |
| Span record | begin and end | ids, parent, timestamps, name id, baggage, status, sampled flag |
| Span, 4 threads | 126 ns/op | 33 ns/op |
| Sampling | none | AlwaysOn, AlwaysOff, ratio, three ParentBased variants; unsampled spans still carry trace context |
| Logs | none | per-shard ring, UTF-16 and UTF-8 entry, ASCII fast path |
| Managed side | probe wrappers | typed API, explicit-context span API, ambient context with `AsyncLocal`, W3C `traceparent` parse and format |
| Span time | 43 ns | 101 to 143 ns, because the record now holds ids, timestamps, and a queue push |
| 100 spans per frame, p50 | 5 µs | 9 µs |

## Decision: OpenTelemetry Rust SDK on the hot path, or own hot path

`compare/` (a separate crate; `cargo run --release`) runs `opentelemetry_sdk` 0.33.1 and the engine in one process with one counting allocator, both called as Rust with no FFI. The full table is `results/phase2/otel-sdk-comparison-apple-m2-pro.md`. The SDK side uses the default aggregation, an in-memory exporter with a 1 hour reader interval, and a batch span processor into an exporter that counts and discards.

| Aspect | A: SDK on the hot path | B: own hot path, convert in the background |
| --- | --- | --- |
| Counter, no attributes, 1 thread | 4 ns | 5 ns |
| Counter, 5 attributes, 1 thread | 122 to 134 ns | 6 ns by series id; 369 ns looked up each call |
| Counter, no attributes, 2 / 4 / 8 threads, ns/op | 33 / 57 / 52 | 2.8 / 5.3 / 1.1 |
| Counter, 5 attributes, 8 threads | 300 ns/op | 68 ns/op looked up, about 1 ns by id |
| Sampled span, 1 thread | 100 ns | 104 ns |
| Sampled span, 2 / 4 / 8 threads | 207 / 235 / 228 ns/op | 60 / 34 / 28 ns/op |
| Unsampled span, 1 thread | 42 ns | 20 ns |
| Allocations on the hot path | 0 in the steady state | 0 |
| Spans delivered at 4 threads (compare harness) | 3,999,556 of 4,000,000 | 1,397,465 of 4,000,000; the rest were dropped and counted because one consumer cannot keep up with producers that are 7x faster |
| Idle heap | 1.08 MB | 1.79 MB (preallocated and bounded; 64 MiB cap) |
| Heap for 1,000 attribute sets | 236 KB, grows with use | 3.8 MB, fixed |
| Dependencies | opentelemetry and opentelemetry_sdk and their trees (about 35 crates in `cargo tree` for `compare/`) | none beyond `std`, `csbindgen` at build time |
| Spec coverage | full API and SDK, views, exemplars, resource, propagators | only what the managed runtime offers today |
| Maintenance | upstream tracks the spec | ours; every change is ours to keep equivalent |

Decision: B for the hot path, with the SDK reserved for the background side later. Reasons, in order of weight:

1. Contention. The SDK counter with no attributes goes from 5 ns per call at one thread to 33, 57, and 52 ns per call at 2, 4, and 8 threads, which is 11 to 47 times slower than the sharded counter. That is the problem Phase 2 set out to fix.
2. The hot path in Unity is a P/Invoke from C#. An SDK `Span` is a Rust object bound to a `Context` and cannot be held by C# as a plain value, so a handle table is needed anyway. At that point the SDK adds cost without removing the table.
3. The steady-state cost is similar at one thread (4 vs 5 ns, 100 vs 104 ns). The SDK is not the faster option anywhere except attribute lookups (122 ns vs 369 ns), and the preregistered path removes that case.
4. The SDK would still be the right thing to build the OTLP payload from: finished spans and metric points can be converted into SDK data types or `opentelemetry-proto` messages on a background thread, which keeps spec compliance without paying for it on the hot path. That belongs to the exporter phase.

What B costs: the dynamic attribute lookup is 3 times slower than the SDK's (369 vs 122 ns) because it hashes and sorts on every call. The SDK does not need a shard-to-consumer queue, so it also delivers every span at 4 threads; B drops spans when one consumer cannot keep up. Both are listed under unmet targets.

## Targets not met, with cause and plan

| Target | Cause | Plan |
| --- | --- | --- |
| Ambient span API at most 500 ns with 0 managed allocation | `AsyncLocal<T>.Value` set and restore creates a new `ExecutionContext` and value map each time: 7 allocations, 512 B per span | The explicit-context API (`StartSpan(nameId, in parent, out started)`) meets the targets today. Plan: a thread-static fast path for synchronous nesting, with `AsyncLocal` used only when a span crosses an `await` (captured through an explicit API), then measure again |
| Unsampled ambient span at most 50 ns, 0 allocation | The same `AsyncLocal` cost; unsampled spans must still be visible to children for `ParentBased` | The same plan |
| 100 spans per frame p99 at most 100 µs with a consumer thread | With no consumer p99 is 60 µs; with a thread that wakes every 1 ms and pops spans, p99 is 488 µs and the number of frames over 100 µs rises (Editor diagnosis: 51 of 1,800 frames against 21). Spans are not lost. The cause is not proven: it correlates with the consumer's activity, and the work per frame is only 9 µs, so the stalls look like host scheduling and cache-line movement between cores rather than code on the path | Add a batch pop (one FFI call per N spans) and a signal-based consumer wake so the consumer touches the queues less often; try lower thread QoS for the consumer; measure on a device with real exporter cadence before changing the design |
| 4-thread cross-thread end at least 1 thread | 87 ns of the 203 ns is the harness's own `ConcurrentQueue` handoff (15 ns at one thread); the native part is 116 ns against 104 ns at one thread | Treated as a harness limit. Replace the handoff with a preallocated ring in the benchmark to confirm |
| Spans delivered under 2 or more fast producers and one slow consumer | The span queue is bounded and never blocks, so a consumer that pops one record per FFI call falls behind and drops are counted. Every thread runs back to back with no frame pacing here. Dropped of started, Release runs 1 to 5: 2 threads 4 to 13%, 4 threads 51 to 71%, 8 threads about 80% | Batch pop. Capacity is configurable (`SpanQueuePerShard`) and bounded by the memory cap |
| Histogram records never dropped | A cell is a try-lock with 128 spins and then a counted drop. No drop was seen in any run | Keep the counter and watch `histogram_drops` in the exporter phase |

## Differences from the C# runtime

- An `Int` and a `Long` attribute with the same value form one series in the native core; the C# buffer keeps them as separate series.
- `FormatTraceParent` follows the sampled bit (`-01` or `-00`); C# always writes `-01`.
- `Activity` bridging is not ported.
- The span-name table holds 1,024 names; after that, new names map to a reserved "(overflow)" id, and an unregistered name costs a native registration call.
- Trace and span ids and baggage ids are not cryptographic. Each thread seeds a fast generator once from the operating system's randomness.
- Truncation limits count bytes at a character boundary; the managed side counts chars.
- Engines are kept per distinct `Config` (limit 32, never freed), so an old handle from before `Init` or `Shutdown` is rejected by its epoch but the memory of earlier configs stays until the process exits.

## Constraints on reading these numbers

- One machine (Apple M2 Pro, macOS 26.5). Mobile and Windows are not measured.
- IL2CPP Release reports `-1` for managed allocation. Allocation counts come from the Editor and the Development player.
- Thread rows are wall time over all threads; at 4 and 8 threads many rows read 1 ns because of the timer resolution. Use the table for the trend.
- Frame-loop maxima and intervals are host scheduling noise (up to 35 ms in `interval_max`); use `work_p50` and `work_p99` and the `frame_slow` rows for comparison.
- Span counts under multithread rows include the benchmark's own consumer; the `popped` and `dropped_queue` values are in each summary.
- `HotPathAllocationTests` in the Editor are vacuous for managed allocation on Mono arm64 (the API returns 0); the profiler-marker probe in `NativeCore.ManagedAllocationProbe` is the real check and `Span_WithoutARecorderDoesNotBuildAnExport` uses it.
- The comparison with the OpenTelemetry SDK is Rust against Rust, so it leaves out P/Invoke cost on both sides.

## Rerunning Phase 2

```
Native~/core/build.sh
TESTS=NativeCore_Phase2Benchmark Native~/core/bench/run-editor.sh 5 my-label
Native~/core/bench/build-il2cpp.sh
BENCH_MODE=phase2 Native~/core/bench/run-player.sh 5 my-label
Native~/core/bench/build-il2cpp.sh --development
BENCH_MODE=phase2 Native~/core/bench/run-player.sh 5 my-label --development
cd Native~/core/compare && cargo run --release
```

`BENCH_MODE` (players only) takes `phase2`, `scenarios`, `memory`, or `all`; the Editor script takes a `TESTS` filter. `UNIMETRY_BENCH_NO_DRAIN=1` runs the span groups without a consumer thread (used for the frame-loop diagnosis). The macOS 26 SDK note above applies to the IL2CPP builds.
