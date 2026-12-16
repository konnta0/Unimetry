# Native core

This crate is the sole live telemetry path for the Unimetry UPM package (`Packages/com.konnta0.unimetry`). Ship binaries with `package-plugins.sh` into `Packages/com.konnta0.unimetry/Plugins/`; do not hand-copy into that tree.

`build.sh` runs the Rust tests and copies a release `libunimetry_core.dylib` into the Unity sample's `Assets/Plugins/macOS` for editor-only PoC / benches.

The hot path is a numeric id plus a `double` or a span handle. Names cross the FFI boundary only at registration, as a UTF-8 pointer and length, and Rust copies them before returning. C# does not keep that pointer. Panics are caught at the ABI. `init` and `shutdown` can be called more than once. There is no Rust thread-local call context; the span handle stays on the C# side so async flow is not tied to a native thread.

Phase 2 (this crate) is feature-equivalent with the managed runtime for metrics, spans, tracing, sampling, baggage, and logs, and it is still not called by the shipping runtime. Layout:

- `src/metrics.rs`: sharded, cache-line padded counters, gauges, and histograms; interned attribute series with the same rules and cardinality limit as the C# `MetricBuffer`.
- `src/spans.rs`: per-shard preallocated slots and bounded queues. A handle is epoch, shard, slot, and generation, so stale, double, invalid, and pre-restart handles are rejected and slot exhaustion returns an error instead of blocking.
- `src/sampler.rs`, `src/baggage.rs`, `src/ids.rs`, `src/clock.rs`: sampling (AlwaysOn, AlwaysOff, ratio, ParentBased), baggage, ids, and time.
- `src/logs.rs`: per-shard bounded log ring with UTF-16 and UTF-8 entry.
- `src/engine.rs`: one engine per configuration; `src/ffi.rs`: the C ABI (version 7), with `catch_unwind` on every call and no stored C# pointers. Every loop on a recording path has a constant bound and ends in a counted drop, never a wait (table in `BENCHMARKS.md`). `unimetry_span_pop_many` reads up to 128 finished spans per call.
- `src/export/`: optional background exporter (OTLP JSON, durable queue, null/callback sinks). Not used by the shipping runtime.
- `compare/`: a separate crate that measures the OpenTelemetry Rust SDK against this hot path. `examples/contention.rs`: the false-sharing and shard-count study. `examples/strings.rs`: the log-string storage study (fixed slots, arena, hybrid, interning). `platform/`: `check.sh` builds the core for macOS, the iOS simulator and device, Android arm64, and Windows and runs the minimal C ABI round trip in `smoke.c` where the platform allows. `ActivityBench~/` and `bench/activity-bench.sh`: optional ActivitySource comparison (DiagnosticSource is staged into the sample for one build only). `crate-type` includes `staticlib` for iOS, whose C# binding uses `__Internal`.

The managed side is in `samples/UnitySample/Assets/NativeCorePoC`: `NativeTelemetry` (typed API), `NativeTraceContext` (ambient Sync/Async and explicit span context, `traceparent`), and the adapters under `Player/`. `Tests/EditMode/NativeCoreEquivalenceTests.cs` compares results with the C# runtime. Phase 1 held a single table of 1024 span slots; that table is gone.

The benchmark record is `BENCHMARKS.md`. Phase 2 results, the SDK decision, targets not met, and known differences from C# are in its Phase 2 section.

OpenTelemetry Rust and tokio are absent from the hot path. OTLP/HTTP JSON encoding lives only in the optional export worker. WebGL is outside this proof.

The proof of concept is closed. `BENCHMARKS.md` records the environment, method, constraints, and the median of 5 runs for Editor Mono, IL2CPP Release, and IL2CPP Development, and it explains how to rerun them with the scripts in `bench/`. Raw runs are in `results/`.

The benchmark reports each of these separately. Allocation count is a Unity `ProfilerRecorder` on the `GC.Alloc` marker for the calling thread. Allocation bytes are the `GC Allocated In Frame` profiler counter. That counter is frame-wide, so a few hundred bytes from another thread can appear on a path whose own `GC.Alloc` count is zero. The marker's own sample value is nanoseconds, not bytes. GC counts are `GC.CollectionCount`, and pause time is the summed `GC.Collect` marker. Rust counts come from this crate's allocator only, so Unity's malloc is not included. Process memory is the macOS task resident size. A 15 second series then samples that resident size, the native live bytes, and the managed heap once a second. The series stops early if native live bytes grow by 64 MiB or the resident size grows by 256 MiB.

`NativeCoreScenarios` runs the span scenarios with the same separated metrics: baggage on spans (0, 5, 8), metric attributes (0, 5, 20), nested spans, async spans across `Task.Yield`, no recorder, one and four threads, building a 32-span OTLP JSON payload in memory, and a 30 second 60 FPS frame loop with 100 spans per frame. The player takes `--bench-mode scenarios|memory|all`.

The IL2CPP numbers come from a macOS arm64 Release player:

```
Unity -batchmode -nographics -projectPath samples/UnitySample -executeMethod Unimetry.NativeCore.EditorTools.NativeCoreIl2CppBuild.Build
```

That build needs the Mac IL2CPP module. The player writes the same rows as the Editor Mono test.
