#!/usr/bin/env python3
"""Decode actual Unity HTTP captures with the independent official Python schema.

Development only: pip install opentelemetry-proto==1.39.0
Run OtlpProtocolTests with UNIMETRY_OTLP_CAPTURE_DIR, then pass that directory here.
No decoder, schema download or Python dependency is included in Unity players.
"""
import json
import math
import sys
from pathlib import Path
from google.protobuf.json_format import Parse

from opentelemetry.proto.collector.trace.v1.trace_service_pb2 import ExportTraceServiceRequest
from opentelemetry.proto.collector.metrics.v1.metrics_service_pb2 import ExportMetricsServiceRequest
from opentelemetry.proto.collector.logs.v1.logs_service_pb2 import ExportLogsServiceRequest


def records(request):
    if isinstance(request, ExportTraceServiceRequest):
        return [span for r in request.resource_spans for s in r.scope_spans for span in s.spans]
    if isinstance(request, ExportMetricsServiceRequest):
        return [metric for r in request.resource_metrics for s in r.scope_metrics for metric in s.metrics]
    return [log for r in request.resource_logs for s in r.scope_logs for log in s.log_records]


def attributes(point):
    return {a.key: getattr(a.value, a.value.WhichOneof("value")) for a in point.attributes}


def verify(root):
    decoded = {}
    for path in sorted(root.glob("*.bin")):
        signal = path.stem.rsplit("-", 1)[1]
        request = {"traces": ExportTraceServiceRequest, "metrics": ExportMetricsServiceRequest,
                   "logs": ExportLogsServiceRequest}[signal]()
        request.ParseFromString(path.read_bytes())
        decoded[path.name] = request
    assert decoded, "no Unity binary request captures"

    for encoding, suffix in [("json", "json"), ("protobuf", "bin")]:
        paths = list(root.glob(f"metrics-{encoding}-*-metrics.{suffix}"))
        assert len(paths) == 1
        request = ExportMetricsServiceRequest()
        if encoding == "json":
            Parse(paths[0].read_text(), request)
        else:
            request.ParseFromString(paths[0].read_bytes())
        values = {m.name: m for m in records(request)}
        assert len(values) == 2, "same-name series must be grouped into one metric"
        sums = values["series.counter"].sum
        assert sums.aggregation_temporality == 1 and sums.is_monotonic
        assert {attributes(p)["region"]: p.as_double for p in sums.data_points} == {"east": 3, "west": 7}
        histogram = values["series.histogram"].histogram
        assert histogram.aggregation_temporality == 1
        series = {attributes(p)["region"]: p for p in histogram.data_points}
        assert set(series) == {"east", "west"}
        for region, p in series.items():
            assert list(p.explicit_bounds) == [0, 5, 10, 25, 50, 75, 100, 250, 500, 750, 1000, 2500, 5000, 7500, 10000]
            assert all(a < b for a, b in zip(p.explicit_bounds, p.explicit_bounds[1:]))
            assert len(p.bucket_counts) == len(p.explicit_bounds) + 1
            assert sum(p.bucket_counts) == p.count == 4
            assert p.HasField("min") and p.min == (0 if region == "east" else -2)
            assert p.HasField("max") and p.max == 10001
            if region == "east":
                assert p.HasField("sum") and math.isclose(p.sum, 10011.1)
                assert [p.bucket_counts[i] for i in [0, 1, 2, 15]] == [1, 1, 1, 1]
            else:
                assert not p.HasField("sum"), "negative histogram observations must omit sum"
                assert [p.bucket_counts[i] for i in [0, 1, 2, 15]] == [2, 1, 0, 1]

    live = [r for name, request in decoded.items() if name.startswith("live-protobuf-") for r in records(request)]
    spans = [r for r in live if r.DESCRIPTOR.name == "Span"]
    span = next(r for r in spans if r.name == "protocol.span")
    assert len(span.trace_id) == 16 and len(span.span_id) == 8
    assert span.start_time_unix_nano <= span.end_time_unix_nano
    assert span.flags & 1 and span.status.code == 1

    logs = [r for r in live if r.DESCRIPTOR.name == "LogRecord"]
    event = next(r for r in logs if r.event_name == "protocol.event")
    assert event.body.string_value == event.event_name
    assert attributes(event)["score"] == 42 and attributes(event)["ready"] is True
    assert attributes(event)["unimetry.event.duration_ns"] == event.observed_time_unix_nano - event.time_unix_nano
    assert any("binary error" in r.body.string_value for r in logs)

    metrics = {r.name: r for r in live if r.DESCRIPTOR.name == "Metric"}
    expected_attrs = {"region": "日本語", "round": -7, "ready": True, "ratio": .5}
    counter = metrics["protocol.counter"].sum
    assert counter.aggregation_temporality == 1 and counter.is_monotonic
    assert sum(p.as_double for p in counter.data_points) == 3
    assert attributes(counter.data_points[0]) == expected_attrs
    updown = metrics["protocol.updown"].sum
    assert updown.aggregation_temporality == 1 and not updown.is_monotonic
    assert sum(p.as_double for p in updown.data_points) == -2
    assert metrics["protocol.gauge"].gauge.data_points[0].as_double == 12

    hist = metrics["protocol.histogram"].histogram
    assert hist.aggregation_temporality == 1
    point = hist.data_points[0]
    assert attributes(point) == expected_attrs
    assert list(point.explicit_bounds) == [0, 5, 10, 25, 50, 75, 100, 250, 500, 750, 1000, 2500, 5000, 7500, 10000]
    assert len(point.bucket_counts) == len(point.explicit_bounds) + 1
    assert sum(point.bucket_counts) == point.count == 4
    assert [point.bucket_counts[i] for i in [0, 1, 2, 15]] == [1, 1, 1, 1]
    assert point.HasField("min") and point.min == 0
    assert point.HasField("max") and point.max == 10001
    assert point.HasField("sum") and math.isclose(point.sum, 10011.1)

    migrated = [r for name, request in decoded.items() if name.startswith("managed-migration-") for r in records(request)]
    migrated_logs = [r for r in migrated if r.DESCRIPTOR.name == "LogRecord"]
    migrated_spans = [r for r in migrated if r.DESCRIPTOR.name == "Span"]
    assert len(migrated_spans) == 5 and len(migrated_logs) == 10
    assert sorted(r.event_name for r in migrated_logs if r.event_name) == ["migration.event." + str(i) for i in range(5)]

    default = list(root.glob("default-json-*.json"))
    replay = list(root.glob("old-json-replay-*.json"))
    assert default and replay
    for path in default + replay:
        assert "resourceLogs" in json.loads(path.read_text())
    print(f"PASS: independently decoded {len(decoded)} binary HTTP requests; traces, metrics, logs/events, "
          f"15 migrated records, {len(default)} default JSON requests and {len(replay)} old JSON replays; "
          "both metric encodings preserve distinct fixed series, boundary/overflow counts, min/max and absent negative sum")


if __name__ == "__main__":
    verify(Path(sys.argv[1]))
