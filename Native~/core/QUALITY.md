# Native core quality verification

Performance targets and Release numbers live in `BENCHMARKS.md`. Distribution rules live in `DISTRIBUTION.md`. This file tracks reliability, memory safety, bounded resources, platform coverage, and the Native Core unification program.

## Product direction (unification)

Unimetry converges on **Rust Native Core** as the only long-term implementation. Managed / Native dual backends are temporary scaffolding, not a permanent product shape.

**Final public surface (after gates):** callers control **enable / disable only**. Internal backend selection is not a product API. Diagnostics remain so callers can see whether the SDK initialized and **why** telemetry is disabled.

**Migration public surface (today):** `TelemetryBackend` (`Managed` / `Native` / `NoOp`), `UnimetryOptions.Backend`, `UnimetrySettings.Backend`, plus `UnimetryClient.IsInitialized` / `ActiveBackend` / `BackendFallbackReason`.

| Rule | Policy |
| --- | --- |
| End state | Single Native Record / Export pipeline; public API is enable/disable + disable reason |
| Init failure | Telemetry **No-op** — game continues; APIs no-op; do not throw; do **not** fall back to Managed |
| Managed fallback | **Abolished for Native failures.** Explicit `Backend = Managed` remains until Managed code is deleted after gates |
| Dual-only abstractions | Do **not** add interfaces or layers solely to keep two backends alive |
| Durable data | Never delete unsent managed or native queue files on switch / failure |
| WebGL / no-native platforms | **NoOp** (document in `DISTRIBUTION.md`). Do not keep Managed as a WebGL-only backend |
| Managed deletion | Only after feature parity, platform device verification, package shipping, public-API perf regression, and ActivitySource re-check via Public API — then delete Managed, `TelemetryBackend`, Backend settings, and dual-only branches; migrate serialized settings safely |
| Held work | Development GC.Alloc re-verification and durable-queue failure-matrix expansion remain **on hold** |

Enum stability during migration: `Managed = 0`, `Native = 1`, `NoOp = 2` — **do not renumber**. Serialized `0` keeps meaning Managed until Managed is removed.

## Status

| Item | Priority | Status | Evidence |
| --- | --- | --- | --- |
| Exporter ON/OFF same-binary frames (Release) | — | Done | `results/phase5-off-on-30s/` |
| 590 µs p99 reproducibility | — | Done (not reproduced) | `BENCHMARKS.md` Phase 5 |
| IL2CPP Development GC.Alloc | P0 | Done (re-verify **on hold**) | `results/phase5-dev-alloc/` |
| Queue overflow (Rust + Unity/FFI + HR ticks) | P0 | Done | Phase5 `queue_overflow` / `queue_overflow_hr` |
| Durable queue ACK (at-least-once except capacity drop) | P0 | Done | `export/disk` peek+ack; worker flush |
| Durable failure-matrix expansion | P0 | **On hold** | Per owner direction |
| Disk full / oversize / write reject | P0 | Done | `push_rejects_when_batch_exceeds_budget`, drop-oldest |
| Shutdown during export | P0 | Done | `stop_while_exporting_joins_without_deadlock` |
| Platform matrix vocabulary | P0 | Done | BUILD-ONLY ≠ runtime verified |
| Native fail → NoOp (not Managed) | P0 | Done | `TelemetryBackend.NoOp`, client init |
| Domain reload native shutdown | P0 | Done | `NativeCoreDomainReload` |
| Native metrics/spans/error-logs (opt-in) | P0 | Done | Public API on Native success |
| Events Native FFI | P0 | Done | `unimetry_event_emit` + `FLAG_EVENT` on log arena (ABI 6); Dispose/Write → one FFI |
| Persistence path policy (no delete) | P0 | Defined | `NativePersistence`; UMQ1→ACK migrator pending |
| ActivitySource comparison | P2 | Charts done; **re-verify via Public API** pending | `results/activity-source/charts/` |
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

1. `EventPipeline.ConfigureNative(...)` at Native init (same pattern as metrics/spans).
2. Weaver continues to emit `UnimetryEvent.Weave*`; complete still goes through `EventPipeline.Publish`.
3. Native success path does **not** allocate or write `EventBuffer` (no dual send).

### Acceptance before deleting `EventBuffer`

- EditMode event tests pass with Native (library present) and NoOp (library absent).
- IL2CPP Release public-API event frame cost does not regress past documented baselines.
- Weaving sync/async smoke still green.

## Development GC.Alloc (IL2CPP Development)

Raw: `results/phase5-dev-alloc/`. Timings are **diagnostic only**. Re-measurement is **on hold**.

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
| Paths | Managed: `unimetry/queue.json`, `events.json` (UMQ1). Native: `unimetry/native/export.queue` (ACK FIFO). Never the same file. |
| Upgrade / switch / NoOp | Do **not** delete unsent data. |
| Native active | Managed flusher may still drain legacy/crash `queue.json`; events/metrics/spans/logs use native export. UMQ1 migrator still pending before Managed deletion. |
| NoOp after Native fail | Leave all queue files; next successful Native start resumes. |
| Migrator | One-shot UMQ1 → send/ACK **pending** before Managed deletion. |
| Native disk protection | Plaintext today — encryption (or explicit plaintext decision) before sole-Native ship. |

## Phase 6 / unification gates

| Gate | Status |
| --- | --- |
| Opt-in Native; default still Managed | Done (temporary) |
| Native init/export failure → **NoOp** + reason | Done |
| Domain reload / quit shuts down native | Done |
| ACK durable queue | Done |
| Native metrics/spans/error-logs via Public API | Done (opt-in) |
| Native events + weaving (complete-at-Dispose FFI) | **Done** (ABI 6 `unimetry_event_emit`) |
| Native `FlushAsync` waits on export worker | **Done** (ABI 7 `unimetry_export_flush`) |
| UMQ1 migrator + disk encryption decision | **Pending** |
| Package ships `unimetry_core` | **No** |
| Device runtime beyond BUILD-ONLY | **Pending** |
| Public-API IL2CPP Release regression | **Pending** |
| ActivitySource re-verify via Public API | **Pending** |
| Delete Managed + Backend public API; enable/disable only | **Blocked** until gates above |
| Sole Native default (no Backend enum) | **Blocked** until Managed deletion gates |

## Rules

- Release timings decide performance pass/fail. Development timings are diagnostic only.
- Record-path allocation is measured on the calling thread. Exporter/worker cost is separate.
- BUILD-ONLY is not device runtime verification.
- Do not optimize single-thread hot path further; preserve the Release baseline in `BENCHMARKS.md`.
- ActivitySource comparison: charts exist; production re-validation uses Public API.
- 4-thread target remains; no optimization until Unity workload harm is shown.
- No dual-backend abstraction layers for their own sake.
