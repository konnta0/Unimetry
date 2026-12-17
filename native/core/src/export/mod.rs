//! Background export: drain finished spans/metrics/logs, encode OTLP JSON, durable queue, retry.
//!
//! Recording paths never wait on the exporter. The worker is woken by a condition variable when
//! a span is queued, and also polls on a short interval so a missed wake cannot stall forever.

mod disk;
mod otlp_json;
pub(crate) mod otlp_proto;
mod worker;

pub use disk::DiskQueue;
pub use otlp_json::{encode_logs_json, encode_metrics_json, encode_traces_json};
pub use worker::{
    notify_span_queued, CallbackSink, CountingSink, ExportConfig, ExportHandle, ExportSignal,
    ExportSink, ExportStats, NullSink, SendFn,
};

use std::sync::Mutex;

use crate::engine::Engine;
use crate::{ERR_STATE};

static PROCESS_EXPORTER: Mutex<Option<ExportHandle>> = Mutex::new(None);

/// Starts the process-wide null exporter against `engine`.
pub fn start_null_process_exporter(engine: &'static Engine, config: ExportConfig) -> Result<(), i32> {
    let mut slot = PROCESS_EXPORTER.lock().map_err(|_| ERR_STATE)?;
    if slot.is_some() {
        return Err(ERR_STATE);
    }
    *slot = Some(ExportHandle::start_null(engine, config)?);
    Ok(())
}

/// Starts the process-wide exporter with a host send callback.
pub fn start_callback_process_exporter(
    engine: &'static Engine,
    config: ExportConfig,
    send: SendFn,
) -> Result<(), i32> {
    let mut slot = PROCESS_EXPORTER.lock().map_err(|_| ERR_STATE)?;
    if slot.is_some() {
        return Err(ERR_STATE);
    }
    *slot = Some(ExportHandle::start_callback(engine, config, send)?);
    Ok(())
}

/// Stops the process-wide exporter if any.
pub fn stop_process_exporter() {
    if let Ok(mut slot) = PROCESS_EXPORTER.lock() {
        if let Some(handle) = slot.take() {
            handle.stop();
        }
    }
}

/// Snapshot of the process exporter counters.
pub fn process_export_stats() -> ExportStats {
    PROCESS_EXPORTER
        .lock()
        .ok()
        .and_then(|g| g.as_ref().map(|h| h.stats()))
        .unwrap_or_default()
}

/// Waits for one export drain cycle on the process exporter. See [`ExportHandle::flush`].
/// Does not hold the process exporter mutex while waiting.
pub fn process_export_flush(timeout_ms: u64) -> Result<(), i32> {
    let shared = {
        let slot = PROCESS_EXPORTER.lock().map_err(|_| ERR_STATE)?;
        let handle = slot.as_ref().ok_or(ERR_STATE)?;
        handle.shared_handle()
    };
    worker::flush_on_shared(&shared, timeout_ms)
}
