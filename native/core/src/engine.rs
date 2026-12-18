//! One telemetry engine: metrics, spans, logs, baggage and the sampler behind a single API.
//!
//! An engine is an ordinary value so tests can build as many as they like. The C ABI in
//! `ffi.rs` talks to one process-wide engine managed by `lib.rs`.

use std::sync::atomic::{AtomicBool, AtomicU32, Ordering};
use std::sync::Mutex;

use crate::baggage::Baggage;
use crate::clock::Clock;
use crate::ids;
use crate::logs::{LogConfig, LogRecord, Logs};
use crate::metrics::{Attr, CollectInfo, Kind, Metrics, MetricsConfig, OwnedAttr};
use crate::sampler::{ParentFlags, Sampler};
use crate::shard::shard_of_current_thread;
use crate::spans::{
    FinishedSpan, ParentContext, SpanConfig, Spans, FLAG_HAS_PARENT, FLAG_REMOTE_PARENT,
    FLAG_SAMPLED, NON_RECORDING,
};
use crate::{ERR_ARGUMENT, ERR_STATE};

/// Largest memory the cells, slots and queues may reserve together.
pub const MEMORY_LIMIT_BYTES: usize = 64 * 1024 * 1024;
pub const MAX_SHARDS: u32 = 16;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct Config {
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

impl Default for Config {
    fn default() -> Config {
        Config {
            shards: 8,
            span_slots_per_shard: 512,
            span_queue_per_shard: 512,
            max_span_names: 1024,
            max_series: 256,
            max_histogram_series: 64,
            max_attributes: 4,
            log_queue_per_shard: 128,
            log_max_message_bytes: 512,
        }
    }
}

impl Config {
    /// Checks every limit and returns the config unchanged, or `ERR_ARGUMENT`.
    pub fn validate(self) -> Result<Config, i32> {
        let pow2 = |value: u32, max: u32| value >= 1 && value <= max && value.is_power_of_two();
        let ok = pow2(self.shards, MAX_SHARDS)
            && pow2(self.span_slots_per_shard, 65_536)
            && pow2(self.span_queue_per_shard, 1 << 20)
            && pow2(self.log_queue_per_shard, 1 << 20)
            && (1..=1 << 20).contains(&self.max_span_names)
            && (1..=4096).contains(&self.max_series)
            && self.max_histogram_series <= self.max_series
            && (1..=32).contains(&self.max_attributes)
            && (1..=4096).contains(&self.log_max_message_bytes);
        if !ok || self.memory_bytes() > MEMORY_LIMIT_BYTES {
            return Err(ERR_ARGUMENT);
        }
        Ok(self)
    }

    /// Memory reserved up front. Registration data (names and attribute sets) is extra, bounded
    /// by `max_series`, `max_span_names` and the attribute limits.
    pub fn memory_bytes(&self) -> usize {
        Metrics::memory_bytes(&self.metrics())
            + Spans::memory_bytes(&self.spans())
            + Logs::memory_bytes(&self.logs())
    }

    fn metrics(&self) -> MetricsConfig {
        MetricsConfig {
            shards: self.shards as usize,
            max_series: self.max_series as usize,
            max_histogram_series: self.max_histogram_series as usize,
            max_attributes: self.max_attributes as usize,
        }
    }

    fn spans(&self) -> SpanConfig {
        SpanConfig {
            shards: self.shards as usize,
            slots_per_shard: self.span_slots_per_shard as usize,
            queue_per_shard: self.span_queue_per_shard as usize,
            max_names: self.max_span_names as usize,
        }
    }

    fn logs(&self) -> LogConfig {
        LogConfig {
            shards: self.shards as usize,
            queue_per_shard: self.log_queue_per_shard as usize,
            max_message_bytes: self.log_max_message_bytes as usize,
        }
    }
}

/// What `span_start` returns. `handle` is `NON_RECORDING` for a span that is not sampled; the
/// ids are still valid so the caller can pass the context on to children and over the network.
#[derive(Clone, Copy, Debug)]
pub struct Started {
    pub handle: u64,
    pub trace_high: u64,
    pub trace_low: u64,
    pub span_id: u64,
    pub parent_span_id: u64,
    pub sampled: bool,
}

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct Stats {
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

/// Upper bound for OTLP resource attributes held on the engine (export path only).
pub const MAX_RESOURCE_ATTRIBUTES: usize = 32;

pub struct Engine {
    config: Config,
    shard_mask: u32,
    running: AtomicBool,
    epoch: AtomicU32,
    clock: Clock,
    sampler: Sampler,
    metrics: Metrics,
    spans: Spans,
    logs: Logs,
    baggage: Baggage,
    /// Copied resource attributes for OTLP encode. Updated via `unimetry_resource_set`.
    resource: Mutex<Vec<OwnedAttr>>,
}

impl Engine {
    /// Builds a stopped engine. Call `start` before recording.
    pub fn new(config: Config) -> Result<Engine, i32> {
        let config = config.validate()?;
        let clock = Clock::new();
        let now = clock.now_unix_nanos();
        Ok(Engine {
            config,
            shard_mask: config.shards - 1,
            running: AtomicBool::new(false),
            epoch: AtomicU32::new(0),
            metrics: Metrics::new(config.metrics(), now),
            spans: Spans::new(config.spans()),
            logs: Logs::new(config.logs()),
            baggage: Baggage::new(),
            sampler: Sampler::new(),
            clock,
            resource: Mutex::new(Vec::new()),
        })
    }

    pub fn config(&self) -> &Config {
        &self.config
    }

    /// Clears all state and starts accepting records. Handles from before the call are invalid.
    pub fn start(&self) {
        self.running.store(false, Ordering::Release);
        self.metrics.reset(self.clock.now_unix_nanos());
        self.spans.reset();
        self.logs.reset();
        self.baggage.clear();
        if let Ok(mut resource) = self.resource.lock() {
            resource.clear();
        }
        let _ = self.sampler.set(crate::sampler::ALWAYS_ON, 0.0);
        // Epochs run 1..=254. The top byte of a handle is the epoch and 0xFF is reserved for
        // `NON_RECORDING`.
        let next = self.epoch.load(Ordering::Relaxed) % 254 + 1;
        self.epoch.store(next, Ordering::Release);
        self.running.store(true, Ordering::Release);
    }

    /// Replaces the OTLP resource attribute set used by the export worker.
    pub fn set_resource_attributes(&self, attributes: Vec<OwnedAttr>) -> Result<(), i32> {
        if attributes.len() > MAX_RESOURCE_ATTRIBUTES {
            return Err(ERR_ARGUMENT);
        }
        let mut guard = self.resource.lock().map_err(|_| ERR_STATE)?;
        *guard = attributes;
        Ok(())
    }

    /// Snapshot of resource attributes for one encode batch.
    pub fn resource_attributes(&self) -> Vec<OwnedAttr> {
        self.resource
            .lock()
            .map(|guard| guard.clone())
            .unwrap_or_default()
    }

    pub fn stop(&self) {
        self.running.store(false, Ordering::Release);
    }

    #[inline]
    pub fn is_running(&self) -> bool {
        self.running.load(Ordering::Acquire)
    }

    pub fn epoch(&self) -> u32 {
        self.epoch.load(Ordering::Acquire)
    }

    #[inline]
    fn shard(&self) -> usize {
        shard_of_current_thread(self.shard_mask)
    }

    #[inline]
    fn require_running(&self) -> Result<(), i32> {
        if self.is_running() {
            Ok(())
        } else {
            Err(ERR_STATE)
        }
    }

    pub fn now_unix_nanos(&self) -> u64 {
        self.clock.now_unix_nanos()
    }

    pub fn shard_of_calling_thread(&self) -> usize {
        self.shard()
    }

    // ---- metrics -------------------------------------------------------------------------

    pub fn metric_register_instrument(&self, name: &str, unit: &str, kind: Kind) -> Result<u32, i32> {
        self.require_running()?;
        self.metrics.register_instrument(name, unit, kind)
    }

    pub fn metric_series(&self, instrument: u32, attributes: &[Attr<'_>]) -> Result<u32, i32> {
        self.require_running()?;
        self.metrics.series_for(instrument, attributes)
    }

    pub fn metric_register_plain(&self, name: &str, unit: &str, kind: Kind) -> Result<u32, i32> {
        self.require_running()?;
        self.metrics.register_plain(name, unit, kind)
    }

    #[inline]
    pub fn metric_record(&self, series: u32, value: f64) -> Result<(), i32> {
        self.require_running()?;
        self.metrics.record(series, value, self.shard())
    }

    /// Records into the series of an attribute set, creating the series when it is new.
    /// An existing set is found without allocating.
    pub fn metric_record_with(
        &self,
        instrument: u32,
        value: f64,
        attributes: &[Attr<'_>],
    ) -> Result<(), i32> {
        self.require_running()?;
        self.metrics.record_with(instrument, value, attributes, self.shard())
    }

    pub fn metrics(&self) -> &Metrics {
        &self.metrics
    }

    pub fn metrics_collect(&self) -> Result<CollectInfo, i32> {
        self.require_running()?;
        Ok(self.metrics.collect(self.clock.now_unix_nanos()))
    }

    // ---- spans ---------------------------------------------------------------------------

    pub fn span_register_name(&self, name: &str) -> Result<u32, i32> {
        self.require_running()?;
        self.spans.register_name(name)
    }

    pub fn span_set_sampler(&self, kind: u32, ratio: f64) -> Result<(), i32> {
        self.require_running()?;
        self.sampler.set(kind, ratio)
    }

    /// Starts a span. The sampling decision comes first. A span that is not sampled takes no
    /// slot and queues nothing, but it still gets ids so its context can be passed on.
    #[inline]
    pub fn span_start(&self, name_id: u32, parent: Option<ParentContext>) -> Result<Started, i32> {
        self.require_running()?;
        if !self.spans.name_is_registered(name_id) {
            return Err(ERR_ARGUMENT);
        }
        let parent = parent.filter(|p| p.span_id != 0 && (p.trace_high | p.trace_low) != 0);
        let (trace_high, trace_low, parent_span_id) = match parent {
            Some(p) => (p.trace_high, p.trace_low, p.span_id),
            None => {
                let (high, low) = ids::new_trace_id();
                (high, low, 0)
            }
        };
        let span_id = ids::new_span_id();
        let sampled = self
            .sampler
            .should_sample(trace_low, parent.map(|p| ParentFlags { sampled: p.sampled }));
        let shard = self.shard();
        if !sampled {
            self.spans.note_unsampled(shard);
            return Ok(Started {
                handle: NON_RECORDING,
                trace_high,
                trace_low,
                span_id,
                parent_span_id,
                sampled: false,
            });
        }
        let mut flags = FLAG_SAMPLED;
        if let Some(p) = parent {
            flags |= FLAG_HAS_PARENT;
            if p.remote {
                flags |= FLAG_REMOTE_PARENT;
            }
        }
        let handle = self.spans.begin(
            self.epoch.load(Ordering::Relaxed),
            shard,
            name_id,
            trace_high,
            trace_low,
            span_id,
            parent_span_id,
            flags,
            self.clock.now_unix_nanos(),
        )?;
        Ok(Started {
            handle,
            trace_high,
            trace_low,
            span_id,
            parent_span_id,
            sampled: true,
        })
    }

    /// Ends a span on any thread. Ending a span that is not recorded succeeds and does nothing.
    #[inline]
    pub fn span_end(&self, handle: u64) -> Result<(), i32> {
        self.require_running()?;
        if handle == NON_RECORDING {
            return Ok(());
        }
        let result = self.spans.end(
            self.epoch.load(Ordering::Relaxed),
            self.shard(),
            handle,
            self.baggage.current_id(),
            || self.clock.now_unix_nanos(),
        );
        if result.is_ok() {
            crate::export::notify_span_queued();
        }
        result
    }

    pub fn span_set_status(&self, handle: u64, status: u32) -> Result<(), i32> {
        self.require_running()?;
        if handle == NON_RECORDING {
            return Ok(());
        }
        self.spans
            .set_status(self.epoch.load(Ordering::Relaxed), handle, status)
    }

    pub fn span_pop(&self) -> Option<FinishedSpan> {
        self.spans.pop()
    }

    /// Takes up to `out.len()` finished spans in one call. Returns how many were written.
    pub fn span_pop_many(&self, out: &mut [FinishedSpan]) -> usize {
        self.spans.pop_many(out)
    }

    pub fn spans(&self) -> &Spans {
        &self.spans
    }

    // ---- baggage and logs ----------------------------------------------------------------

    pub fn baggage(&self) -> &Baggage {
        &self.baggage
    }

    /// Queues a log record. A zero timestamp is replaced by the current time.
    pub fn log_emit_utf8(&self, record: &LogRecord, text: &str) -> Result<(), i32> {
        self.require_running()?;
        crate::logs::validate_severity(record.severity)?;
        let stamped = self.stamp(record);
        self.logs.emit_utf8(self.shard(), &stamped, text)
    }

    pub fn log_emit_utf16(&self, record: &LogRecord, text: &[u16]) -> Result<(), i32> {
        self.require_running()?;
        crate::logs::validate_severity(record.severity)?;
        let stamped = self.stamp(record);
        self.logs.emit_utf16(self.shard(), &stamped, text)
    }

    /// Queues a finished Unimetry event on the log arena with [`crate::logs::FLAG_EVENT`].
    /// `record.timestamp_unix_nanos` is the end time; `start_unix_nanos` is packed in the body.
    pub fn event_emit(
        &self,
        record: &LogRecord,
        name: &[u16],
        start_unix_nanos: u64,
        attributes: &[Attr],
    ) -> Result<(), i32> {
        self.require_running()?;
        crate::logs::validate_severity(record.severity)?;
        let stamped = self.stamp(record);
        self.logs
            .emit_event(self.shard(), &stamped, name, start_unix_nanos, attributes)
    }

    /// Registers an event name (UTF-8) and returns a 1-based id.
    pub fn event_name_register(&self, name: &str) -> Result<u32, i32> {
        self.require_running()?;
        self.logs.register_event_name(name)
    }

    /// Registers a common attribute set and returns a 1-based id (`0` for empty).
    pub fn event_attr_set_register(&self, attributes: &[Attr]) -> Result<u32, i32> {
        self.require_running()?;
        self.logs.register_event_attr_set(attributes)
    }

    /// Queues a finished event using registered name and attribute-set ids.
    pub fn event_emit_ids(
        &self,
        record: &LogRecord,
        name_id: u32,
        start_unix_nanos: u64,
        attr_set_id: u32,
    ) -> Result<(), i32> {
        self.require_running()?;
        crate::logs::validate_severity(record.severity)?;
        let stamped = self.stamp(record);
        self.logs
            .emit_event_ids(self.shard(), &stamped, name_id, start_unix_nanos, attr_set_id)
    }

    fn stamp(&self, record: &LogRecord) -> LogRecord {
        let mut stamped = *record;
        if stamped.timestamp_unix_nanos == 0 {
            stamped.timestamp_unix_nanos = self.clock.now_unix_nanos();
        }
        stamped
    }

    pub fn logs(&self) -> &Logs {
        &self.logs
    }

    // ---- statistics ----------------------------------------------------------------------

    pub fn stats(&self) -> Stats {
        let spans = self.spans.stats();
        let logs = self.logs.stats();
        Stats {
            spans_started: spans.started,
            spans_ended: spans.ended,
            spans_unsampled: spans.unsampled,
            spans_dropped_full: spans.dropped_full,
            spans_dropped_queue: spans.dropped_queue,
            spans_invalid_end: spans.invalid_end,
            spans_live: spans.live,
            logs_emitted: logs.emitted,
            logs_dropped: logs.dropped,
            logs_truncated: logs.truncated,
            series: self.metrics.series_count() as u64,
            memory_budget_bytes: self.config.memory_bytes() as u64,
            shards: self.config.shards as u64,
            histogram_drops: self.metrics.histogram_drops(),
            metric_drops: self.metrics.metric_drops(),
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::alloc::thread_allocation_count;
    use crate::sampler;

    fn engine() -> Engine {
        let engine = Engine::new(Config {
            shards: 2,
            span_slots_per_shard: 8,
            span_queue_per_shard: 8,
            max_series: 16,
            max_histogram_series: 4,
            log_queue_per_shard: 4,
            log_max_message_bytes: 64,
            ..Config::default()
        })
        .unwrap();
        engine.start();
        engine
    }

    fn drain(e: &Engine) -> Vec<FinishedSpan> {
        std::iter::from_fn(|| e.span_pop()).collect()
    }

    #[test]
    fn config_limits_are_enforced() {
        let base = Config::default();
        assert!(base.validate().is_ok());
        for bad in [
            Config { shards: 0, ..base },
            Config { shards: 3, ..base },
            Config { shards: 32, ..base },
            Config { span_slots_per_shard: 100, ..base },
            Config { span_slots_per_shard: 1 << 17, ..base },
            Config { max_series: 0, ..base },
            Config { max_attributes: 33, ..base },
            Config { max_histogram_series: 300, ..base },
            Config { log_max_message_bytes: 5000, ..base },
            // Within each limit, but too much memory together.
            Config { span_queue_per_shard: 1 << 20, shards: 16, ..base },
        ] {
            assert_eq!(bad.validate(), Err(ERR_ARGUMENT), "{bad:?}");
        }
        assert!(base.memory_bytes() < 8 * 1024 * 1024, "{}", base.memory_bytes());
    }

    #[test]
    fn nothing_works_before_start_or_after_stop() {
        let e = Engine::new(Config::default()).unwrap();
        assert_eq!(e.metric_register_plain("c", "", Kind::Counter), Err(ERR_STATE));
        assert_eq!(e.span_register_name("s"), Err(ERR_STATE));
        assert_eq!(e.span_start(1, None).unwrap_err(), ERR_STATE);
        assert_eq!(e.span_end(5), Err(ERR_STATE));
        assert_eq!(e.log_emit_utf8(&LogRecord { severity: 9, ..Default::default() }, "x"), Err(ERR_STATE));
        e.start();
        let c = e.metric_register_plain("c", "", Kind::Counter).unwrap();
        e.metric_record(c, 1.0).unwrap();
        e.stop();
        assert_eq!(e.metric_record(c, 1.0), Err(ERR_STATE));
    }

    #[test]
    fn spans_keep_parent_child_ids_and_timestamps() {
        let e = engine();
        let name = e.span_register_name("match.load").unwrap();
        let root = e.span_start(name, None).unwrap();
        assert!(root.sampled && root.parent_span_id == 0);
        assert_ne!((root.trace_high, root.trace_low), (0, 0));
        let child = e
            .span_start(
                name,
                Some(ParentContext {
                    trace_high: root.trace_high,
                    trace_low: root.trace_low,
                    span_id: root.span_id,
                    sampled: true,
                    remote: false,
                }),
            )
            .unwrap();
        assert_eq!((child.trace_high, child.trace_low), (root.trace_high, root.trace_low));
        assert_eq!(child.parent_span_id, root.span_id);
        assert_ne!(child.span_id, root.span_id);
        e.span_end(child.handle).unwrap();
        e.span_end(root.handle).unwrap();
        let spans = drain(&e);
        assert_eq!(spans.len(), 2);
        let (first, second) = (spans[0], spans[1]);
        assert_eq!(first.span_id, child.span_id);
        assert_eq!(first.parent_span_id, root.span_id);
        assert_eq!(second.span_id, root.span_id);
        assert_eq!(second.parent_span_id, 0);
        assert_eq!(first.flags & FLAG_HAS_PARENT, FLAG_HAS_PARENT);
        assert_eq!(second.flags & FLAG_HAS_PARENT, 0);
        for span in &spans {
            assert_eq!(span.name_id, name);
            assert_eq!(span.status, 1);
            assert!(span.end_unix_nanos >= span.start_unix_nanos);
            assert!(span.start_unix_nanos > 1_600_000_000_000_000_000);
        }
        assert!(second.start_unix_nanos <= first.start_unix_nanos);
        assert!(second.end_unix_nanos >= first.end_unix_nanos);
    }

    #[test]
    fn a_remote_parent_is_marked_and_a_zero_parent_is_ignored() {
        let e = engine();
        let name = e.span_register_name("s").unwrap();
        let remote = ParentContext { trace_high: 1, trace_low: 2, span_id: 3, sampled: true, remote: true };
        let child = e.span_start(name, Some(remote)).unwrap();
        e.span_end(child.handle).unwrap();
        let span = e.span_pop().unwrap();
        assert_eq!((span.trace_high, span.trace_low, span.parent_span_id), (1, 2, 3));
        assert_eq!(span.flags & FLAG_REMOTE_PARENT, FLAG_REMOTE_PARENT);
        let zero = ParentContext { trace_high: 0, trace_low: 0, span_id: 9, sampled: true, remote: false };
        let fresh = e.span_start(name, Some(zero)).unwrap();
        assert_eq!(fresh.parent_span_id, 0);
        e.span_end(fresh.handle).unwrap();
    }

    #[test]
    fn an_unsampled_span_propagates_ids_without_taking_a_slot_or_allocating() {
        let e = engine();
        let name = e.span_register_name("s").unwrap();
        e.span_set_sampler(sampler::ALWAYS_OFF, 0.0).unwrap();
        let parent = ParentContext { trace_high: 5, trace_low: 6, span_id: 7, sampled: false, remote: false };
        let before = thread_allocation_count();
        let started = e.span_start(name, Some(parent)).unwrap();
        assert_eq!(e.span_end(started.handle), Ok(()));
        assert_eq!(thread_allocation_count(), before);
        assert!(!started.sampled);
        assert_eq!(started.handle, NON_RECORDING);
        assert_eq!((started.trace_high, started.trace_low, started.parent_span_id), (5, 6, 7));
        assert_ne!(started.span_id, 0);
        let stats = e.stats();
        assert_eq!((stats.spans_unsampled, stats.spans_started, stats.spans_live), (1, 0, 0));
        assert!(e.span_pop().is_none());
    }

    #[test]
    fn parent_based_sampling_keeps_a_sampled_trace_whole() {
        let e = engine();
        let name = e.span_register_name("s").unwrap();
        e.span_set_sampler(sampler::PARENT_BASED_ALWAYS_OFF, 0.0).unwrap();
        let root = e.span_start(name, None).unwrap();
        assert!(!root.sampled);
        let sampled_remote = ParentContext { trace_high: 1, trace_low: 1, span_id: 1, sampled: true, remote: true };
        let child = e.span_start(name, Some(sampled_remote)).unwrap();
        assert!(child.sampled);
        e.span_end(child.handle).unwrap();
        assert_eq!(drain(&e).len(), 1);
    }

    #[test]
    fn exhausted_spans_fail_fast_and_are_counted() {
        let e = engine();
        let name = e.span_register_name("s").unwrap();
        let live: Vec<_> = (0..16).map(|_| e.span_start(name, None).unwrap().handle).collect();
        assert_eq!(e.span_start(name, None).unwrap_err(), crate::ERR_FULL);
        assert_eq!(e.stats().spans_dropped_full, 1);
        for handle in live {
            e.span_end(handle).unwrap();
        }
        assert!(e.span_start(name, None).is_ok());
    }

    #[test]
    fn restart_invalidates_old_handles_and_registrations() {
        let e = engine();
        let name = e.span_register_name("s").unwrap();
        let old = e.span_start(name, None).unwrap().handle;
        let series = e.metric_register_plain("c", "", Kind::Counter).unwrap();
        let epoch = e.epoch();
        e.start();
        assert_ne!(e.epoch(), epoch);
        assert_eq!(e.span_end(old), Err(ERR_ARGUMENT));
        assert_eq!(e.metric_record(series, 1.0), Err(ERR_ARGUMENT));
        assert_eq!(e.span_start(name, None).unwrap_err(), ERR_ARGUMENT);
        assert_eq!(e.span_register_name("s"), Ok(1));
        assert!(e.span_pop().is_none());
    }

    #[test]
    fn epochs_stay_in_range_over_many_restarts() {
        let e = engine();
        let name = e.span_register_name("s").unwrap();
        for _ in 0..600 {
            e.start();
            assert!((1..=254).contains(&e.epoch()));
        }
        e.span_register_name("s").unwrap();
        let started = e.span_start(name, None).unwrap();
        assert_ne!(started.handle >> 56, 0xff);
    }

    #[test]
    fn spans_carry_the_baggage_in_force_when_they_end() {
        let e = engine();
        let name = e.span_register_name("s").unwrap();
        let started = e.span_start(name, None).unwrap();
        e.baggage().set("user.id", "42");
        e.span_end(started.handle).unwrap();
        let span = e.span_pop().unwrap();
        let mut buffer = [0u8; 64];
        let length = e.baggage().read(span.baggage_id, &mut buffer).unwrap();
        assert_eq!(&buffer[..length], b"user.id=42");
    }

    #[test]
    fn logs_get_a_timestamp_and_keep_the_trace_context() {
        let e = engine();
        let record = LogRecord { severity: 17, trace_high: 1, trace_low: 2, span_id: 3, ..Default::default() };
        e.log_emit_utf8(&record, "boom").unwrap();
        let mut body = [0u8; 16];
        let got = e.logs().pop(&mut body).unwrap();
        assert!(got.timestamp_unix_nanos > 1_600_000_000_000_000_000);
        assert_eq!((got.trace_high, got.trace_low, got.span_id, got.severity), (1, 2, 3, 17));
        assert_eq!(&body[..4], b"boom");
        assert_eq!(e.log_emit_utf8(&LogRecord::default(), "bad"), Err(ERR_ARGUMENT));
    }

    #[test]
    fn metric_recording_with_attributes_counts_each_series() {
        let e = engine();
        let instrument = e.metric_register_instrument("req", "1", Kind::Counter).unwrap();
        let get = [Attr { key: "method", value: crate::metrics::AttrValue::Str("GET") }];
        let post = [Attr { key: "method", value: crate::metrics::AttrValue::Str("POST") }];
        e.metric_record_with(instrument, 1.0, &get).unwrap();
        e.metric_record_with(instrument, 2.0, &get).unwrap();
        e.metric_record_with(instrument, 5.0, &post).unwrap();
        assert_eq!(e.metrics_collect().unwrap().points, 2);
        let mut sums: Vec<f64> = (0..2).map(|i| e.metrics().point(i).unwrap().sum).collect();
        sums.sort_by(f64::total_cmp);
        assert_eq!(sums, [3.0, 5.0]);
    }
}
