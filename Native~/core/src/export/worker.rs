//! Export worker thread and sink.

use std::path::PathBuf;
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::{Arc, Condvar, Mutex};
use std::thread::{self, JoinHandle};
use std::time::{Duration, Instant};

use crate::engine::Engine;
use crate::export::disk::DiskQueue;
use crate::export::otlp_json::encode_traces_json;
use crate::spans::FinishedSpan;
use crate::{ERR_ARGUMENT, ERR_STATE};

const MAX_BATCH: usize = 128;
const DEFAULT_POLL_MS: u64 = 50;

/// Where encoded batches go.
pub trait ExportSink: Send {
    fn send(&mut self, endpoint: &str, body: &[u8]) -> Result<(), i32>;
}

/// Counts successful and failed sends. Used by tests and the recording-with-exporter bench.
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
    fn send(&mut self, _endpoint: &str, body: &[u8]) -> Result<(), i32> {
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

/// Drops every batch. Recording-path overhead of a running worker without I/O.
pub struct NullSink;

impl ExportSink for NullSink {
    fn send(&mut self, _endpoint: &str, _body: &[u8]) -> Result<(), i32> {
        Ok(())
    }
}

#[derive(Clone, Debug)]
pub struct ExportConfig {
    pub endpoint: String,
    pub service_name: String,
    pub batch_max: usize,
    pub poll_ms: u64,
    pub max_retries: u32,
    pub base_backoff_ms: u64,
    pub disk_path: Option<PathBuf>,
    pub disk_max_bytes: u64,
}

impl Default for ExportConfig {
    fn default() -> ExportConfig {
        ExportConfig {
            endpoint: "http://127.0.0.1:4318/v1/traces".into(),
            service_name: "unimetry".into(),
            batch_max: MAX_BATCH,
            poll_ms: DEFAULT_POLL_MS,
            max_retries: 3,
            base_backoff_ms: 25,
            disk_path: None,
            disk_max_bytes: 4 * 1024 * 1024,
        }
    }
}

#[derive(Clone, Copy, Debug, Default)]
pub struct ExportStats {
    pub exported_batches: u64,
    pub exported_spans: u64,
    pub export_failures: u64,
    pub retries: u64,
    pub disk_enqueued: u64,
    pub disk_dropped: u64,
    pub wakeups: u64,
}

struct Shared {
    stop: AtomicBool,
    wake_state: Mutex<bool>,
    wake_cv: Condvar,
    stats: Mutex<ExportStats>,
}

/// Runs until `stop`. Holds a raw pointer to the process engine (never freed).
pub struct ExportHandle {
    shared: Arc<Shared>,
    join: Option<JoinHandle<()>>,
}

impl ExportHandle {
    pub fn start_null(engine: &'static Engine, config: ExportConfig) -> Result<ExportHandle, i32> {
        Self::start(engine, config, Box::new(NullSink))
    }

    pub fn start_counting(
        engine: &'static Engine,
        config: ExportConfig,
        sink: CountingSink,
    ) -> Result<(ExportHandle, Arc<Mutex<CountingSink>>), i32> {
        let shared_sink = Arc::new(Mutex::new(sink));
        let sink_for_thread = Arc::clone(&shared_sink);
        let handle = Self::start_with(
            engine,
            config,
            Box::new(SharedCountingSink(sink_for_thread)),
        )?;
        Ok((handle, shared_sink))
    }

    pub fn start(
        engine: &'static Engine,
        config: ExportConfig,
        sink: Box<dyn ExportSink>,
    ) -> Result<ExportHandle, i32> {
        Self::start_with(engine, config, sink)
    }

    fn start_with(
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
                while !wake.stop.load(Ordering::Acquire) {
                    {
                        let guard = wake.wake_state.lock().unwrap();
                        let _ = wake
                            .wake_cv
                            .wait_timeout(guard, Duration::from_millis(config.poll_ms))
                            .unwrap();
                        *wake.wake_state.lock().unwrap() = false;
                    }
                    if let Ok(mut stats) = wake.stats.lock() {
                        stats.wakeups += 1;
                    }
                    drain_once(engine, &config, &mut sink, &mut disk, &mut batch, &wake);
                }
                drain_once(engine, &config, &mut sink, &mut disk, &mut batch, &wake);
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

    pub fn stop(mut self) {
        self.shared.stop.store(true, Ordering::Release);
        self.notify();
        if let Some(join) = self.join.take() {
            let _ = join.join();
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
    }
}

struct SharedCountingSink(Arc<Mutex<CountingSink>>);

impl ExportSink for SharedCountingSink {
    fn send(&mut self, endpoint: &str, body: &[u8]) -> Result<(), i32> {
        self.0.lock().map_err(|_| ERR_STATE)?.send(endpoint, body)
    }
}

fn drain_once(
    engine: &Engine,
    config: &ExportConfig,
    sink: &mut Box<dyn ExportSink>,
    disk: &mut Option<DiskQueue>,
    batch: &mut [FinishedSpan; MAX_BATCH],
    wake: &Shared,
) {
    loop {
        let n = engine.span_pop_many(&mut batch[..config.batch_max]);
        if n == 0 {
            if let Some(q) = disk.as_mut() {
                match q.pop() {
                    Ok(Some(body)) => {
                        let _ = send_with_retry(config, sink, &body, wake, 0);
                        continue;
                    }
                    _ => break,
                }
            }
            break;
        }
        let payload = encode_traces_json(&batch[..n], &config.service_name, |id| format!("span#{id}"));
        let body = payload.into_bytes();
        if send_with_retry(config, sink, &body, wake, n as u64) {
            continue;
        }
        if let Some(q) = disk.as_mut() {
            match q.push(&body) {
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
}


fn send_with_retry(
    config: &ExportConfig,
    sink: &mut Box<dyn ExportSink>,
    body: &[u8],
    wake: &Shared,
    spans: u64,
) -> bool {
    let mut attempt = 0u32;
    loop {
        match sink.send(&config.endpoint, body) {
            Ok(()) => {
                if let Ok(mut stats) = wake.stats.lock() {
                    stats.exported_batches += 1;
                    stats.exported_spans += spans;
                }
                return true;
            }
            Err(_) => {
                attempt += 1;
                if let Ok(mut stats) = wake.stats.lock() {
                    stats.retries += 1;
                }
                if attempt > config.max_retries {
                    return false;
                }
                let delay = config.base_backoff_ms.saturating_mul(1u64 << (attempt - 1).min(4));
                // Jitter: mix in a cheap tick.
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
    use crate::spans::FLAG_SAMPLED;
    use std::sync::Mutex as StdMutex;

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
                ..ExportConfig::default()
            },
            CountingSink::new(),
        )
        .unwrap();
        for _ in 0..32 {
            let started = engine.span_start(name, None).unwrap();
            engine.span_end(started.handle).unwrap();
        }
        // Wait until exported.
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
        let _ = FLAG_SAMPLED;
        let _ = StdMutex::new(());
    }
}
