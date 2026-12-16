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

The PoC does not store span attributes or events beyond status and the registered name id. An optional exporter exists (Phase 4/5); the Phase 1/2 numbers above are for the record path with the exporter off.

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

Raw runs and per-run tables are in two rounds. Round 1 (`results/phase2-il2cpp/`, `phase2-il2cpp-nodrain/`, `phase2-editor/`) was the first complete run. Round 2 (`results/phase2r2-il2cpp/` with Release and Development, `phase2r2-il2cpp-nodrain/`, `phase2r2-editor/`) re-ran everything after the bounded-producer, batch-pop, and latency/loss changes described under "Supplementary requirements". The tables below use round 2 unless they say otherwise; round 1 stays as recorded. The Phase 1 baseline in `results/poc-final/` is untouched. Rust-only studies are in `results/phase2/`. Every `*-summary.md` is the median of 5 runs with the spread.

## How the numbers were checked

An optimization that drops records would look fast. Each Phase 2 run therefore verifies its own output: 141 checks per run in round 1, 209 in round 2 (the added ones check recorded plus dropped equals attempted on the latency rows, and that no metric was dropped). Per metric row: counter, up/down, gauge last value, histogram count, buckets, bucket total and sum, and the dynamic-attribute rows, each against the expected value after summing all shards. Per span group: started equals ended, no live slots left, popped plus dropped equals ended, no invalid ends. Counter totals during concurrent snapshots, and `async_context_mismatches_native=0`. All 20 runs of round 1 and all 20 runs of round 2 (5 each of Editor, IL2CPP Release, IL2CPP Development, and the no-drain variant) report 0 failed checks. `NativeCore_Phase2Benchmark` asserts `verify_failures=0`.

Where a row can legitimately lose data it says so: spans dropped because a queue was full are counted (`dropped_queue`), and the checks require `popped + dropped = ended`. Histogram records dropped on cell contention are counted too (`histogram_drops`), and so are counter updates that gave up (`metric_drops`). Both are 0 in every run of both rounds.

A row that dropped spans is marked lossy and does not count towards a target. See "Supplementary requirements" item 9.

## What each target measures

Steady hot path means: after initialization and registration, with preregistered ids or explicit span contexts. Dynamic strings, unregistered attributes, init, and registration are separate rows.

## Results against the targets (IL2CPP Release, median of 5, Apple M2 Pro)

| Target | Result | Status |
| --- | --- | --- |
| Counter at most 50 ns | 6 ns (preregistered id); up/down 6, gauge 5, histogram 7 | met |
| Span at most 500 ns | explicit-context API 113 to 137 ns; ambient Sync (thread-static + frame pool) 301 ns; ambient Async (`AsyncLocal`) 1.7 µs | met for explicit and ambient Sync; not met for ambient Async |
| Unsampled span at most 50 ns | 20 ns (explicit); ambient Sync 93 ns (0 alloc); ambient Async still ~1 µs | met for explicit; ambient Sync meets 0 alloc but not 50 ns; ambient Async not met |
| 100 spans per frame p99 at most 100 µs | with the consumer thread polling every 1 ms and popping in batches of up to 128: p50 9 µs, p99 21 µs (19 µs in Development), no span dropped; round 1 with one pop per FFI call had p99 488 µs. p99.9 is 1.2 to 6 ms and the maximum 9 to 21 ms, the same order as with no consumer (3.2 ms, 8 ms) and as the C# row (27 ms), so those tails are host scheduling | met at p99; p99.9 and max are not met and not caused by the consumer |
| Managed allocation 0 in steady hot path | 0 for preregistered metrics, explicit spans, unsampled explicit/ambient Sync, logs; ambient Async still allocates (~1 KB/span) | met except ambient Async |
| Native allocation 0 in steady hot path | 0 allocations, 0 bytes on every row | met |
| 4-thread total throughput at least 1 thread | counter 5 to 1 ns/op, histogram 7 to 1, unsampled span 21 to 8, all lossless. Sampled span 110 to 31 ns/op as issued, but 41% of the spans were dropped at 4 threads (see below), so it is counted by delivered spans: 110 to 56 ns per delivered span. Cross-thread end 152 to 180 ns/op | met for counter, histogram, unsampled; met for sampled spans only by delivered count, and the producers outrun the consumer; not met for cross-thread end |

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
| span start and end, as issued | 110 | 60 | 31 | 20 |
| same, dropped of started (median) | 0% | 2% | 41% | 72% |
| same, per span delivered to the consumer | 110 | 60 | 56 | 69 |
| unsampled span | 21 | 10 | 8 | 6 |
| cross-thread end (includes the harness handoff queue: 14, 110, 73, 71) | 152 | 154 | 180 | 143 |

Rows at 1 ns are at the timer's resolution. Phase 1 had the 4-thread counter at 43 ns/op and the span at 126 ns/op, both slower than one thread.

The sampled span rows at 4 and 8 threads lose spans. Every thread runs back to back with no frame pacing, so the producers together make 50 to 130 million spans per second, which no consumer reads at that rate. The queue is bounded and the producer never waits, so the overflow is dropped and counted. The "per span delivered" row divides the time by what the consumer actually received; even by that count 2, 4, and 8 threads cost no more per span than one thread. With one pop per FFI call (`p2_threads*_span_singlepop_native`) the drop at 4 and 8 threads was 67% and 81%, so batch pop removed about a third of the loss and did not remove it. At the real rate, 100 spans per frame at 60 fps, no span was dropped (366,000 of 366,000 delivered).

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
| Ambient Sync span at most 500 ns with 0 managed allocation | Done in Phase 3: thread-static stack + frame pool. IL2CPP Release 301 ns, 0 alloc (`results/phase3-ambient/`). Default `Start` is Sync | Met |
| Unsampled ambient Sync at most 50 ns, 0 allocation | 0 alloc met (93 ns). Remains above 50 ns because the ambient wrapper still crosses FFI and maintains the frame stack; explicit AlwaysOff is 20 ns | 0 alloc met; 50 ns not met. Further cuts are optional |
| Ambient Async span (`AmbientFlow.Async`) | Still uses `AsyncLocal`; 1.7 µs and ~1 KB/span | Use only across `await`. Not a steady hot-path target |
| 100 spans per frame p99 at most 100 µs with a consumer thread | Round 1 (one pop per FFI call, polling every 1 ms) gave p99 488 µs. Round 2 pops up to 128 spans per call and gives p99 21 µs, 0 dropped. The consumer's FFI traffic was the likely cause, but the batch change was made together with the bounded-producer changes and the two were not separated | Met at p99. p99.9 (1.2 to 6 ms) and max (9 to 21 ms) match the no-consumer and C# rows, which points at host scheduling and was not tested further. Plan: signal-based consumer wake and lower thread QoS, measured on a device with a real exporter cadence |
| 4-thread cross-thread end at least 1 thread | 87 ns of the 203 ns is the harness's own `ConcurrentQueue` handoff (15 ns at one thread); the native part is 116 ns against 104 ns at one thread | Treated as a harness limit. Replace the handoff with a preallocated ring in the benchmark to confirm |
| Spans delivered under 2 or more fast producers and one consumer | The span queue is bounded and never blocks. One consumer cannot read 100 million spans per second. Dropped of started, Release, round 2, median (min to max): 2 threads 2% (0 to 8), 4 threads 41% (34 to 54), 8 threads 72% (67 to 78). Round 1 with one record per pop: 4% to 13%, 51% to 71%, about 80%. Batch pop helped (single pop in round 2: 3%, 67%, 81%) and did not fix it | The drop is the designed outcome of a bounded queue. Options for Phase 3: a consumer per shard group, a larger `SpanQueuePerShard`, a drain that does less per span. None of this is needed at 6,000 spans per second |
| Histogram records never dropped | A cell is a try-lock with 128 spins and then a counted drop. No drop was seen in any run | Keep the counter and watch `histogram_drops` in the exporter phase |

## Supplementary requirements

Nine requirements were added to the Phase 2 plan after it was written. This section answers each one with what was built, what was measured, and what was not.

### 1. Equivalence first, and room to grow

Phase 2 ports what the C# runtime has, plus sampling. Span attributes, events, and links are not built. Where they would attach:

- The finished-span record carries a 32-bit `flags` word of which 3 bits are used (sampled, remote parent, has parent). Attributes, events, and links can be side tables keyed by span id, the way baggage already is, so the hot record does not grow for spans that do not use them.
- The queue cell is `[AtomicU64; 8]` (64 bytes) and is packed and unpacked in one place in `spans.rs`; widening it is a local change plus an ABI version bump, and costs queue memory in proportion.
- The ABI is versioned (`ABI_VERSION = 3` now); new fields are appended to `StatsRaw` and the finished-span struct, never reordered.

### 2. Fixed-length strings: measured, not assumed

`examples/strings.rs` (run `cargo run --release --example strings`) compares fixed slots (128 to 1024 bytes), an arena, a hybrid of 48 inline bytes plus an arena, and interning. One writing thread, a 256 KiB budget per shard, median of 5. Full tables: `results/phase2/string-storage-apple-m2-pro.md`.

| Design | repeated 25 B | templated 50 B | mixed (avg 160 B, max 2085 B) | Text lost on mixed |
| --- | ---: | ---: | ---: | ---: |
| fixed 512 | 3.8 ns | 7.7 ns | 10.3 ns | 24.8% |
| fixed 1024 | 3.9 ns | 8.0 ns | 12.3 ns | 11.7% |
| arena, limit 2048 | 4.2 ns | 7.9 ns | 13.4 ns | 0% |
| hybrid 48 inline + arena | 4.1 ns | 9.8 ns | 18.8 ns | 0% |
| intern | 13.4 ns | 34.8 ns | 77.0 ns | 0%, but 25% to 61% of lookups refused by the table limit |

Records held in 256 KiB for the same inputs: fixed 512 holds 468, arena holds 1,260 to 3,591.

Decision for Phase 2: keep the fixed stride (`log_max_message_bytes`, default 512). Time is the same as the arena for ordinary messages (within 1 ns) and the producer's reservation is one bounded step with no second allocation to fail. The cost is memory: the fixed slot wastes space on short messages and truncates long ones (counted in `logs_truncated`). Interning is rejected: it is 3 to 8 times slower and, with a bounded table, refuses new strings once the table fills. The arena is the better design if log volume or message length makes memory the problem; it needs a bounded multi-producer reservation of a variable length, which is Phase 3 work, to be done only if device measurements call for it. The study is single-threaded and per shard, so it shows storage cost and capacity, not contention.

### 3. No extra allocation on overflow

Every bounded structure drops and counts when full and allocates nothing. Tests with the counting allocator (`alloc.rs`): `queue_overflow_and_slot_exhaustion_allocate_nothing` (spans), `a_full_queue_allocates_nothing` (logs), `a_series_limit_hit_allocates_nothing` (metrics), `the_first_call_on_a_thread_allocates_nothing` (shard registration). The first call on a thread allocates 0 bytes here, so the upper bound for thread registration is 0; the Release rows report `rust_allocs=0` including the first call on each worker thread.

### 4. Bounded producer time

Lock-freedom is not the goal; a producer that finishes in a bounded number of steps is. Each loop on a recording path has a constant bound, and what happens at the bound is a counted drop or an error code, never a wait.

| Path | Bound | When the bound is hit |
| --- | --- | --- |
| Span queue push (Vyukov cell claim) | `MAX_QUEUE_ATTEMPTS` = 16 | span dropped, `dropped_queue` |
| Span slot claim | `MAX_CLAIM_PROBES` = 16 per shard | `ERR_FULL`, `dropped_full` |
| Span end and set status (state CAS) | `MAX_STATE_ATTEMPTS` = 64 | `ERR_FULL`, the span stays live and can be ended again |
| Log ring reserve | `MAX_RESERVE_ATTEMPTS` = 16 | record dropped and counted |
| Counter and gauge add (CAS) | `SUM_ATTEMPTS` = 64 | `ERR_FULL`, `metric_drops` |
| Histogram cell | `HISTOGRAM_SPINS` = 128 | `histogram_drops` |
| New series and instrument kind on the recording path | `REGISTRY_SPINS` = 256 try-lock | `ERR_FULL`, `metric_drops` |
| Series hash probe | table size (4 times `max_series`), and the table is never full | |
| Id generation | no loop (a zero id maps to 1) | |
| Registration APIs (`register_*`, `series_for`) | may take the registry lock and wait | not recording paths |

None of the bounds was reached in the steady-state rows (`metric_drops=0`, `histogram_drops=0`, `dropped_full=0` in all runs of both rounds). The 16-attempt bounds on the queue and ring only matter under heavy contention on one shard; a producer that gives up there drops one record. Tests cover queue overflow, slot exhaustion, a full log ring, the series limit, and a registry lock held by another thread (`a_new_series_gives_up_instead_of_waiting_for_a_held_registry`). The CAS retry bounds are loops over a constant and are not forced by a test.

### 5. Contention measures in the Phase 2 design

Shards (default 8, 1 to 16) with a per-thread ordinal, 128-byte padding so shards do not share cache lines, per-shard span slots, queues, and log rings, and a try-lock histogram cell. The 4-thread counter went from 43 ns/op to 1 ns/op. Tuning the shard count, the histogram layout, and the consumer is Phase 3.

### 6. SDK versus own hot path

Done in Phase 2: see "Decision: OpenTelemetry Rust SDK on the hot path, or own hot path". The exporter is Phase 4.

### 7. Native plugin load on each platform

`platform/check.sh` builds the core for each target and makes one C ABI round trip from `platform/smoke.c` (init, counter, span, stats, shutdown, ABI version check). The last run is in `results/phase2/platform-validation.txt`.

| Platform | What was verified | What was not |
| --- | --- | --- |
| macOS arm64 | `dlopen` and a full ABI round trip (PASS) | |
| iOS simulator | static link into an executable, run in the simulator, ABI round trip (PASS). The generated C# binding uses `__Internal` on iOS | |
| iOS device | the static library links into an arm64 iOS executable | no device run |
| Android arm64 | `.so` builds with Unity 2021.3's NDK r21 (needed a `libunwind` shim) and `-Wl,-z,max-page-size=16384`; LOAD alignment is 0x4000 as Android 15 requires; 38 `unimetry_` exports | not loaded on a device or an arm64 emulator (this Mac has only x86 emulator images) |
| Windows | both `msvc` and `gnu` targets compile to static libraries | not linked and not loaded here; `.github/workflows/native-core-platform.yml` (manual) builds the DLL and runs the smoke test with `LoadLibrary`. It has not been run |

Distribution (where the library goes in the package, per-architecture `.meta`, Unity Plugin Inspector settings) and the full platform matrix are Phase 6.

### 8. Sampling and the C# no-op fast path, separately from the native move

Sampling is measured on the native core only; the C# runtime has no sampler, so there is no managed number to compare. Same player, IL2CPP Release, round 2:

| Span | AlwaysOn (recorded) | AlwaysOff (unsampled) |
| --- | --- | --- |
| Explicit-context API | 113 ns | 20 ns (child of an unsampled parent: 13 ns) |
| Ambient API | 901 ns | 816 ns |

The unsampled path avoids the slot, the record, and the queue push; the ambient API is dominated by `AsyncLocal`, so sampling barely helps it.

The C# change is `TraceContext.Complete` returning early when no span recorder is set. The other no-op paths (uninitialized public API, empty name) were already cheap (8 ns). Before is the file at `75452bb` (the Phase 1 commit), after is the current one; both built into separate IL2CPP players and run in the Editor, 5 runs each, results in `results/phase2-managed-fastpath-before/` and `-after/`. `managed_span_recorder_discard` is the unchanged control path.

| Runtime | no recorder, before | no recorder, after | change | control (recorder discard), before / after |
| --- | --- | --- | --- | --- |
| IL2CPP Release, ns/op | 6,441 (±4%) | 5,657 (±30%) | -12% | 6,919 / 6,731 |
| IL2CPP Development, ns/op | 6,486 (±5%) | 5,672 (±8%) | -13% | 6,883 / 6,998 |
| Editor Mono, ns/op | 15,269 (±47%) | 12,809 (±9%) | -16% | 15,229 / 15,285 |
| IL2CPP Release, gen0 collections | 711 | 612 | -14% | 719 / 720 |
| IL2CPP Release, p50 | 4.6 µs | 3.9 µs | -15% | |

The gain is real but small, 12 to 16%, and the Release median has a wide spread (±30%) in the after run. The cost without a recorder is still about 5.7 µs and 612 gen0 collections per 20,000 spans, so the managed no-op path is not near the native 20 ns unsampled path. The native allocation counts in the Editor (262,144) hit the profiler marker's buffer limit and are not comparable; the gen0 collection counts are the allocation signal here. This does not overwrite the Phase 1 baseline.

### 9. Distribution, drops, and what counts

The Phase 2 run reports p50, p99, p99.9, max, attempted, recorded, and dropped for the latency rows (`latency name=...`), and `work_p99_us`, `work_p999_us`, and `frame_slow` for the frame loop. A row with dropped records is lossy; the summary marks how many of the 5 runs were lossy and the number does not count towards a target. Where a target was only reached because data was dropped, it is listed as not met above. This changed two earlier statements:

- The Phase 2 first-round claim that 4-thread span throughput was at least 1 thread was made on rows that dropped 51% to 71% of their spans. It now stands only by the delivered-span count, and is marked so in the target table.
- The no-drain variant (`phase2r2-il2cpp-nodrain`) has no consumer, so every one of its latency rows is lossy by construction (the queue holds 16,384 to 131,072 and the rest is dropped). Its numbers show the cost of the producer when the queue is full: p50 100 ns, the same as with a consumer. They are for the frame-loop diagnosis only.

Latency rows, IL2CPP Release, round 2 (median of 5, ns):

| Row | p50 | p99 | p99.9 | max | attempted | dropped | lossy runs |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | --- |
| counter, 1 thread | 6 | 9 | 13 | 19 | 1,280,000 | 0 | 0/5 |
| counter, 8 threads | 6 | 19 | 19 | 3,681 | 10,240,000 | 0 | 0/5 |
| sampled span, 1 thread | 100 | 200 | 300 | 11,200 | 40,000 | 0 | 0/5 |
| sampled span, 2 threads | 100 | 400 | 400 | 17,600 | 80,000 | 0 | 0/5 |
| sampled span, 4 threads | 100 | 300 | 400 | 17,400 | 160,000 | 0 (0 to 1,327) | 2/5 |
| sampled span, 8 threads | 100 | 400 | 600 | 169,000 | 320,000 | 28,032 | 4/5 |
| unsampled span, 1 thread | 25 | 38 | 38 | 513 | 320,000 | 0 | 0/5 |
| unsampled span, 8 threads | 25 | 75 | 125 | 22,900 | 2,560,000 | 0 | 0/5 |

p50 and p99 come from batches (counter 32 per timer read, unsampled span 8, span 1), so they are per-operation averages inside a batch; the timer resolution is 100 ns for the span rows (their p50 reads exactly 100). The maxima are single host-scheduling stalls of microseconds to milliseconds and are not code paths; the C# span row has the same kind of maximum.

### Phase 3 and Phase 6 scope

- Phase 3 (in progress): thread-static ambient Sync path done (see above). Still open: shard-count / histogram fine-tuning, signal-based consumer (frame p99 already met with batch pop), arena logs if device memory demands it, dynamic-attribute path faster than C#, unsampled ambient ≤50 ns.
- Phase 4: exporter. Phase 6: full platform support and distribution.


# Phase 3: multi-thread and ambient tuning

Phase 2 already shipped sharding, bounded producers, and batch pop. Phase 3 finishes the remaining hot-path gaps. The shipping runtime is still not switched.

## Ambient Sync fast path

`NativeTraceContext` keeps a thread-static stack and a per-thread frame pool. Default `Start` is `AmbientFlow.Sync` and does not touch `AsyncLocal`. `AmbientFlow.Async` or `PublishAsync()` writes `AsyncLocal` for `await`. Results in `results/phase3-ambient/` (median of 5, IL2CPP Release):

| Row | Before (Phase 2) | After (Phase 3) |
| --- | ---: | ---: |
| ambient id (Sync) | 901 ns, 7 alloc / 512 B | **301 ns, 0 alloc** |
| unsampled ambient | 816 ns, allocates | **93 ns, 0 alloc** |
| ambient Async | (same as Sync then) | 1,711 ns, still allocates |
| explicit AlwaysOn / AlwaysOff | 113 / 20 ns | unchanged |

Editor Mono also reports 0 `GC.Alloc` on the Sync rows. All 10 IL2CPP runs (Release + Development) report 209 checks, 0 failed.

# Phase 4: export pipeline

Not wired into the shipping runtime. Recording paths never wait on the exporter.

- Background worker woken by span queueing (condvar) with a poll fallback
- OTLP/HTTP JSON encoding for traces, metrics, and logs (`export/otlp_json.rs`)
- Bounded durable file queue with drop-oldest overflow (`export/disk.rs`); signal-prefixed batches for replay
- Retry with exponential backoff and jitter
- Null sink and host callback sink (`unimetry_export_start_null` / `start_null_with_config` / `start_callback` / `stop` / `stats`, ABI 5)
- C# `NativeExportHttp` posts JSON with `HttpClient` on the export worker thread (not the Unity main thread)
- Durable path and endpoints configured through `ExportConfigRaw` / `NativeExportConfig`

# Phase 5: exporter-on regression

`BENCH_MODE=phase5` (also included in `all`) runs `NativeCorePhase5Scenarios`:

- Span latency with the null exporter draining the finished-span queue
- Callback sink smoke (counting host send, no socket)
- Durable queue enqueue when the host send fails
- Short 60 FPS frame loop with the null exporter on

Results in `results/phase5-il2cpp/` (first pass, 5 s frames) and `results/phase5-off-on-30s/` (P0 same-binary OFF→ON, 30 s, median of 5, IL2CPP Release). Verify failures: 0.

### P0 same-binary frame compare (30 s, 60 FPS, 100 spans/frame, 1800 frames)

Both arms record `spans_live` and (ON) cumulative export counters every frame. OFF uses a batch-pop drain; ON uses the null exporter. `GC.Alloc` ProfilerRecorder is unavailable in this Release player (`alloc_probe available=0`); gen0 delta stayed 0.

| Arm | work p50 | p95 | p99 | p99.9 | max | >16.7 ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| OFF (drain) | 23 µs | 28 µs | **30 µs** | 39 µs | 70 µs | 0 |
| ON (null export) | 23 µs | 40 µs | **50 µs** | 94 µs | 105 µs | 0 |

Per-run ON p99 stayed 36–58 µs. The earlier 5 s run with ON p99 **590 µs** did **not** reproduce as a stable exporter-on effect: the noisiest 30 s run was **OFF** (p99 186 µs, max 2.7 ms, 32 frames >100 µs). ON max spikes (up to 1.1 ms in one run) did not lift p99. Queue depth (`spans_live`) stayed 0; slow ON frames still showed advancing export counters, not a stalled worker.

Conclusion: do not optimize for the 590 µs p99 until it reproduces under this protocol. ON adds a small steady tail (~+20 µs at p99 vs OFF) and remains under the 100 µs/frame target.

Span latency with exporter on (same player runs): p50 / p99 about **100–200 / 300 ns** (timer resolution still limits unsampled p50). Callback and durable enqueue smoke checks still pass. Shipping stays on the managed path until Phase 6.

### Development GC.Alloc (diagnostic)

IL2CPP Development, `results/phase5-dev-alloc/` (see `QUALITY.md`). Positive control proves the probe works. Steady record-path managed GC.Alloc is **0** with exporter off and on; native alloc appears only on the export worker when encoding. Development frame timings are diagnostic only — Release numbers above remain the pass/fail source.

# Phase 6: Native Core unification (in progress)

Single-thread performance optimization is **closed**; preserve the Release baselines above.

**Direction:** Rust Native Core becomes the sole implementation. Managed is temporary. Native init failure → **NoOp** (game continues). WebGL → NoOp. No dual-backend abstraction layers. See `QUALITY.md` / `DISTRIBUTION.md`.

Started:

- ACK-based durable disk queue (`peek` + `ack_front`) except capacity drop
- Opt-in Native: Public API metrics/spans/error-logs/events on success (`unimetry_event_emit`, ABI 6); `FlushAsync` waits on `unimetry_export_flush` (ABI 7)
- Native init/export failure → NoOp + `DisableReason` (not Managed fallback)
- Domain reload / quit shuts down native
- Persistence paths separated; durable files not deleted on NoOp
- ActivitySource charts labeled Unimetry (`results/activity-source/charts/`)
- BUILD-ONLY ≠ runtime verified

Sole-Native ship gates done for migrator, plaintext disk decision, package `unimetry_core`, and Managed live-path deletion. Still open (manual): device runtime past BUILD-ONLY, public-API IL2CPP Release regression (incl. events), ActivitySource re-verify via Public API. Development GC.Alloc re-measure and durable failure-matrix expansion remain **on hold**.

4-thread target is kept without further optimization for now.

## Comparison with System.Diagnostics.ActivitySource

Unity does not ship `System.Diagnostics.DiagnosticSource`. The comparison therefore lives outside the default sample: `samples~/UnitySample/ActivityBench~/` holds the scenarios and an asmdef that references pinned NuGet DLLs; `bench/activity-bench.sh stage` copies them into `Assets/NativeCorePoC/ActivityBench` for one IL2CPP build and `unstage` removes them again. With the DLL in the player, the managed Unimetry runtime finds `System.Diagnostics.Activity` and reads `Activity.Current` by reflection on every span, so the default sample must not keep it. Raw runs: `results/activity-source/`. DiagnosticSource 8.0.1 (assembly version 8.0.0.0). Every run reports 107 checks, 0 failed.

The Activity side uses one `ActivitySource` and an `ActivityListener`. Four sampling outcomes are measured: no listener at all, `ActivitySamplingResult.None` (sampled out), `PropagationData`, and `AllData` with an `ActivityStopped` counter. The native side uses the same loops: explicit-context AlwaysOn, ambient AlwaysOn, and AlwaysOff. There is no Activity "consumer thread"; finished activities are counted in the listener and then become GC garbage. The native AlwaysOn rows use the same batch-pop consumer as Phase 2, so under back-to-back producers they can drop (and do, at 4 and 8 threads). That difference is part of the comparison: Activity keeps every sampled span in the managed heap; the native core uses a bounded queue.

### Per operation, IL2CPP Release (median of 5)

| Path | ns/op | gen0 collections / 200k ops | Managed bytes / 200k ops (Development) |
| --- | ---: | ---: | ---: |
| Activity, no listener | 9 | 0 | 0 |
| Activity, Sample = None | 267 | 527 | 33.6 MB (~168 B/op) |
| Activity, PropagationData | 1,461 | 2,632 | 177.6 MB (~888 B/op) |
| Activity, AllData | 1,470 | 2,606 | 177.6 MB (~888 B/op) |
| Activity, AllData, nest 4 | 5,643 | 10,596 | 734.4 MB (~3.7 KB per nest) |
| Native explicit AlwaysOn | 89 | 0 | 0 |
| Native ambient AlwaysOn | 819 | 1,479 | 102.4 MB (~512 B/op, AsyncLocal) |
| Native explicit AlwaysOff | 20 | 0 | 0 |
| Unimetry C# (recorder discard), DiagnosticSource loaded | 6,223 | 667 / 20k | 43.1 MB / 20k |
| Unimetry C# (no recorder), DiagnosticSource loaded | 5,320 | 591 / 20k | 37.5 MB / 20k |

Development `GC.Alloc` counts hit the Profiler's 262,144 sample cap on every allocating row, so the byte column is the allocation signal. The Release rows report `-1` for managed allocation; use Development for bytes and Release for time.

Reading the table:

1. The fair "recording" comparison is Activity AllData against native AlwaysOn explicit: 1,470 ns against 89 ns (about 16×), and about 888 B against 0 B per span. Native ambient (819 ns, 512 B) is still about half of Activity AllData and still allocates, because of `AsyncLocal`.
2. The fair "not recording" comparison is Activity Sample = None against native AlwaysOff: 267 ns against 20 ns (about 13×). Sample = None still allocates about 168 B per call and causes 527 gen0 collections over 200k operations; AlwaysOff allocates nothing. Activity with no listener at all is 9 ns and 0 B, but that means nothing is listening and nothing can ever be exported, so it is not a production configuration.
3. Loading DiagnosticSource into the player does not change the managed Unimetry cost in a meaningful way (5.3 to 6.2 µs here against 5.7 to 6.7 µs in the Phase 2 managed-fastpath after run). The reflection lookup for `Activity.Current` stays cheap when Current is null.

### Latency (p50 / p99), IL2CPP Release, 1 thread

| Row | p50 | p99 | attempted | dropped | lossy |
| --- | ---: | ---: | ---: | ---: | --- |
| Activity, no listener (batch 32) | 6 | 9 | 1,280,000 | 0 | 0/5 |
| Activity, Sample = None (batch 32) | 163 | 1,644 | 1,280,000 | 0 | 0/5 |
| Activity, AllData | 800 | 46,000 | 40,000 | 0 | 0/5 |
| Native explicit AlwaysOn | 100 | 200 | 40,000 | 0 | 0/5 |
| Native ambient AlwaysOn | 500 | 2,200 | 40,000 | 0 | 0/5 |
| Native AlwaysOff (batch 8) | 25 | 38 | 320,000 | 0 | 0/5 |

At 4 and 8 threads Activity AllData never drops (p50 rises to 10.7 µs and 22.2 µs); native explicit AlwaysOn keeps p50 at 100 ns and drops a fraction of the queue (3 of 5 runs at 4 threads, all 5 at 8). See the Phase 2 span-throughput note: the drop is the bounded queue under an unrealistic producer rate, and at 6,000 spans/s none are dropped.

### 100 spans per frame, IL2CPP Release

| Series | work p50 | work p99 | gen0 / 30 s |
| --- | ---: | ---: | ---: |
| Activity AllData | 239 µs | 604 µs | 941 |
| Activity Sample = None | 33 µs | 243 µs | 186 |
| Native explicit AlwaysOn | 9 µs | 26 µs | 0 |

Activity AllData's frame p99 is about 23× the native explicit row and misses the 100 µs target; Sample = None also misses it. Native meets it.

### Charts (objective comparison)

PNG/SVG generated from the medians above (`bench/plot-activity-compare.py` → `results/activity-source/charts/`). Product label on charts is **Unimetry** (Rust backend); path variants use names such as `Unimetry explicit AlwaysOn`.

| Chart | Shows |
| --- | --- |
| [`01-ns-per-op`](results/activity-source/charts/01-ns-per-op.png) | Per-op ns: AllData vs Unimetry AlwaysOn, Sample=None vs Unimetry AlwaysOff |
| [`02-speedup`](results/activity-source/charts/02-speedup.png) | Unimetry ≈ **16.5×** (record) and **13.3×** (non-record) vs ActivitySource |
| [`03-frame-p99`](results/activity-source/charts/03-frame-p99.png) | 100 spans/frame p99 vs 100 µs target |
| [`04-alloc-bytes`](results/activity-source/charts/04-alloc-bytes.png) | Managed bytes/op (Development) |
| [`05-latency-p50-p99`](results/activity-source/charts/05-latency-p50-p99.png) | Single-thread p50 / p99 |

### Decision for the Unity hot path

ActivitySource is not a substitute for the native core on Unity's hot path. It is 13 to 16× slower on the fair comparisons, allocates on every sampled span and also when Sample returns None, and its frame loop is well above 100 µs at p99. It remains a reasonable choice on a .NET server where DiagnosticSource is already loaded and GC is budgeted for. The native core stays the candidate for the Unity runtime; Activity bridging, if needed, belongs beside the exporter (Phase 4), not on the recording path. This comparison does not change the Phase 1 baseline.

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

`BENCH_MODE` (players only) takes `phase2`, `phase5`, `scenarios`, `memory`, `managed`, `activity`, or `all`; the Editor script takes a `TESTS` filter. `UNIMETRY_BENCH_NO_DRAIN=1` runs the span groups without a consumer thread (used for the frame-loop diagnosis). The ActivitySource comparison needs `bench/activity-bench.sh stage` before the IL2CPP build and `unstage` after; see that script for the sequence. The macOS 26 SDK note above applies to the IL2CPP builds.
