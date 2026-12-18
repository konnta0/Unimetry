//! C ABI.
//!
//! * Every function returns an `i32` status: 0 or a positive value on success, a negative code on
//!   failure. Results come back through out pointers.
//! * Every function catches panics (`panic = "unwind"` in `Cargo.toml` is required).
//! * Pointers from C# are borrowed for the duration of one call, checked for null and alignment,
//!   and never stored. Lengths are bounded before a slice is formed.
//! * Structs are `#[repr(C)]` and contain only integers, floats and pointers.

use crate::engine::{Config, Engine, MAX_RESOURCE_ATTRIBUTES};
use crate::logs::LogRecord;
use crate::metrics::{Attr, AttrValue, Kind, OwnedAttr, OwnedValue, MAX_RAW_ATTRIBUTES};
use crate::spans::{FinishedSpan, ParentContext};
use crate::{guard, ERR_ARGUMENT, ERR_STATE};

pub const ABI_VERSION: u32 = 10;

const MAX_TEXT_BYTES: usize = 1 << 20;
/// Most spans one `unimetry_span_pop_many` call returns. The batch buffer lives on the stack.
const MAX_POP_BATCH: usize = 128;
const MAX_NAME_BYTES: usize = 4096;

/// Passed to `unimetry_init_with_config`. A zero field selects the default.
#[repr(C)]
#[derive(Clone, Copy)]
pub struct InitConfigRaw {
    pub struct_size: u32,
    pub shards: u32,
    pub span_slots_per_shard: u32,
    pub span_queue_per_shard: u32,
    pub max_span_names: u32,
    pub max_series: u32,
    pub max_histogram_series: u32,
    pub max_attributes: u32,
    pub log_queue_per_shard: u32,
    pub log_max_message_bytes: u32,
}

/// Parent context for `unimetry_span_start`. `flags`: bit 0 sampled, bit 1 remote.
#[repr(C)]
#[derive(Clone, Copy)]
pub struct SpanContextRaw {
    pub trace_high: u64,
    pub trace_low: u64,
    pub span_id: u64,
    pub flags: u32,
    pub reserved: u32,
}

/// Result of `unimetry_span_start`. `flags` bit 0 is set when the span is recorded.
#[repr(C)]
#[derive(Clone, Copy)]
pub struct SpanStartRaw {
    pub handle: u64,
    pub trace_high: u64,
    pub trace_low: u64,
    pub span_id: u64,
    pub parent_span_id: u64,
    pub flags: u32,
    pub reserved: u32,
}

#[repr(C)]
#[derive(Clone, Copy)]
pub struct FinishedSpanRaw {
    pub trace_high: u64,
    pub trace_low: u64,
    pub span_id: u64,
    pub parent_span_id: u64,
    pub start_unix_nanos: u64,
    pub end_unix_nanos: u64,
    pub name_id: u32,
    pub baggage_id: u32,
    pub status: u32,
    pub flags: u32,
}

/// One metric attribute. `kind`: 0 string, 1 integer, 2 double, 3 bool. For a string the text is
/// `text`/`text_len`; for the other kinds the value is in `bits` (a double as its bit pattern).
#[repr(C)]
#[derive(Clone, Copy)]
pub struct AttrRaw {
    pub key: *const u8,
    pub key_len: u32,
    pub kind: u32,
    pub text: *const u8,
    pub text_len: u32,
    pub reserved: u32,
    pub bits: u64,
}

#[repr(C)]
#[derive(Clone, Copy)]
pub struct CollectRaw {
    pub start_unix_nanos: u64,
    pub end_unix_nanos: u64,
    pub points: u32,
    pub flags: u32,
}

#[repr(C)]
#[derive(Clone, Copy)]
pub struct PointRaw {
    pub series: u32,
    pub kind: u32,
    pub count: u64,
    pub sum: f64,
    pub min: f64,
    pub max: f64,
    pub bucket_index: u32,
    pub reserved: u32,
}

#[repr(C)]
#[derive(Clone, Copy)]
pub struct LogRecordRaw {
    pub timestamp_unix_nanos: u64,
    pub trace_high: u64,
    pub trace_low: u64,
    pub span_id: u64,
    pub severity: u32,
    pub flags: u32,
    pub body_len: u32,
    pub reserved: u32,
}

#[repr(C)]
#[derive(Clone, Copy)]
pub struct StatsRaw {
    pub spans_started: u64,
    pub spans_ended: u64,
    pub spans_unsampled: u64,
    pub spans_dropped_full: u64,
    pub spans_dropped_queue: u64,
    pub spans_invalid_end: u64,
    pub spans_live: u64,
    pub logs_emitted: u64,
    pub logs_dropped: u64,
    pub logs_truncated: u64,
    pub series: u64,
    pub memory_budget_bytes: u64,
    pub shards: u64,
    pub histogram_drops: u64,
    pub metric_drops: u64,
}

// ---- lifecycle ---------------------------------------------------------------------------

#[no_mangle]
pub extern "C" fn unimetry_abi_version() -> u32 {
    ABI_VERSION
}

#[no_mangle]
pub extern "C" fn unimetry_nop() -> i32 {
    code(guard(|| Ok(())))
}

#[no_mangle]
pub extern "C" fn unimetry_init() -> i32 {
    code(guard(|| crate::init(Config::default()).map(|_| ())))
}

/// Starts the core with a configuration. `config` is read once and not kept.
#[no_mangle]
pub unsafe extern "C" fn unimetry_init_with_config(config: *const InitConfigRaw) -> i32 {
    code(guard(|| {
        let raw = read_in(config)?;
        if raw.struct_size as usize != std::mem::size_of::<InitConfigRaw>() {
            return Err(ERR_ARGUMENT);
        }
        let defaults = Config::default();
        let pick = |value: u32, default: u32| if value == 0 { default } else { value };
        crate::init(Config {
            shards: pick(raw.shards, defaults.shards),
            span_slots_per_shard: pick(raw.span_slots_per_shard, defaults.span_slots_per_shard),
            span_queue_per_shard: pick(raw.span_queue_per_shard, defaults.span_queue_per_shard),
            max_span_names: pick(raw.max_span_names, defaults.max_span_names),
            max_series: pick(raw.max_series, defaults.max_series),
            max_histogram_series: pick(raw.max_histogram_series, defaults.max_histogram_series),
            max_attributes: pick(raw.max_attributes, defaults.max_attributes),
            log_queue_per_shard: pick(raw.log_queue_per_shard, defaults.log_queue_per_shard),
            log_max_message_bytes: pick(raw.log_max_message_bytes, defaults.log_max_message_bytes),
        })
        .map(|_| ())
    }))
}

#[no_mangle]
pub extern "C" fn unimetry_shutdown() -> i32 {
    code(guard(|| {
        crate::export::stop_process_exporter();
        crate::shutdown().map(|_| ())
    }))
}

/// Replaces the OTLP resource attributes held on the engine (copied; pointers are not retained).
/// `attribute_count` may be 0 to clear. Max [`MAX_RESOURCE_ATTRIBUTES`].
#[no_mangle]
pub unsafe extern "C" fn unimetry_resource_set(
    attributes: *const AttrRaw,
    attribute_count: i32,
) -> i32 {
    code(run(|engine| {
        if attribute_count < 0 || attribute_count as usize > MAX_RESOURCE_ATTRIBUTES {
            return Err(ERR_ARGUMENT);
        }
        let mut storage = [EMPTY; MAX_RAW_ATTRIBUTES];
        let used = convert_attributes(attributes, attribute_count, &mut storage)?;
        let owned = storage[..used]
            .iter()
            .map(|attr| OwnedAttr {
                key: attr.key.to_owned(),
                value: match attr.value {
                    AttrValue::Str(text) => OwnedValue::Str(text.to_owned()),
                    AttrValue::Int(number) => OwnedValue::Int(number),
                    AttrValue::Double(number) => OwnedValue::Double(number),
                    AttrValue::Bool(flag) => OwnedValue::Bool(flag),
                },
            })
            .collect();
        engine.set_resource_attributes(owned)
    }))
}

#[no_mangle]
pub extern "C" fn unimetry_generation() -> u32 {
    crate::generation()
}

/// Shard of the calling thread, to see how threads spread.
#[no_mangle]
pub extern "C" fn unimetry_thread_shard() -> u32 {
    crate::current().map_or(0, |engine| engine.shard_of_calling_thread() as u32)
}

#[no_mangle]
pub unsafe extern "C" fn unimetry_stats(out: *mut StatsRaw) -> i32 {
    code(run(|engine| {
        let stats = engine.stats();
        write_out(
            out,
            StatsRaw {
                spans_started: stats.spans_started,
                spans_ended: stats.spans_ended,
                spans_unsampled: stats.spans_unsampled,
                spans_dropped_full: stats.spans_dropped_full,
                spans_dropped_queue: stats.spans_dropped_queue,
                spans_invalid_end: stats.spans_invalid_end,
                spans_live: stats.spans_live,
                logs_emitted: stats.logs_emitted,
                logs_dropped: stats.logs_dropped,
                logs_truncated: stats.logs_truncated,
                series: stats.series,
                memory_budget_bytes: stats.memory_budget_bytes,
                shards: stats.shards,
                histogram_drops: stats.histogram_drops,
                metric_drops: stats.metric_drops,
            },
        )
    }))
}

/// Writes how many spans each shard started. Returns the number of entries written.
#[no_mangle]
pub unsafe extern "C" fn unimetry_shard_started(out: *mut u64, capacity: i32) -> i32 {
    count_result(run(|engine| {
        let out = out_slice(out, capacity)?;
        Ok(engine.spans().shard_started(out) as i32)
    }))
}

// ---- metrics -----------------------------------------------------------------------------

/// Registers an instrument. `kind`: 0 counter, 1 up-down counter, 2 gauge, 3 histogram.
/// `unit` may be null with length 0.
#[no_mangle]
pub unsafe extern "C" fn unimetry_metric_instrument(
    name: *const u8,
    name_len: i32,
    unit: *const u8,
    unit_len: i32,
    kind: u32,
    out_instrument: *mut u32,
) -> i32 {
    code(run(|engine| {
        let name = text(name, name_len, MAX_NAME_BYTES, false)?;
        let unit = text(unit, unit_len, MAX_NAME_BYTES, true)?;
        let kind = Kind::from_u32(kind).ok_or(ERR_ARGUMENT)?;
        write_out(out_instrument, engine.metric_register_instrument(name, unit, kind)?)
    }))
}

/// Returns the series for an attribute set, creating it when it is new.
#[no_mangle]
pub unsafe extern "C" fn unimetry_metric_series(
    instrument: u32,
    attributes: *const AttrRaw,
    attribute_count: i32,
    out_series: *mut u32,
) -> i32 {
    code(run(|engine| {
        let mut storage = [EMPTY; MAX_RAW_ATTRIBUTES];
        let used = convert_attributes(attributes, attribute_count, &mut storage)?;
        write_out(out_series, engine.metric_series(instrument, &storage[..used])?)
    }))
}

/// Records a value into a series. The series kind decides how the value is used.
#[no_mangle]
pub extern "C" fn unimetry_metric_record(series: u32, value: f64) -> i32 {
    code(run(|engine| engine.metric_record(series, value)))
}

/// Records a value into the series of a dynamic attribute set. Finding an existing set does not
/// allocate. A new set allocates once.
#[no_mangle]
pub unsafe extern "C" fn unimetry_metric_record_attrs(
    instrument: u32,
    value: f64,
    attributes: *const AttrRaw,
    attribute_count: i32,
) -> i32 {
    code(run(|engine| {
        let mut storage = [EMPTY; MAX_RAW_ATTRIBUTES];
        let used = convert_attributes(attributes, attribute_count, &mut storage)?;
        engine.metric_record_with(instrument, value, &storage[..used])
    }))
}

/// Takes every pending value into a snapshot and resets the series.
#[no_mangle]
pub unsafe extern "C" fn unimetry_metrics_collect(out: *mut CollectRaw) -> i32 {
    code(run(|engine| {
        let info = engine.metrics_collect()?;
        write_out(
            out,
            CollectRaw {
                start_unix_nanos: info.start_unix_nanos,
                end_unix_nanos: info.end_unix_nanos,
                points: info.points,
                flags: info.flags,
            },
        )
    }))
}

#[no_mangle]
pub unsafe extern "C" fn unimetry_metrics_point(index: u32, out: *mut PointRaw) -> i32 {
    code(run(|engine| {
        let point = engine.metrics().point(index as usize).ok_or(ERR_ARGUMENT)?;
        write_out(
            out,
            PointRaw {
                series: point.series,
                kind: point.kind as u32,
                count: point.count,
                sum: point.sum,
                min: point.min,
                max: point.max,
                bucket_index: point.bucket_index,
                reserved: 0,
            },
        )
    }))
}

/// Copies the bucket counts of a histogram point. Returns the number written.
#[no_mangle]
pub unsafe extern "C" fn unimetry_metrics_buckets(
    bucket_index: u32,
    out: *mut u64,
    capacity: i32,
) -> i32 {
    count_result(run(|engine| {
        let buckets = engine.metrics().buckets(bucket_index).ok_or(ERR_ARGUMENT)?;
        let out = out_slice(out, capacity)?;
        let written = out.len().min(buckets.len());
        out[..written].copy_from_slice(&buckets[..written]);
        Ok(written as i32)
    }))
}

/// Writes the pending record count of each shard for a series. Returns the number written.
#[no_mangle]
pub unsafe extern "C" fn unimetry_metric_shard_counts(
    series: u32,
    out: *mut u64,
    capacity: i32,
) -> i32 {
    count_result(run(|engine| {
        let out = out_slice(out, capacity)?;
        Ok(engine.metrics().shard_counts(series, out) as i32)
    }))
}

/// Registers a counter with no attributes and returns its series id. Kept from the first
/// proof of concept.
#[no_mangle]
pub unsafe extern "C" fn unimetry_counter_register(
    name: *const u8,
    name_len: i32,
    out_id: *mut u32,
) -> i32 {
    code(run(|engine| {
        let name = text(name, name_len, MAX_NAME_BYTES, false)?;
        write_out(out_id, engine.metric_register_plain(name, "", Kind::Counter)?)
    }))
}

#[no_mangle]
pub extern "C" fn unimetry_counter_add(id: u32, delta: f64) -> i32 {
    code(run(|engine| {
        if engine.metrics().kind_of(id) != Some(Kind::Counter) {
            return Err(ERR_ARGUMENT);
        }
        engine.metric_record(id, delta)
    }))
}

/// Reads the pending sum of a counter without resetting it.
#[no_mangle]
pub unsafe extern "C" fn unimetry_counter_read(id: u32, out_value: *mut f64) -> i32 {
    code(run(|engine| {
        let (sum, _) = engine.metrics().peek_sum(id).ok_or(ERR_ARGUMENT)?;
        write_out(out_value, sum)
    }))
}

// ---- spans -------------------------------------------------------------------------------

/// Registers a span name and returns its id. The text is copied before the call returns.
#[no_mangle]
pub unsafe extern "C" fn unimetry_span_register(
    name: *const u8,
    name_len: i32,
    out_id: *mut u32,
) -> i32 {
    code(run(|engine| {
        let name = text(name, name_len, MAX_NAME_BYTES, false)?;
        write_out(out_id, engine.span_register_name(name)?)
    }))
}

/// Starts a span. `parent` may be null for a new trace. The result carries the ids even when
/// the span is not recorded, so the caller can keep passing the context on.
#[no_mangle]
pub unsafe extern "C" fn unimetry_span_start(
    name_id: u32,
    parent: *const SpanContextRaw,
    out: *mut SpanStartRaw,
) -> i32 {
    code(run(|engine| {
        let parent = if parent.is_null() {
            None
        } else {
            let raw = read_in(parent)?;
            Some(ParentContext {
                trace_high: raw.trace_high,
                trace_low: raw.trace_low,
                span_id: raw.span_id,
                sampled: raw.flags & 1 != 0,
                remote: raw.flags & 2 != 0,
            })
        };
        let started = engine.span_start(name_id, parent)?;
        write_out(
            out,
            SpanStartRaw {
                handle: started.handle,
                trace_high: started.trace_high,
                trace_low: started.trace_low,
                span_id: started.span_id,
                parent_span_id: started.parent_span_id,
                flags: started.sampled as u32,
                reserved: 0,
            },
        )
    }))
}

/// Starts a span with no parent and returns only the handle. Kept from the first proof of
/// concept.
#[no_mangle]
pub unsafe extern "C" fn unimetry_span_begin(name_id: u32, out_handle: *mut u64) -> i32 {
    code(run(|engine| write_out(out_handle, engine.span_start(name_id, None)?.handle)))
}

#[no_mangle]
pub extern "C" fn unimetry_span_end(handle: u64) -> i32 {
    code(run(|engine| engine.span_end(handle)))
}

/// Sets the status of a live span: 0 unset, 1 ok, 2 error.
#[no_mangle]
pub extern "C" fn unimetry_span_set_status(handle: u64, status: u32) -> i32 {
    code(run(|engine| engine.span_set_status(handle, status)))
}

/// Sets the sampler: 0 always on, 1 always off, 2 trace id ratio, 3 parent-based on,
/// 4 parent-based off, 5 parent-based trace id ratio. `ratio` is read by kinds 2 and 5.
#[no_mangle]
pub extern "C" fn unimetry_sampler_set(kind: u32, ratio: f64) -> i32 {
    code(run(|engine| engine.span_set_sampler(kind, ratio)))
}

/// Takes the next finished span. Returns 1 when `out` was written, 0 when none is queued.
#[no_mangle]
pub unsafe extern "C" fn unimetry_span_pop(out: *mut FinishedSpanRaw) -> i32 {
    count_result(run(|engine| match engine.span_pop() {
        None => Ok(0),
        Some(span) => {
            write_out(
                out,
                FinishedSpanRaw {
                    trace_high: span.trace_high,
                    trace_low: span.trace_low,
                    span_id: span.span_id,
                    parent_span_id: span.parent_span_id,
                    start_unix_nanos: span.start_unix_nanos,
                    end_unix_nanos: span.end_unix_nanos,
                    name_id: span.name_id,
                    baggage_id: span.baggage_id,
                    status: span.status,
                    flags: span.flags,
                },
            )?;
            Ok(1)
        }
    }))
}

/// Takes up to `capacity` finished spans into `out`, an array of `FinishedSpanRaw`. Returns how
/// many were written (0 when none is queued). One call costs one FFI crossing and one lock
/// acquisition for the whole batch.
#[no_mangle]
pub unsafe extern "C" fn unimetry_span_pop_many(out: *mut FinishedSpanRaw, capacity: i32) -> i32 {
    count_result(run(|engine| {
        if capacity < 0 || capacity as usize > MAX_POP_BATCH {
            return Err(ERR_ARGUMENT);
        }
        if capacity == 0 {
            return Ok(0);
        }
        if out.is_null() || !out.is_aligned() {
            return Err(ERR_ARGUMENT);
        }
        let mut batch = [FinishedSpan::default(); MAX_POP_BATCH];
        let written = engine.span_pop_many(&mut batch[..capacity as usize]);
        let target = std::slice::from_raw_parts_mut(out, written);
        for (slot, span) in target.iter_mut().zip(batch.iter()) {
            *slot = FinishedSpanRaw {
                trace_high: span.trace_high,
                trace_low: span.trace_low,
                span_id: span.span_id,
                parent_span_id: span.parent_span_id,
                start_unix_nanos: span.start_unix_nanos,
                end_unix_nanos: span.end_unix_nanos,
                name_id: span.name_id,
                baggage_id: span.baggage_id,
                status: span.status,
                flags: span.flags,
            };
        }
        Ok(written as i32)
    }))
}

// ---- baggage -----------------------------------------------------------------------------

/// Sets a baggage entry. An empty value removes the key.
#[no_mangle]
pub unsafe extern "C" fn unimetry_baggage_set(
    key: *const u8,
    key_len: i32,
    value: *const u8,
    value_len: i32,
) -> i32 {
    code(run(|engine| {
        let key = text(key, key_len, MAX_NAME_BYTES, false)?;
        let value = text(value, value_len, MAX_NAME_BYTES, true)?;
        engine.baggage().set(key, value);
        Ok(())
    }))
}

/// Id of the baggage set in force now. Zero is the empty set.
#[no_mangle]
pub extern "C" fn unimetry_baggage_current() -> u32 {
    crate::current().map_or(0, |engine| engine.baggage().current_id())
}

/// Copies the text of a baggage set. `out_len` receives the full length. Returns -5 when the
/// set has been overwritten.
#[no_mangle]
pub unsafe extern "C" fn unimetry_baggage_read(
    id: u32,
    out: *mut u8,
    capacity: i32,
    out_len: *mut i32,
) -> i32 {
    code(run(|engine| {
        let buffer = out_bytes(out, capacity)?;
        let length = engine.baggage().read(id, buffer)?;
        write_out(out_len, length.min(i32::MAX as usize) as i32)
    }))
}

// ---- events ------------------------------------------------------------------------------

/// Queues a finished Unimetry event on the log arena (`FLAG_EVENT`).
/// `record.timestamp_unix_nanos` is the end time (zero means now). `name_len` counts UTF-16 units.
/// Attributes use the same `AttrRaw` layout as metrics (max [`MAX_RAW_ATTRIBUTES`]).
#[no_mangle]
pub unsafe extern "C" fn unimetry_event_emit(
    record: *const LogRecordRaw,
    name_ptr: *const u16,
    name_len: i32,
    start_unix_nanos: u64,
    attributes: *const AttrRaw,
    attribute_count: i32,
) -> i32 {
    code(run(|engine| {
        let record = log_record(read_in(record)?);
        let name = units(name_ptr, name_len)?;
        if name.is_empty() {
            return Err(ERR_ARGUMENT);
        }
        let mut storage = [EMPTY; MAX_RAW_ATTRIBUTES];
        let count = convert_attributes(attributes, attribute_count, &mut storage)?;
        engine.event_emit(&record, name, start_unix_nanos, &storage[..count])
    }))
}

/// Registers an event name as UTF-8 and returns a 1-based id. The text is copied before return.
#[no_mangle]
pub unsafe extern "C" fn unimetry_event_name_register(
    name: *const u8,
    name_len: i32,
    out_id: *mut u32,
) -> i32 {
    code(run(|engine| {
        let name = text(name, name_len, MAX_NAME_BYTES, false)?;
        write_out(out_id, engine.event_name_register(name)?)
    }))
}

/// Registers a common attribute set and returns a 1-based id. An empty set returns `0`.
/// Attributes use the same `AttrRaw` layout as metrics (max [`MAX_RAW_ATTRIBUTES`]).
#[no_mangle]
pub unsafe extern "C" fn unimetry_event_attr_set(
    attributes: *const AttrRaw,
    attribute_count: i32,
    out_id: *mut u32,
) -> i32 {
    code(run(|engine| {
        let mut storage = [EMPTY; MAX_RAW_ATTRIBUTES];
        let count = convert_attributes(attributes, attribute_count, &mut storage)?;
        write_out(out_id, engine.event_attr_set_register(&storage[..count])?)
    }))
}

/// Queues a finished event using registered name and attribute-set ids.
/// `attr_set_id` of `0` means no attributes. `record.timestamp_unix_nanos` is the end time.
#[no_mangle]
pub unsafe extern "C" fn unimetry_event_emit_ids(
    record: *const LogRecordRaw,
    name_id: u32,
    start_unix_nanos: u64,
    attr_set_id: u32,
) -> i32 {
    code(run(|engine| {
        let record = log_record(read_in(record)?);
        engine.event_emit_ids(&record, name_id, start_unix_nanos, attr_set_id)
    }))
}

// ---- logs --------------------------------------------------------------------------------

/// Queues a log record whose message is UTF-8. A zero timestamp means now.
#[no_mangle]
pub unsafe extern "C" fn unimetry_log_emit_utf8(
    record: *const LogRecordRaw,
    text_ptr: *const u8,
    text_len: i32,
) -> i32 {
    code(run(|engine| {
        let record = log_record(read_in(record)?);
        let body = text(text_ptr, text_len, MAX_TEXT_BYTES, true)?;
        engine.log_emit_utf8(&record, body)
    }))
}

/// Queues a log record whose message is UTF-16, as .NET strings are. `text_len` counts `u16`
/// units. Conversion to UTF-8 happens during the copy.
#[no_mangle]
pub unsafe extern "C" fn unimetry_log_emit_utf16(
    record: *const LogRecordRaw,
    text_ptr: *const u16,
    text_len: i32,
) -> i32 {
    code(run(|engine| {
        let record = log_record(read_in(record)?);
        let units = units(text_ptr, text_len)?;
        engine.log_emit_utf16(&record, units)
    }))
}

/// Takes the next log record. Returns 1 when `out` and up to `capacity` bytes of `body` were
/// written, 0 when none is queued. `out.body_len` is the full length.
#[no_mangle]
pub unsafe extern "C" fn unimetry_log_pop(
    out: *mut LogRecordRaw,
    body: *mut u8,
    capacity: i32,
) -> i32 {
    count_result(run(|engine| {
        let buffer = out_bytes(body, capacity)?;
        match engine.logs().pop(buffer) {
            None => Ok(0),
            Some(record) => {
                write_out(
                    out,
                    LogRecordRaw {
                        timestamp_unix_nanos: record.timestamp_unix_nanos,
                        trace_high: record.trace_high,
                        trace_low: record.trace_low,
                        span_id: record.span_id,
                        severity: record.severity,
                        flags: record.flags,
                        body_len: record.body_len,
                        reserved: 0,
                    },
                )?;
                Ok(1)
            }
        }
    }))
}

// ---- allocation counters -----------------------------------------------------------------

/// Allocations inside this library since the process started. Unity's allocator is not included.
#[no_mangle]
pub extern "C" fn unimetry_alloc_count() -> u64 {
    crate::alloc::allocation_count()
}

/// Bytes requested from this library's allocator since the process started.
#[no_mangle]
pub extern "C" fn unimetry_alloc_bytes() -> u64 {
    crate::alloc::allocation_bytes()
}

/// Frees inside this library since the process started.
#[no_mangle]
pub extern "C" fn unimetry_dealloc_count() -> u64 {
    crate::alloc::deallocation_count()
}

/// Bytes returned to this library's allocator since the process started.
#[no_mangle]
pub extern "C" fn unimetry_dealloc_bytes() -> u64 {
    crate::alloc::deallocation_bytes()
}

// ---- helpers -----------------------------------------------------------------------------

const EMPTY: Attr<'static> = Attr { key: "", value: AttrValue::Bool(false) };

fn run<T>(body: impl FnOnce(&'static Engine) -> Result<T, i32>) -> Result<T, i32> {
    guard(|| {
        let engine = crate::current().ok_or(ERR_STATE)?;
        body(engine)
    })
}

fn code(result: Result<(), i32>) -> i32 {
    match result {
        Ok(()) => 0,
        Err(code) => code,
    }
}

/// For calls that return a non-negative count on success.
fn count_result(result: Result<i32, i32>) -> i32 {
    match result {
        Ok(count) => count,
        Err(code) => code,
    }
}

fn log_record(raw: LogRecordRaw) -> LogRecord {
    LogRecord {
        timestamp_unix_nanos: raw.timestamp_unix_nanos,
        trace_high: raw.trace_high,
        trace_low: raw.trace_low,
        span_id: raw.span_id,
        severity: raw.severity,
        // Caller flags other than truncation/event are ignored; emit paths set those.
        flags: raw.flags & !crate::logs::FLAG_TRUNCATED,
        body_len: 0,
    }
}

/// Copies a struct out of a caller pointer.
unsafe fn read_in<T: Copy>(ptr: *const T) -> Result<T, i32> {
    if ptr.is_null() || !ptr.is_aligned() {
        return Err(ERR_ARGUMENT);
    }
    Ok(ptr.read())
}

/// Writes a struct to a caller pointer.
unsafe fn write_out<T>(ptr: *mut T, value: T) -> Result<(), i32> {
    if ptr.is_null() || !ptr.is_aligned() {
        return Err(ERR_ARGUMENT);
    }
    ptr.write(value);
    Ok(())
}

unsafe fn out_slice<'a>(ptr: *mut u64, capacity: i32) -> Result<&'a mut [u64], i32> {
    if capacity < 0 || capacity as usize > MAX_TEXT_BYTES {
        return Err(ERR_ARGUMENT);
    }
    if capacity == 0 {
        return Ok(&mut []);
    }
    if ptr.is_null() || !ptr.is_aligned() {
        return Err(ERR_ARGUMENT);
    }
    Ok(std::slice::from_raw_parts_mut(ptr, capacity as usize))
}

unsafe fn out_bytes<'a>(ptr: *mut u8, capacity: i32) -> Result<&'a mut [u8], i32> {
    if capacity < 0 || capacity as usize > MAX_TEXT_BYTES {
        return Err(ERR_ARGUMENT);
    }
    if capacity == 0 {
        return Ok(&mut []);
    }
    if ptr.is_null() {
        return Err(ERR_ARGUMENT);
    }
    Ok(std::slice::from_raw_parts_mut(ptr, capacity as usize))
}

unsafe fn units<'a>(ptr: *const u16, len: i32) -> Result<&'a [u16], i32> {
    if len < 0 || len as usize > MAX_TEXT_BYTES {
        return Err(ERR_ARGUMENT);
    }
    if len == 0 {
        return Ok(&[]);
    }
    if ptr.is_null() || !ptr.is_aligned() {
        return Err(ERR_ARGUMENT);
    }
    Ok(std::slice::from_raw_parts(ptr, len as usize))
}

/// Borrows UTF-8 text from the caller. An empty value is allowed only when `allow_empty`.
unsafe fn text<'a>(ptr: *const u8, len: i32, max: usize, allow_empty: bool) -> Result<&'a str, i32> {
    if len < 0 || len as usize > max {
        return Err(ERR_ARGUMENT);
    }
    if len == 0 {
        return if allow_empty { Ok("") } else { Err(ERR_ARGUMENT) };
    }
    if ptr.is_null() {
        return Err(ERR_ARGUMENT);
    }
    let bytes = std::slice::from_raw_parts(ptr, len as usize);
    std::str::from_utf8(bytes).map_err(|_| ERR_ARGUMENT)
}

/// Turns raw attributes into borrowed ones. The borrows end with the call.
unsafe fn convert_attributes<'a>(
    attributes: *const AttrRaw,
    count: i32,
    out: &mut [Attr<'a>; MAX_RAW_ATTRIBUTES],
) -> Result<usize, i32> {
    if count < 0 || count as usize > MAX_RAW_ATTRIBUTES {
        return Err(ERR_ARGUMENT);
    }
    if count == 0 {
        return Ok(0);
    }
    if attributes.is_null() || !attributes.is_aligned() {
        return Err(ERR_ARGUMENT);
    }
    let raw = std::slice::from_raw_parts(attributes, count as usize);
    for (slot, item) in out.iter_mut().zip(raw) {
        let key = text(item.key, item.key_len as i32, MAX_TEXT_BYTES, true)?;
        let value = match item.kind {
            0 => AttrValue::Str(text(item.text, item.text_len as i32, MAX_TEXT_BYTES, true)?),
            1 => AttrValue::Int(item.bits as i64),
            2 => AttrValue::Double(f64::from_bits(item.bits)),
            3 => AttrValue::Bool(item.bits != 0),
            _ => return Err(ERR_ARGUMENT),
        };
        *slot = Attr { key, value };
    }
    Ok(raw.len())
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::TEST_ORDER as ORDER;

    fn with_core(body: impl FnOnce()) {
        let _order = ORDER.lock().unwrap_or_else(|p| p.into_inner());
        crate::shutdown().unwrap();
        assert_eq!(unimetry_init(), 0);
        body();
        crate::shutdown().unwrap();
    }

    #[test]
    fn calls_fail_cleanly_when_the_core_is_not_running() {
        let _order = ORDER.lock().unwrap_or_else(|p| p.into_inner());
        crate::shutdown().unwrap();
        assert_eq!(unimetry_metric_record(1, 1.0), ERR_STATE);
        assert_eq!(unimetry_span_end(7), ERR_STATE);
        let mut out = [0u64; 4];
        assert_eq!(unsafe { unimetry_shard_started(out.as_mut_ptr(), 4) }, ERR_STATE);
    }

    #[test]
    fn null_bad_length_and_misaligned_pointers_are_rejected() {
        with_core(|| unsafe {
            let mut id = 0u32;
            assert_eq!(unimetry_counter_register(std::ptr::null(), 4, &mut id), ERR_ARGUMENT);
            assert_eq!(unimetry_counter_register(b"abcd".as_ptr(), -1, &mut id), ERR_ARGUMENT);
            assert_eq!(unimetry_counter_register(b"abcd".as_ptr(), 0, &mut id), ERR_ARGUMENT);
            assert_eq!(unimetry_counter_register(b"abcd".as_ptr(), 4, std::ptr::null_mut()), ERR_ARGUMENT);
            assert_eq!(unimetry_counter_register([0xffu8, 0xfe].as_ptr(), 2, &mut id), ERR_ARGUMENT);
            assert_eq!(unimetry_counter_register(b"abcd".as_ptr(), i32::MAX, &mut id), ERR_ARGUMENT);
            assert_eq!(unimetry_counter_register(b"abcd".as_ptr(), 4, &mut id), 0);

            assert_eq!(unimetry_span_start(1, std::ptr::null(), std::ptr::null_mut()), ERR_ARGUMENT);
            assert_eq!(unimetry_init_with_config(std::ptr::null()), ERR_ARGUMENT);
            let wrong_size = InitConfigRaw { struct_size: 3, shards: 0, span_slots_per_shard: 0, span_queue_per_shard: 0, max_span_names: 0, max_series: 0, max_histogram_series: 0, max_attributes: 0, log_queue_per_shard: 0, log_max_message_bytes: 0 };
            assert_eq!(unimetry_init_with_config(&wrong_size), ERR_ARGUMENT);

            // A misaligned out pointer must not be written through.
            let mut backing = [0u8; 16];
            let misaligned = backing.as_mut_ptr().add(1) as *mut u64;
            assert_eq!(unimetry_shard_started(misaligned, 2), ERR_ARGUMENT);
            assert_eq!(unimetry_shard_started(std::ptr::null_mut(), 2), ERR_ARGUMENT);
            assert_eq!(unimetry_shard_started(std::ptr::null_mut(), -1), ERR_ARGUMENT);

            let record = LogRecordRaw { timestamp_unix_nanos: 0, trace_high: 0, trace_low: 0, span_id: 0, severity: 9, flags: 0, body_len: 0, reserved: 0 };
            let odd = [0u8; 8];
            let misaligned_units = odd.as_ptr().add(1) as *const u16;
            assert_eq!(unimetry_log_emit_utf16(&record, misaligned_units, 2), ERR_ARGUMENT);
            assert_eq!(unimetry_log_emit_utf16(&record, std::ptr::null(), 2), ERR_ARGUMENT);
            assert_eq!(unimetry_log_emit_utf16(&record, std::ptr::null(), 0), 0);
            assert_eq!(unimetry_log_emit_utf8(std::ptr::null(), b"x".as_ptr(), 1), ERR_ARGUMENT);
        });
    }

    #[test]
    fn attribute_conversion_validates_kinds_counts_and_text() {
        with_core(|| unsafe {
            let mut instrument = 0u32;
            assert_eq!(unimetry_metric_instrument(b"m".as_ptr(), 1, std::ptr::null(), 0, 0, &mut instrument), 0);
            let attr = |key: &'static [u8], kind: u32, bits: u64| AttrRaw {
                key: key.as_ptr(),
                key_len: key.len() as u32,
                kind,
                text: b"v".as_ptr(),
                text_len: 1,
                reserved: 0,
                bits,
            };
            let mut series = 0u32;
            let good = [attr(b"s", 0, 0), attr(b"i", 1, 5), attr(b"d", 2, 1.5f64.to_bits()), attr(b"b", 3, 1)];
            assert_eq!(unimetry_metric_series(instrument, good.as_ptr(), 4, &mut series), 0);
            let bad_kind = [attr(b"s", 9, 0)];
            assert_eq!(unimetry_metric_series(instrument, bad_kind.as_ptr(), 1, &mut series), ERR_ARGUMENT);
            assert_eq!(unimetry_metric_series(instrument, good.as_ptr(), 65, &mut series), ERR_ARGUMENT);
            assert_eq!(unimetry_metric_series(instrument, good.as_ptr(), -1, &mut series), ERR_ARGUMENT);
            assert_eq!(unimetry_metric_series(instrument, std::ptr::null(), 1, &mut series), ERR_ARGUMENT);
            assert_eq!(unimetry_metric_series(instrument, std::ptr::null(), 0, &mut series), 0);
            let invalid_text = AttrRaw { text: [0xffu8].as_ptr(), text_len: 1, ..good[0] };
            assert_eq!(unimetry_metric_series(instrument, &invalid_text, 1, &mut series), ERR_ARGUMENT);
            assert_eq!(unimetry_metric_record_attrs(instrument, 1.0, good.as_ptr(), 4), 0);
        });
    }

    #[test]
    fn resource_set_copies_and_rejects_oversize() {
        with_core(|| unsafe {
            let key = b"deployment.environment";
            let value = b"staging";
            let attr = AttrRaw {
                key: key.as_ptr(),
                key_len: key.len() as u32,
                kind: 0,
                text: value.as_ptr(),
                text_len: value.len() as u32,
                reserved: 0,
                bits: 0,
            };
            assert_eq!(unimetry_resource_set(&attr, 1), 0);
            let engine = crate::current().unwrap();
            let snapshot = engine.resource_attributes();
            assert_eq!(snapshot.len(), 1);
            assert_eq!(snapshot[0].key, "deployment.environment");
            assert_eq!(snapshot[0].value, OwnedValue::Str("staging".into()));
            assert_eq!(unimetry_resource_set(std::ptr::null(), 0), 0);
            assert!(engine.resource_attributes().is_empty());
            assert_eq!(
                unimetry_resource_set(std::ptr::null(), (MAX_RESOURCE_ATTRIBUTES + 1) as i32),
                ERR_ARGUMENT
            );
        });
    }

    #[test]
    fn an_instrument_with_the_wrong_kind_for_a_legacy_call_is_rejected() {
        with_core(|| unsafe {
            let mut gauge = 0u32;
            let mut instrument = 0u32;
            assert_eq!(unimetry_metric_instrument(b"g".as_ptr(), 1, std::ptr::null(), 0, 2, &mut instrument), 0);
            assert_eq!(unimetry_metric_series(instrument, std::ptr::null(), 0, &mut gauge), 0);
            assert_eq!(unimetry_counter_add(gauge, 1.0), ERR_ARGUMENT);
            assert_eq!(unimetry_metric_record(gauge, 1.0), 0);
            assert_eq!(unimetry_metric_instrument(b"g".as_ptr(), 1, std::ptr::null(), 0, 77, &mut instrument), ERR_ARGUMENT);
        });
    }

    #[test]
    fn span_start_end_and_pop_round_trip_through_the_abi() {
        with_core(|| unsafe {
            let mut name = 0u32;
            assert_eq!(unimetry_span_register(b"match.load".as_ptr(), 10, &mut name), 0);
            let mut started = std::mem::zeroed::<SpanStartRaw>();
            assert_eq!(unimetry_span_start(name, std::ptr::null(), &mut started), 0);
            assert_eq!(started.flags, 1);
            assert_eq!(unimetry_span_end(started.handle), 0);
            assert_eq!(unimetry_span_end(started.handle), ERR_ARGUMENT);
            let mut finished = std::mem::zeroed::<FinishedSpanRaw>();
            assert_eq!(unimetry_span_pop(&mut finished), 1);
            assert_eq!(finished.span_id, started.span_id);
            assert_eq!(unimetry_span_pop(&mut finished), 0);
            assert_eq!(unimetry_span_start(99, std::ptr::null(), &mut started), ERR_ARGUMENT);
        });
    }

    #[test]
    fn span_pop_many_round_trips_and_validates_its_arguments() {
        with_core(|| unsafe {
            let mut name = 0u32;
            assert_eq!(unimetry_span_register(b"batch".as_ptr(), 5, &mut name), 0);
            let mut ids = Vec::new();
            for _ in 0..5 {
                let mut started = std::mem::zeroed::<SpanStartRaw>();
                assert_eq!(unimetry_span_start(name, std::ptr::null(), &mut started), 0);
                assert_eq!(unimetry_span_end(started.handle), 0);
                ids.push(started.span_id);
            }
            let mut out = [std::mem::zeroed::<FinishedSpanRaw>(); 8];
            assert_eq!(unimetry_span_pop_many(out.as_mut_ptr(), 3), 3);
            let first: Vec<u64> = out[..3].iter().map(|span| span.span_id).collect();
            assert_eq!(unimetry_span_pop_many(out.as_mut_ptr(), 8), 2);
            let mut all = first;
            all.extend(out[..2].iter().map(|span| span.span_id));
            all.sort_unstable();
            ids.sort_unstable();
            assert_eq!(all, ids);
            assert_eq!(unimetry_span_pop_many(out.as_mut_ptr(), 8), 0);
            assert_eq!(unimetry_span_pop_many(std::ptr::null_mut(), 8), ERR_ARGUMENT);
            assert_eq!(unimetry_span_pop_many(std::ptr::null_mut(), 0), 0);
            assert_eq!(unimetry_span_pop_many(out.as_mut_ptr(), -1), ERR_ARGUMENT);
            assert_eq!(unimetry_span_pop_many(out.as_mut_ptr(), 100_000), ERR_ARGUMENT);
            let mut backing = [0u8; 4096];
            let misaligned = backing.as_mut_ptr().add(1) as *mut FinishedSpanRaw;
            assert_eq!(unimetry_span_pop_many(misaligned, 2), ERR_ARGUMENT);
        });
    }
}

// ---- export (Phase 4) --------------------------------------------------------------------

/// Host send callback for `unimetry_export_start_callback`. Returns 0 on success.
pub type ExportSendFn = unsafe extern "C" fn(
    signal: u32,
    endpoint: *const u8,
    endpoint_len: i32,
    body: *const u8,
    body_len: i32,
) -> i32;

/// Optional exporter settings. A null pointer selects library defaults (metrics+logs on).
/// Zero lengths keep default endpoint strings. When `struct_size` is set, `flags` are authoritative:
/// bit 0 metrics, bit 1 logs, bit 2 durable disk when `disk_path` is set (zero flags => traces only).
#[repr(C)]
#[derive(Clone, Copy)]
pub struct ExportConfigRaw {
    pub struct_size: u32,
    pub flags: u32,
    pub batch_max: u32,
    pub poll_ms: u32,
    pub max_retries: u32,
    pub base_backoff_ms: u32,
    pub metrics_interval_ms: u32,
    pub reserved: u32,
    pub disk_max_bytes: u64,
    pub traces_endpoint: *const u8,
    pub traces_endpoint_len: i32,
    pub metrics_endpoint: *const u8,
    pub metrics_endpoint_len: i32,
    pub logs_endpoint: *const u8,
    pub logs_endpoint_len: i32,
    pub service_name: *const u8,
    pub service_name_len: i32,
    pub disk_path: *const u8,
    pub disk_path_len: i32,
}

#[repr(C)]
#[derive(Clone, Copy, Default)]
pub struct ExportStatsRaw {
    pub exported_batches: u64,
    pub exported_spans: u64,
    pub export_failures: u64,
    pub retries: u64,
    pub disk_enqueued: u64,
    pub disk_dropped: u64,
    pub wakeups: u64,
    pub exported_metric_points: u64,
    pub exported_logs: u64,
}

const EXPORT_FLAG_METRICS: u32 = 1;
const EXPORT_FLAG_LOGS: u32 = 2;
const EXPORT_FLAG_DISK: u32 = 4;
const EXPORT_FLAG_PROTOBUF: u32 = 8;

/// Converts OTLP JSON on the export path. Returns required/written byte count;
/// null output with capacity zero queries the size. Signal: 0 traces, 1 metrics, 2 logs.
#[no_mangle]
pub unsafe extern "C" fn unimetry_otlp_json_to_protobuf(
    signal: u32, json: *const u8, json_len: i32, output: *mut u8, capacity: i32,
) -> i32 {
    guard(|| {
        if json.is_null() || json_len <= 0 || json_len > 16 * 1024 * 1024 || capacity < 0 {
            return Err(ERR_ARGUMENT);
        }
        let bytes = match crate::export::otlp_proto::json_to_proto(signal, std::slice::from_raw_parts(json, json_len as usize)) {
            Ok(v) => v, Err(e) => return Err(e),
        };
        if bytes.len() > i32::MAX as usize { return Err(ERR_ARGUMENT); }
        if capacity == 0 { return Ok(bytes.len() as i32); }
        if output.is_null() || (capacity as usize) < bytes.len() { return Err(ERR_ARGUMENT); }
        std::ptr::copy_nonoverlapping(bytes.as_ptr(), output, bytes.len());
        Ok(bytes.len() as i32)
    }).unwrap_or_else(|e| e)
}

/// Checks a binary Export*ServiceResponse: 0 full, 1 partial, negative malformed.
#[no_mangle]
pub unsafe extern "C" fn unimetry_otlp_validate_response(signal: u32, body: *const u8, length: i32) -> i32 {
    guard(|| {
        if length < 0 || length > 16 * 1024 * 1024 || (body.is_null() && length != 0) { return Err(ERR_ARGUMENT); }
        let bytes = if length == 0 { &[] } else { std::slice::from_raw_parts(body, length as usize) };
        Ok(crate::export::otlp_proto::validate_response(signal, bytes))
    }).unwrap_or_else(|e| e)
}

unsafe fn export_config_from_raw(raw: *const ExportConfigRaw) -> Result<crate::export::ExportConfig, i32> {
    let mut config = crate::export::ExportConfig::default();
    if raw.is_null() {
        return Ok(config);
    }
    if !raw.is_aligned() {
        return Err(ERR_ARGUMENT);
    }
    let value = *raw;
    if value.struct_size != 0 && (value.struct_size as usize) < std::mem::size_of::<ExportConfigRaw>() {
        return Err(ERR_ARGUMENT);
    }
    if value.batch_max != 0 {
        config.batch_max = value.batch_max as usize;
    }
    if value.poll_ms != 0 {
        config.poll_ms = value.poll_ms as u64;
    }
    if value.max_retries != 0 {
        config.max_retries = value.max_retries;
    }
    if value.base_backoff_ms != 0 {
        config.base_backoff_ms = value.base_backoff_ms as u64;
    }
    if value.metrics_interval_ms != 0 {
        config.metrics_interval_ms = value.metrics_interval_ms as u64;
    }
    if value.disk_max_bytes != 0 {
        config.disk_max_bytes = value.disk_max_bytes;
    }
    if value.traces_endpoint_len != 0 {
        config.traces_endpoint = text(
            value.traces_endpoint,
            value.traces_endpoint_len,
            MAX_TEXT_BYTES,
            true,
        )?
        .into();
    }
    if value.metrics_endpoint_len != 0 {
        config.metrics_endpoint = text(
            value.metrics_endpoint,
            value.metrics_endpoint_len,
            MAX_TEXT_BYTES,
            true,
        )?
        .into();
    }
    if value.logs_endpoint_len != 0 {
        config.logs_endpoint = text(
            value.logs_endpoint,
            value.logs_endpoint_len,
            MAX_TEXT_BYTES,
            true,
        )?
        .into();
    }
    if value.service_name_len != 0 {
        config.service_name = text(
            value.service_name,
            value.service_name_len,
            MAX_NAME_BYTES,
            false,
        )?
        .into();
    }
    // A non-zero struct_size means the host filled the struct; flag bits are then authoritative
    // (zero flags => traces only). A null config pointer keeps library defaults (metrics+logs on).
    if value.struct_size != 0 {
        config.export_metrics = (value.flags & EXPORT_FLAG_METRICS) != 0;
        config.export_logs = (value.flags & EXPORT_FLAG_LOGS) != 0;
        config.protobuf = (value.flags & EXPORT_FLAG_PROTOBUF) != 0;
        if (value.flags & EXPORT_FLAG_DISK) != 0 && value.disk_path_len > 0 {
            let path = text(value.disk_path, value.disk_path_len, MAX_TEXT_BYTES, false)?;
            config.disk_path = Some(std::path::PathBuf::from(path));
        }
    } else if value.disk_path_len > 0 {
        let path = text(value.disk_path, value.disk_path_len, MAX_TEXT_BYTES, false)?;
        config.disk_path = Some(std::path::PathBuf::from(path));
    }
    Ok(config)
}

/// Starts a background exporter that drains finished spans into a null sink (encode + drop).
#[no_mangle]
pub unsafe extern "C" fn unimetry_export_start_null() -> i32 {
    code(guard(|| {
        let engine = crate::current().ok_or(ERR_STATE)?;
        crate::export::start_null_process_exporter(engine, crate::export::ExportConfig::default())
    }))
}

/// Starts the null exporter with optional settings. `config` may be null for defaults.
#[no_mangle]
pub unsafe extern "C" fn unimetry_export_start_null_with_config(config: *const ExportConfigRaw) -> i32 {
    code(guard(|| {
        let engine = crate::current().ok_or(ERR_STATE)?;
        let parsed = export_config_from_raw(config)?;
        crate::export::start_null_process_exporter(engine, parsed)
    }))
}

/// Starts the exporter with a host send callback (HTTP from C#). `config` may be null.
/// `send` is a function pointer cast to `usize` so the C# binding stays an `UIntPtr` on Unity 2021.
#[no_mangle]
pub unsafe extern "C" fn unimetry_export_start_callback(
    config: *const ExportConfigRaw,
    send: usize,
) -> i32 {
    code(guard(|| {
        let engine = crate::current().ok_or(ERR_STATE)?;
        if send == 0 {
            return Err(ERR_ARGUMENT);
        }
        let send: ExportSendFn = std::mem::transmute(send);
        let parsed = export_config_from_raw(config)?;
        crate::export::start_callback_process_exporter(engine, parsed, send)
    }))
}

/// Stops the background exporter and joins its thread.
#[no_mangle]
pub unsafe extern "C" fn unimetry_export_stop() -> i32 {
    code(guard(|| {
        crate::export::stop_process_exporter();
        Ok(())
    }))
}

/// Wakes the export worker and waits until one full drain cycle finishes.
/// `timeout_ms` is the maximum wait; `0` waits without a deadline.
/// Returns `ERR_TIMEOUT` (-6) when the deadline expires first.
#[no_mangle]
pub unsafe extern "C" fn unimetry_export_flush(timeout_ms: u64) -> i32 {
    code(guard(|| crate::export::process_export_flush(timeout_ms)))
}

/// Reads export counters.
#[no_mangle]
pub unsafe extern "C" fn unimetry_export_stats(out: *mut ExportStatsRaw) -> i32 {
    code(guard(|| {
        if out.is_null() || !out.is_aligned() {
            return Err(ERR_ARGUMENT);
        }
        let stats = crate::export::process_export_stats();
        *out = ExportStatsRaw {
            exported_batches: stats.exported_batches,
            exported_spans: stats.exported_spans,
            export_failures: stats.export_failures,
            retries: stats.retries,
            disk_enqueued: stats.disk_enqueued,
            disk_dropped: stats.disk_dropped,
            wakeups: stats.wakeups,
            exported_metric_points: stats.exported_metric_points,
            exported_logs: stats.exported_logs,
        };
        Ok(())
    }))
}
