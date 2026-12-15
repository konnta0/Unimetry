//! Minimal OTLP/HTTP JSON encoding for finished spans (no protobuf dependency yet).

use crate::spans::FinishedSpan;

/// Builds an OTLP JSON traces payload for one resource/scope batch.
pub fn encode_traces_json(
    spans: &[FinishedSpan],
    service_name: &str,
    name_of: impl Fn(u32) -> String,
) -> String {
    let mut out = String::with_capacity(256 + spans.len() * 192);
    out.push_str(r#"{"resourceSpans":[{"resource":{"attributes":[{"key":"service.name","value":{"stringValue":"#);
    push_json_string(&mut out, service_name);
    out.push_str(r#"}}]},"scopeSpans":[{"scope":{"name":"unimetry.native","version":"0.1.0"},"spans":["#);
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

fn status_code(status: u32) -> u32 {
    match status {
        1 => 1, // OK
        2 => 2, // ERROR
        _ => 0, // UNSET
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

fn push_json_string(out: &mut String, value: &str) {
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
        assert!(json.contains("\"spanId\":\"0000000000000003\""));
        assert!(json.contains("match.load"));
        assert!(json.contains("service.name"));
    }
}
