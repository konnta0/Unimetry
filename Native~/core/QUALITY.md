# Native core quality verification

Performance targets and Release numbers live in `BENCHMARKS.md`. Distribution rules live in `DISTRIBUTION.md`. This file tracks reliability, memory safety, bounded resources, platform coverage, and Phase 6 migration gates.

The **default shipping path remains managed**. Native is opt-in and not production-defaulted.

## Status

| Item | Priority | Status | Evidence |
| --- | --- | --- | --- |
| Exporter ON/OFF same-binary frames (Release) | — | Done | `results/phase5-off-on-30s/` |
| 590 µs p99 reproducibility | — | Done (not reproduced) | `BENCHMARKS.md` Phase 5 |
| IL2CPP Development GC.Alloc | P0 | Done | `results/phase5-dev-alloc/` |
| Queue overflow (Rust + Unity/FFI + HR ticks) | P0 | Done | Phase5 `queue_overflow` / `queue_overflow_hr` |
| Durable queue ACK (at-least-once except capacity drop) | P0 | Done | `export/disk` peek+ack; worker flush |
| Disk full / oversize / write reject | P0 | Done | `push_rejects_when_batch_exceeds_budget`, drop-oldest |
| Shutdown during export | P0 | Done | `stop_while_exporting_joins_without_deadlock` |
| Platform matrix vocabulary | P0 | Done | BUILD-ONLY ≠ runtime verified |
| Backend switch + init fallback | P0 | Done | `TelemetryBackend`, `NativeCoreHost`, client test |
| Domain reload native shutdown | P0 | Done | `NativeCoreDomainReload` |
| Native record/export pipelines (opt-in) | P0 | In progress | Metrics/spans/error-logs native; events still managed; not default |
| Persistence path policy (no delete on switch) | P0 | Defined | `NativePersistence`; encryption for native disk still pending |
| ActivitySource / Meter comparison | P2 | Independent task | Existing `results/activity-source/` |
| 4-thread scalability | P1 | Deferred | Target kept; no optimize now |

## Development GC.Alloc (IL2CPP Development)

Raw: `results/phase5-dev-alloc/`. Timings are **diagnostic only**.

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

Implementation: bounded retry then counted drop; no locks that wait on consumers.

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

**Goal:** except capacity drop, persisted batches are not removed until sink success (at-least-once toward the send API).

## Platform matrix

| Target | Kind | Result |
| --- | --- | --- |
| macOS host | Cross-compile + FFI + **device runtime** | PASS |
| iOS simulator | Cross-compile + FFI + **runtime** | PASS |
| iOS device | Cross-compile | BUILD-ONLY (not runtime-verified) |
| Android aarch64 | Cross-compile + symbol count | BUILD-ONLY (not runtime-verified) |
| Windows | Cross-compile | BUILD-ONLY (CI; not runtime-verified here) |

`results/quality-platform/platform-validation.txt` (ABI 5).

## Persistence compatibility (Managed ↔ Native)

| Rule | Behaviour |
| --- | --- |
| Paths | Managed: `unimetry/queue.json`, `events.json` (UMQ1). Native: `unimetry/native/export.queue` (ACK FIFO). Never the same file. |
| Upgrade / switch | Do **not** delete the other backend's unsent data. |
| Native active | Managed flusher still drains legacy/crash `queue.json` + events; metrics/spans/error-logs use native export only (no dual metrics POST). |
| Managed fallback | Leave `export.queue` on disk; next successful Native start resumes ACK worker. |
| Native disk protection | Still plaintext length-prefixed batches — OfflineProtector-equivalent **pending** before defaulting. |
| ACK crash before ack | Batch remains; covered by `peek_survives_until_ack`. |

## Phase 6 migration gates

| Gate | Status |
| --- | --- |
| Opt-in `TelemetryBackend` (default Managed) | Done |
| Init failure → managed fallback + reason | Done |
| Domain reload / quit shuts down native | Done |
| ACK durable queue | Done |
| Native metrics/spans/error-logs via Public API | Done (opt-in; requires `unimetry_core`) |
| Native events + IL weaving on native buffer | **Pending** (events stay on managed `EventBuffer`) |
| Native disk encryption parity | **Pending** |
| Package ships `unimetry_core` by default | **No** (see `DISTRIBUTION.md`) |
| Dual-backend EditMode + IL2CPP Release public-API benches | **Pending** |
| Default backend flipped to Native | **Blocked** until gates above + platform device coverage |

## Rules

- Release timings decide performance pass/fail. Development timings are diagnostic only.
- Record-path managed allocation is measured on the calling thread. Exporter/worker cost is separate.
- BUILD-ONLY is not device runtime verification.
- Do not optimize single-thread hot path further; preserve the Release baseline in `BENCHMARKS.md`.
- ActivitySource/Meter comparison stays an independent task.
- 4-thread target remains; no optimization until Unity workload harm is shown.
