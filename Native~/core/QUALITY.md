# Native core quality verification

Performance targets and Release numbers live in `BENCHMARKS.md`. Distribution rules live in `DISTRIBUTION.md`. This file tracks reliability, memory safety, bounded resources, platform coverage, and the Native Core unification program.

## Product direction (unification)

Unimetry uses **Rust Native Core** as the sole live telemetry implementation. Callers control **enable / disable only**. Diagnostics expose whether the SDK initialized and **why** telemetry is inactive.

**Public surface:** `UnimetryOptions.Enabled` / `UnimetrySettings.Enabled`, plus `UnimetryClient.IsInitialized` / `IsTelemetryActive` / `DisableReason` (obsolete alias: `BackendFallbackReason`). Historical `TelemetryBackend` is obsolete and retained only for Unity serialization migration (0/1 → enabled, 2 → disabled).

| Rule | Policy |
| --- | --- |
| Live path | Single Native Record / Export pipeline; failure → NoOp (not Managed) |
| Init failure | Telemetry **No-op** — game continues; APIs no-op; do not throw |
| Durable data | Never delete unsent UMQ1 or native queue files on NoOp / upgrade |
| WebGL / no-native platforms | **NoOp** (`DISTRIBUTION.md`) |
| Native disk | **Plaintext** formal decision; encryption is a separate issue |
| Held work | Durable-queue failure-matrix expansion remains **on hold**; device runtime past BUILD-ONLY stays a manual gate |

## Status

| Item | Priority | Status | Evidence |
| --- | --- | --- | --- |
| Exporter ON/OFF same-binary frames (Release) | — | Done | `results/phase5-off-on-30s/` |
| 590 µs p99 reproducibility | — | Done (not reproduced) | `BENCHMARKS.md` Phase 5 |
| IL2CPP Development GC.Alloc | P0 | Done (remeasured 2026-12-16) | `results/phase5-dev-alloc/` / `results/phase5-dev-alloc-20261216/` |
| Queue overflow (Rust + Unity/FFI + HR ticks) | P0 | Done | Phase5 `queue_overflow` / `queue_overflow_hr` |
| Durable queue ACK (at-least-once except capacity drop) | P0 | Done | `export/disk` peek+ack; worker flush |
| Durable failure-matrix expansion | P0 | **On hold** | Per owner direction |
| Disk full / oversize / write reject | P0 | Done | `push_rejects_when_batch_exceeds_budget`, drop-oldest |
| Shutdown during export | P0 | Done | `stop_while_exporting_joins_without_deadlock` |
| Platform matrix vocabulary | P0 | Done | BUILD-ONLY ≠ runtime verified |
| Native fail → NoOp (not Managed) | P0 | Done | `IsTelemetryActive` / `DisableReason`, client init |
| Domain reload native shutdown | P0 | Done | `NativeCoreDomainReload` |
| Native metrics/spans/error-logs | P0 | Done | Public API on Native success |
| Events Native FFI | P0 | Done | `unimetry_event_emit` + `FLAG_EVENT` on log arena (ABI 6); Dispose/Write → one FFI |
| Persistence path policy (no delete) | P0 | Done | `NativePersistence`; `Umq1Migrator` |
| Package ships `unimetry_core` | P0 | Done | `package-plugins.sh` + validate-package |
| Managed live path deleted | P0 | Done | Enabled/NoOp only; obsolete `TelemetryBackend` for serialize |
| ActivitySource comparison | P2 | Done (remeasured 2026-12-16; Public API rows included) | `results/activity-source/` / `results/activity-source-20261216/` |
| 4-thread scalability | P1 | Deferred | Target kept; no optimize now |

## Events FFI (shipped shape)

Goal: `UnimetryEvent` / IL weaving keep the same Public API while recording into Native Core, then drop managed `EventBuffer` after gates.

### ABI (v6)

| Call | Role |
| --- | --- |
| `unimetry_event_emit(record, name_utf16, start_unix_nanos, attrs…)` | One FFI at event complete (`Dispose` / `Write`). Body is packed on the log arena with `FLAG_EVENT` |

Tags, severity, and exception fields stay on the managed `EventHandle` until complete (no live native event handle). Point events use the same call with `start == end`.

Export: OTLP JSON logs encoder emits `eventName`, start/observed times, `unimetry.event.duration_ns`, and packed attributes when `FLAG_EVENT` is set. Same logs HTTP path as ordinary log records.

### C# wiring

1. `EventPipeline.Configure(...)` at Native init (optional EditMode mirror buffer for assertions).
2. Weaver continues to emit `UnimetryEvent.Weave*`; complete still goes through `EventPipeline.Publish`.
3. Live Native success path does **not** write durable `EventBuffer` (mirror is test-only).

## Development GC.Alloc (IL2CPP Development)

Raw: `results/phase5-dev-alloc/` (remeasured 2026-12-16 → also `results/phase5-dev-alloc-20261216/`). Timings are **diagnostic only**. All 5 runs: 15 checks, 0 failed.

| Check | Result |
| --- | --- |
| Positive control (`new byte[256KiB]`) | probe available; count ≥ 1 |
| Record path OFF/ON steady managed | **0** GC.Alloc |
| Exporter worker native alloc (ON) | non-zero (OTLP JSON encode; not charged to record path) |

## Queue overflow

| Layer | Result |
| --- | --- |
| Rust | Drop newest, free slot, no alloc; `ERR_FULL` without waiting |
| Unity/FFI | Tiny queue, no drain: `dropped_queue>0`, managed alloc 0 |
| High-res | `elapsed_ticks` vs `Stopwatch.Frequency/100` (10 ms). Treat `elapsed_ms=0` as sub-ms resolution, not as proof alone |

## Durable queue (ACK-based)

| Scenario | Behaviour | Evidence |
| --- | --- | --- |
| Successful send | `peek` → send → `ack_front` removes batch | worker `flush_disk` |
| Failed send | Batch **remains** on disk (no pop-before-send) | `peek_survives_until_ack` |
| Process reopen | FIFO restored | `reopen_restores_persisted_batches` |
| Capacity pressure | Drop-oldest only intentional discard of persisted data | `drop_oldest_keeps_bytes_bounded` |
| Oversize batch | `ERR_ARGUMENT`, nothing written | `push_rejects_when_batch_exceeds_budget` |
| Recovery resend | After sink recovers, flush acks on success | `failed_send_persists_then_resends_after_recovery` |
| Duplicate | Possible if sink reports failure after collector accept (at-least-once) | By design |
| Shutdown mid-export | `stop` joins &lt; 2s | `stop_while_exporting_joins_without_deadlock` |

Failure-matrix expansion beyond the above is **on hold**.

## Platform matrix

| Target | Kind | Result |
| --- | --- | --- |
| macOS host | Cross-compile + FFI + **device runtime** | PASS |
| iOS simulator | Cross-compile + FFI + **runtime** | PASS |
| iOS device | Cross-compile | BUILD-ONLY (not runtime-verified) |
| Android aarch64 | Cross-compile + symbol count | BUILD-ONLY (not runtime-verified) |
| Windows | Cross-compile | BUILD-ONLY (CI; not runtime-verified here) |
| WebGL | No native core | **NoOp** (policy); not a Managed island |

`results/quality-platform/platform-validation.txt` (last captured at ABI 5; re-run `platform/check.sh` after ABI bumps).

## Persistence compatibility

| Rule | Behaviour |
| --- | --- |
| Paths | Legacy UMQ1: `unimetry/queue.json`, `events.json`. Native: `unimetry/native/export.queue` (ACK FIFO). Never the same file. |
| Upgrade / NoOp | Do **not** delete unsent data. |
| Native active | Live signals use native export; `PersistentQueue` remains crash-ingest + UMQ1 drain only. |
| NoOp after Native fail | Leave all queue files; next successful Native start resumes. |
| Migrator | **Done** — `Umq1Migrator` one-shot drain; marker only when both queues empty. |
| Native disk protection | **Plaintext** (formal decision). Encryption tracked separately. |

## Phase 6 / unification gates

| Gate | Status |
| --- | --- |
| Native init/export failure → **NoOp** + reason | Done |
| Domain reload / quit shuts down native | Done |
| ACK durable queue | Done |
| Native metrics/spans/error-logs/events via Public API | Done |
| Native `FlushAsync` waits on export worker | Done (ABI 7) |
| UMQ1 migrator | **Done** |
| Native disk plaintext decision | **Done** |
| Package ships `unimetry_core` | **Done** (`package-plugins.sh` + validate) |
| Delete Managed live path; enable/disable only | **Done** |
| Release CI (multi-OS cargo + artifacts) | **Done** |
| Device runtime beyond BUILD-ONLY | **Pending** (manual) |
| Public-API IL2CPP Release regression | **Pending** (manual) |
| ActivitySource re-verify via Public API | **Done** (2026-12-16; 107 checks × 5 Release + 5 Dev) |
| Development GC.Alloc re-measure | **Done** (2026-12-16; record-path managed **0**) |

## Rules

- Release timings decide performance pass/fail. Development timings are diagnostic only.
- Record-path allocation is measured on the calling thread. Exporter/worker cost is separate.
- BUILD-ONLY is not device runtime verification.
- Do not optimize single-thread hot path further; preserve the Release baseline in `BENCHMARKS.md`.
- ActivitySource comparison: remeasured after sole-Native; charts refreshed from `results/activity-source/`.
- 4-thread target remains; no optimization until Unity workload harm is shown.
- No dual-backend abstraction layers for their own sake.
