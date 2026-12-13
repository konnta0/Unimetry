# Native core proof of concept: benchmark record

This closes the proof of concept. It records what was measured, how, on what, and what the numbers do not show. The shipping runtime still runs entirely on the managed code. Nothing here is linked into the package.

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
