//! In-process proof of the native core.
//!
//! This crate records counters and span handles. It does not export OTLP and it does not
//! keep a thread-local call context. Async flow stays on the C# side, which holds the handle.
//!
//! Hot-path calls take a numeric id. Names are copied only when an instrument is registered.
//! Pointers from C# are not stored.

mod alloc;
mod ffi;

use std::panic::{catch_unwind, AssertUnwindSafe};
use std::sync::atomic::{AtomicU32, AtomicU64, Ordering};
use std::sync::Mutex;
use std::time::{SystemTime, UNIX_EPOCH};

const MAX_COUNTERS: usize = 64;
const MAX_SPANS: usize = 1024;
const MAX_NAME_LEN: i32 = 128;

const ERR_STATE: i32 = -1;
const ERR_ARGUMENT: i32 = -2;
const ERR_FULL: i32 = -3;
const ERR_PANIC: i32 = -4;

struct Core;

struct SpanSlot {
    /// Zero when the slot is free. Otherwise the handle that owns it.
    owner: AtomicU64,
    name_id: AtomicU32,
    started: AtomicU64,
}

struct Store {
    counter_names: Mutex<Vec<String>>,
    counter_count: AtomicU32,
    counter_sums: [AtomicU64; MAX_COUNTERS],
    span_names: Mutex<Vec<String>>,
    span_count: AtomicU32,
    spans: Box<[SpanSlot]>,
    span_seq: AtomicU64,
    closed_spans: AtomicU64,
}

static GATE: Mutex<()> = Mutex::new(());
static STATE: AtomicU32 = AtomicU32::new(0);
static GENERATION: AtomicU32 = AtomicU32::new(0);

fn store() -> &'static Store {
    use std::sync::OnceLock;
    static STORE: OnceLock<Store> = OnceLock::new();
    STORE.get_or_init(|| Store {
        counter_names: Mutex::new(Vec::with_capacity(MAX_COUNTERS)),
        counter_count: AtomicU32::new(0),
        counter_sums: std::array::from_fn(|_| AtomicU64::new(0)),
        span_names: Mutex::new(Vec::with_capacity(64)),
        span_count: AtomicU32::new(0),
        spans: (0..MAX_SPANS)
            .map(|_| SpanSlot {
                owner: AtomicU64::new(0),
                name_id: AtomicU32::new(0),
                started: AtomicU64::new(0),
            })
            .collect::<Vec<_>>()
            .into_boxed_slice(),
        span_seq: AtomicU64::new(0),
        closed_spans: AtomicU64::new(0),
    })
}

fn guard(body: impl FnOnce() -> Result<i32, i32>) -> Result<i32, i32> {
    match catch_unwind(AssertUnwindSafe(body)) {
        Ok(result) => result,
        Err(_) => Err(ERR_PANIC),
    }
}

impl Core {
    fn init() -> Result<i32, i32> {
        let _gate = lock();
        if STATE.load(Ordering::Acquire) == 1 {
            return Ok(0);
        }

        let store = store();
        store
            .counter_names
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner())
            .clear();
        store.counter_count.store(0, Ordering::Relaxed);
        for sum in &store.counter_sums {
            sum.store(0, Ordering::Relaxed);
        }
        store
            .span_names
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner())
            .clear();
        store.span_count.store(0, Ordering::Relaxed);
        for slot in store.spans.iter() {
            slot.owner.store(0, Ordering::Relaxed);
            slot.name_id.store(0, Ordering::Relaxed);
            slot.started.store(0, Ordering::Relaxed);
        }
        store.span_seq.store(0, Ordering::Relaxed);
        store.closed_spans.store(0, Ordering::Relaxed);
        GENERATION.fetch_add(1, Ordering::Relaxed);
        STATE.store(1, Ordering::Release);
        Ok(0)
    }

    fn shutdown() -> Result<i32, i32> {
        let _gate = lock();
        if STATE.load(Ordering::Acquire) == 0 {
            return Ok(0);
        }

        STATE.store(0, Ordering::Release);
        let store = store();
        store
            .counter_names
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner())
            .clear();
        store.counter_count.store(0, Ordering::Relaxed);
        for sum in &store.counter_sums {
            sum.store(0, Ordering::Relaxed);
        }
        store
            .span_names
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner())
            .clear();
        store.span_count.store(0, Ordering::Relaxed);
        for slot in store.spans.iter() {
            slot.owner.store(0, Ordering::Relaxed);
        }
        Ok(0)
    }

    fn generation() -> u32 {
        GENERATION.load(Ordering::Relaxed)
    }

    fn register_counter(name: &str) -> Result<u32, i32> {
        let _gate = lock();
        require_active()?;
        let store = store();
        let mut names = store
            .counter_names
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner());
        if let Some(index) = names.iter().position(|existing| existing == name) {
            return Ok((index as u32) + 1);
        }
        if names.len() >= MAX_COUNTERS {
            return Err(ERR_FULL);
        }
        names.push(name.to_owned());
        let id = names.len() as u32;
        store.counter_count.store(id, Ordering::Release);
        Ok(id)
    }

    fn add_counter(id: u32, delta: f64) -> Result<i32, i32> {
        if !delta.is_finite() || delta <= 0.0 {
            return Err(ERR_ARGUMENT);
        }
        if STATE.load(Ordering::Acquire) == 0 {
            return Err(ERR_STATE);
        }
        let store = store();
        let index = counter_index(id, store.counter_count.load(Ordering::Acquire))?;
        atomic_f64_add(&store.counter_sums[index], delta);
        Ok(0)
    }

    fn read_counter(id: u32) -> Result<f64, i32> {
        if STATE.load(Ordering::Acquire) == 0 {
            return Err(ERR_STATE);
        }
        let store = store();
        let index = counter_index(id, store.counter_count.load(Ordering::Acquire))?;
        Ok(f64::from_bits(
            store.counter_sums[index].load(Ordering::Relaxed),
        ))
    }

    fn register_span(name: &str) -> Result<u32, i32> {
        let _gate = lock();
        require_active()?;
        let store = store();
        let mut names = store
            .span_names
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner());
        if let Some(index) = names.iter().position(|existing| existing == name) {
            return Ok((index as u32) + 1);
        }
        if names.len() >= 64 {
            return Err(ERR_FULL);
        }
        names.push(name.to_owned());
        let id = names.len() as u32;
        store.span_count.store(id, Ordering::Release);
        Ok(id)
    }

    fn begin_span(name_id: u32) -> Result<u64, i32> {
        if STATE.load(Ordering::Acquire) == 0 {
            return Err(ERR_STATE);
        }
        let store = store();
        if name_id == 0 || name_id > store.span_count.load(Ordering::Acquire) {
            return Err(ERR_ARGUMENT);
        }

        let started = unix_nanos();
        for _ in 0..8 {
            let handle = store.span_seq.fetch_add(1, Ordering::Relaxed) + 1;
            let slot = &store.spans[(handle as usize) % MAX_SPANS];
            if slot
                .owner
                .compare_exchange(0, handle, Ordering::AcqRel, Ordering::Relaxed)
                .is_ok()
            {
                slot.name_id.store(name_id, Ordering::Relaxed);
                slot.started.store(started, Ordering::Relaxed);
                return Ok(handle);
            }
        }
        Err(ERR_FULL)
    }

    fn end_span(handle: u64) -> Result<i32, i32> {
        if handle == 0 {
            return Err(ERR_ARGUMENT);
        }
        if STATE.load(Ordering::Acquire) == 0 {
            return Err(ERR_STATE);
        }
        let slot = &store().spans[(handle as usize) % MAX_SPANS];
        if slot
            .owner
            .compare_exchange(handle, 0, Ordering::AcqRel, Ordering::Relaxed)
            .is_err()
        {
            return Err(ERR_ARGUMENT);
        }
        let _started = slot.started.load(Ordering::Relaxed);
        store().closed_spans.fetch_add(1, Ordering::Relaxed);
        Ok(0)
    }
}

fn counter_index(id: u32, registered: u32) -> Result<usize, i32> {
    if id == 0 || id > registered || id as usize > MAX_COUNTERS {
        return Err(ERR_ARGUMENT);
    }
    Ok((id as usize) - 1)
}

fn require_active() -> Result<(), i32> {
    if STATE.load(Ordering::Acquire) == 0 {
        Err(ERR_STATE)
    } else {
        Ok(())
    }
}

fn lock() -> std::sync::MutexGuard<'static, ()> {
    GATE.lock().unwrap_or_else(|poisoned| poisoned.into_inner())
}

fn atomic_f64_add(target: &AtomicU64, delta: f64) {
    let mut current = target.load(Ordering::Relaxed);
    loop {
        let next = f64::from_bits(current) + delta;
        match target.compare_exchange_weak(
            current,
            next.to_bits(),
            Ordering::Relaxed,
            Ordering::Relaxed,
        ) {
            Ok(_) => return,
            Err(observed) => current = observed,
        }
    }
}

fn unix_nanos() -> u64 {
    SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .map(|elapsed| elapsed.as_nanos() as u64)
        .unwrap_or(0)
}

#[cfg(test)]
mod tests {
    use super::*;

    static TEST_ORDER: Mutex<()> = Mutex::new(());

    #[test]
    fn init_and_shutdown_are_idempotent() {
        let _order = TEST_ORDER.lock().unwrap();
        assert_eq!(Core::shutdown().unwrap(), 0);
        assert_eq!(Core::init().unwrap(), 0);
        let generation = Core::generation();
        assert_eq!(Core::init().unwrap(), 0);
        assert_eq!(Core::generation(), generation);
        assert_eq!(Core::shutdown().unwrap(), 0);
        assert_eq!(Core::shutdown().unwrap(), 0);
        assert_eq!(Core::init().unwrap(), 0);
        assert_eq!(Core::generation(), generation + 1);
        Core::shutdown().unwrap();
    }

    #[test]
    fn counter_sum_uses_the_registered_id() {
        let _order = TEST_ORDER.lock().unwrap();
        Core::init().unwrap();
        let id = Core::register_counter("game.match.started").unwrap();
        assert_eq!(Core::register_counter("game.match.started").unwrap(), id);
        assert_eq!(Core::add_counter(id, 1.5).unwrap(), 0);
        assert_eq!(Core::add_counter(id, 2.5).unwrap(), 0);
        assert_eq!(Core::read_counter(id).unwrap(), 4.0);
        assert_eq!(Core::add_counter(id, f64::NAN).unwrap_err(), ERR_ARGUMENT);
        assert_eq!(Core::add_counter(0, 1.0).unwrap_err(), ERR_ARGUMENT);
        Core::shutdown().unwrap();
        assert_eq!(Core::add_counter(id, 1.0).unwrap_err(), ERR_STATE);
    }

    #[test]
    fn span_handle_opens_and_closes() {
        let _order = TEST_ORDER.lock().unwrap();
        Core::init().unwrap();
        let name = Core::register_span("match.load").unwrap();
        let handle = Core::begin_span(name).unwrap();
        assert_ne!(handle, 0);
        assert_eq!(Core::end_span(handle).unwrap(), 0);
        assert_eq!(Core::end_span(handle).unwrap_err(), ERR_ARGUMENT);
        assert_eq!(Core::begin_span(0).unwrap_err(), ERR_ARGUMENT);
        Core::shutdown().unwrap();
    }

    #[test]
    fn counter_and_span_hot_path_does_not_allocate() {
        let _order = TEST_ORDER.lock().unwrap();
        Core::init().unwrap();
        let counter = Core::register_counter("alloc.probe").unwrap();
        let span = Core::register_span("alloc.span").unwrap();
        Core::add_counter(counter, 1.0).unwrap();
        let warmup = Core::begin_span(span).unwrap();
        Core::end_span(warmup).unwrap();

        let count = alloc::allocation_count();
        let bytes = alloc::allocation_bytes();
        Core::add_counter(counter, 1.0).unwrap();
        let handle = Core::begin_span(span).unwrap();
        Core::end_span(handle).unwrap();
        assert_eq!(alloc::allocation_count(), count);
        assert_eq!(alloc::allocation_bytes(), bytes);
        Core::shutdown().unwrap();
    }

    #[test]
    fn panic_does_not_escape_guard() {
        let result = guard(|| panic!("ffi boundary"));
        assert_eq!(result.unwrap_err(), ERR_PANIC);
    }
}
