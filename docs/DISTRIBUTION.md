# Native core distribution

Unimetry ships **Rust Native Core** as the sole telemetry implementation. Callers enable or disable Unimetry; there is no public Backend selector. This note records packaging layout, unsupported platforms, disk policy, and FFI safety rules.

## Repository layout

Development lives outside the UPM package:

| Path | Role |
| --- | --- |
| `Packages/com.konnta0.unimetry/` | UPM package (Runtime, Editor, Plugins, package.json) |
| `native/` | Rust core, crash helper, benches, platform checks |
| `docs/` | DISTRIBUTION / QUALITY / BENCHMARKS / ARCHITECTURE |
| `samples/` | Unity sample, Aspire, collector |

Git installs must use `?path=/Packages/com.konnta0.unimetry` (root is no longer a package).

## Current state

| Artifact | Location | Package status |
| --- | --- | --- |
| `libunimetry_core` (dylib/so/a/dll) | UPM `Packages/com.konnta0.unimetry/Plugins/{macOS,Windows,iOS,Android}` via `native/core/package-plugins.sh` | Host binary required for validate-package; CI release uploads multi-OS artifacts |
| Crash helper (`libunimetry_crash`) | UPM `Packages/com.konnta0.unimetry/Plugins/{macOS,iOS,Android}` | Shipped (unrelated to telemetry core) |
| C ABI | `native/core/src/ffi.rs` (ABI 10) | Shipping `NativeCoreHost` / bridges |

**Product shape:** `UnimetryOptions.Enabled` / `UnimetrySettings.Enabled` plus `UnimetryClient.IsInitialized` / `IsTelemetryActive` / `DisableReason`. Historical `TelemetryBackend` remains only as a hidden serialized field for Unity asset migration (0/1 → enabled, 2 → disabled).

## Package layout

| Platform | Binary | Plugin Inspector |
| --- | --- | --- |
| macOS | `Packages/com.konnta0.unimetry/Plugins/macOS/libunimetry_core.dylib` | Editor + OSXStandalone |
| iOS | `Packages/com.konnta0.unimetry/Plugins/iOS/libunimetry_core.a` | Device; C# uses `__Internal` |
| Android | `Packages/com.konnta0.unimetry/Plugins/Android/libs/{arm64-v8a,armeabi-v7a,x86_64}/libunimetry_core.so` | Matching CPU (same ABIs as crash helper) |
| Windows | `Packages/com.konnta0.unimetry/Plugins/Windows/unimetry_core.dll` | Standalone |

Install with `native/core/package-plugins.sh` (`--build` to cargo release first, `--sample` to copy into the Unity sample). `.meta` files are cloned from the crash-helper PluginImporter templates with a new GUID — never hand-written. Sample Editor verification still uses `build.sh` → `Assets/Plugins`.

For native artifacts that will be published, run Cargo through `python3 cargo.py`
from `native/core`. The build scripts and CI use this wrapper to remap checkout,
home, and toolchain source paths. macOS libraries use an `@rpath` identity and
are signed ad hoc after stripping. Before saving compiler or benchmark output,
run `python3 native/core/bench/bench_tool.py sanitize <text-files...>`; the
benchmark runners sanitize their result text automatically. Keep raw Unity XML
and logs out of Git; publish the extracted benchmark text instead.

## Enable / disable behaviour

| Condition | Result |
| --- | --- |
| `Enabled = false` | No-op session; empty `DisableReason`; Public APIs no-op; game continues |
| `Enabled = true` and Native starts | `IsTelemetryActive = true`; record/export via Native Core |
| `Enabled = true` but init/export fails | No-op session + `DisableReason`; **not** Managed fallback |
| WebGL / no plugin | Same as Native failure → NoOp |

Serialized settings migration (once): Backend `0`/`1` → `Enabled = true`; Backend `2` → `Enabled = false`.

## Native disk (formal decision)

`unimetry/native/export.queue` is **plaintext**. Encryption is a separate issue. Never delete unsent UMQ1 or native queue files on NoOp or upgrade. UMQ1 `queue.json` / `events.json` are drained once by `Umq1Migrator` after Native starts; a marker is written only when both are empty.

## Platforms without Native Core

| Platform | Support policy |
| --- | --- |
| WebGL | **NoOp.** There is no wasm `unimetry_core` today. |
| Editor / players without the plugin | Enabled → NoOp + reason |
| BUILD-ONLY targets | Cross-compile ≠ device verification (`docs/QUALITY.md`) |

## Package size (host measurement 2026-12-18, ABI 10; macOS rebuilt locally — other OS plugins still need `--cross` packaging)

| Binary | Size |
| --- | --- |
| `Plugins/macOS/libunimetry_core.dylib` | 965 088 bytes |
| `Plugins/iOS/libunimetry_core.a` | 6 597 768 bytes |
| `Plugins/Android/libs/arm64-v8a/libunimetry_core.so` | 1 396 936 bytes |
| `Plugins/Android/libs/armeabi-v7a/libunimetry_core.so` | 960 160 bytes |
| `Plugins/Android/libs/x86_64/libunimetry_core.so` | 1 397 704 bytes |
| `Plugins/Windows/unimetry_core.dll` | 1 279 488 bytes |

Install with `native/core/package-plugins.sh --build` (host) or `--cross` after `platform/check.sh` (adds iOS/Android when those targets exist).

## FFI memory safety rules

- Native APIs borrow caller pointers for the duration of one call only; nothing is stored.
- Lengths are bounded before slices are formed; panics become error codes (`catch_unwind`).
- Host export callbacks must stay reachable (`MonoPInvokeCallback` + static/GCHandle root) for the life of the exporter.
- Domain reload / player quit must call `unimetry_shutdown` (`NativeCoreDomainReload` + `UnimetryClient` shutdown).
- NoOp must not leave a half-started exporter or queue writer open.

## Platform verification vocabulary

| Label | Means |
| --- | --- |
| Cross-compile | Target builds |
| FFI symbols | ABI smoke round trip |
| Device runtime | Executed on that OS/device |

`BUILD-ONLY` rows are **not** runtime-verified.
