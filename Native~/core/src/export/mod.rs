//! Background export: drain finished spans, encode OTLP JSON, optional durable queue, retry.
//!
//! Recording paths never wait on the exporter. The worker is woken by a condition variable when
//! a span is queued, and also polls on a short interval so a missed wake cannot stall forever.

mod disk;
mod otlp_json;
mod worker;

pub use disk::DiskQueue;
pub use otlp_json::encode_traces_json;
pub use worker::{notify_span_queued, ExportConfig, ExportHandle, ExportStats, ExportSink};


use std::sync::Mutex;

use crate::engine::Engine;
use crate::{ERR_STATE};

static PROCESS_EXPORTER: Mutex<Option<ExportHandle>> = Mutex::new(None);

/// Starts the process-wide null exporter against `engine`.
pub fn start_null_process_exporter(engine: &'static Engine) -> Result<(), i32> {
    let mut slot = PROCESS_EXPORTER.lock().map_err(|_| ERR_STATE)?;
    if slot.is_some() {
        return Err(ERR_STATE);
    }
    *slot = Some(ExportHandle::start_null(engine, ExportConfig::default())?);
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
