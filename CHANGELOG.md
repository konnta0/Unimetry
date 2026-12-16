# Changelog

Notable changes to Unimetry are documented in this file.

## [Unreleased]

### Added

- Phase 6 (in progress): Unimetry converges on Rust Native Core. Opt-in `TelemetryBackend.Native`; Native init/export failure → `NoOp` (not Managed) so the game continues; when Native starts successfully, Public API metrics/spans/error-logs/events use the native path (`unimetry_event_emit`, ABI 6; managed `EventBuffer` skipped); `FlushAsync` waits on the native export worker (`unimetry_export_flush`, ABI 7); domain-reload native shutdown; ACK durable queue; persistence path policy; WebGL/unsupported platforms are NoOp; `QUALITY.md` / `DISTRIBUTION.md` unification gates. Managed and public Backend selection are migration-only; the final product surface is enable/disable plus disable-reason diagnostics. Enum values stay stable (`Managed = 0`) until Managed is deleted after gates.
- Added an editor-only native-core proof of concept under `Native~/core`. It is not called by the shipping runtime. `Native~/core/build.sh` builds the macOS dylib used by `NativeCorePoCTests`. The sample benchmark reports Unity Profiler GC allocation, GC counts and pause, native allocation counts, and process resident memory separately.
- Extended the editor-only native core (`Native~/core`) to feature parity with the managed runtime for metrics, spans, tracing, sampling, baggage, and logs, with sharded lock-free hot paths. It is still not called by the shipping runtime. `Native~/core/BENCHMARKS.md` records the results, the OpenTelemetry Rust SDK comparison, and the targets that are not met yet.
- The editor-only native core now bounds every recording-path loop (a constant retry count, then a counted drop), reads finished spans in batches (`unimetry_span_pop_many`, ABI 3), and reports p99, p99.9, max, recorded, and dropped counts. Added a string-storage study, a platform check script (macOS, iOS, Android, Windows), a manual Windows workflow, and a before/after measurement of the managed no-recorder span path.
- Phase 4: native export worker with OTLP JSON for traces/metrics/logs, durable disk queue, retry/backoff, null and host-callback sinks, and C# `HttpClient` transport (ABI 5). Not used by the shipping runtime.
- Phase 5: exporter-on regression scenarios (`BENCH_MODE=phase5`) covering null sink latency, callback smoke, durable enqueue, OFF/ON frames, alloc protocol, and queue overflow.
- Quality verification notes in `Native~/core/QUALITY.md` (Development GC.Alloc, durable queue semantics, platform matrix).
- Phase 3: ambient Sync spans use a thread-static stack and frame pool (0 managed allocation, ~301 ns on IL2CPP Release). `AmbientFlow.Async` remains for await.
- Added an optional ActivitySource comparison (`samples~/UnitySample/ActivityBench~/`, `Native~/core/bench/activity-bench.sh`) measured against the native core and the managed Unimetry span path. DiagnosticSource is staged only for that build and is not part of the default sample.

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

[Unreleased]: https://github.com/konnta0/unimetry/compare/v0.13.0...HEAD
[0.13.0]: https://github.com/konnta0/unimetry/compare/v0.12.0...v0.13.0
[0.12.0]: https://github.com/konnta0/unimetry/compare/v0.11.0...v0.12.0
[0.11.0]: https://github.com/konnta0/unimetry/compare/v0.10.0...v0.11.0
[0.10.0]: https://github.com/konnta0/unimetry/compare/v0.9.1...v0.10.0
[0.9.1]: https://github.com/konnta0/unimetry/compare/v0.9.0...v0.9.1
[0.9.0]: https://github.com/konnta0/unimetry/compare/v0.8.1...v0.9.0
[0.8.1]: https://github.com/konnta0/unimetry/compare/v0.8.0...v0.8.1
[0.8.0]: https://github.com/konnta0/unimetry/compare/v0.7.0...v0.8.0
