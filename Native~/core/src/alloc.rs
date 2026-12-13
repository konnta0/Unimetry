//! Counts allocations made through this crate's allocator.
//!
//! Unity's own malloc and the managed heap are not included. A moved `realloc` is one
//! allocation of the new size and one free of the old size. An in-place resize changes
//! only the byte counters.

use std::alloc::{GlobalAlloc, Layout, System};
use std::sync::atomic::{AtomicU64, Ordering};

static ALLOC_COUNT: AtomicU64 = AtomicU64::new(0);
static ALLOC_BYTES: AtomicU64 = AtomicU64::new(0);
static DEALLOC_COUNT: AtomicU64 = AtomicU64::new(0);
static DEALLOC_BYTES: AtomicU64 = AtomicU64::new(0);

pub(crate) fn allocation_count() -> u64 {
    ALLOC_COUNT.load(Ordering::Relaxed)
}

pub(crate) fn allocation_bytes() -> u64 {
    ALLOC_BYTES.load(Ordering::Relaxed)
}

pub(crate) fn deallocation_count() -> u64 {
    DEALLOC_COUNT.load(Ordering::Relaxed)
}

pub(crate) fn deallocation_bytes() -> u64 {
    DEALLOC_BYTES.load(Ordering::Relaxed)
}

struct CountingAllocator;

unsafe impl GlobalAlloc for CountingAllocator {
    unsafe fn alloc(&self, layout: Layout) -> *mut u8 {
        let ptr = System.alloc(layout);
        if !ptr.is_null() {
            note_alloc(layout.size());
        }
        ptr
    }

    unsafe fn dealloc(&self, ptr: *mut u8, layout: Layout) {
        System.dealloc(ptr, layout);
        note_dealloc(layout.size());
    }

    unsafe fn alloc_zeroed(&self, layout: Layout) -> *mut u8 {
        let ptr = System.alloc_zeroed(layout);
        if !ptr.is_null() {
            note_alloc(layout.size());
        }
        ptr
    }

    unsafe fn realloc(&self, ptr: *mut u8, layout: Layout, new_size: usize) -> *mut u8 {
        let new_ptr = System.realloc(ptr, layout, new_size);
        if new_ptr.is_null() {
            return new_ptr;
        }

        if ptr.is_null() || new_ptr != ptr {
            note_alloc(new_size);
            if !ptr.is_null() {
                note_dealloc(layout.size());
            }
            return new_ptr;
        }

        let old_size = layout.size();
        if new_size > old_size {
            ALLOC_BYTES.fetch_add((new_size - old_size) as u64, Ordering::Relaxed);
        } else if old_size > new_size {
            DEALLOC_BYTES.fetch_add((old_size - new_size) as u64, Ordering::Relaxed);
        }
        new_ptr
    }
}

fn note_alloc(size: usize) {
    ALLOC_COUNT.fetch_add(1, Ordering::Relaxed);
    ALLOC_BYTES.fetch_add(size as u64, Ordering::Relaxed);
}

fn note_dealloc(size: usize) {
    DEALLOC_COUNT.fetch_add(1, Ordering::Relaxed);
    DEALLOC_BYTES.fetch_add(size as u64, Ordering::Relaxed);
}

#[global_allocator]
static ALLOCATOR: CountingAllocator = CountingAllocator;
