//! Measures what sharding and padding buy, outside Unity.
//!
//! Run with `cargo run --release --offline --example contention`. It prints Markdown tables of
//! nanoseconds per operation seen by one thread while 1, 2, 4 or 8 threads run the same loop.
//! Total throughput is `threads / ns`. The numbers choose the design in `metrics.rs`/`spans.rs`.

use std::hint::black_box;
use std::sync::atomic::{AtomicU64, Ordering};
use std::sync::{Arc, Barrier};
use std::time::Instant;

use unimetry_core::engine::{Config, Engine};
use unimetry_core::metrics::Kind;
use unimetry_core::shard::Padded;

const OPS: u64 = 2_000_000;
const THREAD_COUNTS: [usize; 4] = [1, 2, 4, 8];
const RUNS: usize = 5;

fn cas_add(cell: &AtomicU64, delta: f64) {
    let mut current = cell.load(Ordering::Relaxed);
    loop {
        let next = f64::from_bits(current) + delta;
        match cell.compare_exchange_weak(current, next.to_bits(), Ordering::Relaxed, Ordering::Relaxed) {
            Ok(_) => return,
            Err(observed) => current = observed,
        }
    }
}

/// Runs `work(thread_index)` on `threads` threads at once and returns the median over RUNS of
/// the nanoseconds per operation seen by the slowest thread.
fn measure<F>(threads: usize, work: F) -> f64
where
    F: Fn(usize) + Send + Sync + 'static,
{
    let work = Arc::new(work);
    let mut samples = Vec::new();
    for _ in 0..RUNS {
        let barrier = Arc::new(Barrier::new(threads + 1));
        let handles: Vec<_> = (0..threads)
            .map(|index| {
                let work = work.clone();
                let barrier = barrier.clone();
                std::thread::spawn(move || {
                    barrier.wait();
                    let start = Instant::now();
                    work(index);
                    start.elapsed()
                })
            })
            .collect();
        barrier.wait();
        let slowest = handles
            .into_iter()
            .map(|handle| handle.join().unwrap())
            .max()
            .unwrap();
        samples.push(slowest.as_nanos() as f64 / OPS as f64);
    }
    samples.sort_by(f64::total_cmp);
    samples[RUNS / 2]
}

fn row(name: &str, results: &[f64]) {
    print!("| {name} |");
    for value in results {
        print!(" {value:.1} |");
    }
    println!();
}

fn header(title: &str) {
    println!("\n### {title}\n");
    print!("| variant |");
    for threads in THREAD_COUNTS {
        print!(" {threads} thread{} |", if threads == 1 { "" } else { "s" });
    }
    println!();
    println!("|---|{}", "---:|".repeat(THREAD_COUNTS.len()));
}

fn engine(shards: u32) -> Arc<Engine> {
    let engine = Engine::new(Config {
        shards,
        span_slots_per_shard: 4096,
        span_queue_per_shard: 1024,
        ..Config::default()
    })
    .unwrap();
    engine.start();
    Arc::new(engine)
}

fn main() {
    println!("ns per operation as seen by the slowest thread (median of {RUNS} runs, {OPS} ops per thread)");

    header("Counter add, one shared id: cell layout");
    let shared = Arc::new(AtomicU64::new(0));
    let unpadded: Arc<[AtomicU64; 8]> = Arc::new(std::array::from_fn(|_| AtomicU64::new(0)));
    let padded: Arc<[Padded<AtomicU64>; 8]> = Arc::new(std::array::from_fn(|_| Padded(AtomicU64::new(0))));
    let results: Vec<f64> = THREAD_COUNTS
        .iter()
        .map(|&threads| {
            let cell = shared.clone();
            measure(threads, move |_| {
                for _ in 0..OPS {
                    cas_add(black_box(&cell), 1.0);
                }
            })
        })
        .collect();
    row("one shared atomic (phase 1)", &results);
    let results: Vec<f64> = THREAD_COUNTS
        .iter()
        .map(|&threads| {
            let cells = unpadded.clone();
            measure(threads, move |index| {
                for _ in 0..OPS {
                    cas_add(black_box(&cells[index]), 1.0);
                }
            })
        })
        .collect();
    row("8 shards, adjacent in memory (false sharing)", &results);
    let results: Vec<f64> = THREAD_COUNTS
        .iter()
        .map(|&threads| {
            let cells = padded.clone();
            measure(threads, move |index| {
                for _ in 0..OPS {
                    cas_add(black_box(&cells[index].0), 1.0);
                }
            })
        })
        .collect();
    row("8 shards, 128-byte padded", &results);

    header("Counter add through the engine");
    for (label, shards, distinct) in [
        ("1 shard, same id", 1, false),
        ("8 shards, same id", 8, false),
        ("8 shards, different ids", 8, true),
    ] {
        let results: Vec<f64> = THREAD_COUNTS
            .iter()
            .map(|&threads| {
                let engine = engine(shards);
                let ids: Vec<u32> = (0..8)
                    .map(|n| engine.metric_register_plain(&format!("c{n}"), "", Kind::Counter).unwrap())
                    .collect();
                measure(threads, move |index| {
                    let id = if distinct { ids[index] } else { ids[0] };
                    for _ in 0..OPS {
                        let _ = black_box(engine.metric_record(black_box(id), 1.0));
                    }
                })
            })
            .collect();
        row(label, &results);
    }

    header("Histogram record through the engine");
    for (label, shards, distinct) in [
        ("1 shard, same id", 1, false),
        ("8 shards, same id", 8, false),
        ("8 shards, different ids", 8, true),
    ] {
        let results: Vec<f64> = THREAD_COUNTS
            .iter()
            .map(|&threads| {
                let engine = engine(shards);
                let ids: Vec<u32> = (0..8)
                    .map(|n| engine.metric_register_plain(&format!("h{n}"), "", Kind::Histogram).unwrap())
                    .collect();
                measure(threads, move |index| {
                    let id = if distinct { ids[index] } else { ids[0] };
                    for n in 0..OPS {
                        let _ = black_box(engine.metric_record(black_box(id), (n & 63) as f64));
                    }
                })
            })
            .collect();
        row(label, &results);
    }

    header("Span start + end through the engine (a consumer drains the queues)");
    for (label, shards) in [("1 shard", 1), ("8 shards", 8)] {
        let results: Vec<f64> = THREAD_COUNTS
            .iter()
            .map(|&threads| {
                let engine = engine(shards);
                let name = engine.span_register_name("s").unwrap();
                let running = Arc::new(std::sync::atomic::AtomicBool::new(true));
                let consumer = {
                    let engine = engine.clone();
                    let running = running.clone();
                    std::thread::spawn(move || {
                        while running.load(Ordering::Relaxed) {
                            while engine.span_pop().is_some() {}
                            std::thread::yield_now();
                        }
                    })
                };
                let value = {
                    let engine = engine.clone();
                    measure(threads, move |_| {
                        for _ in 0..OPS {
                            if let Ok(started) = engine.span_start(black_box(name), None) {
                                let _ = black_box(engine.span_end(started.handle));
                            }
                        }
                    })
                };
                running.store(false, Ordering::Relaxed);
                consumer.join().unwrap();
                value
            })
            .collect();
        row(label, &results);
    }

    header("Span start + end, not sampled");
    let results: Vec<f64> = THREAD_COUNTS
        .iter()
        .map(|&threads| {
            let engine = engine(8);
            let name = engine.span_register_name("s").unwrap();
            engine.span_set_sampler(unimetry_core::sampler::ALWAYS_OFF, 0.0).unwrap();
            measure(threads, move |_| {
                for _ in 0..OPS {
                    if let Ok(started) = engine.span_start(black_box(name), None) {
                        let _ = black_box(engine.span_end(started.handle));
                    }
                }
            })
        })
        .collect();
    row("8 shards, always off", &results);
}
