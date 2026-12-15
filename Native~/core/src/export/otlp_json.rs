//! Minimal OTLP/HTTP JSON encoding (no protobuf dependency).

use crate::logs::LogRecord;
use crate::metrics::{Kind, Point};
use crate::spans::FinishedSpan;

/// Builds an OTLP JSON traces payload for one resource/scope batch.
pub fn encode_traces_json(
    spans: &[FinishedSpan],
    service_name: &str,
    name_of: impl Fn(u32) -> String,
) -> String {
    let mut out = String::with_capacity(256 + spans.len() * 192);
    out.push_str(r#"{"resourceSpans":[{"resource":{"attributes":[{"key":"service.name","value":{"stringValue":""#);
    push_json_string(&mut out, service_name);
    out.push_str(r#""}}]},"scopeSpans":[{"scope":{"name":"unimetry.native","version":"0.1.0"},"spans":["#);
    for (index, span) in spans.iter().enumerate() {
        if index > 0 {
            out.push(',');
        }
        out.push_str(r#"{"traceId":""#);
        push_hex_u128(&mut out, span.trace_high, span.trace_low);
        out.push_str(r#"","spanId":""#);
        push_hex_u64(&mut out, span.span_id);
        out.push('"');
        if span.parent_span_id != 0 {
            out.push_str(r#","parentSpanId":""#);
            push_hex_u64(&mut out, span.parent_span_id);
            out.push('"');
        }
        out.push_str(r#","name":""#);
        push_json_string(&mut out, &name_of(span.name_id));
        out.push_str(r#"","kind":1,"startTimeUnixNano":""#);
        out.push_str(&span.start_unix_nanos.to_string());
        out.push_str(r#"","endTimeUnixNano":""#);
        out.push_str(&span.end_unix_nanos.to_string());
        out.push_str(r#"","status":{"code":"#);
        out.push_str(&status_code(span.status).to_string());
        out.push_str(r#"}}"#);
    }
    out.push_str("]}]}]}");
    out
}

/// One metric data point plus its instrument identity for OTLP JSON.
pub struct MetricExportPoint<'a> {
    pub name: &'a str,
    pub unit: &'a str,
    pub kind: Kind,
    pub point: Point,
    pub buckets: Option<&'a [u64]>,
}

/// Builds an OTLP JSON metrics payload.
pub fn encode_metrics_json(
    points: &[MetricExportPoint<'_>],
    service_name: &str,
    start_unix_nanos: u64,
    end_unix_nanos: u64,
) -> String {
    let mut out = String::with_capacity(256 + points.len() * 160);
    out.push_str(r#"{"resourceMetrics":[{"resource":{"attributes":[{"key":"service.name","value":{"stringValue":""#);
    push_json_string(&mut out, service_name);
    out.push_str(r#""}}]},"scopeMetrics":[{"scope":{"name":"unimetry.native","version":"0.1.0"},"metrics":["#);
    for (index, item) in points.iter().enumerate() {
        if index > 0 {
            out.push(',');
        }
        out.push_str(r#"{"name":""#);
        push_json_string(&mut out, item.name);
        out.push_str(r#"","unit":""#);
        push_json_string(&mut out, item.unit);
        out.push('"');
        match item.kind {
            Kind::Counter | Kind::UpDownCounter => {
                let temporary = if item.kind == Kind::Counter {
                    "true"
                } else {
                    "false"
                };
                out.push_str(r#","sum":{"aggregationTemporality":1,"isMonotonic":"#);
                out.push_str(temporary);
                out.push_str(r#","dataPoints":[{"asDouble":"#);
                out.push_str(&format_f64(item.point.sum));
                out.push_str(r#","startTimeUnixNano":""#);
                out.push_str(&start_unix_nanos.to_string());
                out.push_str(r#"","timeUnixNano":""#);
                out.push_str(&end_unix_nanos.to_string());
                out.push_str(r#""}]}"#);
            }
            Kind::Gauge => {
                out.push_str(r#","gauge":{"dataPoints":[{"asDouble":"#);
                out.push_str(&format_f64(item.point.sum));
                out.push_str(r#","timeUnixNano":""#);
                out.push_str(&end_unix_nanos.to_string());
                out.push_str(r#""}]}"#);
            }
            Kind::Histogram => {
                out.push_str(r#","histogram":{"aggregationTemporality":1,"dataPoints":[{"count":""#);
                out.push_str(&item.point.count.to_string());
                out.push_str(r#"","sum":"#);
                out.push_str(&format_f64(item.point.sum));
                out.push_str(r#","startTimeUnixNano":""#);
                out.push_str(&start_unix_nanos.to_string());
                out.push_str(r#"","timeUnixNano":""#);
                out.push_str(&end_unix_nanos.to_string());
                out.push('"');
                if let Some(buckets) = item.buckets {
                    out.push_str(r#","bucketCounts":["#);
                    for (b, count) in buckets.iter().enumerate() {
                        if b > 0 {
                            out.push(',');
                        }
                        out.push('"');
                        out.push_str(&count.to_string());
                        out.push('"');
                    }
                    out.push(']');
                }
                out.push_str(r#"}]}"#);
            }
        }
        out.push('}');
    }
    out.push_str("]}]}]}");
    out
}

/// Builds an OTLP JSON logs payload.
pub fn encode_logs_json(
    records: &[(LogRecord, &[u8])],
    service_name: &str,
) -> String {
    let mut out = String::with_capacity(256 + records.len() * 128);
    out.push_str(r#"{"resourceLogs":[{"resource":{"attributes":[{"key":"service.name","value":{"stringValue":""#);
    push_json_string(&mut out, service_name);
    out.push_str(r#""}}]},"scopeLogs":[{"scope":{"name":"unimetry.native","version":"0.1.0"},"logRecords":["#);
    for (index, (record, body)) in records.iter().enumerate() {
        if index > 0 {
            out.push(',');
        }
        out.push_str(r#"{"timeUnixNano":""#);
        out.push_str(&record.timestamp_unix_nanos.to_string());
        out.push_str(r#"","severityNumber":"#);
        out.push_str(&record.severity.to_string());
        out.push_str(r#","body":{"stringValue":""#);
        push_json_string(&mut out, &String::from_utf8_lossy(body));
        out.push('"');
        out.push('}');
        if (record.trace_high | record.trace_low) != 0 {
            out.push_str(r#","traceId":""#);
            push_hex_u128(&mut out, record.trace_high, record.trace_low);
            out.push_str(r#"","spanId":""#);
            push_hex_u64(&mut out, record.span_id);
            out.push('"');
        }
        out.push('}');
    }
    out.push_str("]}]}]}");
    out
}

fn status_code(status: u32) -> u32 {
    match status {
        1 => 1,
        2 => 2,
        _ => 0,
    }
}

fn format_f64(value: f64) -> String {
    if value.is_finite() {
        let mut text = value.to_string();
        if !text.contains('.') && !text.contains('e') && !text.contains('E') {
            text.push_str(".0");
        }
        text
    } else if value.is_nan() {
        "0.0".into()
    } else if value.is_sign_positive() {
        "1.7976931348623157e+308".into()
    } else {
        "-1.7976931348623157e+308".into()
    }
}

fn push_hex_u64(out: &mut String, value: u64) {
    use std::fmt::Write;
    let _ = write!(out, "{value:016x}");
}

fn push_hex_u128(out: &mut String, high: u64, low: u64) {
    use std::fmt::Write;
    let _ = write!(out, "{high:016x}{low:016x}");
}

pub(crate) fn push_json_string(out: &mut String, value: &str) {
    for ch in value.chars() {
        match ch {
            '"' => out.push_str("\\\""),
            '\\' => out.push_str("\\\\"),
            '\n' => out.push_str("\\n"),
            '\r' => out.push_str("\\r"),
            '\t' => out.push_str("\\t"),
            c if c.is_control() => {
                use std::fmt::Write;
                let _ = write!(out, "\\u{:04x}", c as u32);
            }
            c => out.push(c),
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::spans::FLAG_SAMPLED;

    #[test]
    fn encodes_a_span() {
        let span = FinishedSpan {
            trace_high: 1,
            trace_low: 2,
            span_id: 3,
            parent_span_id: 0,
            start_unix_nanos: 10,
            end_unix_nanos: 20,
            name_id: 7,
            baggage_id: 0,
            status: 1,
            flags: FLAG_SAMPLED,
        };
        let json = encode_traces_json(&[span], "game", |_| "match.load".into());
        assert!(json.contains("\"traceId\":\"00000000000000010000000000000002\""));
        assert!(json.contains("match.load"));
        assert!(json.contains(r#""stringValue":"game""#));
    }

    #[test]
    fn encodes_metrics_and_logs() {
        let point = MetricExportPoint {
            name: "hits",
            unit: "1",
            kind: Kind::Counter,
            point: Point {
                series: 1,
                kind: Kind::Counter,
                count: 2,
                sum: 3.0,
                min: 0.0,
                max: 0.0,
                bucket_index: 0,
            },
            buckets: None,
        };
        let metrics = encode_metrics_json(&[point], "game", 1, 2);
        assert!(metrics.contains("\"name\":\"hits\""));
        assert!(metrics.contains("resourceMetrics"));

        let record = LogRecord {
            severity: 9,
            timestamp_unix_nanos: 5,
            trace_high: 1,
            trace_low: 2,
            span_id: 3,
            ..LogRecord::default()
        };
        let body = b"hello";
        let logs = encode_logs_json(&[(record, body.as_slice())], "game");
        assert!(logs.contains("hello"));
        assert!(logs.contains("resourceLogs"));
    }
}
