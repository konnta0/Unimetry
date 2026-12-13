# Native core proof of concept

This crate is not linked into the Unimetry package. The public C# API still runs entirely on the managed runtime.

`build.sh` runs the Rust tests and copies a release `libunimetry_core.dylib` into the Unity sample's `Assets/Plugins/macOS`. That folder is editor-only for this experiment. Do not copy the dylib into the package `Plugins/` directory.

The hot path is a numeric id plus a `double` or a span handle. Names cross the FFI boundary only at registration, as a UTF-8 pointer and length, and Rust copies them before returning. C# does not keep that pointer. Panics are caught at the ABI. `init` and `shutdown` can be called more than once. There is no Rust thread-local call context; the span handle stays on the C# side so async flow is not tied to a native thread.

A span handle owns one slot in a fixed table of 1024. `end` clears a slot only when that handle is still the owner, so an old handle cannot close a newer span. Calls during `shutdown` are rejected.

OpenTelemetry Rust, tokio, and OTLP are absent so the measurement stays on the FFI and the record path. WebGL is outside this proof.

The proof of concept is closed. `BENCHMARKS.md` records the environment, method, constraints, and the median of 5 runs for Editor Mono, IL2CPP Release, and IL2CPP Development, and it explains how to rerun them with the scripts in `bench/`. Raw runs are in `results/`.

The benchmark reports each of these separately. Allocation count is a Unity `ProfilerRecorder` on the `GC.Alloc` marker for the calling thread. Allocation bytes are the `GC Allocated In Frame` profiler counter. That counter is frame-wide, so a few hundred bytes from another thread can appear on a path whose own `GC.Alloc` count is zero. The marker's own sample value is nanoseconds, not bytes. GC counts are `GC.CollectionCount`, and pause time is the summed `GC.Collect` marker. Rust counts come from this crate's allocator only, so Unity's malloc is not included. Process memory is the macOS task resident size. A 15 second series then samples that resident size, the native live bytes, and the managed heap once a second. The series stops early if native live bytes grow by 64 MiB or the resident size grows by 256 MiB.

`NativeCoreScenarios` runs the span scenarios with the same separated metrics: baggage on spans (0, 5, 8), metric attributes (0, 5, 20), nested spans, async spans across `Task.Yield`, no recorder, one and four threads, building a 32-span OTLP JSON payload in memory, and a 30 second 60 FPS frame loop with 100 spans per frame. The player takes `--bench-mode scenarios|memory|all`.

The IL2CPP numbers come from a macOS arm64 Release player:

```
Unity -batchmode -nographics -projectPath samples~/UnitySample -executeMethod Unimetry.NativeCore.EditorTools.NativeCoreIl2CppBuild.Build
```

That build needs the Mac IL2CPP module. The player writes the same rows as the Editor Mono test.
