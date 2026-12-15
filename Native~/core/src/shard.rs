//! Cache-line padding and the calling thread's shard.
//!
//! A shard is a slice of every hot structure (counter cells, span slots, queues) that one
//! group of threads writes to. Threads get a process-wide ordinal the first time they ask and
//! use `ordinal & mask` as their shard. Reading the ordinal is a thread-local load.

use std::cell::Cell;
use std::sync::atomic::{AtomicU32, Ordering};

/// Aligns `T` to 128 bytes, the cache line of Apple silicon and the adjacent-line prefetch
/// pair on x86-64, so neighbouring values never share a line.
#[repr(align(128))]
pub struct Padded<T>(pub T);

static NEXT_ORDINAL: AtomicU32 = AtomicU32::new(0);

thread_local! {
    // Const-initialised and without a destructor, so access never allocates and never fails.
    static ORDINAL: Cell<u32> = const { Cell::new(u32::MAX) };
}

/// A process-wide, monotonically assigned number for the calling thread.
#[inline]
pub fn thread_ordinal() -> u32 {
    ORDINAL.with(|cell| {
        let value = cell.get();
        if value != u32::MAX {
            return value;
        }
        let assigned = NEXT_ORDINAL.fetch_add(1, Ordering::Relaxed) & 0x7fff_ffff;
        cell.set(assigned);
        assigned
    })
}

/// Shard of the calling thread for a power-of-two shard count described by `mask`.
#[inline]
pub fn shard_of_current_thread(mask: u32) -> usize {
    (thread_ordinal() & mask) as usize
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn padded_values_do_not_share_a_cache_line() {
        assert_eq!(std::mem::align_of::<Padded<u8>>(), 128);
        assert_eq!(std::mem::size_of::<Padded<u64>>(), 128);
    }

    #[test]
    fn ordinal_is_stable_per_thread_and_distinct_across_threads() {
        let first = thread_ordinal();
        assert_eq!(thread_ordinal(), first);
        let other = std::thread::spawn(thread_ordinal).join().unwrap();
        assert_ne!(other, first);
    }

    #[test]
    fn the_first_call_on_a_thread_allocates_nothing() {
        let allocations = std::thread::spawn(|| {
            let before = crate::alloc::thread_allocation_count();
            let _ = thread_ordinal();
            let _ = shard_of_current_thread(7);
            crate::alloc::thread_allocation_count() - before
        })
        .join()
        .unwrap();
        assert_eq!(allocations, 0);
    }
}
