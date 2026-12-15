//! Trace and span id generation.
//!
//! Ids come from a per-thread xoroshiro128++ generator. The OpenTelemetry specification asks
//! for random ids but does not ask for a cryptographic generator. Each thread seeds itself once
//! from the operating system through `RandomState`, which is keyed from OS randomness.

use std::cell::Cell;
use std::collections::hash_map::RandomState;
use std::hash::{BuildHasher, Hasher};
use std::sync::atomic::{AtomicU64, Ordering};

static SEED_COUNTER: AtomicU64 = AtomicU64::new(0);

thread_local! {
    static STATE: Cell<[u64; 2]> = const { Cell::new([0, 0]) };
}

#[cold]
fn seed() -> [u64; 2] {
    let counter = SEED_COUNTER.fetch_add(1, Ordering::Relaxed);
    let build = RandomState::new();
    let mut first = build.build_hasher();
    first.write_u64(counter);
    let mut second = build.build_hasher();
    second.write_u64(counter ^ 0x9e37_79b9_7f4a_7c15);
    let mut state = [first.finish(), second.finish()];
    if state == [0, 0] {
        state = [0x2545_f491_4f6c_dd1d, 0x9e37_79b9_7f4a_7c15];
    }
    state
}

/// Next 64 random bits from the calling thread's generator.
#[inline]
pub fn next_u64() -> u64 {
    STATE.with(|cell| {
        let mut state = cell.get();
        if state[0] | state[1] == 0 {
            state = seed();
        }
        let s0 = state[0];
        let mut s1 = state[1];
        let result = s0.wrapping_add(s1).rotate_left(17).wrapping_add(s0);
        s1 ^= s0;
        state[0] = s0.rotate_left(49) ^ s1 ^ (s1 << 21);
        state[1] = s1.rotate_left(28);
        cell.set(state);
        result
    })
}

/// A non-zero 64-bit span id.
#[inline]
pub fn new_span_id() -> u64 {
    loop {
        let value = next_u64();
        if value != 0 {
            return value;
        }
    }
}

/// A trace id as `(high, low)` halves, never all zero. The id is the big-endian
/// concatenation of the two halves, which is how W3C `traceparent` writes it.
#[inline]
pub fn new_trace_id() -> (u64, u64) {
    loop {
        let high = next_u64();
        let low = next_u64();
        if high | low != 0 {
            return (high, low);
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::collections::HashSet;

    #[test]
    fn ids_are_non_zero_and_do_not_repeat() {
        let mut spans = HashSet::new();
        let mut traces = HashSet::new();
        for _ in 0..100_000 {
            let span = new_span_id();
            assert_ne!(span, 0);
            assert!(spans.insert(span));
            let trace = new_trace_id();
            assert_ne!(trace, (0, 0));
            assert!(traces.insert(trace));
        }
    }

    #[test]
    fn threads_do_not_share_a_sequence() {
        let a: Vec<u64> = std::thread::spawn(|| (0..64).map(|_| next_u64()).collect())
            .join()
            .unwrap();
        let b: Vec<u64> = std::thread::spawn(|| (0..64).map(|_| next_u64()).collect())
            .join()
            .unwrap();
        assert_ne!(a, b);
    }

    #[test]
    fn bits_are_balanced() {
        let mut ones = 0u32;
        for _ in 0..10_000 {
            ones += next_u64().count_ones();
        }
        let ratio = ones as f64 / (10_000.0 * 64.0);
        assert!((0.49..0.51).contains(&ratio), "ratio {ratio}");
    }
}
