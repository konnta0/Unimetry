# Changelog

Notable changes to Unimetry are documented in this file.

## [Unreleased]

## [0.14.4] - 2026-12-18

### Added

- `UnimetryTrace.StartExplicit(name, traceParent)` starts a span with an incoming W3C `traceparent` as its remote parent without changing the ambient context. An empty or invalid header starts a new root.
- `UnimetryTrace.ExtractTraceParentScope(header)` returns a disposable scope that makes the incoming `traceparent` the parent of spans started inside it, including across `await`, and restores the previous context on dispose. Nested scopes are supported; an invalid header leaves the current context unchanged.

### Deprecated

- `UnimetryTrace.ExtractTraceParent(header)` is marked `[Obsolete]` because it replaces the ambient parent without a way to restore it. It keeps its previous behavior; use `ExtractTraceParentScope` or `StartExplicit(name, traceParent)` instead.

## [0.14.3] - 2026-12-18

### Added

- `UnimetryTrace.StartExplicit` / `StartExplicit(name, parent)` for hot paths that pass parents explicitly and skip ambient stack push/pop. Default `Start` keeps ambient nesting unchanged.
- Native Core ABI 10: `unimetry_event_name_register`, `unimetry_event_attr_set`, and `unimetry_event_emit_ids` intern event names and common attribute sets so repeated `UnimetryEvent.Write` / `SetAttribute` recording avoids per-call UTF-16 name conversion and attribute re-validation. Existing `unimetry_event_emit` remains for variable-tag handle completion.

### Fixed

- `traceparent` flags must be two hex digits; headers such as `...-0g` are rejected.
- Local-only (pre-Configure) spans keep nesting with each other; only a Native child skips a local-only parent so it never references an unexported span.
- `NativeRecordBridge.Activate` refreshes cached span/event/series ids every time, and `UnimetryTrace.SetBaggage` reaches Native Core even when the native host flag was not set by `TryInitialize`.

### Changed

- `NativeRecordBridge` point events register names and the current `EventAttributes` set once, then record by numeric ids. Metric dynamic attribute recording caches series ids; UTF-8/tag scratch buffers avoid per-call heap growth on warm paths.
- `UnimetryTrace.Start` uses a thread-static ambient stack and pooled frames/spans (no `AsyncLocal` on the default path). Span ids stay binary until `TraceId` / `SpanId` / `FormatTraceParent` need hex.
- Native `emit_event_ids` writes a fixed 16-byte id reference (`FLAG_EVENT_REF`) instead of copying UTF-8 name/attrs into the log arena; the export worker resolves ids when encoding OTLP. Variable-tag `emit_event` stays expanded.

## [0.14.2] - 2026-12-17

### Fixed

- Gameplay spans that start before Native `TraceContext.Configure` no longer become missing parents: after Configure, children cut local-only parents and start a new root instead of linking to an unexported span. `Complete` no longer depends on a managed span recorder.

### Changed

- Removed the managed `SetSpanRecorder` / `useNative` dual path from `TraceContext`. Runtime always configures Native for `UnimetryTrace` when live; `ExportErrorSpans` only gates error/crash spans. `EventPipeline` / `MetricPipeline` no longer carry a separate UseNative flag.

## [0.14.1] - 2026-12-17

### Fixed

- Native OTLP JSON trace encode resolves span names from the name table (same as Protobuf) instead of always emitting `span#<id>`.
- Native OTLP JSON and Protobuf trace encode emit baggage snapshot entries as span attributes. Managed `UnimetryTrace.SetBaggage` pushes into Native Core via `unimetry_baggage_set` so those attributes appear on the export path.
- Native export flush no longer acknowledges a request that arrives during an in-flight HTTP send before its metrics cycle runs.

## [0.14.0] - 2026-12-17

### Added

- Android `unimetry_core` plugins for `armeabi-v7a` and `x86_64` (alongside `arm64-v8a`), matching the crash helper ABIs so those players are not forced into NoOp.
- Optional OTLP/HTTP Protobuf (`UnimetryOptions.Protocol` / `OtlpProtocol.HttpProtobuf`, default remains JSON). Native Core ABI 8 adds `unimetry_otlp_json_to_protobuf` / response validation; managed and native export paths set `application/x-protobuf` when selected.
- Native Core ABI 9: `unimetry_resource_set` copies managed resource attributes (including `deployment.environment`) onto the engine for OTLP encode. `UnimetryClient.Initialize` and `SetResourceAttribute` push the snapshot after init.
- Windows `Plugins/Windows/unimetry_core.dll` packaging validators and mobile native CI workflow hooks.

### Changed

- **Breaking (Git URL):** The UPM package moved from the repository root to `Packages/com.konnta0.unimetry`. Update installs from `?path=/` to `?path=/Packages/com.konnta0.unimetry`. Development trees are `native/`, `docs/`, and `samples/` beside the package (no `upm` compatibility branch).
- `validate-package.sh` requires macOS / Windows / Android (`arm64-v8a`, `armeabi-v7a`, `x86_64`) / iOS `unimetry_core` plugins and prints their byte sizes.
- CI builds host natives and installs them into the package Plugins tree via `native/core/package-plugins.sh`.
- Docs no longer list metric attribute / histogram `explicitBounds`/`min`/`max` omission as a known exporter defect; Native OTLP JSON and Protobuf encode those fields (shared `metrics_request`).
- Phase 6: Unimetry ships Rust Native Core as the sole live telemetry path. Public surface is `Enabled` / `IsTelemetryActive` / `DisableReason` (breaking: remove `UnimetryOptions.Backend` / `ActiveBackend` product use). Native init/export failure → NoOp (not Managed). Metrics/spans/error-logs/events use Native (`unimetry_event_emit`, ABI 6); `FlushAsync` waits on the export worker (`unimetry_export_flush`, ABI 7). UMQ1 one-shot migrator + `umq1.migrated` marker (never deletes unsent data). Package ships `unimetry_core` via `package-plugins.sh`; release CI builds multi-OS artifacts. Native `export.queue` is plaintext by formal decision. Obsolete `TelemetryBackend` remains only for Unity settings serialization (0/1 → enabled, 2 → disabled).
- Added an editor-only native-core proof of concept under `native/core`. It is not called by the shipping runtime. `native/core/build.sh` builds the macOS dylib used by `NativeCorePoCTests`. The sample benchmark reports Unity Profiler GC allocation, GC counts and pause, native allocation counts, and process resident memory separately.
- Extended the editor-only native core (`native/core`) to feature parity with the managed runtime for metrics, spans, tracing, sampling, baggage, and logs, with sharded lock-free hot paths. It is still not called by the shipping runtime. `docs/BENCHMARKS.md` records the results, the OpenTelemetry Rust SDK comparison, and the targets that are not met yet.
- The editor-only native core now bounds every recording-path loop (a constant retry count, then a counted drop), reads finished spans in batches (`unimetry_span_pop_many`, ABI 3), and reports p99, p99.9, max, recorded, and dropped counts. Added a string-storage study, a platform check script (macOS, iOS, Android, Windows), a manual Windows workflow, and a before/after measurement of the managed no-recorder span path.
- Phase 4: native export worker with OTLP JSON for traces/metrics/logs, durable disk queue, retry/backoff, null and host-callback sinks, and C# `HttpClient` transport (ABI 5). Not used by the shipping runtime.
- Phase 5: exporter-on regression scenarios (`BENCH_MODE=phase5`) covering null sink latency, callback smoke, durable enqueue, OFF/ON frames, alloc protocol, and queue overflow.
- Quality verification notes in `docs/QUALITY.md` (Development GC.Alloc, durable queue semantics, platform matrix).
- Phase 3: ambient Sync spans use a thread-static stack and frame pool (0 managed allocation, ~301 ns on IL2CPP Release). `AmbientFlow.Async` remains for await.
- Added an optional ActivitySource comparison (`samples/UnitySample/ActivityBench~/`, `native/core/bench/activity-bench.sh`) measured against the native core and the managed Unimetry span path. DiagnosticSource is staged only for that build and is not part of the default sample.

### Fixed

- A span that ends with no span recorder installed no longer builds the `PendingExport` payload.

## [0.13.0] - 2026-12-04

### Added

- Added `UnimetryEvent.Start(string name, DateTimeOffset startTime)` to start an event from a UTC-normalized date and time. Values at or before the Unix epoch fall back to the current time.

## [0.12.0] - 2026-12-04

### Added

- Added `UnimetryEvent.Start(string name, long startUnixNano)` to start an event at a caller-supplied Unix epoch nanosecond timestamp. Non-positive values fall back to the current time.

### Changed

- Event log records now set `observedTimeUnixNano` to the time the OTLP payload is serialized instead of the event end time.

## [0.11.0] - 2026-11-20

### Added

- Added `CaptureMetricLimitCounters` to `UnimetryOptions` and `UnimetrySettings`. It defaults to enabled and independently controls the one-shot metric-limit counters without affecting the built-in Unity gauges or application metrics.

## [0.10.0] - 2026-11-20

### Added

- Added configurable `MaxInstruments` and `MaxAttributes` limits to `UnimetryOptions` and `UnimetrySettings`, retaining the previous defaults of 128 time series and four attributes per measurement.
- Added one-shot built-in counters for the first instrument-series and attribute limit overflow in each initialization. Failed exports retry the pending notification, and `CaptureBuiltInMetrics` opts out of these counters.

## [0.9.1] - 2026-11-06

### Changed

- Exported `unimetry.fingerprint` is now hashed from the sanitized exception type, message, and stack trace. The sent value does not match 0.9.0 or earlier when a sanitizer rewrites that text.

### Fixed

- Native crashes use the same sanitized fingerprint. In-process deduplication still uses the pre-sanitizer value. A sanitizer fingerprint is kept only when it is non-empty and different from the fingerprint it received, so copying the input fingerprint does not preserve a machine-specific hash.

## [0.9.0] - 2026-11-06

### Added

- `EventScope.SetSeverity`, `EventHandle.SetSeverity`, and `UnimetryEvent.Write(name, severity)` set an event's OpenTelemetry severity without recording an exception. Omitting them still records `Info`. A recorded exception stays at `Error` or higher.

## [0.8.1] - 2026-11-01

### Changed

- Repeated resource captures, updates to an existing metric series, and OTLP JSON export no longer allocate on the steady-state path. An event still keeps the resource identity captured when it was recorded.

## [0.8.0] - 2026-10-30

### Added

- Added `UnimetryOptions.CaptureBuiltInMetrics` and the matching `UnimetrySettings` field. It defaults to enabled; disabling it stops and omits the built-in FPS, managed memory, and startup gauges without disabling application metrics.

[Unreleased]: https://github.com/konnta0/Unimetry/compare/v0.14.4...HEAD
[0.14.4]: https://github.com/konnta0/Unimetry/compare/v0.14.3...v0.14.4
[0.14.3]: https://github.com/konnta0/Unimetry/compare/v0.14.2...v0.14.3
[0.14.2]: https://github.com/konnta0/Unimetry/compare/v0.14.1...v0.14.2
[0.14.1]: https://github.com/konnta0/Unimetry/compare/v0.14.0...v0.14.1
[0.14.0]: https://github.com/konnta0/Unimetry/compare/v0.13.0...v0.14.0
[0.13.0]: https://github.com/konnta0/Unimetry/compare/v0.12.0...v0.13.0
[0.12.0]: https://github.com/konnta0/Unimetry/compare/v0.11.0...v0.12.0
[0.11.0]: https://github.com/konnta0/Unimetry/compare/v0.10.0...v0.11.0
[0.10.0]: https://github.com/konnta0/Unimetry/compare/v0.9.1...v0.10.0
[0.9.1]: https://github.com/konnta0/Unimetry/compare/v0.9.0...v0.9.1
[0.9.0]: https://github.com/konnta0/Unimetry/compare/v0.8.1...v0.9.0
[0.8.1]: https://github.com/konnta0/Unimetry/compare/v0.8.0...v0.8.1
[0.8.0]: https://github.com/konnta0/Unimetry/compare/v0.7.0...v0.8.0
