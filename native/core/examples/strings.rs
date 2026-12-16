//! String storage study: which way should the core keep variable-length text that crosses the
//! FFI (log bodies, string attribute values)?
//!
//! Four candidates, each a per-shard structure that one thread writes (producer contention is a
//! separate question, studied in `contention.rs` and in the queue code):
//!
//! * `fixed N`    a record with an inline buffer of N bytes, text cut at N (what `logs.rs` does)
//! * `intern`     a bounded table that maps text to a small id, stores each distinct text once
//! * `arena`      a preallocated byte ring: length header plus the bytes, nothing else
//! * `hybrid`     up to 48 bytes inline in the record, the rest spills into an arena
//!
//! It reports time per record, how many records fit in 256 KiB, how many bytes of text are lost
//! to the length limit, and how often a lookup structure has to give up. Run:
//! `cargo run --release --example strings`.

use std::collections::hash_map::DefaultHasher;
use std::hash::Hasher;
use std::hint::black_box;
use std::time::Instant;

const BUDGET: usize = 256 * 1024;
const RECORD_HEADER: usize = 48; // timestamp, trace id, span id, severity, length, sequence

struct Rng(u64);

impl Rng {
    fn next(&mut self) -> u64 {
        self.0 ^= self.0 << 13;
        self.0 ^= self.0 >> 7;
        self.0 ^= self.0 << 17;
        self.0
    }
}

/// A set of messages with one of three shapes.
fn messages(kind: &str) -> Vec<Vec<u8>> {
    let mut rng = Rng(0x9e37_79b9_7f4a_7c15);
    let mut out = Vec::new();
    for index in 0..4096usize {
        let text = match kind {
            // 64 fixed messages, like span names or enum-like attribute values.
            "repeated" => format!("player.state.changed to {}", index % 64),
            // One template with a number, like "loaded chunk 1234 in 12 ms".
            "templated" => format!("loaded chunk {} in {} ms from the streaming cache", rng.next() % 5000, rng.next() % 90),
            // Realistic Unity log lengths: mostly 20 to 120 characters, some long, a few stack traces.
            _ => {
                let roll = rng.next() % 100;
                let length = if roll < 80 {
                    20 + (rng.next() % 100) as usize
                } else if roll < 95 {
                    120 + (rng.next() % 280) as usize
                } else {
                    400 + (rng.next() % 1700) as usize
                };
                let mut body = String::with_capacity(length);
                while body.len() < length {
                    body.push_str(&format!("{:x} ", rng.next()));
                }
                body.truncate(length);
                body
            }
        };
        out.push(text.into_bytes());
    }
    out
}

// ---- candidates ------------------------------------------------------------------------

struct Fixed {
    slots: Vec<u8>,
    stride: usize,
    max: usize,
    next: usize,
    lost: u64,
}

impl Fixed {
    fn new(max: usize) -> Fixed {
        let stride = RECORD_HEADER + max;
        Fixed { slots: vec![0; BUDGET / stride * stride], stride, max, next: 0, lost: 0 }
    }

    fn capacity(&self) -> usize {
        self.slots.len() / self.stride
    }

    #[inline]
    fn write(&mut self, text: &[u8]) {
        let take = text.len().min(self.max);
        self.lost += (text.len() - take) as u64;
        let base = self.next * self.stride;
        self.slots[base..base + 8].copy_from_slice(&(take as u64).to_le_bytes());
        self.slots[base + RECORD_HEADER..base + RECORD_HEADER + take].copy_from_slice(&text[..take]);
        self.next += 1;
        if self.next == self.capacity() {
            self.next = 0;
        }
    }
}

struct Arena {
    bytes: Vec<u8>,
    head: usize,
    max: usize,
    records: u64,
    lost: u64,
    wraps: u64,
}

impl Arena {
    fn new(max: usize) -> Arena {
        Arena { bytes: vec![0; BUDGET], head: 0, max, records: 0, lost: 0, wraps: 0 }
    }

    #[inline]
    fn write(&mut self, text: &[u8]) {
        let take = text.len().min(self.max);
        self.lost += (text.len() - take) as u64;
        let need = RECORD_HEADER + take;
        if self.head + need > self.bytes.len() {
            self.head = 0;
            self.wraps += 1;
        }
        let base = self.head;
        self.bytes[base..base + 8].copy_from_slice(&(take as u64).to_le_bytes());
        self.bytes[base + RECORD_HEADER..base + need].copy_from_slice(&text[..take]);
        self.head += need;
        self.records += 1;
    }

    fn records_per_budget(&self) -> usize {
        // Average record size after the run.
        BUDGET / (self.bytes_written() / self.records.max(1) as usize).max(1)
    }

    fn bytes_written(&self) -> usize {
        self.head + self.wraps as usize * BUDGET
    }
}

struct Intern {
    table: Vec<(u64, u32, u32)>, // hash, offset, length (offset+1 so zero means empty)
    pool: Vec<u8>,
    pool_limit: usize,
    mask: usize,
    ids: u32,
    gave_up: u64,
    inserts: u64,
    calls: u64,
}

impl Intern {
    fn new() -> Intern {
        Intern { table: vec![(0, 0, 0); 4096], pool: Vec::with_capacity(BUDGET), pool_limit: BUDGET, mask: 4095, ids: 0, gave_up: 0, inserts: 0, calls: 0 }
    }

    #[inline]
    fn id(&mut self, text: &[u8]) -> u32 {
        self.calls += 1;
        let mut hasher = DefaultHasher::new();
        hasher.write(text);
        let hash = hasher.finish() | 1;
        let mut position = hash as usize & self.mask;
        for _ in 0..32 {
            let (stored, offset, length) = self.table[position];
            if stored == 0 {
                if self.pool.len() + text.len() > self.pool_limit || self.ids >= 3072 {
                    self.gave_up += 1;
                    return 0;
                }
                let start = self.pool.len() as u32;
                self.pool.extend_from_slice(text);
                self.ids += 1;
                self.inserts += 1;
                self.table[position] = (hash, start + 1, text.len() as u32);
                return self.ids;
            }
            if stored == hash && length as usize == text.len() {
                let start = (offset - 1) as usize;
                if &self.pool[start..start + text.len()] == text {
                    return position as u32 + 1;
                }
            }
            position = (position + 1) & self.mask;
        }
        self.gave_up += 1;
        0
    }
}

struct Hybrid {
    slots: Vec<u8>,
    stride: usize,
    next: usize,
    arena: Arena,
    spilled: u64,
}

impl Hybrid {
    const INLINE: usize = 48;

    fn new(max: usize) -> Hybrid {
        let stride = RECORD_HEADER + Self::INLINE;
        let slot_budget = BUDGET / 2;
        let mut arena = Arena::new(max);
        arena.bytes = vec![0; BUDGET / 2];
        Hybrid { slots: vec![0; slot_budget / stride * stride], stride, next: 0, arena, spilled: 0 }
    }

    #[inline]
    fn write(&mut self, text: &[u8]) {
        let inline = text.len().min(Self::INLINE);
        let base = self.next * self.stride;
        self.slots[base + RECORD_HEADER..base + RECORD_HEADER + inline].copy_from_slice(&text[..inline]);
        if text.len() > Self::INLINE {
            self.spilled += 1;
            self.arena.write(&text[Self::INLINE..]);
        }
        self.next += 1;
        if self.next * self.stride + self.stride > self.slots.len() {
            self.next = 0;
        }
    }
}

// ---- measurement -------------------------------------------------------------------------

fn time<F: FnMut(&[u8])>(set: &[Vec<u8>], mut write: F) -> f64 {
    for text in set.iter().cycle().take(20_000) {
        write(black_box(text));
    }
    let rounds = 200_000;
    let mut samples = Vec::new();
    for _ in 0..5 {
        let start = Instant::now();
        for text in set.iter().cycle().take(rounds) {
            write(black_box(text));
        }
        samples.push(start.elapsed().as_nanos() as f64 / rounds as f64);
    }
    samples.sort_by(f64::total_cmp);
    samples[2]
}

fn main() {
    println!("# String storage study\n");
    println!("Per-shard structures, one writing thread, 256 KiB budget, median of 5 runs. Record header {RECORD_HEADER} bytes.\n");
    for kind in ["repeated", "templated", "mixed"] {
        let set = messages(kind);
        let average = set.iter().map(Vec::len).sum::<usize>() / set.len();
        let longest = set.iter().map(Vec::len).max().unwrap();
        let total: usize = set.iter().map(Vec::len).sum();
        println!("## Messages: {kind} (average {average} bytes, longest {longest})\n");
        println!("| design | ns per record | records in 256 KiB | text lost to the limit | gave up |");
        println!("| --- | ---: | ---: | ---: | ---: |");
        for max in [128usize, 256, 512, 1024] {
            let mut fixed = Fixed::new(max);
            let ns = time(&set, |text| fixed.write(text));
            black_box(&fixed.slots);
            let lost = set.iter().map(|t| t.len().saturating_sub(max)).sum::<usize>() as f64 / total as f64;
            println!("| fixed {max} | {ns:.1} | {} | {:.1}% | 0 |", fixed.capacity(), lost * 100.0);
        }
        for max in [512usize, 2048] {
            let mut arena = Arena::new(max);
            let ns = time(&set, |text| arena.write(text));
            black_box(&arena.bytes);
            let lost = set.iter().map(|t| t.len().saturating_sub(max)).sum::<usize>() as f64 / total as f64;
            println!("| arena (limit {max}) | {ns:.1} | {} | {:.1}% | 0 |", arena.records_per_budget(), lost * 100.0);
        }
        {
            let mut hybrid = Hybrid::new(2048);
            let ns = time(&set, |text| hybrid.write(text));
            black_box((&hybrid.slots, &hybrid.arena.bytes));
            let spill = hybrid.spilled as f64 / hybrid.next.max(1) as f64;
            let _ = spill;
            let capacity = hybrid.slots.len() / hybrid.stride;
            println!("| hybrid (48 inline + arena, limit 2048) | {ns:.1} | {capacity} (arena holds the spills) | {:.1}% | 0 |",
                set.iter().map(|t| t.len().saturating_sub(48 + 2048)).sum::<usize>() as f64 / total as f64 * 100.0);
        }
        {
            let mut intern = Intern::new();
            let ns = time(&set, |text| {
                black_box(intern.id(text));
            });
            let distinct = intern.ids;
            let refused = intern.gave_up as f64 / intern.calls.max(1) as f64 * 100.0;
            println!("| intern (record keeps a 4-byte id) | {ns:.1} | {} (header only) | 0% | {distinct} distinct stored, {refused:.1}% of lookups refused |",
                BUDGET / (RECORD_HEADER + 4));
        }
        println!();
    }
}
