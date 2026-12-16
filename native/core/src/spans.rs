//! Span storage: a sharded, preallocated slot table and a bounded queue of finished spans.
//!
//! A handle names a slot as `epoch | shard | slot | generation`. The generation changes every time
//! a slot is freed, and the epoch changes every time the core is reset, so a stale, repeated or
//! forged handle is rejected by comparing integers. Nothing is allocated after construction.
//!
//! Start picks a free slot in the calling thread's shard and only spills into another shard when
//! its own is full. End can run on any thread. It frees the slot and pushes the finished record
//! into the queue of the *ending* thread's shard, so queue producers do not meet unless two
//! threads share a shard. When everything is full the call fails at once and counts a drop.

use std::collections::HashMap;
use std::sync::atomic::{AtomicU32, AtomicU64, Ordering};
use std::sync::{Mutex, MutexGuard};

use crate::shard::Padded;
use crate::{ERR_ARGUMENT, ERR_FULL};

/// Handle returned for a span that is not recorded. Ending it does nothing.
pub const NON_RECORDING: u64 = u64::MAX;

pub const FLAG_SAMPLED: u32 = 1;
pub const FLAG_REMOTE_PARENT: u32 = 2;
pub const FLAG_HAS_PARENT: u32 = 4;

pub const STATUS_UNSET: u32 = 0;
pub const STATUS_OK: u32 = 1;
pub const STATUS_ERROR: u32 = 2;

/// Upper bounds on retries in the producer paths. A producer that cannot finish within its bound
/// gives up and the loss is counted, so the time of one call never depends on other threads.
const MAX_QUEUE_ATTEMPTS: usize = 16;
const MAX_STATE_ATTEMPTS: usize = 64;
/// Slots examined in one shard before the shard is treated as full.
const MAX_CLAIM_PROBES: usize = 16;

const PHASE_MASK: u64 = 3;
const PHASE_FREE: u64 = 0;
const PHASE_BUSY: u64 = 1;
const PHASE_ENDING: u64 = 2;
const STATUS_SHIFT: u32 = 2;
const GENERATION_SHIFT: u32 = 4;

/// Parent of a new span, taken from the caller's context or from a remote `traceparent`.
#[derive(Clone, Copy, Debug)]
pub struct ParentContext {
    pub trace_high: u64,
    pub trace_low: u64,
    pub span_id: u64,
    pub sampled: bool,
    pub remote: bool,
}

/// A span that has ended.
#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct FinishedSpan {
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

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct SpanStats {
    pub started: u64,
    pub ended: u64,
    pub unsampled: u64,
    pub dropped_full: u64,
    pub dropped_queue: u64,
    pub invalid_end: u64,
    pub live: u64,
}

#[derive(Clone, Copy, Debug)]
pub struct SpanConfig {
    pub shards: usize,
    pub slots_per_shard: usize,
    pub queue_per_shard: usize,
    pub max_names: usize,
}

#[repr(align(64))]
struct Slot {
    /// `generation << 4 | status << 2 | phase`.
    state: AtomicU64,
    trace_high: AtomicU64,
    trace_low: AtomicU64,
    span_id: AtomicU64,
    parent_span_id: AtomicU64,
    start_unix_nanos: AtomicU64,
    name_and_flags: AtomicU64,
}

#[repr(align(64))]
struct QueueCell {
    sequence: AtomicU64,
    words: [AtomicU64; 8],
}

/// Bounded queue with many producers and one consumer (Vyukov's sequence-number design).
struct Queue {
    cells: Box<[QueueCell]>,
    mask: usize,
    tail: Padded<AtomicU64>,
    head: Padded<AtomicU64>,
}

struct Shard {
    slots: Box<[Slot]>,
    slot_mask: usize,
    cursor: AtomicU32,
    queue: Queue,
    started: AtomicU64,
    ended: AtomicU64,
    unsampled: AtomicU64,
    dropped_full: AtomicU64,
    dropped_queue: AtomicU64,
    invalid_end: AtomicU64,
    live: AtomicU32,
}

pub struct Spans {
    shards: Box<[Padded<Shard>]>,
    shard_mask: usize,
    names: Mutex<(Vec<String>, HashMap<String, u32>)>,
    name_count: AtomicU32,
    max_names: usize,
    consumer: Mutex<usize>,
}

impl Spans {
    pub fn new(config: SpanConfig) -> Spans {
        debug_assert!(config.shards.is_power_of_two());
        debug_assert!(config.slots_per_shard.is_power_of_two());
        debug_assert!(config.queue_per_shard.is_power_of_two());
        let shards = (0..config.shards)
            .map(|_| Padded(Shard::new(config.slots_per_shard, config.queue_per_shard)))
            .collect::<Vec<_>>()
            .into_boxed_slice();
        Spans {
            shards,
            shard_mask: config.shards - 1,
            names: Mutex::new((Vec::new(), HashMap::new())),
            name_count: AtomicU32::new(0),
            max_names: config.max_names,
            consumer: Mutex::new(0),
        }
    }

    pub fn memory_bytes(config: &SpanConfig) -> usize {
        config.shards
            * (config.slots_per_shard * std::mem::size_of::<Slot>()
                + config.queue_per_shard * std::mem::size_of::<QueueCell>()
                + std::mem::size_of::<Padded<Shard>>())
    }

    /// Frees every slot and empties every queue. Handles from before the call stop resolving.
    pub fn reset(&self) {
        for shard in self.shards.iter() {
            let shard = &shard.0;
            for slot in shard.slots.iter() {
                let state = slot.state.load(Ordering::Relaxed);
                let generation = ((state >> GENERATION_SHIFT) as u32).wrapping_add(1);
                slot.state
                    .store((generation as u64) << GENERATION_SHIFT, Ordering::Release);
            }
            shard.live.store(0, Ordering::Relaxed);
            shard.cursor.store(0, Ordering::Relaxed);
            while shard.queue.pop().is_some() {}
            for counter in [
                &shard.started,
                &shard.ended,
                &shard.unsampled,
                &shard.dropped_full,
                &shard.dropped_queue,
                &shard.invalid_end,
            ] {
                counter.store(0, Ordering::Relaxed);
            }
        }
        let mut names = lock(&self.names);
        names.0.clear();
        names.1.clear();
        self.name_count.store(0, Ordering::Release);
    }

    // ---- names ---------------------------------------------------------------------------

    pub fn register_name(&self, name: &str) -> Result<u32, i32> {
        if name.trim().is_empty() {
            return Err(ERR_ARGUMENT);
        }
        let mut names = lock(&self.names);
        if let Some(&id) = names.1.get(name) {
            return Ok(id);
        }
        if names.0.len() >= self.max_names {
            return Err(ERR_FULL);
        }
        names.0.push(name.to_owned());
        let id = names.0.len() as u32;
        names.1.insert(name.to_owned(), id);
        self.name_count.store(id, Ordering::Release);
        Ok(id)
    }

    #[inline]
    pub fn name_is_registered(&self, id: u32) -> bool {
        id != 0 && id <= self.name_count.load(Ordering::Acquire)
    }

    pub fn name(&self, id: u32) -> Option<String> {
        lock(&self.names).0.get((id as usize).wrapping_sub(1)).cloned()
    }

    // ---- start / end ---------------------------------------------------------------------

    #[inline]
    pub fn note_unsampled(&self, shard: usize) {
        self.shards[shard].0.unsampled.fetch_add(1, Ordering::Relaxed);
    }

    /// Claims a slot and stores the span. The caller's shard is tried first.
    #[allow(clippy::too_many_arguments)]
    #[inline]
    pub fn begin(
        &self,
        epoch: u32,
        shard: usize,
        name_id: u32,
        trace_high: u64,
        trace_low: u64,
        span_id: u64,
        parent_span_id: u64,
        flags: u32,
        start_unix_nanos: u64,
    ) -> Result<u64, i32> {
        for offset in 0..self.shards.len() {
            let index = (shard + offset) & self.shard_mask;
            let candidate = &self.shards[index].0;
            if candidate.live.load(Ordering::Relaxed) as usize >= candidate.slots.len() {
                continue;
            }
            if let Some((slot_index, generation)) = candidate.claim() {
                let slot = &candidate.slots[slot_index];
                slot.trace_high.store(trace_high, Ordering::Relaxed);
                slot.trace_low.store(trace_low, Ordering::Relaxed);
                slot.span_id.store(span_id, Ordering::Relaxed);
                slot.parent_span_id.store(parent_span_id, Ordering::Relaxed);
                slot.start_unix_nanos.store(start_unix_nanos, Ordering::Relaxed);
                slot.name_and_flags
                    .store(((name_id as u64) << 32) | flags as u64, Ordering::Relaxed);
                self.shards[shard].0.started.fetch_add(1, Ordering::Relaxed);
                return Ok(encode(epoch, index, slot_index, generation));
            }
        }
        self.shards[shard].0.dropped_full.fetch_add(1, Ordering::Relaxed);
        Err(ERR_FULL)
    }

    /// Sets the status of a live span.
    pub fn set_status(&self, epoch: u32, handle: u64, status: u32) -> Result<(), i32> {
        if status > 3 {
            return Err(ERR_ARGUMENT);
        }
        let (slot, generation) = self.resolve(epoch, handle).ok_or(ERR_ARGUMENT)?;
        let mut current = slot.state.load(Ordering::Acquire);
        for _ in 0..MAX_STATE_ATTEMPTS {
            if (current >> GENERATION_SHIFT) as u32 != generation || current & PHASE_MASK != PHASE_BUSY {
                return Err(ERR_ARGUMENT);
            }
            let next = (current & !(3 << STATUS_SHIFT)) | ((status as u64) << STATUS_SHIFT);
            match slot
                .state
                .compare_exchange_weak(current, next, Ordering::AcqRel, Ordering::Acquire)
            {
                Ok(_) => return Ok(()),
                Err(observed) => current = observed,
            }
        }
        Err(ERR_FULL)
    }

    /// Ends a span on any thread. `caller_shard` is the shard of the thread that ends it.
    /// `now` is read after the handle is accepted, as late as possible.
    #[inline]
    pub fn end(
        &self,
        epoch: u32,
        caller_shard: usize,
        handle: u64,
        baggage_id: u32,
        now: impl FnOnce() -> u64,
    ) -> Result<(), i32> {
        let caller = &self.shards[caller_shard].0;
        let (slot, generation) = match self.resolve(epoch, handle) {
            Some(found) => found,
            None => {
                caller.invalid_end.fetch_add(1, Ordering::Relaxed);
                return Err(ERR_ARGUMENT);
            }
        };

        // Only one caller can move busy -> ending, so a repeated end is rejected here.
        let mut current = slot.state.load(Ordering::Acquire);
        let mut status = None;
        for _ in 0..MAX_STATE_ATTEMPTS {
            if (current >> GENERATION_SHIFT) as u32 != generation || current & PHASE_MASK != PHASE_BUSY {
                caller.invalid_end.fetch_add(1, Ordering::Relaxed);
                return Err(ERR_ARGUMENT);
            }
            let next = (current & !PHASE_MASK) | PHASE_ENDING;
            match slot
                .state
                .compare_exchange_weak(current, next, Ordering::AcqRel, Ordering::Acquire)
            {
                Ok(_) => {
                    status = Some(((current >> STATUS_SHIFT) & 3) as u32);
                    break;
                }
                Err(observed) => current = observed,
            }
        }
        // Only a burst of concurrent `set_status` calls on this very span can use up the
        // attempts. The span stays live and the caller may end it again.
        let status = match status {
            Some(status) => status,
            None => return Err(ERR_FULL),
        };

        let start = slot.start_unix_nanos.load(Ordering::Relaxed);
        let name_and_flags = slot.name_and_flags.load(Ordering::Relaxed);
        let finished = FinishedSpan {
            trace_high: slot.trace_high.load(Ordering::Relaxed),
            trace_low: slot.trace_low.load(Ordering::Relaxed),
            span_id: slot.span_id.load(Ordering::Relaxed),
            parent_span_id: slot.parent_span_id.load(Ordering::Relaxed),
            start_unix_nanos: start,
            // A clock step backwards must not produce a negative duration.
            end_unix_nanos: now().max(start),
            name_id: (name_and_flags >> 32) as u32,
            baggage_id,
            status,
            flags: name_and_flags as u32,
        };

        // Free the slot before queueing so a full queue never pins a slot.
        slot.state.store(
            (generation.wrapping_add(1) as u64) << GENERATION_SHIFT,
            Ordering::Release,
        );
        let owner = &self.shards[decode_shard(handle)].0;
        owner.live.fetch_sub(1, Ordering::Relaxed);

        caller.ended.fetch_add(1, Ordering::Relaxed);
        if !caller.queue.push(&finished) {
            caller.dropped_queue.fetch_add(1, Ordering::Relaxed);
        }
        Ok(())
    }

    fn resolve(&self, epoch: u32, handle: u64) -> Option<(&Slot, u32)> {
        if handle == 0 || handle == NON_RECORDING || (handle >> 56) as u32 != epoch {
            return None;
        }
        let shard = decode_shard(handle);
        let slot = ((handle >> 32) & 0xffff) as usize;
        let shard = &self.shards.get(shard)?.0;
        if slot >= shard.slots.len() {
            return None;
        }
        Some((&shard.slots[slot], handle as u32))
    }

    // ---- reading -------------------------------------------------------------------------

    /// Takes the next finished span. Shards are served in turn so none starves.
    pub fn pop(&self) -> Option<FinishedSpan> {
        let mut next = lock(&self.consumer);
        for _ in 0..self.shards.len() {
            let index = *next & self.shard_mask;
            *next = (*next + 1) & self.shard_mask;
            if let Some(span) = self.shards[index].0.queue.pop() {
                return Some(span);
            }
        }
        None
    }

    /// Takes up to `out.len()` finished spans under one acquisition of the consumer lock.
    /// Shards are served in turn. Returns how many entries were written.
    pub fn pop_many(&self, out: &mut [FinishedSpan]) -> usize {
        let mut next = lock(&self.consumer);
        let mut written = 0;
        while written < out.len() {
            let mut progress = false;
            for _ in 0..self.shards.len() {
                if written == out.len() {
                    break;
                }
                let index = *next & self.shard_mask;
                *next = (*next + 1) & self.shard_mask;
                if let Some(span) = self.shards[index].0.queue.pop() {
                    out[written] = span;
                    written += 1;
                    progress = true;
                }
            }
            if !progress {
                break;
            }
        }
        written
    }

    pub fn stats(&self) -> SpanStats {
        let mut total = SpanStats::default();
        for shard in self.shards.iter() {
            let shard = &shard.0;
            total.started += shard.started.load(Ordering::Relaxed);
            total.ended += shard.ended.load(Ordering::Relaxed);
            total.unsampled += shard.unsampled.load(Ordering::Relaxed);
            total.dropped_full += shard.dropped_full.load(Ordering::Relaxed);
            total.dropped_queue += shard.dropped_queue.load(Ordering::Relaxed);
            total.invalid_end += shard.invalid_end.load(Ordering::Relaxed);
            total.live += shard.live.load(Ordering::Relaxed) as u64;
        }
        total
    }

    /// `started` count of each shard, to see how evenly threads spread.
    pub fn shard_started(&self, out: &mut [u64]) -> usize {
        let written = out.len().min(self.shards.len());
        for (slot, shard) in out[..written].iter_mut().zip(self.shards.iter()) {
            *slot = shard.0.started.load(Ordering::Relaxed);
        }
        written
    }

    pub fn slot_capacity(&self) -> usize {
        self.shards.iter().map(|shard| shard.0.slots.len()).sum()
    }
}

impl Shard {
    fn new(slots: usize, queue: usize) -> Shard {
        Shard {
            slots: (0..slots)
                .map(|_| Slot {
                    state: AtomicU64::new(0),
                    trace_high: AtomicU64::new(0),
                    trace_low: AtomicU64::new(0),
                    span_id: AtomicU64::new(0),
                    parent_span_id: AtomicU64::new(0),
                    start_unix_nanos: AtomicU64::new(0),
                    name_and_flags: AtomicU64::new(0),
                })
                .collect::<Vec<_>>()
                .into_boxed_slice(),
            slot_mask: slots - 1,
            cursor: AtomicU32::new(0),
            queue: Queue::new(queue),
            started: AtomicU64::new(0),
            ended: AtomicU64::new(0),
            unsampled: AtomicU64::new(0),
            dropped_full: AtomicU64::new(0),
            dropped_queue: AtomicU64::new(0),
            invalid_end: AtomicU64::new(0),
            live: AtomicU32::new(0),
        }
    }

    /// Finds a free slot and marks it busy with the default status. The first probe succeeds
    /// unless the shard is nearly full.
    #[inline]
    fn claim(&self) -> Option<(usize, u32)> {
        let start = self.cursor.load(Ordering::Relaxed) as usize;
        for offset in 0..self.slots.len().min(MAX_CLAIM_PROBES) {
            let index = (start + offset) & self.slot_mask;
            let slot = &self.slots[index];
            let current = slot.state.load(Ordering::Relaxed);
            if current & PHASE_MASK != PHASE_FREE {
                continue;
            }
            let busy = current | PHASE_BUSY | ((STATUS_OK as u64) << STATUS_SHIFT);
            if slot
                .state
                .compare_exchange(current, busy, Ordering::AcqRel, Ordering::Relaxed)
                .is_ok()
            {
                self.cursor.store((index + 1) as u32, Ordering::Relaxed);
                self.live.fetch_add(1, Ordering::Relaxed);
                return Some((index, (current >> GENERATION_SHIFT) as u32));
            }
        }
        None
    }
}

impl Queue {
    fn new(capacity: usize) -> Queue {
        Queue {
            cells: (0..capacity)
                .map(|index| QueueCell {
                    sequence: AtomicU64::new(index as u64),
                    words: std::array::from_fn(|_| AtomicU64::new(0)),
                })
                .collect::<Vec<_>>()
                .into_boxed_slice(),
            mask: capacity - 1,
            tail: Padded(AtomicU64::new(0)),
            head: Padded(AtomicU64::new(0)),
        }
    }

    /// Returns false when the queue is full. Never waits.
    #[inline]
    fn push(&self, span: &FinishedSpan) -> bool {
        let mut position = self.tail.0.load(Ordering::Relaxed);
        for _ in 0..MAX_QUEUE_ATTEMPTS {
            let cell = &self.cells[(position as usize) & self.mask];
            let sequence = cell.sequence.load(Ordering::Acquire);
            let difference = sequence as i64 - position as i64;
            if difference == 0 {
                match self.tail.0.compare_exchange_weak(
                    position,
                    position + 1,
                    Ordering::Relaxed,
                    Ordering::Relaxed,
                ) {
                    Ok(_) => {
                        let words = [
                            span.trace_high,
                            span.trace_low,
                            span.span_id,
                            span.parent_span_id,
                            span.start_unix_nanos,
                            span.end_unix_nanos,
                            ((span.name_id as u64) << 32) | span.baggage_id as u64,
                            ((span.status as u64) << 32) | span.flags as u64,
                        ];
                        for (target, word) in cell.words.iter().zip(words) {
                            target.store(word, Ordering::Relaxed);
                        }
                        cell.sequence.store(position + 1, Ordering::Release);
                        return true;
                    }
                    Err(observed) => position = observed,
                }
            } else if difference < 0 {
                return false;
            } else {
                position = self.tail.0.load(Ordering::Relaxed);
            }
        }
        // Too many producers moved the tail at once: count it as a drop rather than keep trying.
        false
    }

    /// Single consumer. The caller serialises calls.
    fn pop(&self) -> Option<FinishedSpan> {
        let position = self.head.0.load(Ordering::Relaxed);
        let cell = &self.cells[(position as usize) & self.mask];
        if cell.sequence.load(Ordering::Acquire) != position + 1 {
            return None;
        }
        let mut words = [0u64; 8];
        for (word, source) in words.iter_mut().zip(cell.words.iter()) {
            *word = source.load(Ordering::Relaxed);
        }
        cell.sequence
            .store(position + self.mask as u64 + 1, Ordering::Release);
        self.head.0.store(position + 1, Ordering::Relaxed);
        Some(FinishedSpan {
            trace_high: words[0],
            trace_low: words[1],
            span_id: words[2],
            parent_span_id: words[3],
            start_unix_nanos: words[4],
            end_unix_nanos: words[5],
            name_id: (words[6] >> 32) as u32,
            baggage_id: words[6] as u32,
            status: (words[7] >> 32) as u32,
            flags: words[7] as u32,
        })
    }
}

#[inline]
fn encode(epoch: u32, shard: usize, slot: usize, generation: u32) -> u64 {
    ((epoch as u64) << 56) | ((shard as u64) << 48) | ((slot as u64) << 32) | generation as u64
}

#[inline]
fn decode_shard(handle: u64) -> usize {
    ((handle >> 48) & 0xff) as usize
}

fn lock<T>(mutex: &Mutex<T>) -> MutexGuard<'_, T> {
    mutex.lock().unwrap_or_else(|poisoned| poisoned.into_inner())
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::alloc::thread_allocation_count;
    use std::sync::Arc;

    fn spans(shards: usize, slots: usize, queue: usize) -> Spans {
        Spans::new(SpanConfig {
            shards,
            slots_per_shard: slots,
            queue_per_shard: queue,
            max_names: 8,
        })
    }

    fn begin(s: &Spans, shard: usize, id: u64) -> Result<u64, i32> {
        s.begin(1, shard, 1, 9, id, id, 0, FLAG_SAMPLED, 100)
    }

    #[test]
    fn a_span_round_trips_through_start_and_end() {
        let s = spans(2, 4, 4);
        let handle = s
            .begin(1, 0, 7, 0xaa, 0xbb, 0xcc, 0xdd, FLAG_SAMPLED | FLAG_HAS_PARENT, 1_000)
            .unwrap();
        s.set_status(1, handle, STATUS_ERROR).unwrap();
        s.end(1, 0, handle, 3, || 5_000).unwrap();
        let span = s.pop().unwrap();
        assert_eq!(
            span,
            FinishedSpan {
                trace_high: 0xaa,
                trace_low: 0xbb,
                span_id: 0xcc,
                parent_span_id: 0xdd,
                start_unix_nanos: 1_000,
                end_unix_nanos: 5_000,
                name_id: 7,
                baggage_id: 3,
                status: STATUS_ERROR,
                flags: FLAG_SAMPLED | FLAG_HAS_PARENT,
            }
        );
        assert!(s.pop().is_none());
        assert_eq!(s.stats().live, 0);
    }

    #[test]
    fn status_defaults_to_ok_and_a_backward_clock_gives_zero_duration() {
        let s = spans(1, 2, 2);
        let handle = begin(&s, 0, 1).unwrap();
        s.end(1, 0, handle, 0, || 50).unwrap();
        let span = s.pop().unwrap();
        assert_eq!(span.status, STATUS_OK);
        assert_eq!(span.end_unix_nanos, span.start_unix_nanos);
    }

    #[test]
    fn a_second_end_and_bad_handles_are_rejected_and_counted() {
        let s = spans(2, 4, 4);
        let handle = begin(&s, 0, 1).unwrap();
        assert_eq!(s.end(1, 0, handle, 0, || 200), Ok(()));
        assert_eq!(s.end(1, 0, handle, 0, || 200), Err(ERR_ARGUMENT));
        assert_eq!(s.end(1, 0, 0, 0, || 200), Err(ERR_ARGUMENT));
        assert_eq!(s.end(1, 0, 0x0123_4567_89ab_cdef, 0, || 200), Err(ERR_ARGUMENT));
        // A handle from another epoch.
        assert_eq!(s.end(2, 0, handle, 0, || 200), Err(ERR_ARGUMENT));
        // A handle whose slot was reused is rejected by its generation.
        let reused = begin(&s, 0, 2).unwrap();
        assert_ne!(reused, handle);
        assert_eq!(s.end(1, 0, handle, 0, || 200), Err(ERR_ARGUMENT));
        assert_eq!(s.end(1, 0, reused, 0, || 200), Ok(()));
        assert_eq!(s.stats().invalid_end, 5);
        assert_eq!(s.stats().ended, 2);
        assert_eq!(s.set_status(1, handle, 1), Err(ERR_ARGUMENT));
        assert_eq!(s.set_status(1, reused, 1), Err(ERR_ARGUMENT));
    }

    #[test]
    fn non_recording_and_out_of_range_handles_do_nothing() {
        let s = spans(2, 4, 4);
        assert_eq!(s.end(1, 0, NON_RECORDING, 0, || 0), Err(ERR_ARGUMENT));
        let forged = (1u64 << 56) | (200u64 << 48);
        assert_eq!(s.end(1, 0, forged, 0, || 0), Err(ERR_ARGUMENT));
        let forged = (1u64 << 56) | (1u64 << 48) | (4000u64 << 32);
        assert_eq!(s.end(1, 0, forged, 0, || 0), Err(ERR_ARGUMENT));
    }

    #[test]
    fn exhaustion_spills_to_other_shards_then_fails_without_blocking() {
        let s = spans(2, 2, 8);
        let handles: Vec<u64> = (0..4).map(|n| begin(&s, 0, n + 1).unwrap()).collect();
        assert_eq!(s.stats().live, 4);
        assert_eq!(begin(&s, 0, 9), Err(ERR_FULL));
        assert_eq!(begin(&s, 1, 9), Err(ERR_FULL));
        assert_eq!(s.stats().dropped_full, 2);
        // Ending one span frees a slot again.
        s.end(1, 0, handles[1], 0, || 500).unwrap();
        assert!(begin(&s, 0, 10).is_ok());
        for handle in handles.iter().copied().filter(|&h| h != handles[1]) {
            s.end(1, 1, handle, 0, || 500).unwrap();
        }
    }

    #[test]
    fn a_full_queue_drops_the_newest_and_frees_the_slot() {
        let s = spans(1, 8, 2);
        for n in 0..5u64 {
            let handle = begin(&s, 0, n + 1).unwrap();
            s.end(1, 0, handle, 0, || 500).unwrap();
        }
        let stats = s.stats();
        assert_eq!((stats.ended, stats.dropped_queue, stats.live), (5, 3, 0));
        let first = s.pop().unwrap();
        let second = s.pop().unwrap();
        assert_eq!((first.span_id, second.span_id), (1, 2));
        assert!(s.pop().is_none());
        // The queue accepts new spans again after being drained.
        let handle = begin(&s, 0, 6).unwrap();
        s.end(1, 0, handle, 0, || 500).unwrap();
        assert_eq!(s.pop().unwrap().span_id, 6);
    }

    #[test]
    fn a_span_can_end_on_a_different_thread() {
        let s = Arc::new(spans(4, 8, 8));
        let handle = begin(&s, 0, 1).unwrap();
        let other = s.clone();
        std::thread::spawn(move || other.end(1, 3, handle, 0, || 900).unwrap())
            .join()
            .unwrap();
        assert_eq!(s.pop().unwrap().span_id, 1);
        assert_eq!(s.stats().live, 0);
    }

    #[test]
    fn reset_invalidates_live_handles_and_clears_queues() {
        let s = spans(2, 4, 4);
        let live = begin(&s, 0, 1).unwrap();
        let done = begin(&s, 0, 2).unwrap();
        s.end(1, 0, done, 0, || 500).unwrap();
        s.register_name("a").unwrap();
        s.reset();
        assert_eq!(s.end(1, 0, live, 0, || 600), Err(ERR_ARGUMENT));
        assert!(s.pop().is_none());
        assert_eq!(s.stats(), SpanStats { invalid_end: 1, ..SpanStats::default() });
        assert!(!s.name_is_registered(1));
        assert_eq!(s.slot_capacity(), 8);
    }

    #[test]
    fn names_are_interned_and_bounded() {
        let s = spans(1, 2, 2);
        let a = s.register_name("a").unwrap();
        assert_eq!(s.register_name("a"), Ok(a));
        assert_eq!(s.register_name("  "), Err(ERR_ARGUMENT));
        for n in 1..8 {
            s.register_name(&format!("n{n}")).unwrap();
        }
        assert_eq!(s.register_name("overflow"), Err(ERR_FULL));
        assert!(s.name_is_registered(a));
        assert!(!s.name_is_registered(0));
        assert_eq!(s.name(a).as_deref(), Some("a"));
    }

    #[test]
    fn start_and_end_do_not_allocate() {
        let s = spans(2, 8, 8);
        let warmup = begin(&s, 0, 1).unwrap();
        s.end(1, 0, warmup, 0, || 1).unwrap();
        let _ = s.pop();
        let before = thread_allocation_count();
        for n in 0..100u64 {
            let handle = begin(&s, 0, n + 1).unwrap();
            s.end(1, 0, handle, 0, || 500).unwrap();
            let _ = s.pop();
        }
        assert_eq!(thread_allocation_count(), before);
    }

    #[test]
    fn concurrent_spans_are_all_accounted_for() {
        const THREADS: usize = 4;
        const PER_THREAD: u64 = 20_000;
        let s = Arc::new(spans(4, 64, 1024));
        let consumed = Arc::new(AtomicU64::new(0));
        let stop = Arc::new(std::sync::atomic::AtomicBool::new(false));
        let consumer = {
            let s = s.clone();
            let consumed = consumed.clone();
            let stop = stop.clone();
            std::thread::spawn(move || loop {
                let finished = stop.load(Ordering::Acquire);
                while let Some(span) = s.pop() {
                    assert_eq!(span.trace_low, span.span_id);
                    assert!(span.end_unix_nanos >= span.start_unix_nanos);
                    consumed.fetch_add(1, Ordering::Relaxed);
                }
                if finished {
                    return;
                }
            })
        };
        let workers: Vec<_> = (0..THREADS)
            .map(|shard| {
                let s = s.clone();
                std::thread::spawn(move || {
                    let mut dropped = 0u64;
                    for n in 0..PER_THREAD {
                        let id = ((shard as u64) << 32) | (n + 1);
                        match begin(&s, shard, id) {
                            Ok(handle) => {
                                // End on the next shard to exercise cross-shard end.
                                s.end(1, (shard + 1) & 3, handle, 0, || 500).unwrap();
                            }
                            Err(_) => dropped += 1,
                        }
                    }
                    dropped
                })
            })
            .collect();
        let dropped_starts: u64 = workers.into_iter().map(|w| w.join().unwrap()).sum();
        stop.store(true, Ordering::Release);
        consumer.join().unwrap();
        let stats = s.stats();
        let total = THREADS as u64 * PER_THREAD;
        assert_eq!(stats.started + dropped_starts, total);
        assert_eq!(stats.ended, stats.started);
        assert_eq!(stats.live, 0);
        assert_eq!(consumed.load(Ordering::Relaxed) + stats.dropped_queue, stats.ended);
        assert_eq!(stats.dropped_full, dropped_starts);
    }

    #[test]
    fn pop_many_serves_every_shard_and_stops_at_the_buffer_size() {
        let s = spans(4, 8, 8);
        for shard in 0..4usize {
            for n in 0..3u64 {
                let handle = begin(&s, shard, (shard as u64) * 10 + n + 1).unwrap();
                s.end(1, shard, handle, 0, || 500).unwrap();
            }
        }
        let mut out = [FinishedSpan::default(); 5];
        assert_eq!(s.pop_many(&mut out), 5);
        let mut seen: Vec<u64> = out.iter().map(|span| span.span_id).collect();
        let mut rest = [FinishedSpan::default(); 16];
        let remaining = s.pop_many(&mut rest);
        assert_eq!(remaining, 7);
        seen.extend(rest[..remaining].iter().map(|span| span.span_id));
        seen.sort_unstable();
        let mut expected: Vec<u64> = (0..4u64).flat_map(|shard| (0..3).map(move |n| shard * 10 + n + 1)).collect();
        expected.sort_unstable();
        assert_eq!(seen, expected);
        assert_eq!(s.pop_many(&mut rest), 0);
        assert_eq!(s.pop_many(&mut []), 0);
    }

    #[test]
    fn queue_overflow_and_slot_exhaustion_allocate_nothing() {
        let s = spans(1, 2, 2);
        // Warm the thread-local state that the first call may touch.
        let warm = begin(&s, 0, 1).unwrap();
        s.end(1, 0, warm, 0, || 500).unwrap();
        s.pop().unwrap();

        let before = thread_allocation_count();
        // The queue holds 2. Everything after that is dropped.
        for n in 0..50u64 {
            let handle = begin(&s, 0, n + 2).unwrap();
            s.end(1, 0, handle, 0, || 500).unwrap();
        }
        // Both slots busy: the next start fails at once.
        let a = begin(&s, 0, 100).unwrap();
        let b = begin(&s, 0, 101).unwrap();
        assert_eq!(begin(&s, 0, 102), Err(ERR_FULL));
        s.end(1, 0, a, 0, || 500).unwrap();
        s.end(1, 0, b, 0, || 500).unwrap();
        assert_eq!(thread_allocation_count(), before);
        assert!(s.stats().dropped_queue > 0);
    }
}
