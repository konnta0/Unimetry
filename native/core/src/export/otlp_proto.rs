//! OTLP/HTTP binary Protobuf. Only the export thread constructs generated messages.
//! Types and JSON mapping come from the official OpenTelemetry Rust proto crate;
//! no schemas, code generators, network clients or downloads run in the player.

use opentelemetry_proto::tonic::{
    collector::{logs::v1::ExportLogsServiceRequest, metrics::v1::ExportMetricsServiceRequest,
        trace::v1::ExportTraceServiceRequest},
    common::v1::{any_value::Value, AnyValue, InstrumentationScope, KeyValue},
    logs::v1::{LogRecord as ProtoLog, ResourceLogs, ScopeLogs},
    metrics::v1::{metric::Data, number_data_point, Gauge, Histogram, HistogramDataPoint,
        Metric, NumberDataPoint, ResourceMetrics, ScopeMetrics, Sum},
    resource::v1::Resource,
    trace::v1::{ResourceSpans, ScopeSpans, Span, Status},
};
use prost::Message;
use crate::logs::{resolve_event_for_export, LogRecord, Logs, FLAG_EVENT};
use crate::metrics::{Kind, OwnedAttr, OwnedValue, Point};
use crate::spans::{FinishedSpan, FLAG_SAMPLED};
/// One collected series, shared by both encodings. Bounds come from the aggregator.
pub struct MetricExportPoint<'a> {
    pub name: &'a str,
    pub unit: &'a str,
    pub kind: Kind,
    pub point: Point,
    pub buckets: Option<&'a [u64]>,
    pub bounds: Option<&'a [f64]>,
    pub attributes: &'a [OwnedAttr],
}

fn kv(key: &str, value: Value) -> KeyValue {
    KeyValue { key: key.into(), value: Some(AnyValue { value: Some(value) }), ..Default::default() }
}
fn resource(resource_attrs: &[OwnedAttr], fallback_service: &str) -> Option<Resource> {
    let mut attributes = attrs(resource_attrs);
    if attributes.is_empty() && !fallback_service.is_empty() {
        attributes.push(kv("service.name", Value::StringValue(fallback_service.into())));
    }
    Some(Resource { attributes, ..Default::default() })
}
fn scope() -> Option<InstrumentationScope> {
    Some(InstrumentationScope { name: "unimetry.native".into(), version: "0.1.0".into(), ..Default::default() })
}
fn trace_id(high: u64, low: u64) -> Vec<u8> {
    [high.to_be_bytes(), low.to_be_bytes()].concat()
}
fn attrs(items: &[OwnedAttr]) -> Vec<KeyValue> {
    items.iter().map(|a| kv(&a.key, match &a.value {
        OwnedValue::Str(v) => Value::StringValue(v.clone()),
        OwnedValue::Int(v) => Value::IntValue(*v),
        OwnedValue::Double(v) => Value::DoubleValue(*v),
        OwnedValue::Bool(v) => Value::BoolValue(*v),
    })).collect()
}

pub fn encode_traces_proto(
    spans: &[FinishedSpan],
    resource_attrs: &[OwnedAttr],
    fallback_service: &str,
    name_of: impl Fn(u32) -> String,
    baggage_of: impl Fn(u32) -> Vec<(String, String)>,
) -> Vec<u8> {
    ExportTraceServiceRequest { resource_spans: vec![ResourceSpans {
        resource: resource(resource_attrs, fallback_service), scope_spans: vec![ScopeSpans {
            scope: scope(), spans: spans.iter().map(|s| {
                let attributes = baggage_of(s.baggage_id)
                    .into_iter()
                    .map(|(key, value)| kv(&key, Value::StringValue(value)))
                    .collect();
                Span {
                    trace_id: trace_id(s.trace_high, s.trace_low),
                    span_id: s.span_id.to_be_bytes().to_vec(),
                    parent_span_id: if s.parent_span_id == 0 {
                        vec![]
                    } else {
                        s.parent_span_id.to_be_bytes().to_vec()
                    },
                    name: name_of(s.name_id),
                    kind: 1,
                    start_time_unix_nano: s.start_unix_nanos,
                    end_time_unix_nano: s.end_unix_nanos,
                    attributes,
                    flags: if s.flags & FLAG_SAMPLED != 0 { 1 } else { 0 },
                    status: Some(Status {
                        code: if s.status <= 2 { s.status as i32 } else { 0 },
                        ..Default::default()
                    }),
                    ..Default::default()
                }
            }).collect(), ..Default::default()
        }], ..Default::default()
    }] }.encode_to_vec()
}

pub fn encode_metrics_proto(
    points: &[MetricExportPoint<'_>],
    resource_attrs: &[OwnedAttr],
    fallback_service: &str,
    start: u64,
    end: u64,
) -> Vec<u8> {
    metrics_request(points, resource_attrs, fallback_service, start, end).encode_to_vec()
}

pub fn metrics_request(
    points: &[MetricExportPoint<'_>],
    resource_attrs: &[OwnedAttr],
    fallback_service: &str,
    start: u64,
    end: u64,
) -> ExportMetricsServiceRequest {
    let mut metrics: Vec<Metric> = Vec::new();
    for item in points {
        let attributes = item.attributes;
        let point = NumberDataPoint {
            attributes: attrs(attributes), start_time_unix_nano: if item.kind == Kind::Gauge { 0 } else { start },
            time_unix_nano: end, value: Some(number_data_point::Value::AsDouble(item.point.sum)), ..Default::default()
        };
        let data = match item.kind {
            Kind::Counter | Kind::UpDownCounter => Data::Sum(Sum {
                data_points: vec![point], aggregation_temporality: 1, is_monotonic: item.kind == Kind::Counter,
            }),
            Kind::Gauge => Data::Gauge(Gauge { data_points: vec![point] }),
            Kind::Histogram => Data::Histogram(Histogram {
                aggregation_temporality: 1, data_points: vec![HistogramDataPoint {
                    attributes: attrs(attributes), start_time_unix_nano: start, time_unix_nano: end,
                    count: item.point.count,
                    // OTLP omits sum when negative observations make it non-monotonic.
                    sum: if item.point.min < 0.0 { None } else { Some(item.point.sum) },
                    bucket_counts: item.buckets.unwrap_or(&[]).to_vec(), explicit_bounds: item.bounds.unwrap_or(&[]).to_vec(),
                    min: Some(item.point.min), max: Some(item.point.max), ..Default::default()
                }],
            }),
        };
        if let Some(existing) = metrics.iter_mut().find(|m| m.name == item.name && m.unit == item.unit) {
            match (existing.data.as_mut(), data) {
                (Some(Data::Sum(a)), Data::Sum(b)) => a.data_points.extend(b.data_points),
                (Some(Data::Gauge(a)), Data::Gauge(b)) => a.data_points.extend(b.data_points),
                (Some(Data::Histogram(a)), Data::Histogram(b)) => a.data_points.extend(b.data_points),
                _ => unreachable!("the registry enforces one kind per instrument name"),
            }
        } else {
            metrics.push(Metric { name: item.name.into(), unit: item.unit.into(), data: Some(data), ..Default::default() });
        }
    }
    ExportMetricsServiceRequest { resource_metrics: vec![ResourceMetrics {
        resource: resource(resource_attrs, fallback_service),
        scope_metrics: vec![ScopeMetrics { scope: scope(), metrics, ..Default::default() }],
        ..Default::default()
    }] }
}

pub fn encode_logs_proto(
    records: &[(LogRecord, &[u8])],
    resource_attrs: &[OwnedAttr],
    fallback_service: &str,
    logs: Option<&Logs>,
) -> Vec<u8> {
    let log_records = records.iter().map(|(r, body)| {
        let mut log = ProtoLog {
            time_unix_nano: r.timestamp_unix_nanos, severity_number: r.severity as i32,
            body: Some(AnyValue { value: Some(Value::StringValue(String::from_utf8_lossy(body).into_owned())) }),
            ..Default::default()
        };
        if r.trace_high | r.trace_low != 0 {
            log.trace_id = trace_id(r.trace_high, r.trace_low);
            log.span_id = r.span_id.to_be_bytes().to_vec();
        }
        if r.flags & FLAG_EVENT != 0 {
            if let Some(event) = resolve_event_for_export(r.flags, body, logs) {
                log.time_unix_nano = event.start_unix_nanos;
                log.observed_time_unix_nano = r.timestamp_unix_nanos;
                log.event_name = event.name.clone();
                log.severity_text = match r.severity { 1 => "TRACE", 5 => "DEBUG", 13 => "WARN", 17 => "ERROR", 21 => "FATAL", _ => "INFO" }.into();
                log.body = Some(AnyValue { value: Some(Value::StringValue(event.name.clone())) });
                log.attributes.push(kv("unimetry.event.duration_ns", Value::IntValue(r.timestamp_unix_nanos.saturating_sub(event.start_unix_nanos).min(i64::MAX as u64) as i64)));
                for (kind, key, text, bits) in event.attributes {
                    log.attributes.push(kv(&key, match kind {
                        0 => Value::StringValue(text.unwrap_or_default()),
                        1 => Value::IntValue(bits as i64), 2 => Value::DoubleValue(f64::from_bits(bits)),
                        3 => Value::BoolValue(bits != 0), _ => continue,
                    }));
                }
            }
        }
        log
    }).collect();
    ExportLogsServiceRequest { resource_logs: vec![ResourceLogs {
        resource: resource(resource_attrs, fallback_service),
        scope_logs: vec![ScopeLogs { scope: scope(), log_records, ..Default::default() }],
        ..Default::default()
    }] }.encode_to_vec()
}

/// Legacy managed records are JSON until export. Preserve the official OTLP JSON
/// mapping (hex IDs, string int64, typed AnyValue) when converting on that path.
pub fn json_to_proto(signal: u32, json: &[u8]) -> Result<Vec<u8>, i32> {
    match signal {
        0 => serde_json::from_slice::<ExportTraceServiceRequest>(json).map(|v| v.encode_to_vec()),
        1 => serde_json::from_slice::<ExportMetricsServiceRequest>(json).map(|v| v.encode_to_vec()),
        2 => serde_json::from_slice::<ExportLogsServiceRequest>(json).map(|v| v.encode_to_vec()),
        _ => return Err(crate::ERR_ARGUMENT),
    }.map_err(|_| crate::ERR_ARGUMENT)
}

/// 0 full success, 1 partial success/warning, negative malformed response.
pub fn validate_response(signal: u32, body: &[u8]) -> i32 {
    use opentelemetry_proto::tonic::collector::{logs::v1::ExportLogsServiceResponse,
        metrics::v1::ExportMetricsServiceResponse, trace::v1::ExportTraceServiceResponse};
    let partial = match signal {
        0 => ExportTraceServiceResponse::decode(body).map(|r| r.partial_success.is_some()),
        1 => ExportMetricsServiceResponse::decode(body).map(|r| r.partial_success.is_some()),
        2 => ExportLogsServiceResponse::decode(body).map(|r| r.partial_success.is_some()),
        _ => return crate::ERR_ARGUMENT,
    };
    partial.map(|p| if p { 1 } else { 0 }).unwrap_or(crate::ERR_ARGUMENT)
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::{engine::{Engine, Config}, metrics::{Attr, AttrValue, HISTOGRAM_BOUNDS}};

    #[test]
    fn histogram_preserves_attributes_boundaries_counts_and_extrema() {
        let engine = Engine::new(Config::default()).unwrap();
        engine.start();
        let instrument = engine.metric_register_instrument("latency", "ms", Kind::Histogram).unwrap();
        let series = engine.metric_series(instrument, &[
            Attr { key: "region", value: AttrValue::Str("日本語") },
            Attr { key: "players", value: AttrValue::Int(-7) },
            Attr { key: "ratio", value: AttrValue::Double(0.5) },
            Attr { key: "ready", value: AttrValue::Bool(true) },
        ]).unwrap();
        for value in [0.0, 5.0, 5.1, 10001.0] { engine.metric_record(series, value).unwrap(); }
        let window = engine.metrics_collect().unwrap();
        let point = engine.metrics().point(0).unwrap();
        let buckets = engine.metrics().buckets(point.bucket_index).unwrap();
        let (_, _, _, attributes) = engine.metrics().series_info(series).unwrap();
        let bytes = encode_metrics_proto(&[MetricExportPoint { name: "latency", unit: "ms", kind: Kind::Histogram, point, buckets: Some(&buckets), bounds: Some(&HISTOGRAM_BOUNDS), attributes: &attributes }],
            &[], "game", window.start_unix_nanos, window.end_unix_nanos);
        let decoded = ExportMetricsServiceRequest::decode(bytes.as_slice()).unwrap();
        let metric = &decoded.resource_metrics[0].scope_metrics[0].metrics[0];
        let Some(Data::Histogram(hist)) = &metric.data else { panic!("histogram expected") };
        assert_eq!(hist.aggregation_temporality, 1);
        let p = &hist.data_points[0];
        assert_eq!(p.attributes.len(), 4);
        assert!(p.attributes.iter().any(|a| a.value.as_ref().unwrap().value == Some(Value::IntValue(-7))));
        assert_eq!(p.explicit_bounds, HISTOGRAM_BOUNDS);
        assert_eq!(p.bucket_counts.len(), p.explicit_bounds.len() + 1);
        assert_eq!(p.bucket_counts.iter().sum::<u64>(), p.count);
        assert_eq!((p.bucket_counts[0], p.bucket_counts[1], p.bucket_counts[2], p.bucket_counts[15]), (1, 1, 1, 1));
        assert_eq!((p.count, p.min, p.max, p.sum), (4, Some(0.0), Some(10001.0), Some(10011.1)));
    }

    #[test]
    fn metric_series_are_grouped_and_negative_histogram_sum_is_absent() {
        use crate::metrics::Point;
        let point = Point { series: 1, kind: Kind::Histogram, count: 2, sum: 1.0, min: -1.0, max: 2.0, bucket_index: 0 };
        let mut buckets = [0; 16]; buckets[0] = 1; buckets[1] = 1;
        let attrs = [OwnedAttr { key: "other".into(), value: OwnedValue::Bool(true) }];
        let points = [MetricExportPoint { name: "h", unit: "1", kind: Kind::Histogram, point, buckets: Some(&buckets), bounds: Some(&HISTOGRAM_BOUNDS), attributes: &[] },
            MetricExportPoint { name: "h", unit: "1", kind: Kind::Histogram, point, buckets: Some(&buckets), bounds: Some(&HISTOGRAM_BOUNDS), attributes: &attrs }];
        let bytes = encode_metrics_proto(&points, &[], "game", 1, 2);
        let request = ExportMetricsServiceRequest::decode(bytes.as_slice()).unwrap();
        let metrics = &request.resource_metrics[0].scope_metrics[0].metrics;
        assert_eq!(metrics.len(), 1);
        let Some(Data::Histogram(hist)) = &metrics[0].data else { panic!() };
        assert_eq!(hist.data_points.len(), 2);
        assert!(hist.data_points[0].sum.is_none());
        let json = super::super::otlp_json::encode_metrics_json(&points, &[], "game", 1, 2);
        let json_request: ExportMetricsServiceRequest = serde_json::from_str(&json).unwrap();
        assert_eq!(request, json_request, "JSON and Protobuf must carry identical series and histogram semantics");
    }

    #[test]
    fn resource_attributes_are_emitted_on_metrics() {
        use crate::metrics::Point;
        let resource_attrs = [OwnedAttr {
            key: "deployment.environment".into(),
            value: OwnedValue::Str("staging".into()),
        }];
        let point = Point {
            series: 1,
            kind: Kind::Counter,
            count: 1,
            sum: 1.0,
            min: 0.0,
            max: 0.0,
            bucket_index: 0,
        };
        let points = [MetricExportPoint {
            name: "hits",
            unit: "1",
            kind: Kind::Counter,
            point,
            buckets: None,
            bounds: None,
            attributes: &[],
        }];
        let bytes = encode_metrics_proto(&points, &resource_attrs, "fallback", 1, 2);
        let request = ExportMetricsServiceRequest::decode(bytes.as_slice()).unwrap();
        let attrs = &request.resource_metrics[0].resource.as_ref().unwrap().attributes;
        assert!(attrs.iter().any(|a| {
            a.key == "deployment.environment"
                && a.value.as_ref().unwrap().value == Some(Value::StringValue("staging".into()))
        }));
        assert!(!attrs.iter().any(|a| a.key == "service.name" && a.value.as_ref().unwrap().value == Some(Value::StringValue("fallback".into()))),
            "fallback service.name is only used when resource attrs are empty");
    }

    #[test]
    fn traces_have_byte_ids_parent_timestamps_status_and_sampled_flags() {
        let span = FinishedSpan { trace_high: 1, trace_low: 2, span_id: 3, parent_span_id: 4,
            start_unix_nanos: 10, end_unix_nanos: 20, name_id: 1, baggage_id: 0, status: 2, flags: FLAG_SAMPLED };
        let bytes = encode_traces_proto(&[span], &[], "game", |_| "test.span".into(), |_| Vec::new());
        let request = ExportTraceServiceRequest::decode(bytes.as_slice()).unwrap();
        let span = &request.resource_spans[0].scope_spans[0].spans[0];
        assert_eq!(span.trace_id, trace_id(1, 2));
        assert_eq!(span.span_id, 3u64.to_be_bytes());
        assert_eq!(span.parent_span_id, 4u64.to_be_bytes());
        assert_eq!((span.start_time_unix_nano, span.end_time_unix_nano), (10, 20));
        assert_eq!(span.status.as_ref().unwrap().code, 2);
        assert_eq!(span.flags, 1);
        assert!(span.attributes.is_empty());
    }

    #[test]
    fn traces_emit_baggage_as_span_attributes() {
        let span = FinishedSpan { trace_high: 1, trace_low: 2, span_id: 3, parent_span_id: 4,
            start_unix_nanos: 10, end_unix_nanos: 20, name_id: 1, baggage_id: 7, status: 1, flags: FLAG_SAMPLED };
        let bytes = encode_traces_proto(&[span], &[], "game", |_| "test.span".into(), |id| {
            assert_eq!(id, 7);
            vec![("user.id".into(), "42".into())]
        });
        let request = ExportTraceServiceRequest::decode(bytes.as_slice()).unwrap();
        let span = &request.resource_spans[0].scope_spans[0].spans[0];
        assert_eq!(span.attributes.len(), 1);
        assert_eq!(span.attributes[0].key, "user.id");
        assert_eq!(
            span.attributes[0].value.as_ref().unwrap().value,
            Some(Value::StringValue("42".into()))
        );
    }

    #[test]
    fn legacy_json_conversion_and_export_response_decoding() {
        let json = br#"{"resourceLogs":[{"scopeLogs":[{"logRecords":[{"timeUnixNano":"123","traceId":"00000000000000010000000000000002","spanId":"0000000000000003","body":{"stringValue":"hello"},"attributes":[{"key":"n","value":{"intValue":"-9"}}]}]}]}]}"#;
        let bytes = json_to_proto(2, json).unwrap();
        let request = ExportLogsServiceRequest::decode(bytes.as_slice()).unwrap();
        let log = &request.resource_logs[0].scope_logs[0].log_records[0];
        assert_eq!(log.time_unix_nano, 123);
        assert_eq!(log.trace_id, trace_id(1, 2));
        assert_eq!(log.attributes[0].value.as_ref().unwrap().value, Some(Value::IntValue(-9)));
        assert!(json_to_proto(3, json).is_err());
        assert!(json_to_proto(2, b"invalid").is_err());
        for signal in 0..3 {
            assert_eq!(validate_response(signal, &[]), 0);
            assert_eq!(validate_response(signal, &[10, 2, 8, 1]), 1);
            assert!(validate_response(signal, &[255]).is_negative());
        }
    }
}
