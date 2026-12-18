//! Minimal OTLP/HTTP JSON encoding (no protobuf dependency).

use crate::logs::{resolve_event_for_export, LogRecord, Logs, OwnedParsedEvent, FLAG_EVENT};
use crate::metrics::OwnedAttr;
#[cfg(test)]
use crate::metrics::{Kind, Point};
use crate::spans::FinishedSpan;

/// Builds an OTLP JSON traces payload for one resource/scope batch.
/// `baggage_of` resolves a finished span's baggage set id into string attributes.
pub fn encode_traces_json(
    spans: &[FinishedSpan],
    resource_attrs: &[OwnedAttr],
    fallback_service: &str,
    name_of: impl Fn(u32) -> String,
    baggage_of: impl Fn(u32) -> Vec<(String, String)>,
) -> String {
    let mut out = String::with_capacity(256 + spans.len() * 192);
    out.push_str(r#"{"resourceSpans":[{"resource":{"attributes":["#);
    push_resource_attributes_json(&mut out, resource_attrs, fallback_service);
    out.push_str(r#"]},"scopeSpans":[{"scope":{"name":"unimetry.native","version":"0.1.0"},"spans":["#);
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
        out.push('}');
        let attrs = baggage_of(span.baggage_id);
        if !attrs.is_empty() {
            out.push_str(r#","attributes":["#);
            for (attr_index, (key, value)) in attrs.iter().enumerate() {
                if attr_index > 0 {
                    out.push(',');
                }
                out.push_str(r#"{"key":""#);
                push_json_string(&mut out, key);
                out.push_str(r#"","value":{"stringValue":""#);
                push_json_string(&mut out, value);
                out.push_str(r#""}}"#);
            }
            out.push(']');
        }
        out.push('}');
    }
    out.push_str("]}]}]}");
    out
}

pub use super::otlp_proto::MetricExportPoint;

/// Both encodings share the generated request built from the same metric snapshot.
pub fn encode_metrics_json(
    points: &[MetricExportPoint<'_>],
    resource_attrs: &[OwnedAttr],
    fallback_service: &str,
    start_unix_nanos: u64,
    end_unix_nanos: u64,
) -> String {
    serde_json::to_string(&super::otlp_proto::metrics_request(
        points,
        resource_attrs,
        fallback_service,
        start_unix_nanos,
        end_unix_nanos,
    ))
    .expect("OTLP metric request contains only supported protobuf fields")
}

/// Builds an OTLP JSON logs payload.
/// `logs` resolves [`crate::logs::FLAG_EVENT_REF`] bodies; expanded events parse from `body` alone.
pub fn encode_logs_json(
    records: &[(LogRecord, &[u8])],
    resource_attrs: &[OwnedAttr],
    fallback_service: &str,
    logs: Option<&Logs>,
) -> String {
    let mut out = String::with_capacity(256 + records.len() * 128);
    out.push_str(r#"{"resourceLogs":[{"resource":{"attributes":["#);
    push_resource_attributes_json(&mut out, resource_attrs, fallback_service);
    out.push_str(r#"]},"scopeLogs":[{"scope":{"name":"unimetry.native","version":"0.1.0"},"logRecords":["#);
    for (index, (record, body)) in records.iter().enumerate() {
        if index > 0 {
            out.push(',');
        }
        if record.flags & FLAG_EVENT != 0 {
            if let Some(event) = resolve_event_for_export(record.flags, body, logs) {
                push_event_record(&mut out, record, &event);
                continue;
            }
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

fn push_event_record(out: &mut String, record: &LogRecord, event: &OwnedParsedEvent) {
    let end = record.timestamp_unix_nanos;
    let start = event.start_unix_nanos;
    let duration = end.saturating_sub(start);
    out.push_str(r#"{"timeUnixNano":""#);
    out.push_str(&start.to_string());
    out.push_str(r#"","observedTimeUnixNano":""#);
    out.push_str(&end.to_string());
    out.push_str(r#"","severityNumber":"#);
    out.push_str(&record.severity.to_string());
    out.push_str(r#","severityText":""#);
    out.push_str(severity_text(record.severity));
    out.push_str(r#"","eventName":""#);
    push_json_string(out, &event.name);
    out.push_str(r#"","body":{"stringValue":""#);
    push_json_string(out, &event.name);
    out.push_str(r#""},"attributes":[{"key":"unimetry.event.duration_ns","value":{"intValue":""#);
    out.push_str(&duration.to_string());
    out.push_str(r#""}}"#);
    for (kind, key, text, bits) in &event.attributes {
        out.push_str(r#",{"key":""#);
        push_json_string(out, key);
        out.push_str(r#"","value":{"#);
        match *kind {
            0 => {
                out.push_str(r#""stringValue":""#);
                push_json_string(out, text.as_deref().unwrap_or(""));
                out.push('"');
            }
            1 => {
                out.push_str(r#""intValue":""#);
                out.push_str(&(*bits as i64).to_string());
                out.push('"');
            }
            2 => {
                out.push_str(r#""doubleValue":"#);
                out.push_str(&format_f64(f64::from_bits(*bits)));
            }
            3 => {
                out.push_str(r#""boolValue":"#);
                out.push_str(if *bits != 0 { "true" } else { "false" });
            }
            _ => {
                out.push_str(r#""stringValue":"""#);
            }
        }
        out.push_str(r#"}}"#);
    }
    out.push(']');
    if (record.trace_high | record.trace_low) != 0 {
        out.push_str(r#","traceId":""#);
        push_hex_u128(out, record.trace_high, record.trace_low);
        out.push_str(r#"","spanId":""#);
        push_hex_u64(out, record.span_id);
        out.push('"');
    }
    out.push('}');
}

fn push_resource_attributes_json(out: &mut String, resource_attrs: &[OwnedAttr], fallback_service: &str) {
    use crate::metrics::OwnedValue;
    if resource_attrs.is_empty() {
        out.push_str(r#"{"key":"service.name","value":{"stringValue":""#);
        push_json_string(out, fallback_service);
        out.push_str(r#""}}"#);
        return;
    }
    for (index, attr) in resource_attrs.iter().enumerate() {
        if index > 0 {
            out.push(',');
        }
        out.push_str(r#"{"key":""#);
        push_json_string(out, &attr.key);
        out.push_str(r#"","value":{"#);
        match &attr.value {
            OwnedValue::Str(v) => {
                out.push_str(r#""stringValue":""#);
                push_json_string(out, v);
                out.push('"');
            }
            OwnedValue::Int(v) => {
                out.push_str(r#""intValue":""#);
                out.push_str(&v.to_string());
                out.push('"');
            }
            OwnedValue::Double(v) => {
                out.push_str(r#""doubleValue":"#);
                out.push_str(&format_f64(*v));
            }
            OwnedValue::Bool(v) => {
                out.push_str(r#""boolValue":"#);
                out.push_str(if *v { "true" } else { "false" });
            }
        }
        out.push_str(r#"}}"#);
    }
}

fn severity_text(severity: u32) -> &'static str {
    match severity {
        1 => "TRACE",
        5 => "DEBUG",
        9 => "INFO",
        13 => "WARN",
        17 => "ERROR",
        21 => "FATAL",
        _ => "INFO",
    }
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
        let json = encode_traces_json(&[span], &[], "game", |_| "match.load".into(), |_| Vec::new());
        assert!(json.contains("\"traceId\":\"00000000000000010000000000000002\""));
        assert!(json.contains("match.load"));
        assert!(json.contains(r#""stringValue":"game""#));
        assert!(!json.contains("\"attributes\":[{\"key\":\"user.id\""));
    }

    #[test]
    fn encodes_span_baggage_as_attributes_and_keeps_parent() {
        let span = FinishedSpan {
            trace_high: 1,
            trace_low: 2,
            span_id: 3,
            parent_span_id: 9,
            start_unix_nanos: 10,
            end_unix_nanos: 20,
            name_id: 7,
            baggage_id: 11,
            status: 1,
            flags: FLAG_SAMPLED,
        };
        let json = encode_traces_json(
            &[span],
            &[],
            "game",
            |_| "match.load".into(),
            |id| {
                assert_eq!(id, 11);
                vec![
                    ("user.id".into(), "42".into()),
                    ("session.id".into(), "abc".into()),
                ]
            },
        );
        assert!(json.contains(r#""parentSpanId":"0000000000000009""#));
        assert!(json.contains(r#""key":"user.id","value":{"stringValue":"42"}"#));
        assert!(json.contains(r#""key":"session.id","value":{"stringValue":"abc"}"#));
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
            buckets: None, attributes: &[], bounds: None,
        };
        let metrics = encode_metrics_json(&[point], &[], "game", 1, 2);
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
        let logs = encode_logs_json(&[(record, body.as_slice())], &[], "game", None);
        assert!(logs.contains("hello"));
        assert!(logs.contains("resourceLogs"));
    }

    #[test]
    fn encodes_an_event_log_record() {
        use crate::logs::{LogConfig, Logs, FLAG_EVENT};
        use crate::metrics::{Attr, AttrValue};

        let table = Logs::new(LogConfig {
            shards: 1,
            queue_per_shard: 4,
            max_message_bytes: 256,
        });
        let name: Vec<u16> = "quest.clear".encode_utf16().collect();
        let attrs = [Attr {
            key: "region",
            value: AttrValue::Str("eu"),
        }];
        let record = LogRecord {
            severity: 9,
            timestamp_unix_nanos: 50,
            flags: FLAG_EVENT,
            ..LogRecord::default()
        };
        table.emit_event(0, &record, &name, 10, &attrs).unwrap();
        let mut body = [0u8; 256];
        let got = table.pop(&mut body).unwrap();
        let length = (got.body_len as usize).min(body.len());
        let json = encode_logs_json(&[(got, &body[..length])], &[], "game", Some(&table));
        assert!(json.contains(r#""eventName":"quest.clear""#));
        assert!(json.contains(r#""timeUnixNano":"10""#));
        assert!(json.contains(r#""observedTimeUnixNano":"50""#));
        assert!(json.contains("unimetry.event.duration_ns"));
        assert!(json.contains(r#""stringValue":"eu""#));
    }

    #[test]
    fn encodes_an_event_ref_log_record() {
        use crate::logs::{LogConfig, Logs};
        use crate::metrics::{Attr, AttrValue};

        let table = Logs::new(LogConfig {
            shards: 1,
            queue_per_shard: 4,
            max_message_bytes: 64,
        });
        let name_id = table.register_event_name("quest.clear").unwrap();
        let attr_set = table
            .register_event_attr_set(&[Attr {
                key: "region",
                value: AttrValue::Str("eu"),
            }])
            .unwrap();
        let record = LogRecord {
            severity: 9,
            timestamp_unix_nanos: 50,
            ..LogRecord::default()
        };
        table
            .emit_event_ids(0, &record, name_id, 10, attr_set)
            .unwrap();
        let mut body = [0u8; 64];
        let got = table.pop(&mut body).unwrap();
        let length = (got.body_len as usize).min(body.len());
        let json = encode_logs_json(&[(got, &body[..length])], &[], "game", Some(&table));
        assert!(json.contains(r#""eventName":"quest.clear""#));
        assert!(json.contains(r#""stringValue":"eu""#));
        assert_eq!(got.body_len, 16);
    }
}
