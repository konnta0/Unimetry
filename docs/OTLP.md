# OTLP/HTTP protocols

```csharp
UnimetryClient.Initialize(new UnimetryOptions
{
    Endpoint = "https://collector.example.com:4318",
    Protocol = OtlpProtocol.HttpProtobuf, // HttpJson is the default.
    ServiceName = "my-game",
    Headers = new Dictionary<string, string>
    {
        ["Authorization"] = "Bearer my-token",
    },
});
```

The same choice is available in **Project Settings > Unimetry > Protocol**. Existing options, serialized assets and recording APIs retain their defaults. Reinitialize to change the native worker's protocol. Both protocols POST to the base endpoint plus `/v1/traces`, `/v1/metrics`, or `/v1/logs`; events are log records. Protobuf uses `application/x-protobuf`, JSON uses `application/json`. The encoder controls Content-Type; authorization and other custom headers still apply. TLS validates certificates by default; `AllowInsecureTls` remains an explicit development option.

The implementation uses official generated `ExportTraceServiceRequest`, `ExportMetricsServiceRequest`, and `ExportLogsServiceRequest` types from the pinned OpenTelemetry Rust proto dependency. Encoding happens on export, with no runtime schema downloads or managed Protobuf reflection. The recording paths and fixed-handle allocation contract remain unchanged. All bundled libraries require ABI 9; a stale library disables telemetry with an ABI mismatch diagnostic.

## Queues and responses

Each native durable batch retains its encoding tag. Older JSON entries replay as JSON even when the new session selects Protobuf; queued binary entries replay as binary when selecting JSON. Replay uses the currently configured endpoints, headers and TLS policy. Unsent batches remain on disk until acknowledged; the existing bounded queue can still evict entries under capacity pressure. Legacy encrypted managed errors/events are converted to the selected encoding during export. Their loader preserves existing records when configured limits decrease, and export commits records after success.

Binary success requires HTTP 200, the matching content type, and a valid `Export*ServiceResponse` (including the empty success message). Partial success is final, avoiding duplicates of accepted records. Native binary requests retry connection failures and HTTP 429/502/503/504; other HTTP statuses are terminal rejections. Existing JSON response/retry behavior is preserved. Backoff remains the existing bounded exponential policy; `Retry-After` handling, compression and gRPC are outside this change. Managed migration keeps unsuccessful records for a later attempt.

## Metric correctness

JSON and binary metrics share one generated request built from the collected points, canonical typed series attributes and the aggregator's actual bounds. Different attributes produce separate data points under the same metric. Histograms carry ascending bounds, sixteen bucket counts for fifteen bounds, count, and optional min/max. Sum is omitted for a window containing negative observations, as specified by the [official metrics schema](https://github.com/open-telemetry/opentelemetry-proto/blob/main/opentelemetry/proto/metrics/v1/metrics.proto). The earlier JSON omissions of series attributes and histogram bounds/min/max are fixed.

Independent decoder checks exercise two fixed `region=east/west` series. Positive observations `0, 5, 5.1, 10001` produce count 4, min 0, max 10001, sum 10011.1, and one observation each in buckets 0, 1, 2 and overflow. Observations `-2, 0, 5, 10001` produce count 4, min -2, max 10001, bucket counts 2/1/0/1 at those positions, and no sum. Both encodings preserve these values. Native gauge aggregation across shards, contention/drop behavior, resource snapshot timing and baggage behavior are unchanged; this validation does not establish equivalence for every telemetry feature.

## Reproducing validation

Run `OtlpProtocolTests` in the Unity sample with `UNIMETRY_OTLP_CAPTURE_DIR` set to an empty temporary directory. The tests check real HTTP methods, endpoints, headers, content types, response classification, migration failure/recovery and old JSON queue replay. To include the optional TLS test, set `UNIMETRY_OTLP_TLS_ENDPOINT` to a local HTTPS OTLP receiver with an untrusted certificate; it must reject strict validation and accept the explicit insecure option.

Install the independent development decoder with `pip install opentelemetry-proto==1.39.0`, then run `.github/scripts/verify-otlp-captures.py <capture-directory>`. This dependency is used only for verification. It decodes actual binary requests and parses JSON using the official Python schema; no Collector execution is claimed.

The ABI 9 follow-up fixes a reproducible flush race: a request arriving during an HTTP send could be acknowledged before its metric collection. `flush_requested_during_a_send_waits_for_a_metrics_cycle` fails before the fix and passes after it. Each cycle now acknowledges only the request snapshot it serviced. The full Rust library suite passes with 103 tests.

On Unity 2021.3.12f1 Editor Mono, all 179 functional tests pass, including the 35 protocol/fixed-handle cases and the optional TLS check. The independent Python decoder accepts 13 captured binary requests, fifteen migrated records, the JSON metrics request, default JSON and old JSON replay. It also verifies ABI 9 `service.name` and `deployment.environment` on live traces, metrics and logs. Long-running native performance benchmarks are excluded from this functional run.

A fresh macOS arm64 IL2CPP Release player completes binary export through the public APIs. An independent HTTP receiver decodes its traces, logs/events, two attributed counter series and histogram successfully. Building Unity 2021 against the modern macOS SDK requires the previously documented temporary zlib `fdopen` guard; the installed header and project settings are restored after the build. The sample package reference is also corrected temporarily for validation and restored. See the [concise verification record](../native/core/results/otlp-abi9-20261217/verification.txt).

Windows and mobile libraries are rebuilt and inspected locally; Windows LoadLibrary/Unity execution and iOS/Android device execution require those platforms. The previous pushed commit's CI runs [49954199421](https://github.com/konnta0/Unimetry/actions/runs/49954199421) and [49954199281](https://github.com/konnta0/Unimetry/actions/runs/49954199281) both completed successfully.
