//! Compares the OpenTelemetry Rust SDK (option A) with the unimetry-core hot path (option B).
//!
//! Both run in the same process, with the same counting allocator, on the calling thread. The SDK
//! uses its default aggregation and a batch span processor with an exporter that discards data.
//! unimetry-core is called directly (no FFI), so the numbers show the library, not the P/Invoke.
//! Run: `cargo run --release` in this directory. It prints Markdown tables.

use std::future::Future;
use std::hint::black_box;
use std::sync::atomic::{AtomicBool, AtomicU64, Ordering};
use std::sync::{Arc, Barrier};
use std::time::{Duration, Instant};

use opentelemetry::metrics::MeterProvider as _;
use opentelemetry::trace::{Span as _, Tracer as _, TracerProvider as _};
use opentelemetry::KeyValue;
use opentelemetry_sdk::error::OTelSdkResult;
use opentelemetry_sdk::metrics::{InMemoryMetricExporter, PeriodicReader, SdkMeterProvider};
use opentelemetry_sdk::trace::{BatchSpanProcessor, Sampler, SdkTracerProvider, SpanData, SpanExporter};

use unimetry_core::engine::{Config, Engine};
use unimetry_core::metrics::{Attr, AttrValue, Kind};

// ---- counting allocator ------------------------------------------------------------------
// unimetry-core installs a counting global allocator that wraps the system allocator; this
// crate reads it, so the SDK and the engine are counted the same way.

fn allocations() -> u64 {
    unimetry_core::alloc::thread_allocation_count()
}

fn live_bytes() -> i64 {
    (unimetry_core::alloc::allocation_bytes() as i64) - (unimetry_core::alloc::deallocation_bytes() as i64)
}

// ---- helpers -----------------------------------------------------------------------------

const RUNS: usize = 5;
const THREAD_COUNTS: [usize; 4] = [1, 2, 4, 8];

/// Median nanoseconds per call and allocations per call on this thread.
fn single<F: FnMut()>(iterations: u64, mut work: F) -> (f64, f64) {
    for _ in 0..iterations.min(10_000) {
        work();
    }
    let mut samples = Vec::new();
    let mut allocs = 0.0;
    for _ in 0..RUNS {
        let before = allocations();
        let start = Instant::now();
        for _ in 0..iterations {
            work();
        }
        let elapsed = start.elapsed();
        allocs = (allocations() - before) as f64 / iterations as f64;
        samples.push(elapsed.as_nanos() as f64 / iterations as f64);
    }
    samples.sort_by(f64::total_cmp);
    (samples[RUNS / 2], allocs)
}

/// Median wall nanoseconds per operation over all threads (total throughput).
fn threaded<F>(threads: usize, per_thread: u64, work: F) -> f64
where
    F: Fn() + Send + Sync + 'static,
{
    let work = Arc::new(work);
    let mut samples = Vec::new();
    for _ in 0..RUNS {
        let barrier = Arc::new(Barrier::new(threads + 1));
        let handles: Vec<_> = (0..threads)
            .map(|_| {
                let work = Arc::clone(&work);
                let barrier = Arc::clone(&barrier);
                std::thread::spawn(move || {
                    barrier.wait();
                    for _ in 0..per_thread {
                        work();
                    }
                })
            })
            .collect();
        barrier.wait();
        let start = Instant::now();
        for handle in handles {
            handle.join().unwrap();
        }
        samples.push(start.elapsed().as_nanos() as f64 / (per_thread * threads as u64) as f64);
    }
    samples.sort_by(f64::total_cmp);
    samples[RUNS / 2]
}

fn row(name: &str, sdk: (f64, f64), ours: (f64, f64)) {
    println!(
        "| {name} | {:.0} | {:.2} | {:.0} | {:.2} | {:.1}x |",
        sdk.0,
        sdk.1,
        ours.0,
        ours.1,
        sdk.0 / ours.0.max(0.01)
    );
}

/// Discards the data but counts it, so a run can tell how many spans really arrived.
#[derive(Debug, Default)]
struct NullExporter {
    exported: Arc<AtomicU64>,
}

impl SpanExporter for NullExporter {
    fn export(&self, batch: Vec<SpanData>) -> impl Future<Output = OTelSdkResult> + Send {
        self.exported.fetch_add(batch.len() as u64, Ordering::Relaxed);
        drop(batch);
        std::future::ready(Ok(()))
    }
}

fn sdk_meter(name: &'static str) -> (SdkMeterProvider, opentelemetry::metrics::Meter) {
    let reader = PeriodicReader::builder(InMemoryMetricExporter::default())
        .with_interval(Duration::from_secs(3600))
        .build();
    let provider = SdkMeterProvider::builder().with_reader(reader).build();
    let meter = provider.meter(name);
    (provider, meter)
}

fn sdk_tracer(sampler: Sampler) -> (SdkTracerProvider, opentelemetry_sdk::trace::SdkTracer) {
    let processor = BatchSpanProcessor::builder(NullExporter::default()).build();
    let provider = SdkTracerProvider::builder()
        .with_sampler(sampler)
        .with_span_processor(processor)
        .build();
    let tracer = provider.tracer("bench");
    (provider, tracer)
}

fn engine() -> Engine {
    let engine = Engine::new(Config {
        shards: 8,
        max_series: 512,
        max_attributes: 20,
        span_slots_per_shard: 1024,
        span_queue_per_shard: 16384,
        ..Config::default()
    })
    .unwrap();
    engine.start();
    engine
}

/// Pops finished spans like an exporter, until dropped.
struct Drain {
    stop: Arc<AtomicBool>,
    popped: Arc<AtomicU64>,
    handle: Option<std::thread::JoinHandle<()>>,
}

impl Drain {
    fn start(engine: &'static Engine) -> Drain {
        let stop = Arc::new(AtomicBool::new(false));
        let flag = Arc::clone(&stop);
        let popped = Arc::new(AtomicU64::new(0));
        let counter = Arc::clone(&popped);
        let handle = std::thread::spawn(move || {
            while !flag.load(Ordering::Relaxed) {
                if engine.span_pop().is_some() {
                    counter.fetch_add(1, Ordering::Relaxed);
                } else {
                    std::hint::spin_loop();
                }
            }
            while engine.span_pop().is_some() {
                counter.fetch_add(1, Ordering::Relaxed);
            }
        });
        Drain { stop, popped, handle: Some(handle) }
    }
}

impl Drain {
    /// Stops the thread after it has emptied the queue and returns how many spans it popped.
    fn finish(mut self) -> u64 {
        self.stop.store(true, Ordering::Relaxed);
        if let Some(handle) = self.handle.take() {
            handle.join().unwrap();
        }
        self.popped.load(Ordering::Relaxed)
    }
}

impl Drop for Drain {
    fn drop(&mut self) {
        self.stop.store(true, Ordering::Relaxed);
        if let Some(handle) = self.handle.take() {
            handle.join().unwrap();
        }
    }
}

fn attrs_sdk() -> [KeyValue; 5] {
    [
        KeyValue::new("attr0", "value0"),
        KeyValue::new("attr1", "value1"),
        KeyValue::new("attr2", "value2"),
        KeyValue::new("attr3", "value3"),
        KeyValue::new("attr4", "value4"),
    ]
}

const OUR_ATTRS: [Attr<'static>; 5] = [
    Attr { key: "attr0", value: AttrValue::Str("value0") },
    Attr { key: "attr1", value: AttrValue::Str("value1") },
    Attr { key: "attr2", value: AttrValue::Str("value2") },
    Attr { key: "attr3", value: AttrValue::Str("value3") },
    Attr { key: "attr4", value: AttrValue::Str("value4") },
];

fn main() {
    let engine: &'static Engine = Box::leak(Box::new(engine()));
    println!("# OpenTelemetry Rust SDK versus unimetry-core hot path\n");
    println!("opentelemetry_sdk 0.33.1, release build, median of {RUNS} runs. Both sides are called as Rust, with no FFI.\n");

    // ---- memory at rest ----
    let before = live_bytes();
    let (meter_provider, meter) = sdk_meter("memory");
    let counter = meter.u64_counter("c").build();
    counter.add(1, &[]);
    let (tracer_provider, tracer) = sdk_tracer(Sampler::AlwaysOn);
    let mut span = tracer.start("s");
    span.end();
    let sdk_idle = live_bytes() - before;
    let before = live_bytes();
    let small = Engine::new(Config { shards: 8, ..Config::default() }).unwrap();
    small.start();
    let ours_idle = live_bytes() - before;
    println!("## Heap after setup (default settings)\n");
    println!("| | live heap bytes |\n| --- | ---: |");
    println!("| SDK meter + tracer provider (batch processor queue 2048) | {sdk_idle} |");
    println!("| unimetry-core default engine (8 shards) | {ours_idle} |\n");
    drop(tracer_provider);
    drop(meter_provider);
    drop(small);

    // ---- metrics, single thread ----
    println!("## Metrics, one thread\n");
    println!("| case | SDK ns | SDK allocs/op | ours ns | ours allocs/op | SDK/ours |\n| --- | ---: | ---: | ---: | ---: | ---: |");
    let (_provider, meter) = sdk_meter("single");
    let sdk_counter = meter.u64_counter("sdk.counter").build();
    let sdk_hist = meter.f64_histogram("sdk.hist").build();
    let attrs = attrs_sdk();
    let counter_instrument = engine.metric_register_instrument("ours.counter", "1", Kind::Counter).unwrap();
    let hist_instrument = engine.metric_register_instrument("ours.hist", "1", Kind::Histogram).unwrap();
    let counter_plain = engine.metric_series(counter_instrument, &[]).unwrap();
    let hist_5 = engine.metric_series(hist_instrument, &OUR_ATTRS).unwrap();
    let n = 2_000_000;
    row(
        "counter, no attributes",
        single(n, || sdk_counter.add(1, &[])),
        single(n, || {
            engine.metric_record(counter_plain, 1.0).unwrap();
        }),
    );
    row(
        "counter, 5 attributes (prebuilt)",
        single(n / 4, || sdk_counter.add(1, black_box(&attrs))),
        single(n, || {
            engine.metric_record_with(counter_instrument, 1.0, black_box(&OUR_ATTRS)).unwrap();
        }),
    );
    row(
        "counter, 5 attributes (built each call)",
        single(n / 4, || {
            let built = attrs_sdk();
            sdk_counter.add(1, black_box(&built));
        }),
        single(n, || {
            let built = OUR_ATTRS;
            engine.metric_record_with(counter_instrument, 1.0, black_box(&built)).unwrap();
        }),
    );
    let counter_5 = engine.metric_series(counter_instrument, &OUR_ATTRS).unwrap();
    row(
        "counter, 5 attributes (series id from registration)",
        single(n / 4, || sdk_counter.add(1, black_box(&attrs))),
        single(n, || {
            engine.metric_record(counter_5, 1.0).unwrap();
        }),
    );
    row(
        "histogram, 5 attributes (looked up each call)",
        single(n / 4, || sdk_hist.record(12.5, black_box(&attrs))),
        single(n, || {
            engine.metric_record_with(hist_instrument, 12.5, black_box(&OUR_ATTRS)).unwrap();
        }),
    );
    row(
        "histogram, 5 attributes (series id from registration)",
        single(n / 4, || sdk_hist.record(12.5, black_box(&attrs))),
        single(n, || {
            engine.metric_record(hist_5, 12.5).unwrap();
        }),
    );
    println!();
    println!("`ours` rows: \"series id\" rows record into a series resolved once at registration (the preregistered path); \"looked up\" and \"built\" rows hash and sort the attribute set on every call. The SDK always resolves the attribute set on every call.\n");

    // ---- spans, single thread ----
    println!("## Spans, one thread (start + end)\n");
    println!("| case | SDK ns | SDK allocs/op | ours ns | ours allocs/op | SDK/ours |\n| --- | ---: | ---: | ---: | ---: | ---: |");
    let name_id = engine.span_register_name("ours.span").unwrap();
    {
        let (_tp, tracer) = sdk_tracer(Sampler::AlwaysOn);
        let drain = Drain::start(engine);
        let sdk = single(200_000, || {
            let mut span = tracer.start("sdk.span");
            span.end();
        });
        let ours = single(1_000_000, || {
            let started = engine.span_start(name_id, None).unwrap();
            engine.span_end(started.handle).unwrap();
        });
        row("sampled span", sdk, ours);
        drop(drain);
    }
    {
        let (_tp, tracer) = sdk_tracer(Sampler::AlwaysOff);
        engine.span_set_sampler(unimetry_core::sampler::ALWAYS_OFF, 0.0).unwrap();
        let sdk = single(1_000_000, || {
            let mut span = tracer.start("sdk.span");
            span.end();
        });
        let ours = single(4_000_000, || {
            let started = engine.span_start(name_id, None).unwrap();
            engine.span_end(started.handle).unwrap();
        });
        row("unsampled span (AlwaysOff)", sdk, ours);
        engine.span_set_sampler(unimetry_core::sampler::ALWAYS_ON, 0.0).unwrap();
    }
    println!();

    // ---- threads ----
    println!("## Threads, wall nanoseconds per operation over all threads (lower is better)\n");
    println!("| case | threads | SDK ns/op | ours ns/op | SDK/ours |\n| --- | ---: | ---: | ---: | ---: |");
    for &threads in &THREAD_COUNTS {
        let (_provider, meter) = sdk_meter("threads");
        let shared = meter.u64_counter("sdk.threads").build();
        let sdk = threaded(threads, 500_000, move || shared.add(1, &[]));
        let ours = threaded(threads, 2_000_000, move || {
            engine.metric_record(counter_plain, 1.0).unwrap();
        });
        println!("| counter, no attributes | {threads} | {sdk:.1} | {ours:.1} | {:.1}x |", sdk / ours);
    }
    for &threads in &THREAD_COUNTS {
        let (_provider, meter) = sdk_meter("threads");
        let shared = meter.u64_counter("sdk.threads.attrs").build();
        let attrs = Arc::new(attrs_sdk());
        let sdk = threaded(threads, 200_000, move || shared.add(1, &attrs[..]));
        let ours = threaded(threads, 1_000_000, move || {
            engine.metric_record_with(counter_instrument, 1.0, &OUR_ATTRS).unwrap();
        });
        println!("| counter, 5 attributes | {threads} | {sdk:.1} | {ours:.1} | {:.1}x |", sdk / ours);
    }
    for &threads in &THREAD_COUNTS {
        let (_tp, tracer) = sdk_tracer(Sampler::AlwaysOn);
        let drain = Drain::start(engine);
        let sdk = threaded(threads, 100_000, move || {
            let mut span = tracer.start("sdk.span");
            span.end();
        });
        let ours = threaded(threads, 200_000, move || {
            if let Ok(started) = engine.span_start(name_id, None) {
                let _ = engine.span_end(started.handle);
            }
        });
        drop(drain);
        println!("| sampled span | {threads} | {sdk:.1} | {ours:.1} | {:.1}x |", sdk / ours);
    }

    // ---- completeness ----
    println!("\n## Spans that actually arrived\n");
    println!("The throughput rows above are only fair if both sides keep the data. Each thread starts 200000 spans in each of the 5 runs, then waits for the pipeline to finish.\n");
    println!("| threads | started | SDK exported | SDK lost | ours popped | ours dropped (queue+slots) |\n| ---: | ---: | ---: | ---: | ---: | ---: |");
    for &threads in &[1usize, 4] {
        let per_thread = 200_000u64;
        let total = per_thread * threads as u64 * RUNS as u64;
        let exported = Arc::new(AtomicU64::new(0));
        let processor = BatchSpanProcessor::builder(NullExporter { exported: Arc::clone(&exported) }).build();
        let provider = SdkTracerProvider::builder().with_sampler(Sampler::AlwaysOn).with_span_processor(processor).build();
        let tracer = provider.tracer("completeness");
        threaded(threads, per_thread, move || {
            let mut span = tracer.start("sdk.span");
            span.end();
        });
        let _ = provider.shutdown();
        let sdk_exported = exported.load(Ordering::Relaxed).min(total);

        let local: &'static Engine = Box::leak(Box::new(Engine::new(Config {
            shards: 8,
            span_slots_per_shard: 1024,
            span_queue_per_shard: 16384,
            ..Config::default()
        }).unwrap()));
        local.start();
        let id = local.span_register_name("ours.span").unwrap();
        let drain = Drain::start(local);
        threaded(threads, per_thread, move || {
            if let Ok(started) = local.span_start(id, None) {
                let _ = local.span_end(started.handle);
            }
        });
        let popped = drain.finish();
        let stats = local.stats();
        println!(
            "| {threads} | {total} | {sdk_exported} | {} | {popped} | {} |",
            total - sdk_exported,
            stats.spans_dropped_full + stats.spans_dropped_queue
        );
    }

    // ---- series memory ----
    println!("\n## Memory for many attribute sets (counter)\n");
    println!("| distinct attribute sets | SDK live heap bytes | ours live heap bytes |\n| ---: | ---: | ---: |");
    for &sets in &[100usize, 1000] {
        let before = live_bytes();
        let (provider, meter) = sdk_meter("cardinality");
        let counter = meter.u64_counter("sdk.cardinality").build();
        for index in 0..sets {
            counter.add(1, &[KeyValue::new("id", index as i64)]);
        }
        let sdk_bytes = live_bytes() - before;
        drop(counter);
        drop(provider);
        let before = live_bytes();
        let local = Engine::new(Config { max_series: 2048, ..Config::default() }).unwrap();
        local.start();
        let instrument = local.metric_register_instrument("ours.cardinality", "1", Kind::Counter).unwrap();
        for index in 0..sets {
            let attr = [Attr { key: "id", value: AttrValue::Int(index as i64) }];
            local.metric_record_with(instrument, 1.0, &attr).unwrap();
        }
        let ours_bytes = live_bytes() - before;
        drop(local);
        println!("| {sets} | {sdk_bytes} | {ours_bytes} |");
    }
}
