//! Unix-epoch nanosecond clock built on a monotonic clock.
//!
//! The wall clock is read once and then every minute. In between, the monotonic clock supplies
//! the nanoseconds, so timestamps taken close together differ and never go backwards inside one
//! minute. This mirrors the managed `EventClock` and does not take a lock.

use std::sync::atomic::{AtomicU64, Ordering};
use std::time::{Instant, SystemTime, UNIX_EPOCH};

const RESYNC_INTERVAL_NANOS: u64 = 60_000_000_000;

pub struct Clock {
    origin: Instant,
    /// `unix_nanos - monotonic_nanos`, stored with wrapping arithmetic.
    offset: AtomicU64,
    next_resync: AtomicU64,
}

impl Clock {
    pub fn new() -> Clock {
        let clock = Clock {
            origin: Instant::now(),
            offset: AtomicU64::new(0),
            next_resync: AtomicU64::new(RESYNC_INTERVAL_NANOS),
        };
        clock.offset.store(unix_nanos().wrapping_sub(0), Ordering::Relaxed);
        clock
    }

    /// Current Unix time in nanoseconds.
    #[inline]
    pub fn now_unix_nanos(&self) -> u64 {
        let mono = self.origin.elapsed().as_nanos() as u64;
        if mono >= self.next_resync.load(Ordering::Relaxed) {
            self.resync(mono);
        }
        mono.wrapping_add(self.offset.load(Ordering::Relaxed))
    }

    #[cold]
    fn resync(&self, mono: u64) {
        let due = self.next_resync.load(Ordering::Relaxed);
        if mono < due {
            return;
        }
        // One thread wins the right to re-anchor. The others keep the old offset for a moment.
        if self
            .next_resync
            .compare_exchange(due, mono + RESYNC_INTERVAL_NANOS, Ordering::Relaxed, Ordering::Relaxed)
            .is_ok()
        {
            self.offset
                .store(unix_nanos().wrapping_sub(mono), Ordering::Relaxed);
        }
    }
}

impl Default for Clock {
    fn default() -> Self {
        Clock::new()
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

    #[test]
    fn tracks_the_wall_clock_and_never_goes_backwards() {
        let clock = Clock::new();
        let before = unix_nanos();
        let mut last = clock.now_unix_nanos();
        for _ in 0..10_000 {
            let now = clock.now_unix_nanos();
            assert!(now >= last);
            last = now;
        }
        let after = unix_nanos();
        assert!(last + 1_000_000_000 >= before && last <= after + 1_000_000_000);
    }
}
