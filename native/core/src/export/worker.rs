//! Export worker thread and sink.

use std::path::PathBuf;
use std::sync::atomic::{AtomicBool, AtomicU64, Ordering};
use std::sync::{Arc, Condvar, Mutex};
use std::thread::{self, JoinHandle};
use std::time::{Duration, Instant};

use crate::engine::Engine;
use crate::export::disk::DiskQueue;
use crate::export::otlp_json::{
    encode_logs_json, encode_metrics_json, encode_traces_json, MetricExportPoint,
};
use crate::logs::LogRecord;
use crate::metrics::Kind;
use super::otlp_proto::{encode_traces_proto, encode_metrics_proto, encode_logs_proto};
use crate::spans::FinishedSpan;
use crate::{ERR_ARGUMENT, ERR_STATE, ERR_TIMEOUT};

const MAX_BATCH: usize = 128;
const DEFAULT_POLL_MS: u64 = 50;
const LOG_BODY_CAP: usize = 2048;

/// Signal for which OTLP path a batch belongs to.
#[repr(u32)]
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum ExportSignal {
    Traces = 0,
    Metrics = 1,
    Logs = 2,
    TracesProtobuf = 128,
    MetricsProtobuf = 129,
    LogsProtobuf = 130,
}

/// Where encoded batches go.
pub trait ExportSink: Send {
    fn send(&mut self, signal: ExportSignal, endpoint: &str, body: &[u8]) -> Result<(), i32>;
}

/// Counts successful and failed sends.
pub struct CountingSink {
    pub ok: u64,
    pub fail: u64,
    pub bytes: u64,
    pub fail_next: u64,
}

impl CountingSink {
    pub fn new() -> CountingSink {
        CountingSink {
            ok: 0,
            fail: 0,
            bytes: 0,
            fail_next: 0,
        }
    }
}

impl ExportSink for CountingSink {
    fn send(&mut self, _signal: ExportSignal, _endpoint: &str, body: &[u8]) -> Result<(), i32> {
        if self.fail_next > 0 {
            self.fail_next -= 1;
            self.fail += 1;
            return Err(ERR_STATE);
        }
        self.ok += 1;
        self.bytes += body.len() as u64;
        Ok(())
    }
}

/// Drops every batch.
pub struct NullSink;

impl ExportSink for NullSink {
    fn send(&mut self, _signal: ExportSignal, _endpoint: &str, _body: &[u8]) -> Result<(), i32> {
        Ok(())
    }
}

/// C ABI send callback: returns 0 on success, negative on failure.
pub type SendFn = unsafe extern "C" fn(
    signal: u32,
    endpoint: *const u8,
    endpoint_len: i32,
    body: *const u8,
    body_len: i32,
) -> i32;

/// Calls a host-provided send function (Unity HttpClient / UnityWebRequest bridge).
pub struct CallbackSink {
    send: SendFn,
}

impl CallbackSink {
    pub fn new(send: SendFn) -> CallbackSink {
        CallbackSink { send }
    }
}

impl ExportSink for CallbackSink {
    fn send(&mut self, signal: ExportSignal, endpoint: &str, body: &[u8]) -> Result<(), i32> {
        if body.len() > i32::MAX as usize || endpoint.len() > i32::MAX as usize {
            return Err(ERR_ARGUMENT);
        }
        let code = unsafe {
            (self.send)(
                signal as u32,
                endpoint.as_ptr(),
                endpoint.len() as i32,
                body.as_ptr(),
                body.len() as i32,
            )
        };
        if code == 0 {
            Ok(())
        } else if code < 0 {
            Err(code)
        } else {
            // A positive callback result is a permanent OTLP rejection: do not retry.
            Err(code)
        }
    }
}

#[derive(Clone, Debug)]
pub struct ExportConfig {
    pub protobuf: bool,
    pub traces_endpoint: String,
    pub metrics_endpoint: String,
    pub logs_endpoint: String,
    pub service_name: String,
    pub batch_max: usize,
    pub poll_ms: u64,
    pub max_retries: u32,
    pub base_backoff_ms: u64,
    pub disk_path: Option<PathBuf>,
    pub disk_max_bytes: u64,
    pub export_metrics: bool,
    pub export_logs: bool,
    pub metrics_interval_ms: u64,
}

impl Default for ExportConfig {
    fn default() -> ExportConfig {
        ExportConfig {
            protobuf: false,
            traces_endpoint: "http://127.0.0.1:4318/v1/traces".into(),
            metrics_endpoint: "http://127.0.0.1:4318/v1/metrics".into(),
            logs_endpoint: "http://127.0.0.1:4318/v1/logs".into(),
            service_name: "unimetry".into(),
            batch_max: MAX_BATCH,
            poll_ms: DEFAULT_POLL_MS,
            max_retries: 3,
            base_backoff_ms: 25,
            disk_path: None,
            disk_max_bytes: 4 * 1024 * 1024,
            export_metrics: true,
            export_logs: true,
            metrics_interval_ms: 1000,
        }
    }
}

#[derive(Clone, Copy, Debug, Default)]
pub struct ExportStats {
    pub exported_batches: u64,
    pub exported_spans: u64,
    pub exported_metric_points: u64,
    pub exported_logs: u64,
    pub export_failures: u64,
    pub retries: u64,
    pub disk_enqueued: u64,
    pub disk_dropped: u64,
    pub wakeups: u64,
}

pub(crate) struct Shared {
    stop: AtomicBool,
    wake_state: Mutex<bool>,
    wake_cv: Condvar,
    stats: Mutex<ExportStats>,
    /// Bumped by [`ExportHandle::flush`]; the worker copies it into `flush_acked` after a cycle.
    flush_request: AtomicU64,
    flush_acked: AtomicU64,
    flush_mu: Mutex<()>,
    flush_cv: Condvar,
}

/// Runs until `stop`.
pub struct ExportHandle {
    shared: Arc<Shared>,
    join: Option<JoinHandle<()>>,
}

impl ExportHandle {
    pub fn start_null(engine: &'static Engine, config: ExportConfig) -> Result<ExportHandle, i32> {
        Self::start(engine, config, Box::new(NullSink))
    }

    pub fn start_callback(
        engine: &'static Engine,
        config: ExportConfig,
        send: SendFn,
    ) -> Result<ExportHandle, i32> {
        Self::start(engine, config, Box::new(CallbackSink::new(send)))
    }

    pub fn start_counting(
        engine: &'static Engine,
        config: ExportConfig,
        sink: CountingSink,
    ) -> Result<(ExportHandle, Arc<Mutex<CountingSink>>), i32> {
        let shared_sink = Arc::new(Mutex::new(sink));
        let sink_for_thread = Arc::clone(&shared_sink);
        let handle = Self::start(
            engine,
            config,
            Box::new(SharedCountingSink(sink_for_thread)),
        )?;
        Ok((handle, shared_sink))
    }

    pub fn start(
        engine: &'static Engine,
        config: ExportConfig,
        mut sink: Box<dyn ExportSink>,
    ) -> Result<ExportHandle, i32> {
        if config.batch_max == 0 || config.batch_max > MAX_BATCH {
            return Err(ERR_ARGUMENT);
        }
        let shared = Arc::new(Shared {
            stop: AtomicBool::new(false),
            wake_state: Mutex::new(false),
            wake_cv: Condvar::new(),
            stats: Mutex::new(ExportStats::default()),
            flush_request: AtomicU64::new(0),
            flush_acked: AtomicU64::new(0),
            flush_mu: Mutex::new(()),
            flush_cv: Condvar::new(),
        });
        let wake = Arc::clone(&shared);
        install_wake(Arc::clone(&shared));
        let join = thread::Builder::new()
            .name("unimetry-export".into())
            .spawn(move || {
                let mut disk = match &config.disk_path {
                    Some(path) => DiskQueue::open(path, config.disk_max_bytes).ok(),
                    None => None,
                };
                let mut batch = [FinishedSpan::default(); MAX_BATCH];
                let mut last_metrics = Instant::now();
                while !wake.stop.load(Ordering::Acquire) {
                    let flush_waiting =
                        wake.flush_request.load(Ordering::Acquire) > wake.flush_acked.load(Ordering::Acquire);
                    {
                        let guard = wake.wake_state.lock().unwrap();
                        let wait = if flush_waiting {
                            Duration::from_millis(0)
                        } else {
                            Duration::from_millis(config.poll_ms)
                        };
                        let _ = wake.wake_cv.wait_timeout(guard, wait).unwrap();
                        *wake.wake_state.lock().unwrap() = false;
                    }
                    if let Ok(mut stats) = wake.stats.lock() {
                        stats.wakeups += 1;
                    }
                    // Re-read after wait so a flush that arrived during the wait forces metrics.
                    let flush_request = wake.flush_request.load(Ordering::Acquire);
                    let force_metrics = flush_request > wake.flush_acked.load(Ordering::Acquire);
                    run_export_cycle(
                        engine,
                        &config,
                        &mut sink,
                        &mut disk,
                        &mut batch,
                        &wake,
                        force_metrics,
                        &mut last_metrics,
                    );
                    // A request that arrives during this cycle still needs its own
                    // metrics drain; acknowledging the latest request here loses it.
                    ack_flush_if_needed(&wake, flush_request);
                }
                let flush_request = wake.flush_request.load(Ordering::Acquire);
                run_export_cycle(
                    engine,
                    &config,
                    &mut sink,
                    &mut disk,
                    &mut batch,
                    &wake,
                    true,
                    &mut last_metrics,
                );
                ack_flush_if_needed(&wake, flush_request);
                clear_wake();
            })
            .map_err(|_| ERR_STATE)?;
        Ok(ExportHandle {
            shared,
            join: Some(join),
        })
    }

    pub fn notify(&self) {
        if let Ok(mut flagged) = self.shared.wake_state.lock() {
            *flagged = true;
            self.shared.wake_cv.notify_one();
        }
    }

    pub fn stats(&self) -> ExportStats {
        self.shared.stats.lock().map(|s| *s).unwrap_or_default()
    }

    /// Wakes the worker, forces one full drain (including metrics), and waits until that cycle
    /// completes or `timeout_ms` elapses. `timeout_ms == 0` means wait without a deadline.
    pub fn flush(&self, timeout_ms: u64) -> Result<(), i32> {
        flush_on_shared(&self.shared, timeout_ms)
    }

    /// Shared state for process-wide flush without holding the exporter slot mutex.
    pub(crate) fn shared_handle(&self) -> Arc<Shared> {
        Arc::clone(&self.shared)
    }

    pub fn stop(mut self) {
        self.shared.stop.store(true, Ordering::Release);
        self.notify();
        if let Some(join) = self.join.take() {
            let _ = join.join();
        }
        // Unblock any flush waiters that raced with stop.
        if let Ok(mut acked) = self.shared.flush_mu.lock() {
            let request = self.shared.flush_request.load(Ordering::Acquire);
            self.shared.flush_acked.store(request, Ordering::Release);
            self.shared.flush_cv.notify_all();
            let _ = &mut acked;
        }
    }
}

pub(crate) fn flush_on_shared(shared: &Arc<Shared>, timeout_ms: u64) -> Result<(), i32> {
    if shared.stop.load(Ordering::Acquire) {
        return Err(ERR_STATE);
    }
    let request = shared.flush_request.fetch_add(1, Ordering::AcqRel) + 1;
    if let Ok(mut flagged) = shared.wake_state.lock() {
        *flagged = true;
        shared.wake_cv.notify_one();
    }
    let deadline = if timeout_ms == 0 {
        None
    } else {
        Some(Instant::now() + Duration::from_millis(timeout_ms))
    };
    let mut guard = shared.flush_mu.lock().map_err(|_| ERR_STATE)?;
    loop {
        if shared.flush_acked.load(Ordering::Acquire) >= request {
            return Ok(());
        }
        if shared.stop.load(Ordering::Acquire) {
            return Err(ERR_STATE);
        }
        guard = match deadline {
            None => shared.flush_cv.wait(guard).map_err(|_| ERR_STATE)?,
            Some(until) => {
                let now = Instant::now();
                if now >= until {
                    return Err(ERR_TIMEOUT);
                }
                let (next, wait_result) = shared
                    .flush_cv
                    .wait_timeout(guard, until - now)
                    .map_err(|_| ERR_STATE)?;
                if wait_result.timed_out()
                    && shared.flush_acked.load(Ordering::Acquire) < request
                {
                    if shared.stop.load(Ordering::Acquire) {
                        return Err(ERR_STATE);
                    }
                    return Err(ERR_TIMEOUT);
                }
                next
            }
        };
    }
}

fn run_export_cycle(
    engine: &Engine,
    config: &ExportConfig,
    sink: &mut Box<dyn ExportSink>,
    disk: &mut Option<DiskQueue>,
    batch: &mut [FinishedSpan; MAX_BATCH],
    wake: &Shared,
    force_metrics: bool,
    last_metrics: &mut Instant,
) {
    drain_traces(engine, config, sink, disk, batch, wake);
    if config.export_logs {
        drain_logs(engine, config, sink, disk, wake);
    }
    if config.export_metrics
        && (force_metrics
            || last_metrics.elapsed() >= Duration::from_millis(config.metrics_interval_ms.max(50)))
    {
        drain_metrics(engine, config, sink, disk, wake);
        *last_metrics = Instant::now();
    }
    flush_disk(config, sink, disk, wake);
}

fn ack_flush_if_needed(wake: &Shared, request: u64) {
    let acked = wake.flush_acked.load(Ordering::Acquire);
    if request > acked {
        wake.flush_acked.store(request, Ordering::Release);
        if let Ok(_guard) = wake.flush_mu.lock() {
            wake.flush_cv.notify_all();
        }
    }
}

impl Drop for ExportHandle {
    fn drop(&mut self) {
        self.shared.stop.store(true, Ordering::Release);
        if let Ok(mut flagged) = self.shared.wake_state.lock() {
            *flagged = true;
            self.shared.wake_cv.notify_one();
        }
        if let Some(join) = self.join.take() {
            let _ = join.join();
        }
        if let Ok(_guard) = self.shared.flush_mu.lock() {
            let request = self.shared.flush_request.load(Ordering::Acquire);
            self.shared.flush_acked.store(request, Ordering::Release);
            self.shared.flush_cv.notify_all();
        }
    }
}

struct SharedCountingSink(Arc<Mutex<CountingSink>>);

impl ExportSink for SharedCountingSink {
    fn send(&mut self, signal: ExportSignal, endpoint: &str, body: &[u8]) -> Result<(), i32> {
        self.0
            .lock()
            .map_err(|_| ERR_STATE)?
            .send(signal, endpoint, body)
    }
}

fn drain_traces(
    engine: &Engine,
    config: &ExportConfig,
    sink: &mut Box<dyn ExportSink>,
    disk: &mut Option<DiskQueue>,
    batch: &mut [FinishedSpan; MAX_BATCH],
    wake: &Shared,
) {
    if config.traces_endpoint.is_empty() {
        // Still clear the queue so live slots free.
        while engine.span_pop_many(&mut batch[..config.batch_max]) > 0 {}
        return;
    }
    loop {
        let n = engine.span_pop_many(&mut batch[..config.batch_max]);
        if n == 0 {
            break;
        }
        let resource = engine.resource_attributes();
        let name_of = |id| engine.spans().name(id).unwrap_or_else(|| format!("span#{id}"));
        let baggage_of = |id| engine.baggage().items(id);
        let payload = if config.protobuf {
            encode_traces_proto(
                &batch[..n],
                &resource,
                &config.service_name,
                name_of,
                baggage_of,
            )
        } else {
            encode_traces_json(
                &batch[..n],
                &resource,
                &config.service_name,
                name_of,
                baggage_of,
            )
            .into_bytes()
        };
        dispatch(
            if config.protobuf { ExportSignal::TracesProtobuf } else { ExportSignal::Traces },
            &config.traces_endpoint,
            payload,
            n as u64,
            0,
            0,
            config,
            sink,
            disk,
            wake,
        );
    }
}

fn drain_logs(
    engine: &Engine,
    config: &ExportConfig,
    sink: &mut Box<dyn ExportSink>,
    disk: &mut Option<DiskQueue>,
    wake: &Shared,
) {
    let mut body = vec![0u8; LOG_BODY_CAP];
    if config.logs_endpoint.is_empty() {
        while engine.logs().pop(&mut body).is_some() {}
        return;
    }
    let mut batch: Vec<(LogRecord, Vec<u8>)> = Vec::with_capacity(32);
    while let Some(record) = engine.logs().pop(&mut body) {
        let len = (record.body_len as usize).min(body.len());
        batch.push((record, body[..len].to_vec()));
        if batch.len() >= 32 {
            break;
        }
    }
    if batch.is_empty() {
        return;
    }
    let refs: Vec<(LogRecord, &[u8])> = batch
        .iter()
        .map(|(record, bytes)| (*record, bytes.as_slice()))
        .collect();
    let resource = engine.resource_attributes();
    let payload = if config.protobuf {
        encode_logs_proto(&refs, &resource, &config.service_name, Some(engine.logs()))
    } else {
        encode_logs_json(&refs, &resource, &config.service_name, Some(engine.logs())).into_bytes()
    };
    let count = batch.len() as u64;
    dispatch(
        if config.protobuf { ExportSignal::LogsProtobuf } else { ExportSignal::Logs },
        &config.logs_endpoint,
        payload,
        0,
        0,
        count,
        config,
        sink,
        disk,
        wake,
    );
}

fn drain_metrics(
    engine: &Engine,
    config: &ExportConfig,
    sink: &mut Box<dyn ExportSink>,
    disk: &mut Option<DiskQueue>,
    wake: &Shared,
) {
    if config.metrics_endpoint.is_empty() {
        return;
    }
    let info = match engine.metrics_collect() {
        Ok(info) if info.points > 0 => info,
        _ => return,
    };
    let metrics = engine.metrics();
    let mut owned_names: Vec<(String, String, Kind, Option<Vec<u64>>)> = Vec::new();
    let mut points: Vec<PointScratch> = Vec::new();
    let mut attributes = Vec::new();
    for index in 0..info.points as usize {
        let Some(point) = metrics.point(index) else {
            continue;
        };
        let Some((name, unit, kind, attrs)) = metrics.series_info(point.series) else {
            continue;
        };
        let buckets = if kind == Kind::Histogram {
            metrics
                .buckets(point.bucket_index)
                .map(|b| b.to_vec())
        } else {
            None
        };
        owned_names.push((name, unit, kind, buckets));
        attributes.push(attrs);
        points.push(PointScratch { point });
    }
    if points.is_empty() {
        return;
    }
    let export_points: Vec<MetricExportPoint<'_>> = points
        .iter()
        .zip(owned_names.iter())
        .zip(attributes.iter())
        .map(|((scratch, (name, unit, kind, buckets)), attributes)| MetricExportPoint {
            name,
            unit,
            kind: *kind,
            point: scratch.point,
            buckets: buckets.as_deref(),
            bounds: if *kind == Kind::Histogram { Some(&crate::metrics::HISTOGRAM_BOUNDS) } else { None },
            attributes,
        })
        .collect();
    let resource = engine.resource_attributes();
    let payload = if config.protobuf {
        encode_metrics_proto(
            &export_points,
            &resource,
            &config.service_name,
            info.start_unix_nanos,
            info.end_unix_nanos,
        )
    } else {
        encode_metrics_json(
            &export_points,
            &resource,
            &config.service_name,
            info.start_unix_nanos,
            info.end_unix_nanos,
        )
        .into_bytes()
    };
    let count = export_points.len() as u64;
    dispatch(
        if config.protobuf { ExportSignal::MetricsProtobuf } else { ExportSignal::Metrics },
        &config.metrics_endpoint,
        payload,
        0,
        count,
        0,
        config,
        sink,
        disk,
        wake,
    );
}

struct PointScratch {
    point: crate::metrics::Point,
}

fn dispatch(
    signal: ExportSignal,
    endpoint: &str,
    body: Vec<u8>,
    spans: u64,
    metric_points: u64,
    logs: u64,
    config: &ExportConfig,
    sink: &mut Box<dyn ExportSink>,
    disk: &mut Option<DiskQueue>,
    wake: &Shared,
) {
    let outcome = send_with_retry(signal, endpoint, sink, &body, config, wake);
    if outcome == SendOutcome::Rejected { return; }
    if outcome == SendOutcome::Accepted {
        if let Ok(mut stats) = wake.stats.lock() {
            stats.exported_batches += 1;
            stats.exported_spans += spans;
            stats.exported_metric_points += metric_points;
            stats.exported_logs += logs;
        }
        return;
    }
    if let Some(q) = disk.as_mut() {
        // Prefix durable batches with signal byte so replay knows the endpoint kind.
        let mut stored = Vec::with_capacity(1 + body.len());
        stored.push(signal as u8);
        stored.extend_from_slice(&body);
        match q.push(&stored) {
            Ok(()) => {
                if let Ok(mut stats) = wake.stats.lock() {
                    stats.disk_enqueued += 1;
                    stats.disk_dropped = q.dropped();
                }
            }
            Err(_) => {
                if let Ok(mut stats) = wake.stats.lock() {
                    stats.disk_dropped = q.dropped() + 1;
                    stats.export_failures += 1;
                }
            }
        }
    } else if let Ok(mut stats) = wake.stats.lock() {
        stats.export_failures += 1;
    }
}

fn flush_disk(
    config: &ExportConfig,
    sink: &mut Box<dyn ExportSink>,
    disk: &mut Option<DiskQueue>,
    wake: &Shared,
) {
    let Some(q) = disk.as_mut() else {
        return;
    };
    // Peek + ack: the batch remains on disk until the sink accepts it.
    while let Ok(Some(stored)) = q.peek() {
        if stored.is_empty() {
            let _ = q.ack_front();
            continue;
        }
        let stored_signal = match stored[0] {
            0 => ExportSignal::Traces,
            1 => ExportSignal::Metrics,
            2 => ExportSignal::Logs,
            128 => ExportSignal::TracesProtobuf,
            129 => ExportSignal::MetricsProtobuf,
            130 => ExportSignal::LogsProtobuf,
            // Leave unknown entries recoverable for a newer reader.
            _ => break,
        };
        let endpoint = endpoint_for(config, stored_signal);
        if endpoint.is_empty() {
            break;
        }
        let body = &stored[1..];
        let outcome = send_with_retry(stored_signal, endpoint, sink, body, config, wake);
        if outcome != SendOutcome::Exhausted {
            if q.ack_front().is_ok() {
                if let Ok(mut stats) = wake.stats.lock() {
                    if outcome == SendOutcome::Accepted { stats.exported_batches += 1; }
                }
            }
        } else {
            break;
        }
    }
}

fn endpoint_for(config: &ExportConfig, signal: ExportSignal) -> &str {
    match signal {
        ExportSignal::Traces | ExportSignal::TracesProtobuf => &config.traces_endpoint,
        ExportSignal::Metrics | ExportSignal::MetricsProtobuf => &config.metrics_endpoint,
        ExportSignal::Logs | ExportSignal::LogsProtobuf => &config.logs_endpoint,
    }
}

#[derive(PartialEq, Debug)]
enum SendOutcome { Accepted, Rejected, Exhausted }

fn send_with_retry(
    signal: ExportSignal,
    endpoint: &str,
    sink: &mut Box<dyn ExportSink>,
    body: &[u8],
    config: &ExportConfig,
    wake: &Shared,
) -> SendOutcome {
    let mut attempt = 0u32;
    loop {
        match sink.send(signal, endpoint, body) {
            Ok(()) => return SendOutcome::Accepted,
            Err(code) if code > 0 => {
                if let Ok(mut stats) = wake.stats.lock() { stats.export_failures += 1; }
                // OTLP permanent/partial rejection must not be retried or persisted.
                return SendOutcome::Rejected;
            }
            Err(_) => {
                attempt += 1;
                if let Ok(mut stats) = wake.stats.lock() {
                    stats.retries += 1;
                }
                if attempt > config.max_retries {
                    return SendOutcome::Exhausted;
                }
                let delay = config
                    .base_backoff_ms
                    .saturating_mul(1u64 << (attempt - 1).min(4));
                let jitter = Instant::now().elapsed().as_nanos() as u64 % (delay / 2 + 1);
                thread::sleep(Duration::from_millis(delay + jitter));
            }
        }
    }
}

static GLOBAL_WAKE: Mutex<Option<Arc<Shared>>> = Mutex::new(None);

fn install_wake(shared: Arc<Shared>) {
    *GLOBAL_WAKE.lock().unwrap() = Some(shared);
}

fn clear_wake() {
    *GLOBAL_WAKE.lock().unwrap() = None;
}

/// Called from the recording path after a finished span is queued. Never blocks.
pub fn notify_span_queued() {
    let guard = match GLOBAL_WAKE.lock() {
        Ok(g) => g,
        Err(_) => return,
    };
    if let Some(shared) = guard.as_ref() {
        if let Ok(mut flagged) = shared.wake_state.lock() {
            *flagged = true;
            shared.wake_cv.notify_one();
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::engine::Config;

    struct CycleBarrierSink {
        entered: std::sync::mpsc::Sender<()>,
        release: std::sync::mpsc::Receiver<()>,
        signals: Arc<Mutex<Vec<ExportSignal>>>,
        blocked: bool,
    }

    impl ExportSink for CycleBarrierSink {
        fn send(&mut self, signal: ExportSignal, _: &str, _: &[u8]) -> Result<(), i32> {
            if !self.blocked {
                self.blocked = true;
                self.entered.send(()).unwrap();
                self.release.recv_timeout(Duration::from_secs(5)).unwrap();
            }
            self.signals.lock().unwrap().push(signal);
            Ok(())
        }
    }

    #[test]
    fn flush_requested_during_a_send_waits_for_a_metrics_cycle() {
        let engine = Box::leak(Box::new(Engine::new(Config::default()).unwrap()));
        engine.start();
        let series = engine.metric_register_plain("pending", "1", Kind::Counter).unwrap();
        engine.metric_record(series, 7.0).unwrap();
        let name = engine.span_register_name("in.flight").unwrap();
        let span = engine.span_start(name, None).unwrap();
        engine.span_end(span.handle).unwrap();
        let (entered_tx, entered_rx) = std::sync::mpsc::channel();
        let (release_tx, release_rx) = std::sync::mpsc::channel();
        let signals = Arc::new(Mutex::new(Vec::new()));
        let handle = Arc::new(ExportHandle::start(engine, ExportConfig {
            poll_ms: 1, metrics_interval_ms: 60_000, ..Default::default()
        }, Box::new(CycleBarrierSink {
            entered: entered_tx, release: release_rx, signals: signals.clone(), blocked: false,
        })).unwrap());
        entered_rx.recv_timeout(Duration::from_secs(2)).unwrap();
        let flushing = handle.clone();
        let flush = thread::spawn(move || flushing.flush(2_000));
        let deadline = Instant::now() + Duration::from_secs(1);
        while handle.shared.flush_request.load(Ordering::Acquire) == 0 && Instant::now() < deadline {
            thread::yield_now();
        }
        release_tx.send(()).unwrap();
        let result = flush.join().unwrap();
        let metric_sent_before_ack = signals.lock().unwrap().contains(&ExportSignal::Metrics);
        match Arc::try_unwrap(handle) { Ok(handle) => handle.stop(), Err(_) => panic!("flush retained handle") }
        assert_eq!(result, Ok(()));
        assert!(metric_sent_before_ack, "flush acknowledged a request that arrived after the cycle's metrics decision");
    }

    struct CaptureSink(Arc<Mutex<Vec<(ExportSignal, Vec<u8>)>>>);
    impl ExportSink for CaptureSink {
        fn send(&mut self, signal: ExportSignal, _: &str, body: &[u8]) -> Result<(), i32> {
            self.0.lock().unwrap().push((signal, body.to_vec()));
            Ok(())
        }
    }

    #[test]
    fn binary_worker_exports_all_signals_and_typed_events() {
        use prost::Message;
        use opentelemetry_proto::tonic::collector::{logs::v1::ExportLogsServiceRequest,
            metrics::v1::ExportMetricsServiceRequest, trace::v1::ExportTraceServiceRequest};
        let engine = Box::leak(Box::new(Engine::new(Config::default()).unwrap()));
        engine.start();
        let name = engine.span_register_name("actual.name").unwrap();
        let span = engine.span_start(name, None).unwrap();
        engine.span_end(span.handle).unwrap();
        let counter = engine.metric_register_plain("hits", "1", Kind::Counter).unwrap();
        engine.metric_record(counter, 3.0).unwrap();
        engine.log_emit_utf8(&LogRecord { severity: 17, ..Default::default() }, "error text").unwrap();
        engine.event_emit(&LogRecord { severity: 9, timestamp_unix_nanos: 50, ..Default::default() },
            &"quest.clear".encode_utf16().collect::<Vec<_>>(), 10,
            &[crate::metrics::Attr { key: "score", value: crate::metrics::AttrValue::Int(42) }]).unwrap();
        let captured = Arc::new(Mutex::new(Vec::new()));
        let handle = ExportHandle::start(engine, ExportConfig { protobuf: true, ..Default::default() }, Box::new(CaptureSink(captured.clone()))).unwrap();
        handle.flush(2000).unwrap();
        handle.stop();
        let got = captured.lock().unwrap();
        let traces = &got.iter().find(|(s, _)| *s == ExportSignal::TracesProtobuf).unwrap().1;
        let traces = ExportTraceServiceRequest::decode(traces.as_slice()).unwrap();
        assert_eq!(traces.resource_spans[0].scope_spans[0].spans[0].name, "actual.name");
        let metrics = &got.iter().find(|(s, _)| *s == ExportSignal::MetricsProtobuf).unwrap().1;
        ExportMetricsServiceRequest::decode(metrics.as_slice()).unwrap();
        let logs = &got.iter().find(|(s, _)| *s == ExportSignal::LogsProtobuf).unwrap().1;
        let logs = ExportLogsServiceRequest::decode(logs.as_slice()).unwrap();
        let records = &logs.resource_logs[0].scope_logs[0].log_records;
        assert_eq!(records.len(), 2);
        let event = records.iter().find(|r| r.event_name == "quest.clear").unwrap();
        assert_eq!((event.time_unix_nano, event.observed_time_unix_nano), (10, 50));
        assert_eq!(event.attributes.len(), 2);
    }

    #[test]
    fn durable_entries_retain_their_protocol_across_configuration_changes() {
        for protobuf in [false, true] {
            let path = std::env::temp_dir().join(format!("unimetry-mixed-{}-{protobuf}.bin", std::process::id()));
            let _ = std::fs::remove_file(&path);
            {
                let mut queue = DiskQueue::open(&path, 4096).unwrap();
                for tag in [0u8, 1, 2, 128, 129, 130] {
                    let mut bytes = vec![tag];
                    bytes.extend_from_slice(if tag < 128 { b"{}" } else { b"\x0a\x00" });
                    queue.push(&bytes).unwrap();
                }
            }
            let engine = Box::leak(Box::new(Engine::new(Config::default()).unwrap()));
            engine.start();
            let captured = Arc::new(Mutex::new(Vec::new()));
            let handle = ExportHandle::start(engine, ExportConfig { protobuf, disk_path: Some(path.clone()), ..Default::default() },
                Box::new(CaptureSink(captured.clone()))).unwrap();
            handle.flush(2000).unwrap();
            handle.stop();
            let got = captured.lock().unwrap();
            assert_eq!(got.len(), 6);
            for ((signal, body), tag) in got.iter().zip([0, 1, 2, 128, 129, 130]) {
                assert_eq!(*signal as u32, tag);
                assert_eq!(body.as_slice(), if tag < 128 { b"{}" } else { b"\x0a\x00" });
            }
            assert_eq!(std::fs::metadata(&path).unwrap().len(), 0);
            let _ = std::fs::remove_file(path);
        }
    }

    #[test]
    fn worker_exports_finished_spans() {
        let engine = Box::leak(Box::new(
            Engine::new(Config {
                shards: 2,
                span_slots_per_shard: 64,
                span_queue_per_shard: 64,
                ..Config::default()
            })
            .unwrap(),
        ));
        engine.start();
        let name = engine.span_register_name("export.demo").unwrap();
        let (handle, sink) = ExportHandle::start_counting(
            engine,
            ExportConfig {
                poll_ms: 5,
                max_retries: 0,
                export_metrics: false,
                export_logs: false,
                ..ExportConfig::default()
            },
            CountingSink::new(),
        )
        .unwrap();
        for _ in 0..32 {
            let started = engine.span_start(name, None).unwrap();
            engine.span_end(started.handle).unwrap();
        }
        for _ in 0..200 {
            if sink.lock().unwrap().ok >= 1 {
                break;
            }
            thread::sleep(Duration::from_millis(5));
        }
        handle.stop();
        let got = sink.lock().unwrap();
        assert!(got.ok >= 1, "ok={}", got.ok);
        assert!(got.bytes > 0);
        assert_eq!(got.fail, 0);
    }

    #[test]
    fn failed_send_persists_then_resends_after_recovery() {
        let dir = std::env::temp_dir().join(format!("unimetry-export-disk-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&dir);
        std::fs::create_dir_all(&dir).unwrap();
        let path = dir.join("q.bin");
        let engine = Box::leak(Box::new(
            Engine::new(Config {
                shards: 1,
                span_slots_per_shard: 64,
                span_queue_per_shard: 64,
                ..Config::default()
            })
            .unwrap(),
        ));
        engine.start();
        let name = engine.span_register_name("export.disk").unwrap();
        let (handle, sink) = ExportHandle::start_counting(
            engine,
            ExportConfig {
                poll_ms: 5,
                max_retries: 0,
                export_metrics: false,
                export_logs: false,
                disk_path: Some(path),
                disk_max_bytes: 64 * 1024,
                ..ExportConfig::default()
            },
            CountingSink {
                ok: 0,
                fail: 0,
                bytes: 0,
                fail_next: 2,
            },
        )
        .unwrap();
        for _ in 0..16 {
            let started = engine.span_start(name, None).unwrap();
            engine.span_end(started.handle).unwrap();
        }
        for _ in 0..200 {
            if handle.stats().disk_enqueued > 0 {
                break;
            }
            thread::sleep(Duration::from_millis(5));
        }
        assert!(handle.stats().disk_enqueued > 0, "expected durable enqueue after send failures");
        sink.lock().unwrap().fail_next = 0;
        for _ in 0..400 {
            if handle.stats().exported_batches > 0 {
                break;
            }
            thread::sleep(Duration::from_millis(5));
        }
        let stats = handle.stats();
        handle.stop();
        assert!(stats.exported_batches > 0, "expected resend after recovery");
        let _ = std::fs::remove_dir_all(&dir);
    }

    #[test]
    fn flush_drains_queued_spans_promptly() {
        let engine = Box::leak(Box::new(
            Engine::new(Config {
                shards: 2,
                span_slots_per_shard: 64,
                span_queue_per_shard: 64,
                ..Config::default()
            })
            .unwrap(),
        ));
        engine.start();
        let name = engine.span_register_name("export.flush").unwrap();
        let (handle, sink) = ExportHandle::start_counting(
            engine,
            ExportConfig {
                // Long poll would hide a broken flush wake.
                poll_ms: 60_000,
                max_retries: 0,
                export_metrics: false,
                export_logs: false,
                ..ExportConfig::default()
            },
            CountingSink::new(),
        )
        .unwrap();
        for _ in 0..16 {
            let started = engine.span_start(name, None).unwrap();
            engine.span_end(started.handle).unwrap();
        }
        handle.flush(2_000).unwrap();
        let got = sink.lock().unwrap();
        assert!(got.ok >= 1, "flush should export before long poll, ok={}", got.ok);
        assert_eq!(got.fail, 0);
        handle.stop();
    }

    #[test]
    fn stop_while_exporting_joins_without_deadlock() {
        let engine = Box::leak(Box::new(
            Engine::new(Config {
                shards: 2,
                span_slots_per_shard: 128,
                span_queue_per_shard: 128,
                ..Config::default()
            })
            .unwrap(),
        ));
        engine.start();
        let name = engine.span_register_name("export.stop").unwrap();
        let (handle, _sink) = ExportHandle::start_counting(
            engine,
            ExportConfig {
                poll_ms: 5,
                max_retries: 0,
                export_metrics: false,
                export_logs: false,
                ..ExportConfig::default()
            },
            CountingSink::new(),
        )
        .unwrap();
        for _ in 0..64 {
            let started = engine.span_start(name, None).unwrap();
            engine.span_end(started.handle).unwrap();
        }
        // stop must join promptly even with queued work.
        let begin = Instant::now();
        handle.stop();
        assert!(begin.elapsed() < Duration::from_secs(2), "stop hung");
    }
}
