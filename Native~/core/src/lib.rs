//! Unimetry native telemetry core.
//!
//! The crate holds the in-process part of telemetry: metrics, spans and logs. It stores
//! records in preallocated, sharded memory and hands finished records to a consumer through
//! bounded queues. Phase 4 adds an optional background exporter (OTLP JSON, durable queue, retry).
//!
//! * Hot-path calls take numeric ids or handles. Names and attribute sets are copied once, when
//!   they are registered.
//! * Pointers from C# are borrowed for the duration of one call and never stored.
//! * Nothing on a recording path allocates or waits on another recording thread.
//! * Every exported function catches panics, so an internal bug becomes an error code.
//!
//! The managed shipping runtime does not call this crate.

pub mod alloc;
pub mod baggage;
pub mod clock;
pub mod engine;
pub mod export;
pub mod ffi;
pub mod ids;
pub mod logs;
pub mod metrics;
pub mod sampler;
pub mod shard;
pub mod spans;

use std::panic::{catch_unwind, AssertUnwindSafe};
use std::sync::atomic::{AtomicPtr, AtomicU32, Ordering};
use std::sync::{Mutex, MutexGuard};

use engine::{Config, Engine};

pub const ERR_STATE: i32 = -1;
pub const ERR_ARGUMENT: i32 = -2;
pub const ERR_FULL: i32 = -3;
pub const ERR_PANIC: i32 = -4;
/// A timed wait (for example export flush) expired before completion.
pub const ERR_TIMEOUT: i32 = -6;

/// The process-wide engine is shared, so tests that use it take this lock.
#[cfg(test)]
pub(crate) static TEST_ORDER: Mutex<()> = Mutex::new(());

/// Different configurations the process may use over its lifetime. Each one keeps its tables.
const MAX_CONFIGS: usize = 32;

/// The running engine, or null when the core is shut down.
///
/// Engines are created once per distinct configuration and are never freed, so a thread that
/// loaded the pointer just before a shutdown can still use it safely. A re-initialisation with
/// the same configuration reuses the engine and clears it.
static CURRENT: AtomicPtr<Engine> = AtomicPtr::new(std::ptr::null_mut());
static RETAINED: Mutex<Vec<&'static Engine>> = Mutex::new(Vec::new());
static GENERATION: AtomicU32 = AtomicU32::new(0);

/// The running engine.
#[inline]
pub fn current() -> Option<&'static Engine> {
    // SAFETY: `CURRENT` only ever holds null or a pointer made from `Box::leak` in `init`.
    // That allocation is never freed, so the reference is valid for the whole process.
    unsafe { CURRENT.load(Ordering::Acquire).as_ref() }
}

/// Starts the core with `config`. Starting a running core with the same configuration succeeds
/// and changes nothing. A different configuration needs a shutdown first.
pub fn init(config: Config) -> Result<i32, i32> {
    let config = config.validate()?;
    let mut retained = lock(&RETAINED);
    if let Some(running) = current() {
        return if *running.config() == config { Ok(0) } else { Err(ERR_STATE) };
    }
    let engine = engine_for(&mut retained, config, MAX_CONFIGS)?;
    engine.start();
    GENERATION.fetch_add(1, Ordering::Relaxed);
    CURRENT.store(engine as *const Engine as *mut Engine, Ordering::Release);
    Ok(0)
}

/// Finds the engine built for `config`, or builds and keeps one while fewer than `limit` exist.
fn engine_for(
    retained: &mut Vec<&'static Engine>,
    config: Config,
    limit: usize,
) -> Result<&'static Engine, i32> {
    if let Some(existing) = retained.iter().copied().find(|e| *e.config() == config) {
        return Ok(existing);
    }
    if retained.len() >= limit {
        return Err(ERR_FULL);
    }
    let created: &'static Engine = Box::leak(Box::new(Engine::new(config)?));
    retained.push(created);
    Ok(created)
}

/// Stops the core. Callers should stop recording first. A call that races the shutdown is safe
/// and its record is lost.
pub fn shutdown() -> Result<i32, i32> {
    let _retained = lock(&RETAINED);
    let previous = CURRENT.swap(std::ptr::null_mut(), Ordering::AcqRel);
    // SAFETY: see `engine`.
    if let Some(engine) = unsafe { previous.as_ref() } {
        engine.stop();
    }
    Ok(0)
}

/// Number of times the core went from stopped to running.
pub fn generation() -> u32 {
    GENERATION.load(Ordering::Relaxed)
}

pub(crate) fn guard<T>(body: impl FnOnce() -> Result<T, i32>) -> Result<T, i32> {
    match catch_unwind(AssertUnwindSafe(body)) {
        Ok(result) => result,
        Err(_) => Err(ERR_PANIC),
    }
}

fn lock<T>(mutex: &Mutex<T>) -> MutexGuard<'_, T> {
    mutex.lock().unwrap_or_else(|poisoned| poisoned.into_inner())
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::metrics::Kind;

    fn small(shards: u32) -> Config {
        Config { shards, span_slots_per_shard: 8, span_queue_per_shard: 8, ..Config::default() }
    }

    #[test]
    fn init_and_shutdown_are_idempotent_and_count_generations() {
        let _order = lock(&crate::TEST_ORDER);
        shutdown().unwrap();
        let generation = generation();
        assert_eq!(init(small(2)), Ok(0));
        assert_eq!(init(small(2)), Ok(0));
        assert_eq!(self::generation(), generation + 1);
        // A different configuration is refused while running and accepted after a shutdown.
        assert_eq!(init(small(4)), Err(ERR_STATE));
        assert_eq!(shutdown(), Ok(0));
        assert_eq!(shutdown(), Ok(0));
        assert!(current().is_none());
        assert_eq!(init(small(4)), Ok(0));
        assert_eq!(self::generation(), generation + 2);
        shutdown().unwrap();
    }

    #[test]
    fn invalid_configuration_is_rejected_without_starting() {
        let _order = lock(&crate::TEST_ORDER);
        shutdown().unwrap();
        assert_eq!(init(Config { shards: 3, ..Config::default() }), Err(ERR_ARGUMENT));
        assert!(current().is_none());
    }

    #[test]
    fn reinitialising_with_the_same_config_reuses_the_engine_and_clears_it() {
        let _order = lock(&crate::TEST_ORDER);
        shutdown().unwrap();
        init(small(2)).unwrap();
        let first = current().unwrap() as *const Engine;
        let series = current().unwrap().metric_register_plain("c", "", Kind::Counter).unwrap();
        shutdown().unwrap();
        init(small(2)).unwrap();
        assert_eq!(current().unwrap() as *const Engine, first);
        assert_eq!(current().unwrap().metric_record(series, 1.0), Err(ERR_ARGUMENT));
        shutdown().unwrap();
    }

    #[test]
    fn the_number_of_distinct_configurations_is_bounded() {
        let mut retained = Vec::new();
        let a = engine_for(&mut retained, small(1), 2).unwrap();
        let b = engine_for(&mut retained, small(2), 2).unwrap();
        assert!(!std::ptr::eq(a, b));
        assert!(std::ptr::eq(engine_for(&mut retained, small(1), 2).unwrap(), a));
        assert_eq!(engine_for(&mut retained, small(4), 2).err(), Some(ERR_FULL));
        assert_eq!(retained.len(), 2);
    }

    #[test]
    fn a_panic_does_not_escape_the_guard() {
        let result: Result<i32, i32> = guard(|| panic!("ffi boundary"));
        assert_eq!(result.unwrap_err(), ERR_PANIC);
    }
}
