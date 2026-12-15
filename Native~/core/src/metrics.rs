//! Metric storage: preregistered instruments, attribute sets interned into series, and sharded cells.
//!
//! The recording path takes a series id and a value. It reads one atomic count, one kind and one
//! cell, and it does not allocate or take an operating-system lock. A histogram update changes
//! several fields together, so each histogram cell has a one-word try-lock. It is contended only
//! by threads of the same shard and by the collector. A recorder that cannot take it within about
//! a microsecond drops the value and counts the drop.
//!
//! Every series owns one cell per shard. A thread writes the cell of its own shard, and each cell
//! sits on its own cache line. Collection swaps each cell back to zero, so every recorded value
//! lands in exactly one collected window (delta temporality). Nothing is shared between writers.

use std::collections::hash_map::RandomState;
use std::collections::HashMap;
use std::hash::{BuildHasher, Hasher};
use std::sync::atomic::{AtomicU32, AtomicU64, Ordering};
use std::sync::{Mutex, MutexGuard};

use crate::shard::Padded;
use crate::{ERR_ARGUMENT, ERR_FULL};

/// OpenTelemetry SDK default explicit histogram boundaries, the same as the managed buffer.
pub const HISTOGRAM_BOUNDS: [f64; 15] = [
    0.0, 5.0, 10.0, 25.0, 50.0, 75.0, 100.0, 250.0, 500.0, 750.0, 1000.0, 2500.0, 5000.0, 7500.0,
    10000.0,
];
pub const HISTOGRAM_BUCKETS: usize = HISTOGRAM_BOUNDS.len() + 1;

pub const MAX_ATTRIBUTE_LIMIT: usize = 32;
pub const MAX_RAW_ATTRIBUTES: usize = 64;
const MAX_NAME_BYTES: usize = 255;
const MAX_UNIT_BYTES: usize = 63;
const MAX_KEY_BYTES: usize = 256;
const MAX_VALUE_BYTES: usize = 4096;
/// Tries before a histogram record is dropped. About a microsecond.
const HISTOGRAM_SPINS: usize = 128;
/// Compare-and-swap attempts on one counter cell before the record is dropped and counted.
const SUM_ATTEMPTS: usize = 64;
/// Attempts to take the registry lock for a series that is new to a recording call.
const REGISTRY_SPINS: usize = 256;

pub const FLAG_SERIES_LIMIT: u32 = 1;
pub const FLAG_ATTRIBUTE_LIMIT: u32 = 2;

#[derive(Copy, Clone, Debug, PartialEq, Eq)]
#[repr(u32)]
pub enum Kind {
    Counter = 0,
    UpDownCounter = 1,
    Gauge = 2,
    Histogram = 3,
}

impl Kind {
    pub fn from_u32(value: u32) -> Option<Kind> {
        match value {
            0 => Some(Kind::Counter),
            1 => Some(Kind::UpDownCounter),
            2 => Some(Kind::Gauge),
            3 => Some(Kind::Histogram),
            _ => None,
        }
    }
}

#[derive(Copy, Clone, Debug, PartialEq)]
pub enum AttrValue<'a> {
    Str(&'a str),
    Int(i64),
    Double(f64),
    Bool(bool),
}

#[derive(Copy, Clone, Debug)]
pub struct Attr<'a> {
    pub key: &'a str,
    pub value: AttrValue<'a>,
}

const EMPTY_ATTR: Attr<'static> = Attr {
    key: "",
    value: AttrValue::Bool(false),
};

#[derive(Clone, Debug, PartialEq)]
pub enum OwnedValue {
    Str(String),
    Int(i64),
    Double(f64),
    Bool(bool),
}

#[derive(Clone, Debug, PartialEq)]
pub struct OwnedAttr {
    pub key: String,
    pub value: OwnedValue,
}

pub struct InstrumentInfo {
    pub name: String,
    pub unit: String,
    pub kind: Kind,
}

pub struct SeriesInfo {
    pub instrument: u32,
    pub attributes: Vec<OwnedAttr>,
}

struct Registry {
    instruments: Vec<InstrumentInfo>,
    by_name: HashMap<String, u32>,
    series: Vec<SeriesInfo>,
}

struct SumCell {
    /// Sum as `f64` bits for counters and up-down counters, or the latest value for a gauge.
    value: AtomicU64,
    /// Records since the last collection. A gauge uses it as the "has a value" flag.
    count: AtomicU64,
}

#[derive(Clone, Copy)]
struct HistState {
    count: u64,
    sum: f64,
    min: f64,
    max: f64,
    buckets: [u64; HISTOGRAM_BUCKETS],
}

/// A histogram cell. `lock` makes the multi-field update atomic with respect to collection and to
/// another thread that shares the shard. It is only ever tried, never waited on, by recorders.
struct HistCell {
    lock: AtomicU32,
    count: AtomicU64,
    sum: AtomicU64,
    min: AtomicU64,
    max: AtomicU64,
    buckets: [AtomicU64; HISTOGRAM_BUCKETS],
}

impl HistCell {
    fn new() -> HistCell {
        HistCell {
            lock: AtomicU32::new(0),
            count: AtomicU64::new(0),
            sum: AtomicU64::new(0),
            min: AtomicU64::new(0),
            max: AtomicU64::new(0),
            buckets: std::array::from_fn(|_| AtomicU64::new(0)),
        }
    }

    #[inline]
    fn try_lock(&self) -> bool {
        self.lock
            .compare_exchange(0, 1, Ordering::Acquire, Ordering::Relaxed)
            .is_ok()
    }

    #[inline]
    fn unlock(&self) {
        self.lock.store(0, Ordering::Release);
    }

    /// Waits for the cell. Only the collector and `reset` use this, and the holder never blocks,
    /// so the wait is a few nanoseconds unless the holder was descheduled.
    fn lock_blocking(&self) {
        while !self.try_lock() {
            std::thread::yield_now();
        }
    }

    /// Adds one value. The caller holds the lock.
    fn apply(&self, value: f64) -> Result<(), i32> {
        let sum = f64::from_bits(self.sum.load(Ordering::Relaxed)) + value;
        if !sum.is_finite() {
            return Err(ERR_ARGUMENT);
        }
        let count = self.count.load(Ordering::Relaxed);
        if count == 0 {
            self.min.store(value.to_bits(), Ordering::Relaxed);
            self.max.store(value.to_bits(), Ordering::Relaxed);
        } else {
            let min = f64::from_bits(self.min.load(Ordering::Relaxed)).min(value);
            let max = f64::from_bits(self.max.load(Ordering::Relaxed)).max(value);
            self.min.store(min.to_bits(), Ordering::Relaxed);
            self.max.store(max.to_bits(), Ordering::Relaxed);
        }
        self.sum.store(sum.to_bits(), Ordering::Relaxed);
        self.count.store(count + 1, Ordering::Relaxed);
        let mut bucket = 0;
        while bucket < HISTOGRAM_BOUNDS.len() && value > HISTOGRAM_BOUNDS[bucket] {
            bucket += 1;
        }
        let slot = &self.buckets[bucket];
        slot.store(slot.load(Ordering::Relaxed) + 1, Ordering::Relaxed);
        Ok(())
    }

    /// Returns the contents and zeroes them. The caller holds the lock.
    fn take(&self) -> HistState {
        let mut state = EMPTY_HISTOGRAM;
        state.count = self.count.swap(0, Ordering::Relaxed);
        state.sum = f64::from_bits(self.sum.swap(0, Ordering::Relaxed));
        state.min = f64::from_bits(self.min.swap(0, Ordering::Relaxed));
        state.max = f64::from_bits(self.max.swap(0, Ordering::Relaxed));
        for (target, source) in state.buckets.iter_mut().zip(self.buckets.iter()) {
            *target = source.swap(0, Ordering::Relaxed);
        }
        state
    }
}

const EMPTY_HISTOGRAM: HistState = HistState {
    count: 0,
    sum: 0.0,
    min: 0.0,
    max: 0.0,
    buckets: [0; HISTOGRAM_BUCKETS],
};

/// One collected data point. Histogram buckets are read separately by `bucket_index`.
#[derive(Clone, Copy, Debug)]
pub struct Point {
    pub series: u32,
    pub kind: Kind,
    pub count: u64,
    pub sum: f64,
    pub min: f64,
    pub max: f64,
    pub bucket_index: u32,
}

#[derive(Clone, Copy, Debug, Default)]
pub struct CollectInfo {
    pub start_unix_nanos: u64,
    pub end_unix_nanos: u64,
    pub points: u32,
    pub flags: u32,
}

struct Snapshot {
    points: Vec<Point>,
    buckets: Vec<[u64; HISTOGRAM_BUCKETS]>,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct MetricsConfig {
    pub shards: usize,
    pub max_series: usize,
    pub max_histogram_series: usize,
    pub max_attributes: usize,
}

pub struct Metrics {
    shards: usize,
    max_series: usize,
    max_histograms: usize,
    max_attributes: usize,
    series_count: AtomicU32,
    kinds: Box<[AtomicU32]>,
    hist_index: Box<[AtomicU32]>,
    hash_a: Box<[AtomicU64]>,
    hash_b: Box<[AtomicU64]>,
    table: Box<[AtomicU32]>,
    table_mask: usize,
    sums: Box<[Padded<SumCell>]>,
    hists: Box<[Padded<HistCell>]>,
    histogram_drops: AtomicU64,
    metric_drops: AtomicU64,
    registry: Mutex<Registry>,
    hasher_a: RandomState,
    hasher_b: RandomState,
    limits_reported: AtomicU32,
    limits_pending: AtomicU32,
    window_start: AtomicU64,
    snapshot: Mutex<Snapshot>,
}

impl Metrics {
    pub fn new(config: MetricsConfig, now_unix_nanos: u64) -> Metrics {
        let shards = config.shards;
        debug_assert!(shards.is_power_of_two());
        let table_len = (config.max_series * 4).next_power_of_two();
        Metrics {
            shards,
            max_series: config.max_series,
            max_histograms: config.max_histogram_series,
            max_attributes: config.max_attributes.clamp(1, MAX_ATTRIBUTE_LIMIT),
            series_count: AtomicU32::new(0),
            kinds: atomic_u32_array(config.max_series),
            hist_index: atomic_u32_array(config.max_series),
            hash_a: atomic_u64_array(config.max_series),
            hash_b: atomic_u64_array(config.max_series),
            table: atomic_u32_array(table_len),
            table_mask: table_len - 1,
            sums: (0..config.max_series * shards)
                .map(|_| {
                    Padded(SumCell {
                        value: AtomicU64::new(0),
                        count: AtomicU64::new(0),
                    })
                })
                .collect::<Vec<_>>()
                .into_boxed_slice(),
            hists: (0..config.max_histogram_series * shards)
                .map(|_| Padded(HistCell::new()))
                .collect::<Vec<_>>()
                .into_boxed_slice(),
            histogram_drops: AtomicU64::new(0),
            metric_drops: AtomicU64::new(0),
            registry: Mutex::new(Registry {
                instruments: Vec::new(),
                by_name: HashMap::new(),
                series: Vec::new(),
            }),
            hasher_a: RandomState::new(),
            hasher_b: RandomState::new(),
            limits_reported: AtomicU32::new(0),
            limits_pending: AtomicU32::new(0),
            window_start: AtomicU64::new(now_unix_nanos),
            snapshot: Mutex::new(Snapshot {
                points: Vec::with_capacity(config.max_series),
                buckets: Vec::with_capacity(config.max_histogram_series),
            }),
        }
    }

    /// Bytes reserved for cells, tables and the snapshot. Registration data is extra and bounded
    /// by the series limit.
    pub fn memory_bytes(config: &MetricsConfig) -> usize {
        let table_len = (config.max_series * 4).next_power_of_two();
        config.max_series * config.shards * std::mem::size_of::<Padded<SumCell>>()
            + config.max_histogram_series
                * config.shards
                * std::mem::size_of::<Padded<HistCell>>()
            + table_len * 4
            + config.max_series * (4 + 4 + 8 + 8)
            + config.max_series * std::mem::size_of::<Point>()
            + config.max_histogram_series * HISTOGRAM_BUCKETS * 8
    }

    /// Forgets every instrument, series and value. Previous ids stop resolving.
    pub fn reset(&self, now_unix_nanos: u64) {
        let mut registry = lock(&self.registry);
        self.series_count.store(0, Ordering::Release);
        for entry in self.table.iter() {
            entry.store(0, Ordering::Relaxed);
        }
        for kind in self.kinds.iter() {
            kind.store(0, Ordering::Relaxed);
        }
        for cell in self.sums.iter() {
            cell.0.value.store(0, Ordering::Relaxed);
            cell.0.count.store(0, Ordering::Relaxed);
        }
        for cell in self.hists.iter() {
            cell.0.lock_blocking();
            cell.0.take();
            cell.0.unlock();
        }
        self.histogram_drops.store(0, Ordering::Relaxed);
        self.metric_drops.store(0, Ordering::Relaxed);
        registry.instruments.clear();
        registry.by_name.clear();
        registry.series.clear();
        self.limits_reported.store(0, Ordering::Relaxed);
        self.limits_pending.store(0, Ordering::Relaxed);
        self.window_start.store(now_unix_nanos, Ordering::Relaxed);
        let mut snapshot = lock(&self.snapshot);
        snapshot.points.clear();
        snapshot.buckets.clear();
    }

    pub fn series_count(&self) -> u32 {
        self.series_count.load(Ordering::Acquire)
    }

    // ---- registration (cold) -------------------------------------------------------------

    /// Registers an instrument, or returns the id of an identical one.
    /// The same name with another kind or unit is rejected.
    pub fn register_instrument(&self, name: &str, unit: &str, kind: Kind) -> Result<u32, i32> {
        let name = truncate(name.trim(), MAX_NAME_BYTES);
        if name.is_empty() {
            return Err(ERR_ARGUMENT);
        }
        let unit = truncate(unit.trim(), MAX_UNIT_BYTES);
        let mut registry = lock(&self.registry);
        if let Some(&id) = registry.by_name.get(name) {
            let existing = &registry.instruments[(id - 1) as usize];
            return if existing.kind == kind && existing.unit == unit {
                Ok(id)
            } else {
                Err(ERR_ARGUMENT)
            };
        }
        if registry.instruments.len() >= self.max_series {
            self.note_limit(FLAG_SERIES_LIMIT);
            return Err(ERR_FULL);
        }
        registry.instruments.push(InstrumentInfo {
            name: name.to_owned(),
            unit: unit.to_owned(),
            kind,
        });
        let id = registry.instruments.len() as u32;
        registry.by_name.insert(name.to_owned(), id);
        Ok(id)
    }

    /// Returns the series for an attribute set, creating it when it is new.
    /// Lookup of an existing series does not allocate and does not lock.
    pub fn series_for(&self, instrument: u32, attributes: &[Attr<'_>]) -> Result<u32, i32> {
        if attributes.len() > MAX_RAW_ATTRIBUTES {
            return Err(ERR_ARGUMENT);
        }
        let prepared = self.prepare(attributes);
        if prepared.limit_hit {
            self.note_limit(FLAG_ATTRIBUTE_LIMIT);
        }
        let items = &prepared.items[..prepared.len];
        let (hash_a, hash_b) = self.hash_series(instrument, items);
        if let Some(id) = self.lookup(hash_a, hash_b) {
            return Ok(id);
        }
        self.insert_series(instrument, items, hash_a, hash_b, false)
    }

    /// Records into the series of an attribute set, creating the series when it is new.
    ///
    /// A value the instrument would reject never creates a series and never sets the attribute
    /// limit flag, so bad input cannot use up the cardinality budget. This is the order the
    /// managed buffer follows.
    pub fn record_with(
        &self,
        instrument: u32,
        value: f64,
        attributes: &[Attr<'_>],
        shard: usize,
    ) -> Result<(), i32> {
        if attributes.len() > MAX_RAW_ATTRIBUTES {
            return Err(ERR_ARGUMENT);
        }
        let prepared = self.prepare(attributes);
        let items = &prepared.items[..prepared.len];
        let (hash_a, hash_b) = self.hash_series(instrument, items);
        let series = match self.lookup(hash_a, hash_b) {
            Some(id) => {
                self.record(id, value, shard)?;
                if prepared.limit_hit {
                    self.note_limit(FLAG_ATTRIBUTE_LIMIT);
                }
                return Ok(());
            }
            None => {
                let kind = self.instrument_kind(instrument)?;
                if !value_accepted(kind, value) {
                    return Err(ERR_ARGUMENT);
                }
                // The managed buffer reports the attribute limit before it looks at the series limit.
                if prepared.limit_hit {
                    self.note_limit(FLAG_ATTRIBUTE_LIMIT);
                }
                self.insert_series(instrument, items, hash_a, hash_b, true)?
            }
        };
        self.record(series, value, shard)
    }

    /// Kind of an instrument for a recording call. It waits for the registry a bounded time.
    fn instrument_kind(&self, instrument: u32) -> Result<Kind, i32> {
        let registry = self.lock_registry_bounded().ok_or(ERR_FULL)?;
        registry
            .instruments
            .get((instrument as usize).wrapping_sub(1))
            .map(|info| info.kind)
            .ok_or(ERR_ARGUMENT)
    }

    /// Takes the registry lock without waiting longer than `REGISTRY_SPINS` attempts. Recording
    /// calls use this so a thread that holds the lock and is descheduled cannot stall a producer.
    /// A failure is counted as a dropped record.
    fn lock_registry_bounded(&self) -> Option<MutexGuard<'_, Registry>> {
        for _ in 0..REGISTRY_SPINS {
            match self.registry.try_lock() {
                Ok(guard) => return Some(guard),
                Err(std::sync::TryLockError::Poisoned(poisoned)) => return Some(poisoned.into_inner()),
                Err(std::sync::TryLockError::WouldBlock) => std::hint::spin_loop(),
            }
        }
        self.metric_drops.fetch_add(1, Ordering::Relaxed);
        None
    }

    /// Registers an instrument and its attribute-free series in one step.
    pub fn register_plain(&self, name: &str, unit: &str, kind: Kind) -> Result<u32, i32> {
        let instrument = self.register_instrument(name, unit, kind)?;
        self.series_for(instrument, &[])
    }

    fn insert_series(
        &self,
        instrument: u32,
        items: &[Attr<'_>],
        hash_a: u64,
        hash_b: u64,
        bounded: bool,
    ) -> Result<u32, i32> {
        let mut registry = if bounded {
            self.lock_registry_bounded().ok_or(ERR_FULL)?
        } else {
            lock(&self.registry)
        };
        if let Some(id) = self.lookup(hash_a, hash_b) {
            return Ok(id);
        }
        let kind = match registry.instruments.get((instrument as usize).wrapping_sub(1)) {
            Some(info) => info.kind,
            None => return Err(ERR_ARGUMENT),
        };
        let index = registry.series.len();
        if index >= self.max_series {
            self.note_limit(FLAG_SERIES_LIMIT);
            return Err(ERR_FULL);
        }
        let mut hist = 0u32;
        if kind == Kind::Histogram {
            let used = registry
                .series
                .iter()
                .filter(|info| {
                    registry.instruments[(info.instrument - 1) as usize].kind == Kind::Histogram
                })
                .count();
            if used >= self.max_histograms {
                self.note_limit(FLAG_SERIES_LIMIT);
                return Err(ERR_FULL);
            }
            hist = used as u32;
        }
        registry.series.push(SeriesInfo {
            instrument,
            attributes: items.iter().map(to_owned_attr).collect(),
        });
        self.hash_a[index].store(hash_a, Ordering::Relaxed);
        self.hash_b[index].store(hash_b, Ordering::Relaxed);
        self.hist_index[index].store(hist, Ordering::Relaxed);
        self.kinds[index].store(kind as u32 + 1, Ordering::Relaxed);
        let mut position = (hash_a as usize) & self.table_mask;
        while self.table[position].load(Ordering::Relaxed) != 0 {
            position = (position + 1) & self.table_mask;
        }
        self.table[position].store(index as u32 + 1, Ordering::Release);
        self.series_count.store(index as u32 + 1, Ordering::Release);
        Ok(index as u32 + 1)
    }

    fn lookup(&self, hash_a: u64, hash_b: u64) -> Option<u32> {
        let mut position = (hash_a as usize) & self.table_mask;
        // The table always keeps empty entries, so this ends.
        loop {
            let entry = self.table[position].load(Ordering::Acquire);
            if entry == 0 {
                return None;
            }
            let index = (entry - 1) as usize;
            if self.hash_a[index].load(Ordering::Relaxed) == hash_a
                && self.hash_b[index].load(Ordering::Relaxed) == hash_b
            {
                return Some(entry);
            }
            position = (position + 1) & self.table_mask;
        }
    }

    fn note_limit(&self, flag: u32) {
        // A limit is reported once for the life of the buffer, like the managed implementation.
        let previous = self.limits_reported.fetch_or(flag, Ordering::Relaxed);
        if previous & flag == 0 {
            self.limits_pending.fetch_or(flag, Ordering::Relaxed);
        }
    }

    /// Keeps valid attributes, lets a later duplicate key win, keeps the first `max_attributes`
    /// distinct keys, then sorts by key.
    fn prepare<'a>(&self, source: &[Attr<'a>]) -> Prepared<'a> {
        let mut prepared = Prepared {
            items: [EMPTY_ATTR; MAX_ATTRIBUTE_LIMIT],
            len: 0,
            limit_hit: false,
        };
        for attr in source {
            let key = truncate(attr.key.trim(), MAX_KEY_BYTES);
            if key.is_empty() {
                continue;
            }
            let value = match attr.value {
                AttrValue::Str(text) => AttrValue::Str(truncate(text, MAX_VALUE_BYTES)),
                AttrValue::Double(number) => {
                    if !number.is_finite() {
                        continue;
                    }
                    AttrValue::Double(number)
                }
                other => other,
            };
            let mut existing = None;
            for index in 0..prepared.len {
                if prepared.items[index].key == key {
                    existing = Some(index);
                    break;
                }
            }
            match existing {
                Some(index) => prepared.items[index] = Attr { key, value },
                None if prepared.len < self.max_attributes => {
                    prepared.items[prepared.len] = Attr { key, value };
                    prepared.len += 1;
                }
                None => prepared.limit_hit = true,
            }
        }
        // Insertion sort over at most 32 items. Sorting makes the order of the caller irrelevant.
        for left in 1..prepared.len {
            let current = prepared.items[left];
            let mut right = left;
            while right > 0 && prepared.items[right - 1].key > current.key {
                prepared.items[right] = prepared.items[right - 1];
                right -= 1;
            }
            prepared.items[right] = current;
        }
        prepared
    }

    fn hash_series(&self, instrument: u32, items: &[Attr<'_>]) -> (u64, u64) {
        let mut first = self.hasher_a.build_hasher();
        let mut second = self.hasher_b.build_hasher();
        feed(&mut first, instrument, items);
        feed(&mut second, instrument, items);
        (first.finish(), second.finish())
    }

    // ---- recording (hot) -----------------------------------------------------------------

    /// Records `value` into `series` using the cell of `shard`.
    #[inline]
    pub fn record(&self, series: u32, value: f64, shard: usize) -> Result<(), i32> {
        if series == 0 || series > self.series_count.load(Ordering::Acquire) {
            return Err(ERR_ARGUMENT);
        }
        let index = (series - 1) as usize;
        match self.kinds[index].load(Ordering::Relaxed) {
            1 => {
                if !(value.is_finite() && value > 0.0) {
                    return Err(ERR_ARGUMENT);
                }
                self.add_sum(index, value, shard)
            }
            2 => {
                if !value.is_finite() {
                    return Err(ERR_ARGUMENT);
                }
                self.add_sum(index, value, shard)
            }
            3 => {
                if !value.is_finite() {
                    return Err(ERR_ARGUMENT);
                }
                self.set_gauge(index, value);
                Ok(())
            }
            4 => {
                if !value.is_finite() {
                    return Err(ERR_ARGUMENT);
                }
                self.record_histogram(index, value, shard)
            }
            _ => Err(ERR_ARGUMENT),
        }
    }

    /// The kind of a registered series.
    #[inline]
    pub fn kind_of(&self, series: u32) -> Option<Kind> {
        if series == 0 || series > self.series_count.load(Ordering::Acquire) {
            return None;
        }
        Kind::from_u32(self.kinds[(series - 1) as usize].load(Ordering::Relaxed).wrapping_sub(1))
    }

    #[inline]
    fn add_sum(&self, index: usize, delta: f64, shard: usize) -> Result<(), i32> {
        let cell = &self.sums[index * self.shards + shard].0;
        let mut current = cell.value.load(Ordering::Relaxed);
        for _ in 0..SUM_ATTEMPTS {
            let next = f64::from_bits(current) + delta;
            if !next.is_finite() {
                return Err(ERR_ARGUMENT);
            }
            match cell.value.compare_exchange_weak(
                current,
                next.to_bits(),
                Ordering::Relaxed,
                Ordering::Relaxed,
            ) {
                Ok(_) => {
                    cell.count.fetch_add(1, Ordering::Relaxed);
                    return Ok(());
                }
                Err(observed) => current = observed,
            }
        }
        // Threads that share this shard's cell kept winning. Drop the value and count it.
        self.metric_drops.fetch_add(1, Ordering::Relaxed);
        Err(ERR_FULL)
    }

    #[inline]
    fn set_gauge(&self, index: usize, value: f64) {
        // Only the latest value matters, so a gauge keeps one cell for all threads.
        let cell = &self.sums[index * self.shards].0;
        cell.value.store(value.to_bits(), Ordering::Relaxed);
        cell.count.store(1, Ordering::Release);
    }

    fn record_histogram(&self, index: usize, value: f64, shard: usize) -> Result<(), i32> {
        // Only the threads of this shard and the collector ever touch the home cell, and they
        // hold it for a few nanoseconds. Another shard's cell is never touched, because probing
        // it would pull its cache line away from the thread that owns it.
        let cell = &self.hists[self.hist_index[index].load(Ordering::Relaxed) as usize * self.shards + shard].0;
        for _ in 0..HISTOGRAM_SPINS {
            if cell.try_lock() {
                let result = cell.apply(value);
                cell.unlock();
                return result;
            }
            std::hint::spin_loop();
        }
        // The holder is probably descheduled. Dropping one measurement and counting it is better
        // than stalling a game thread.
        self.histogram_drops.fetch_add(1, Ordering::Relaxed);
        Err(ERR_FULL)
    }

    /// Histogram records dropped because every cell of the series was busy.
    pub fn histogram_drops(&self) -> u64 {
        self.histogram_drops.load(Ordering::Relaxed)
    }

    /// Counter, up/down, and dynamic-series records dropped because a bounded retry ran out.
    pub fn metric_drops(&self) -> u64 {
        self.metric_drops.load(Ordering::Relaxed)
    }

    // ---- reading -------------------------------------------------------------------------

    /// Pending sum and record count of a sum series without resetting it.
    pub fn peek_sum(&self, series: u32) -> Option<(f64, u64)> {
        match self.kind_of(series)? {
            Kind::Histogram => None,
            Kind::Gauge => {
                let cell = &self.sums[(series - 1) as usize * self.shards].0;
                Some((
                    f64::from_bits(cell.value.load(Ordering::Relaxed)),
                    cell.count.load(Ordering::Relaxed),
                ))
            }
            _ => {
                let base = (series - 1) as usize * self.shards;
                let mut sum = 0.0;
                let mut count = 0;
                for cell in &self.sums[base..base + self.shards] {
                    sum += f64::from_bits(cell.0.value.load(Ordering::Relaxed));
                    count += cell.0.count.load(Ordering::Relaxed);
                }
                Some((sum, count))
            }
        }
    }

    /// Writes each shard's pending record count of a series into `out`. Returns the number written.
    pub fn shard_counts(&self, series: u32, out: &mut [u64]) -> usize {
        match self.kind_of(series) {
            None | Some(Kind::Histogram) => 0,
            Some(_) => {
                let base = (series - 1) as usize * self.shards;
                let written = out.len().min(self.shards);
                for (slot, cell) in out[..written].iter_mut().zip(&self.sums[base..]) {
                    *slot = cell.0.count.load(Ordering::Relaxed);
                }
                written
            }
        }
    }

    /// Takes every pending value, resets it, and stores the result as the current snapshot.
    pub fn collect(&self, now_unix_nanos: u64) -> CollectInfo {
        let mut snapshot = lock(&self.snapshot);
        snapshot.points.clear();
        snapshot.buckets.clear();
        let count = self.series_count.load(Ordering::Acquire) as usize;
        for index in 0..count {
            let kind = match Kind::from_u32(self.kinds[index].load(Ordering::Relaxed).wrapping_sub(1)) {
                Some(kind) => kind,
                None => continue,
            };
            let series = index as u32 + 1;
            match kind {
                Kind::Counter | Kind::UpDownCounter => {
                    let base = index * self.shards;
                    let mut sum = 0.0;
                    let mut records = 0u64;
                    for cell in &self.sums[base..base + self.shards] {
                        records += cell.0.count.swap(0, Ordering::Relaxed);
                        sum += f64::from_bits(cell.0.value.swap(0, Ordering::Relaxed));
                    }
                    if records > 0 || sum != 0.0 {
                        snapshot.points.push(Point {
                            series,
                            kind,
                            count: records,
                            sum,
                            min: 0.0,
                            max: 0.0,
                            bucket_index: u32::MAX,
                        });
                    }
                }
                Kind::Gauge => {
                    let cell = &self.sums[index * self.shards].0;
                    if cell.count.swap(0, Ordering::Acquire) != 0 {
                        snapshot.points.push(Point {
                            series,
                            kind,
                            count: 1,
                            sum: f64::from_bits(cell.value.load(Ordering::Relaxed)),
                            min: 0.0,
                            max: 0.0,
                            bucket_index: u32::MAX,
                        });
                    }
                }
                Kind::Histogram => {
                    let base = self.hist_index[index].load(Ordering::Relaxed) as usize * self.shards;
                    let mut merged = EMPTY_HISTOGRAM;
                    for cell in &self.hists[base..base + self.shards] {
                        cell.0.lock_blocking();
                        let taken = cell.0.take();
                        cell.0.unlock();
                        merge_histogram(&mut merged, &taken);
                    }
                    if merged.count > 0 {
                        let bucket_index = snapshot.buckets.len() as u32;
                        snapshot.buckets.push(merged.buckets);
                        snapshot.points.push(Point {
                            series,
                            kind,
                            count: merged.count,
                            sum: merged.sum,
                            min: merged.min,
                            max: merged.max,
                            bucket_index,
                        });
                    }
                }
            }
        }
        let start = self.window_start.swap(now_unix_nanos, Ordering::Relaxed);
        CollectInfo {
            start_unix_nanos: start,
            end_unix_nanos: now_unix_nanos,
            points: snapshot.points.len() as u32,
            flags: self.limits_pending.swap(0, Ordering::Relaxed),
        }
    }

    /// A point of the current snapshot.
    pub fn point(&self, index: usize) -> Option<Point> {
        lock(&self.snapshot).points.get(index).copied()
    }

    /// Bucket counts of a histogram point of the current snapshot.
    pub fn buckets(&self, bucket_index: u32) -> Option<[u64; HISTOGRAM_BUCKETS]> {
        lock(&self.snapshot).buckets.get(bucket_index as usize).copied()
    }

    /// Registration details of a series, for tests and the future exporter.
    pub fn series_info(&self, series: u32) -> Option<(String, String, Kind, Vec<OwnedAttr>)> {
        let registry = lock(&self.registry);
        let info = registry.series.get((series as usize).wrapping_sub(1))?;
        let instrument = &registry.instruments[(info.instrument - 1) as usize];
        Some((
            instrument.name.clone(),
            instrument.unit.clone(),
            instrument.kind,
            info.attributes.clone(),
        ))
    }
}

struct Prepared<'a> {
    items: [Attr<'a>; MAX_ATTRIBUTE_LIMIT],
    len: usize,
    limit_hit: bool,
}

/// Whether an instrument of `kind` accepts `value`.
fn value_accepted(kind: Kind, value: f64) -> bool {
    match kind {
        Kind::Counter => value.is_finite() && value > 0.0,
        _ => value.is_finite(),
    }
}

fn merge_histogram(into: &mut HistState, from: &HistState) {
    if from.count == 0 {
        return;
    }
    if into.count == 0 {
        into.min = from.min;
        into.max = from.max;
    } else {
        into.min = into.min.min(from.min);
        into.max = into.max.max(from.max);
    }
    into.count += from.count;
    into.sum += from.sum;
    for (target, source) in into.buckets.iter_mut().zip(from.buckets.iter()) {
        *target += *source;
    }
}

fn feed<H: Hasher>(hasher: &mut H, instrument: u32, items: &[Attr<'_>]) {
    hasher.write_u32(instrument);
    hasher.write_usize(items.len());
    for item in items {
        hasher.write_usize(item.key.len());
        hasher.write(item.key.as_bytes());
        match item.value {
            AttrValue::Str(text) => {
                hasher.write_u8(0);
                hasher.write_usize(text.len());
                hasher.write(text.as_bytes());
            }
            AttrValue::Int(number) => {
                hasher.write_u8(1);
                hasher.write_i64(number);
            }
            AttrValue::Double(number) => {
                hasher.write_u8(2);
                hasher.write_u64(number.to_bits());
            }
            AttrValue::Bool(flag) => {
                hasher.write_u8(3);
                hasher.write_u8(flag as u8);
            }
        }
    }
}

fn to_owned_attr(attr: &Attr<'_>) -> OwnedAttr {
    OwnedAttr {
        key: attr.key.to_owned(),
        value: match attr.value {
            AttrValue::Str(text) => OwnedValue::Str(text.to_owned()),
            AttrValue::Int(number) => OwnedValue::Int(number),
            AttrValue::Double(number) => OwnedValue::Double(number),
            AttrValue::Bool(flag) => OwnedValue::Bool(flag),
        },
    }
}

/// Cuts `text` to at most `max` bytes on a character boundary.
pub fn truncate(text: &str, max: usize) -> &str {
    if text.len() <= max {
        return text;
    }
    let mut end = max;
    while !text.is_char_boundary(end) {
        end -= 1;
    }
    &text[..end]
}

fn lock<T>(mutex: &Mutex<T>) -> MutexGuard<'_, T> {
    mutex.lock().unwrap_or_else(|poisoned| poisoned.into_inner())
}

fn atomic_u32_array(len: usize) -> Box<[AtomicU32]> {
    (0..len).map(|_| AtomicU32::new(0)).collect::<Vec<_>>().into_boxed_slice()
}

fn atomic_u64_array(len: usize) -> Box<[AtomicU64]> {
    (0..len).map(|_| AtomicU64::new(0)).collect::<Vec<_>>().into_boxed_slice()
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::alloc::thread_allocation_count;
    use std::sync::Arc;

    fn config(shards: usize) -> MetricsConfig {
        MetricsConfig {
            shards,
            max_series: 64,
            max_histogram_series: 8,
            max_attributes: 4,
        }
    }

    fn metrics(shards: usize) -> Metrics {
        Metrics::new(config(shards), 1)
    }

    fn s(key: &'static str, value: &'static str) -> Attr<'static> {
        Attr { key, value: AttrValue::Str(value) }
    }

    #[test]
    fn counter_sums_across_shards_and_resets_on_collect() {
        let m = metrics(4);
        let id = m.register_plain("c", "{x}", Kind::Counter).unwrap();
        for shard in 0..4 {
            m.record(id, 1.5, shard).unwrap();
        }
        assert_eq!(m.peek_sum(id), Some((6.0, 4)));
        let info = m.collect(10);
        assert_eq!(info.points, 1);
        let point = m.point(0).unwrap();
        assert_eq!((point.sum, point.count), (6.0, 4));
        assert_eq!(m.collect(20).points, 0);
        assert_eq!(m.peek_sum(id), Some((0.0, 0)));
    }

    #[test]
    fn window_bounds_chain_between_collections() {
        let m = metrics(1);
        let a = m.collect(100);
        let b = m.collect(250);
        assert_eq!((a.start_unix_nanos, a.end_unix_nanos), (1, 100));
        assert_eq!((b.start_unix_nanos, b.end_unix_nanos), (100, 250));
    }

    #[test]
    fn rejects_bad_values_by_kind() {
        let m = metrics(1);
        let counter = m.register_plain("c", "", Kind::Counter).unwrap();
        let updown = m.register_plain("u", "", Kind::UpDownCounter).unwrap();
        let gauge = m.register_plain("g", "", Kind::Gauge).unwrap();
        let hist = m.register_plain("h", "", Kind::Histogram).unwrap();
        for bad in [0.0, -1.0, f64::NAN, f64::INFINITY] {
            assert_eq!(m.record(counter, bad, 0), Err(ERR_ARGUMENT), "{bad}");
        }
        assert_eq!(m.record(updown, -2.0, 0), Ok(()));
        assert_eq!(m.record(updown, f64::NAN, 0), Err(ERR_ARGUMENT));
        assert_eq!(m.record(gauge, f64::INFINITY, 0), Err(ERR_ARGUMENT));
        assert_eq!(m.record(hist, f64::NAN, 0), Err(ERR_ARGUMENT));
        assert_eq!(m.record(0, 1.0, 0), Err(ERR_ARGUMENT));
        assert_eq!(m.record(99, 1.0, 0), Err(ERR_ARGUMENT));
    }

    #[test]
    fn sum_that_would_overflow_is_dropped() {
        let m = metrics(1);
        let id = m.register_plain("c", "", Kind::UpDownCounter).unwrap();
        m.record(id, f64::MAX, 0).unwrap();
        assert_eq!(m.record(id, f64::MAX, 0), Err(ERR_ARGUMENT));
        assert_eq!(m.peek_sum(id), Some((f64::MAX, 1)));
    }

    #[test]
    fn updown_counter_with_zero_net_is_still_reported() {
        let m = metrics(2);
        let id = m.register_plain("u", "", Kind::UpDownCounter).unwrap();
        m.record(id, 3.0, 0).unwrap();
        m.record(id, -3.0, 1).unwrap();
        m.collect(5);
        let point = m.point(0).unwrap();
        assert_eq!((point.sum, point.count), (0.0, 2));
    }

    #[test]
    fn gauge_reports_only_the_latest_value_once() {
        let m = metrics(2);
        let id = m.register_plain("g", "", Kind::Gauge).unwrap();
        m.record(id, 1.0, 0).unwrap();
        m.record(id, 7.0, 1).unwrap();
        assert_eq!(m.collect(5).points, 1);
        assert_eq!(m.point(0).unwrap().sum, 7.0);
        assert_eq!(m.collect(6).points, 0);
    }

    #[test]
    fn histogram_matches_the_default_buckets() {
        let m = metrics(4);
        let id = m.register_plain("h", "ms", Kind::Histogram).unwrap();
        for (shard, value) in [0.0, 3.0, 5.0, 12.0, 20_000.0, -1.0].into_iter().enumerate() {
            m.record(id, value, shard % 4).unwrap();
        }
        m.collect(9);
        let point = m.point(0).unwrap();
        assert_eq!(point.count, 6);
        assert_eq!(point.sum, 0.0 + 3.0 + 5.0 + 12.0 + 20_000.0 - 1.0);
        assert_eq!((point.min, point.max), (-1.0, 20_000.0));
        let buckets = m.buckets(point.bucket_index).unwrap();
        // -1 and 0 fall in (-inf, 0]; 3 and 5 in (0, 5]; 12 in (10, 25]; 20000 overflows.
        assert_eq!(buckets[0], 2);
        assert_eq!(buckets[1], 2);
        assert_eq!(buckets[3], 1);
        assert_eq!(buckets[HISTOGRAM_BUCKETS - 1], 1);
        assert_eq!(buckets.iter().sum::<u64>(), point.count);
    }

    #[test]
    fn attribute_sets_become_series_regardless_of_order_and_repeat() {
        let m = metrics(1);
        let instrument = m.register_instrument("requests", "1", Kind::Counter).unwrap();
        let a = m.series_for(instrument, &[s("b", "2"), s("a", "1")]).unwrap();
        let b = m.series_for(instrument, &[s("a", "1"), s("b", "2")]).unwrap();
        let c = m.series_for(instrument, &[s("a", "1"), s("b", "3")]).unwrap();
        let plain = m.series_for(instrument, &[]).unwrap();
        assert_eq!(a, b);
        assert_ne!(a, c);
        assert_ne!(a, plain);
        let (_, _, _, attributes) = m.series_info(a).unwrap();
        assert_eq!(attributes[0].key, "a");
        assert_eq!(attributes[1].key, "b");
    }

    #[test]
    fn attribute_value_types_are_distinct() {
        let m = metrics(1);
        let i = m.register_instrument("t", "", Kind::Counter).unwrap();
        let text = m.series_for(i, &[s("k", "1")]).unwrap();
        let int = m.series_for(i, &[Attr { key: "k", value: AttrValue::Int(1) }]).unwrap();
        let double = m.series_for(i, &[Attr { key: "k", value: AttrValue::Double(1.0) }]).unwrap();
        let flag = m.series_for(i, &[Attr { key: "k", value: AttrValue::Bool(true) }]).unwrap();
        let ids = [text, int, double, flag];
        for (left, a) in ids.iter().enumerate() {
            for b in &ids[left + 1..] {
                assert_ne!(a, b);
            }
        }
    }

    #[test]
    fn attribute_rules_match_the_managed_buffer() {
        let m = metrics(1);
        let i = m.register_instrument("t", "", Kind::Counter).unwrap();
        // Invalid entries are skipped, a later duplicate key wins, whitespace is trimmed.
        let a = m
            .series_for(
                i,
                &[
                    s("  ", "ignored"),
                    s("k", "old"),
                    Attr { key: "n", value: AttrValue::Double(f64::NAN) },
                    s(" k ", "new"),
                ],
            )
            .unwrap();
        let (_, _, _, attributes) = m.series_info(a).unwrap();
        assert_eq!(
            attributes,
            vec![OwnedAttr { key: "k".into(), value: OwnedValue::Str("new".into()) }]
        );
        // More than max_attributes distinct keys keeps the first four in source order and flags it.
        let b = m
            .series_for(i, &[s("e", "1"), s("d", "1"), s("c", "1"), s("b", "1"), s("a", "1")])
            .unwrap();
        let (_, _, _, attributes) = m.series_info(b).unwrap();
        let keys: Vec<&str> = attributes.iter().map(|a| a.key.as_str()).collect();
        assert_eq!(keys, ["b", "c", "d", "e"]);
        assert_eq!(m.collect(2).flags & FLAG_ATTRIBUTE_LIMIT, FLAG_ATTRIBUTE_LIMIT);
        // The flag is reported once.
        m.series_for(i, &[s("e", "2"), s("d", "1"), s("c", "1"), s("b", "1"), s("a", "1")]).unwrap();
        assert_eq!(m.collect(3).flags & FLAG_ATTRIBUTE_LIMIT, 0);
    }

    #[test]
    fn long_keys_and_values_are_cut_on_character_boundaries() {
        let m = metrics(1);
        let i = m.register_instrument("t", "", Kind::Counter).unwrap();
        let key = "k".repeat(300);
        let value = "あ".repeat(2000);
        let id = m.series_for(i, &[Attr { key: &key, value: AttrValue::Str(&value) }]).unwrap();
        let (_, _, _, attributes) = m.series_info(id).unwrap();
        assert_eq!(attributes[0].key.len(), 256);
        match &attributes[0].value {
            OwnedValue::Str(text) => {
                assert!(text.len() <= 4096);
                assert!(text.chars().all(|c| c == 'あ'));
            }
            other => panic!("{other:?}"),
        }
    }

    #[test]
    fn series_limit_drops_new_series_keeps_existing_and_reports_once() {
        let m = Metrics::new(MetricsConfig { max_series: 3, ..config(1) }, 1);
        let a = m.register_plain("a", "", Kind::Counter).unwrap();
        let b = m.register_plain("b", "", Kind::Counter).unwrap();
        let c = m.register_plain("c", "", Kind::Counter).unwrap();
        assert_eq!(m.register_plain("d", "", Kind::Counter), Err(ERR_FULL));
        assert_eq!(m.register_plain("e", "", Kind::Counter), Err(ERR_FULL));
        m.record(a, 1.0, 0).unwrap();
        m.record(b, 1.0, 0).unwrap();
        m.record(c, 1.0, 0).unwrap();
        // Existing series keep recording.
        assert_eq!(m.register_plain("a", "", Kind::Counter), Ok(a));
        assert_eq!(m.collect(2).flags & FLAG_SERIES_LIMIT, FLAG_SERIES_LIMIT);
        assert_eq!(m.collect(3).flags & FLAG_SERIES_LIMIT, 0);
        assert!(m.series_count() as usize <= 3);
    }

    #[test]
    fn rejected_values_do_not_create_series_or_set_the_attribute_flag() {
        let m = Metrics::new(MetricsConfig { max_attributes: 1, ..config(1) }, 1);
        let counter = m.register_instrument("c", "", Kind::Counter).unwrap();
        let gauge = m.register_instrument("g", "", Kind::Gauge).unwrap();
        let two = [s("a", "1"), s("b", "2")];
        for bad in [0.0, -1.0, f64::NAN, f64::INFINITY] {
            assert_eq!(m.record_with(counter, bad, &two, 0), Err(ERR_ARGUMENT));
        }
        assert_eq!(m.record_with(gauge, f64::NAN, &two, 0), Err(ERR_ARGUMENT));
        assert_eq!(m.record_with(99, 1.0, &two, 0), Err(ERR_ARGUMENT));
        assert_eq!(m.series_count(), 0);
        assert_eq!(m.collect(2).flags, 0);

        m.record_with(counter, 1.0, &two, 0).unwrap();
        assert_eq!(m.series_count(), 1);
        assert_eq!(m.collect(3).flags & FLAG_ATTRIBUTE_LIMIT, FLAG_ATTRIBUTE_LIMIT);
        // Gauge accepts zero and negative values.
        m.record_with(gauge, -2.0, &[], 0).unwrap();
        assert_eq!(m.series_count(), 2);
    }

    #[test]
    fn histogram_pool_is_limited() {
        let m = Metrics::new(MetricsConfig { max_histogram_series: 2, ..config(1) }, 1);
        m.register_plain("h1", "", Kind::Histogram).unwrap();
        m.register_plain("h2", "", Kind::Histogram).unwrap();
        assert_eq!(m.register_plain("h3", "", Kind::Histogram), Err(ERR_FULL));
        assert!(m.register_plain("c", "", Kind::Counter).is_ok());
    }

    #[test]
    fn instrument_kind_or_unit_conflict_is_rejected() {
        let m = metrics(1);
        let id = m.register_instrument("x", "ms", Kind::Histogram).unwrap();
        assert_eq!(m.register_instrument("x", "ms", Kind::Histogram), Ok(id));
        assert_eq!(m.register_instrument("x", "s", Kind::Histogram), Err(ERR_ARGUMENT));
        assert_eq!(m.register_instrument("x", "ms", Kind::Counter), Err(ERR_ARGUMENT));
        assert_eq!(m.register_instrument("   ", "", Kind::Counter), Err(ERR_ARGUMENT));
        assert_eq!(m.series_for(99, &[]), Err(ERR_ARGUMENT));
    }

    #[test]
    fn reset_invalidates_old_ids_and_clears_values() {
        let m = metrics(2);
        let id = m.register_plain("c", "", Kind::Counter).unwrap();
        m.record(id, 1.0, 0).unwrap();
        m.reset(5);
        assert_eq!(m.record(id, 1.0, 0), Err(ERR_ARGUMENT));
        assert_eq!(m.series_count(), 0);
        let again = m.register_plain("c", "", Kind::Counter).unwrap();
        assert_eq!(m.peek_sum(again), Some((0.0, 0)));
    }

    #[test]
    fn recording_does_not_allocate() {
        let m = metrics(2);
        let counter = m.register_plain("c", "", Kind::Counter).unwrap();
        let gauge = m.register_plain("g", "", Kind::Gauge).unwrap();
        let hist = m.register_plain("h", "", Kind::Histogram).unwrap();
        let i = m.register_instrument("dyn", "", Kind::Counter).unwrap();
        let attributes = [s("a", "1"), s("b", "2")];
        let known = m.series_for(i, &attributes).unwrap();
        let before = thread_allocation_count();
        for n in 0..1000 {
            m.record(counter, 1.0, n & 1).unwrap();
            m.record(gauge, n as f64, 0).unwrap();
            m.record(hist, n as f64, n & 1).unwrap();
            // A dynamic attribute set that already exists is found without allocating.
            assert_eq!(m.series_for(i, &attributes).unwrap(), known);
        }
        assert_eq!(thread_allocation_count(), before);
    }

    #[test]
    fn concurrent_recording_and_collecting_loses_and_repeats_nothing() {
        const THREADS: usize = 4;
        const PER_THREAD: u64 = 50_000;
        let m = Arc::new(Metrics::new(config(4), 1));
        let counter = m.register_plain("c", "", Kind::Counter).unwrap();
        let hist = m.register_plain("h", "", Kind::Histogram).unwrap();
        let stop = Arc::new(std::sync::atomic::AtomicBool::new(false));
        let collector = {
            let m = m.clone();
            let stop = stop.clone();
            std::thread::spawn(move || {
                let mut sum = 0.0;
                let mut count = 0u64;
                let mut hist_count = 0u64;
                let mut hist_bucket_total = 0u64;
                let mut round = 0;
                loop {
                    let finished = stop.load(Ordering::Acquire);
                    round += 1;
                    m.collect(round);
                    for index in 0..m.series_count() as usize {
                        if let Some(point) = m.point(index) {
                            if point.series == counter {
                                sum += point.sum;
                                count += point.count;
                            } else if point.series == hist {
                                hist_count += point.count;
                                let buckets = m.buckets(point.bucket_index).unwrap();
                                hist_bucket_total += buckets.iter().sum::<u64>();
                                assert_eq!(buckets.iter().sum::<u64>(), point.count);
                            }
                        }
                    }
                    if finished {
                        return (sum, count, hist_count, hist_bucket_total);
                    }
                }
            })
        };
        let workers: Vec<_> = (0..THREADS)
            .map(|shard| {
                let m = m.clone();
                std::thread::spawn(move || {
                    for n in 0..PER_THREAD {
                        m.record(counter, 2.0, shard).unwrap();
                        // A histogram record may be dropped under contention. It is counted.
                        let _ = m.record(hist, (n % 50) as f64, shard);
                    }
                })
            })
            .collect();
        for worker in workers {
            worker.join().unwrap();
        }
        stop.store(true, Ordering::Release);
        let (sum, count, hist_count, hist_bucket_total) = collector.join().unwrap();
        let total = THREADS as u64 * PER_THREAD;
        assert_eq!(count, total);
        assert_eq!(sum, 2.0 * total as f64);
        assert_eq!(hist_count + m.histogram_drops(), total);
        assert_eq!(hist_bucket_total, hist_count);
    }

    #[test]
    fn a_new_series_gives_up_instead_of_waiting_for_a_held_registry() {
        let m = Arc::new(metrics(2));
        let instrument = m.register_instrument("c", "", Kind::Counter).unwrap();
        let known = [Attr { key: "k", value: AttrValue::Str("known") }];
        m.record_with(instrument, 1.0, &known, 0).unwrap();
        let guard = lock(&m.registry);
        let worker = {
            let m = m.clone();
            std::thread::spawn(move || {
                let fresh = [Attr { key: "k", value: AttrValue::Str("fresh") }];
                let started = std::time::Instant::now();
                let fresh_result = m.record_with(instrument, 1.0, &fresh, 0);
                let known_result = m.record_with(instrument, 1.0, &[Attr { key: "k", value: AttrValue::Str("known") }], 0);
                (fresh_result, known_result, started.elapsed())
            })
        };
        let (fresh_result, known_result, elapsed) = worker.join().unwrap();
        drop(guard);
        assert_eq!(fresh_result, Err(ERR_FULL));
        assert_eq!(known_result, Ok(()));
        assert!(elapsed < std::time::Duration::from_millis(500), "{elapsed:?}");
        assert_eq!(m.metric_drops(), 1);
        // Once the lock is free the same attribute set is created normally.
        let fresh = [Attr { key: "k", value: AttrValue::Str("fresh") }];
        m.record_with(instrument, 1.0, &fresh, 0).unwrap();
    }

    #[test]
    fn a_series_limit_hit_allocates_nothing() {
        let m = Metrics::new(MetricsConfig { max_series: 2, ..config(2) }, 1);
        let instrument = m.register_instrument("c", "", Kind::Counter).unwrap();
        for value in ["a", "b"] {
            m.record_with(instrument, 1.0, &[Attr { key: "k", value: AttrValue::Str(value) }], 0).unwrap();
        }
        let before = crate::alloc::thread_allocation_count();
        for _ in 0..100 {
            let extra = [Attr { key: "k", value: AttrValue::Str("c") }];
            assert_eq!(m.record_with(instrument, 1.0, &extra, 0), Err(ERR_FULL));
        }
        assert_eq!(crate::alloc::thread_allocation_count(), before);
    }
}
