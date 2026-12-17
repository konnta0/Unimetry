# Fixed metric handles

`UnimetryMetric` exposes four reusable, typed, readonly handles. All values remain `double`:

| Factory | Handle call | Existing semantics |
| --- | --- | --- |
| `CreateCounter(name, unit, attributes)` | `CounterHandle.Add(double delta = 1d)` | Positive finite deltas; monotonic delta sum |
| `CreateUpDownCounter(name, unit, attributes)` | `UpDownCounterHandle.Add(double delta)` | Signed finite deltas, including zero; non-monotonic delta sum |
| `CreateGauge(name, unit, attributes)` | `GaugeHandle.Record(double value)` | Latest finite value using the existing native gauge aggregation |
| `CreateHistogram(name, unit, attributes)` | `HistogramHandle.Record(double value)` | Finite observations; existing count, sum, min, max and explicit buckets |

```csharp
// Create once and retain these handles, for example as fields.
var matches = UnimetryMetric.CreateCounter("game.match.started", "{match}",
    new MetricAttribute("region", "jp"));
var players = UnimetryMetric.CreateUpDownCounter("game.players.active", "{player}");
var queue = UnimetryMetric.CreateGauge("game.queue.depth", "{item}",
    new MetricAttribute("queue", "ranked"));
var duration = UnimetryMetric.CreateHistogram("game.match.duration", "ms",
    new MetricAttribute("mode", "ranked"));

matches.Add();
players.Add(-1);
queue.Record(7);
duration.Record(842.5);

// Attributes varying per call continue through the established route.
UnimetryMetric.AddCounter("game.match.started", 1, "{match}",
    new MetricAttribute("region", currentRegion));
```

Creation copies the attribute array, so mutating the caller's array cannot change the handle's identity. Handle copies share an internal descriptor and registration. No global list retains descriptors after callers release their handles. Fixed series and the existing name-based APIs share native series canonicalization and aggregation. Name/unit trimming, typed attribute normalization, duplicate attribute handling and limits remain the existing native rules; fixed registration reuses the bridge's attribute conversion (at most the first eight supplied attributes, then native canonicalization and the configured native attribute limit).

Names and units are encoded, attributes are converted, and the native instrument and series are registered at creation when metrics are active. Before initialization or while disabled, creation only retains the definition. The first enabled use registers it. Each runtime activation has a managed epoch; a retained handle registers again before using an ID in a subsequent runtime. A default handle, empty name or disabled call is a no-op. Rejected values do not cause lazy registration. A capacity, kind or unit registration failure leaves the handle inert for that runtime; it can register after a restart. A failed registration never falls back to an attribute-free series or reuses an old ID.

Metric registration and numeric recording hold the bridge's existing gate, which also guards deactivation. Shutdown drains in-flight metric calls before resetting native IDs. The name-based metric route participates in the same gate so concurrent registration cannot repopulate its caches with old IDs. This serializes managed metric calls, including calls to different handles; the contract is about allocation, not lock freedom or a throughput guarantee. The existing native bounded contention/drop behavior and gauge aggregation across shards are unchanged.

## Allocation contract

For pre-created fixed series in a warmed runtime and record thread, `Add`/`Record` allocates no managed objects or Rust heap memory, constructs no `params` arrays, and does no string encoding or hashing. The warm path validates the numeric value, checks the activation epoch under the gate and calls the existing `unimetry_metric_record(seriesId, value)` ABI. Histogram updates use the existing preallocated native cells and bucket boundaries:

`0, 5, 10, 25, 50, 75, 100, 250, 500, 750, 1000, 2500, 5000, 7500, 10000` (plus overflow).

Creation, first registration after initialization/restart, initial runtime/JIT/PInvoke/monitor work, and exporter activity are excluded. Constructing new handles in a recording loop or calling the name-based dynamic-attribute methods is outside the contract. No new FFI entry point or ABI version is introduced, and no shipped native binary is changed.

## Verification

`MetricHandleTests` covers disabled/default/pre-init use, immutable attributes and dynamic-route equivalence, all four instrument kinds and invalid values, delta collection, histogram extrema and buckets, restart with ID reuse, kind/unit conflicts, series/histogram capacity, retry after restart, shared concurrent first use and recording during restart. `FixedMetricHandleScenarios` is shared by the Editor test and the existing IL2CPP player (`--bench-mode metric-handles`).

Allocation probes warm each operation for 32 calls, then measure 4,096 calls for each instrument with empty attributes and with two fixed attributes. Unity's calling-thread `GC.Alloc` event count measures managed allocations. A call to the existing attributed `AddCounter` route is the managed positive control. Rust's existing allocator counters measure native allocation count and bytes with the exporter stopped; cold fixed-series registration is their positive control. The `GC.Alloc` sample value is a duration and is never reported as bytes. On Mono, `GC.GetAllocatedBytesForCurrentThread` is calibrated with a retained allocating control; byte results are used only when that control returns nonzero bytes.

Editor Mono, Unity 2021.3.12f1, macOS arm64: all eight warm paths measured **0 managed allocation events, 0 Rust allocations and 0 Rust bytes** per 4,096 calls. The managed control recorded 320 events for 64 calls; the native control recorded 5 allocations / 99 bytes. Mono's per-thread byte API returned zero for a retained 1 KiB allocation, so managed byte measurements are unavailable; the positive-control-validated profiler count establishes the managed allocation result. Raw measurements and callback OTLP are in [editor.txt](../native/core/results/metric-handles-20261217/editor.txt).

IL2CPP Development, Unity 2021.3.12f1, macOS arm64: all eight warm paths also measured **0 managed allocation events, 0 Rust allocations and 0 Rust bytes** per 4,096 calls. Both positive controls matched Editor results (320 managed events, 5 Rust allocations / 99 bytes). Raw measurements and callback OTLP are in [il2cpp-development.txt](../native/core/results/metric-handles-20261217/il2cpp-development.txt). Unity 2021's IL2CPP implementation of `GC.GetAllocatedBytesForCurrentThread` is an unimplemented native trap; the shared probe excludes that call under `ENABLE_IL2CPP` and reports managed bytes as unavailable.

IL2CPP Release, Unity 2021.3.12f1, macOS arm64: all eight warm paths measured **0 Rust allocations / 0 Rust bytes**. Its managed `GC.Alloc` recorder is unavailable (`-1` for the allocating positive control), so no managed zero-allocation claim is made from this Release run. Numeric export checks passed. Raw measurements and callback OTLP are in [il2cpp-release.txt](../native/core/results/metric-handles-20261217/il2cpp-release.txt).

The selected Editor suite passed **36/36** tests; after the byte-counter guard was added, the focused handle suite passed **7/7** again. See [editor-tests.txt](../native/core/results/metric-handles-20261217/editor-tests.txt). `cargo test --manifest-path native/core/Cargo.toml` passed **94/94** native tests. `.github/scripts/validate-package.sh` passed, including the Windows PE architecture/import/export checks. The native source, ABI version and shipped plugin contents are unchanged.

Independent review reran the expanded Editor selection: **39/39 passed**, including ten handle tests. The additional regressions verify mixed fixed/name-based producers (4,000 observations per series), 20 restarts with a sentinel to detect stale cache IDs, normalized typed attributes and duplicate keys within the first-eight prefix, registration without an observation, and rejected lazy values preserving capacity. The allocation/callback scenario was rerun and again measured zero managed allocation events and Rust allocations for all eight warm paths with working positive controls. Results are in [review-editor-tests.txt](../native/core/results/metric-handles-20261217/review-editor-tests.txt). Native **94/94** tests, package validation and the native packaging regression script passed again. The review did not rebuild or rerun the earlier IL2CPP players; their raw reports above remain the evidence for those platforms.

The callback exporter receives all four metrics with the existing values and temporality: counter `2 + 3 = 5` (monotonic), up/down `2 - 5 = -3` (non-monotonic), gauge `7` then `11` exports `11`, and histogram `25, 75` exports count `2`, sum `100`, with one observation in each corresponding bucket. Internal collection separately verifies histogram min `25`, max `75` and reset after collection. Invalid numeric observations are ignored.

## Existing exporter and platform limits

The current native exporter drops per-series metric attributes, and its histogram OTLP JSON omits `explicitBounds`, `min` and `max`, although the series registry and aggregation retain them. This applies to existing dynamic metrics and the new fixed handles alike. The callback check establishes that numeric points and bucket counts reach export; it does **not** establish attribute-complete or bounds-complete OTLP, nor acceptance by an external collector. Distinct attributed series therefore cannot be reliably distinguished by a downstream consumer of the current native payload. No claim of full attributed OTLP equivalence is made. Fixing that existing exporter behavior requires a separate native implementation and coherent plugin rebuild.

Missing histogram bounds are a correctness defect in the existing exporter, not merely omitted optional metadata: OTLP requires the bucket-count array to have one more element than the explicit-bound array. The current sixteen counts with no bounds violate that requirement; missing min/max alone is allowed because those fields are optional. See the [OTLP histogram definition](https://github.com/open-telemetry/opentelemetry-proto/blob/main/opentelemetry/proto/metrics/v1/metrics.proto). Fixed handles introduce no new exporter path or payload shape. The README and factory API remarks explicitly disclose these limitations so the new fixed-attribute and histogram API does not imply downstream support that is absent. An exporter rewrite is not needed to preserve the feature's existing aggregation and allocation semantics and is outside this change.

Measurements exercise the unchanged shipped macOS core library (the Editor sample dylib has the same SHA-256). Windows, Android and iOS execution and allocation probes are not run by this change. Native allocator counters cover Rust heap allocations, not Unity or OS internal allocations. Non-development IL2CPP builds may not expose `GC.Alloc`; a missing allocating positive control is reported as unavailable, never as a zero-allocation pass.

The sample's existing local package dependency resolves one directory short under Unity 2021. It was corrected temporarily for validation and restored afterward. The known Unity 2021/macOS 26 zlib `fdopen` macro build failure requires a temporary Apple guard in the installed `zutil.h`; that header is restored after validation.

## Independent implementation review

Reviewed the complete change against the original `main` at `9c8f002055ddd041adddd7a45611dd3d6b1e7f64`: the bridge and public API, README, player mode, shared allocation/export scenario, tests and results. No material in-scope correctness issue remains. No native code, shipped plugin, package version or ABI change is included.

All fixed descriptor state (`Epoch`, `Id`) is accessed under the bridge gate; readonly strings and a cloned array retain the definition. Copies of a handle share the descriptor. Activation increments the epoch under that gate, and registration clears an old ID before trying to bind. A failed bind cannot record into the previous runtime or a fallback series. Native registration canonicalizes the same typed attributes as the dynamic route, and series creation itself records no zero observation. Rejected observations are filtered before lazy registration. Registration failures intentionally stay inert until a new activation, as documented above.

Both metric routes hold the gate across cache lookup, registration and the numeric FFI call. Deactivation waits for those calls, disables entry and clears caches before native shutdown. Thus a producer cannot publish a stale instrument/empty-series cache entry after deactivation, nor use a fixed ID while the native registry resets. The checked lifetime is normal shutdown followed by reinitialization with producers running; this feature does not add support for racing independent lifecycle controllers or direct native resets that bypass managed deactivation.

The wider gate is a scheduling/performance tradeoff for existing name-based calls: previously their encoding and FFI ran outside the dictionary lock; now cold registration, attributed conversion and numeric calls serialize with every other managed metric producer, and briefly with span-name cache access. The monitor is reentrant, and these metric FFI calls do not invoke managed callbacks or wait for the exporter, so review found no new lock cycle. Concurrency tests establish accounting and restart safety, not unchanged throughput, fairness, bounded wait time or tail latency. A descheduled producer or cold registration can delay other producers; this change makes no throughput or nonblocking guarantee. The native contention/drop policy remains the same once a call reaches native code.

Allocation evidence is limited to warmed, pre-created series and the calling thread, with export stopped and explicit allocating controls. The profiler setup and delegate construction happen outside the measured loop. Native allocation counter readings surround the profiler measurement, so they cover the calls as well as its setup and teardown. Source inspection confirms that the warm route only checks the value/epoch and passes the ID/value through the existing numeric ABI. The sample and shipped macOS dylibs both have SHA-256 `259abb1e65ca84d7e9b008b604aaee9cff538265250457a81c2e9d61e94eb99a`.
