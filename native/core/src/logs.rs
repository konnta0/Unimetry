//! Log records: bounded per-shard queues whose message bytes live in one preallocated arena.
//!
//! The managed side keeps Unity log and exception capture. It hands each record to the core
//! with a severity, a timestamp, the current trace and span ids, and the message text. The text
//! is copied into the arena (UTF-8, cut at `max_message_bytes` on a character boundary), so
//! nothing the caller passed is kept and memory use is `shards * queue * record_size` by
//! construction. A full queue drops the new record and counts it. The caller never waits.

use std::collections::HashMap;
use std::sync::atomic::{AtomicU32, AtomicU64, Ordering};
use std::sync::{Arc, Mutex, MutexGuard};

use crate::metrics::{OwnedAttr, OwnedValue};
use crate::shard::Padded;
use crate::{ERR_ARGUMENT, ERR_FULL};

/// Bound for interned event names (same order as default max span names).
const MAX_EVENT_NAMES: usize = 1024;
/// Bound for interned common attribute sets used by point events.
const MAX_EVENT_ATTR_SETS: usize = 256;

/// Retries of the queue claim before a record is dropped. See `spans.rs`.
const MAX_RESERVE_ATTEMPTS: usize = 16;
const HEADER_WORDS: usize = 6;
pub const MAX_MESSAGE_BYTES_LIMIT: usize = 4096;

pub const FLAG_TRUNCATED: u32 = 1;
/// Body carries a finished Unimetry event (start time + name + optional attributes).
pub const FLAG_EVENT: u32 = 2;
/// With [`FLAG_EVENT`]: body is `start_unix_nanos (u64 LE) || name_id (u32 LE) || attr_set_id (u32 LE)`.
/// Resolve through [`Logs::resolve_event`] at export time. Without this bit the body is expanded UTF-8.
pub const FLAG_EVENT_REF: u32 = 4;

#[derive(Clone, Copy, Debug)]
pub struct LogConfig {
    pub shards: usize,
    pub queue_per_shard: usize,
    pub max_message_bytes: usize,
}

/// A log record without its text.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct LogRecord {
    pub timestamp_unix_nanos: u64,
    pub trace_high: u64,
    pub trace_low: u64,
    pub span_id: u64,
    pub severity: u32,
    pub flags: u32,
    /// Bytes of text stored, which can exceed the buffer given to `pop`.
    pub body_len: u32,
}

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct LogStats {
    pub emitted: u64,
    pub dropped: u64,
    pub truncated: u64,
}

struct LogShard {
    cells: Box<[AtomicU64]>,
    stride: usize,
    mask: usize,
    tail: Padded<AtomicU64>,
    head: Padded<AtomicU64>,
    emitted: AtomicU64,
    dropped: AtomicU64,
    truncated: AtomicU64,
}

pub struct Logs {
    shards: Box<[Padded<LogShard>]>,
    shard_mask: usize,
    max_bytes: usize,
    consumer: Mutex<usize>,
    names: Mutex<(Vec<Arc<[u8]>>, HashMap<String, u32>)>,
    name_count: AtomicU32,
    max_names: usize,
    /// Equality key plus arena-ready `attr_count || attrs` bytes (after the name NUL).
    attr_sets: Mutex<Vec<(Vec<OwnedAttr>, Arc<[u8]>)>>,
    attr_set_count: AtomicU32,
    max_attr_sets: usize,
}

impl Logs {
    pub fn new(config: LogConfig) -> Logs {
        let body_words = config.max_message_bytes.div_ceil(8);
        let stride = HEADER_WORDS + body_words;
        let shards = (0..config.shards)
            .map(|_| {
                let cells = (0..config.queue_per_shard * stride)
                    .map(|_| AtomicU64::new(0))
                    .collect::<Vec<_>>()
                    .into_boxed_slice();
                for index in 0..config.queue_per_shard {
                    cells[index * stride].store(index as u64, Ordering::Relaxed);
                }
                Padded(LogShard {
                    cells,
                    stride,
                    mask: config.queue_per_shard - 1,
                    tail: Padded(AtomicU64::new(0)),
                    head: Padded(AtomicU64::new(0)),
                    emitted: AtomicU64::new(0),
                    dropped: AtomicU64::new(0),
                    truncated: AtomicU64::new(0),
                })
            })
            .collect::<Vec<_>>()
            .into_boxed_slice();
        Logs {
            shards,
            shard_mask: config.shards - 1,
            max_bytes: config.max_message_bytes,
            consumer: Mutex::new(0),
            names: Mutex::new((Vec::new(), HashMap::new())),
            name_count: AtomicU32::new(0),
            max_names: MAX_EVENT_NAMES,
            attr_sets: Mutex::new(Vec::new()),
            attr_set_count: AtomicU32::new(0),
            max_attr_sets: MAX_EVENT_ATTR_SETS,
        }
    }

    pub fn memory_bytes(config: &LogConfig) -> usize {
        let stride = HEADER_WORDS + config.max_message_bytes.div_ceil(8);
        config.shards * (config.queue_per_shard * stride * 8 + std::mem::size_of::<Padded<LogShard>>())
    }

    pub fn max_message_bytes(&self) -> usize {
        self.max_bytes
    }

    pub fn reset(&self) {
        let mut scratch = [0u8; 8];
        for shard in 0..self.shards.len() {
            while self.pop_from(shard, &mut scratch).is_some() {}
            let shard = &self.shards[shard].0;
            shard.emitted.store(0, Ordering::Relaxed);
            shard.dropped.store(0, Ordering::Relaxed);
            shard.truncated.store(0, Ordering::Relaxed);
        }
        {
            let mut names = lock(&self.names);
            names.0.clear();
            names.1.clear();
            self.name_count.store(0, Ordering::Release);
        }
        {
            let mut sets = lock(&self.attr_sets);
            sets.clear();
            self.attr_set_count.store(0, Ordering::Release);
        }
    }

    /// Registers an event name and returns a 1-based id. The text is copied before return.
    pub fn register_event_name(&self, name: &str) -> Result<u32, i32> {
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
        names.0.push(Arc::from(name.as_bytes()));
        let id = names.0.len() as u32;
        names.1.insert(name.to_owned(), id);
        self.name_count.store(id, Ordering::Release);
        Ok(id)
    }

    /// Registers a common attribute set and returns a 1-based id. An empty set returns `0`
    /// without allocating a slot (emit treats `0` as no attributes).
    pub fn register_event_attr_set(&self, attributes: &[crate::metrics::Attr<'_>]) -> Result<u32, i32> {
        if attributes.is_empty() {
            return Ok(0);
        }
        if attributes.len() > 255 {
            return Err(ERR_ARGUMENT);
        }
        let owned: Vec<OwnedAttr> = attributes
            .iter()
            .map(|attr| OwnedAttr {
                key: attr.key.to_owned(),
                value: match attr.value {
                    crate::metrics::AttrValue::Str(text) => OwnedValue::Str(text.to_owned()),
                    crate::metrics::AttrValue::Int(number) => OwnedValue::Int(number),
                    crate::metrics::AttrValue::Double(number) => OwnedValue::Double(number),
                    crate::metrics::AttrValue::Bool(flag) => OwnedValue::Bool(flag),
                },
            })
            .collect();
        let packed: Arc<[u8]> = pack_event_attrs(&owned).into();
        let mut sets = lock(&self.attr_sets);
        for (index, (existing, _)) in sets.iter().enumerate() {
            if existing == &owned {
                return Ok((index + 1) as u32);
            }
        }
        if sets.len() >= self.max_attr_sets {
            return Err(ERR_FULL);
        }
        sets.push((owned, packed));
        let id = sets.len() as u32;
        self.attr_set_count.store(id, Ordering::Release);
        Ok(id)
    }

    #[inline]
    fn event_name_is_registered(&self, id: u32) -> bool {
        id != 0 && id <= self.name_count.load(Ordering::Acquire)
    }

    #[inline]
    fn event_attr_set_is_registered(&self, id: u32) -> bool {
        id == 0 || id <= self.attr_set_count.load(Ordering::Acquire)
    }

    /// Stores a UTF-8 message. Preserves `record.flags` (for example [`FLAG_EVENT`]);
    /// truncation still ORs in [`FLAG_TRUNCATED`].
    pub fn emit_utf8(&self, shard: usize, record: &LogRecord, text: &str) -> Result<(), i32> {
        let log = &self.shards[shard & self.shard_mask].0;
        let (base, position) = match log.reserve() {
            Some(slot) => slot,
            None => {
                log.dropped.fetch_add(1, Ordering::Relaxed);
                return Err(ERR_FULL);
            }
        };
        let flags = (record.flags & !FLAG_TRUNCATED)
            | if text.len() > self.max_bytes {
                FLAG_TRUNCATED
            } else {
                0
            };
        let text = crate::metrics::truncate(text, self.max_bytes);
        let bytes = text.as_bytes();
        let body = base + HEADER_WORDS;
        let mut word = 0;
        let mut chunks = bytes.chunks_exact(8);
        for chunk in chunks.by_ref() {
            let value = u64::from_le_bytes([
                chunk[0], chunk[1], chunk[2], chunk[3], chunk[4], chunk[5], chunk[6], chunk[7],
            ]);
            log.cells[body + word].store(value, Ordering::Relaxed);
            word += 1;
        }
        let rest = chunks.remainder();
        if !rest.is_empty() {
            let mut value = 0u64;
            for (index, byte) in rest.iter().enumerate() {
                value |= (*byte as u64) << (8 * index);
            }
            log.cells[body + word].store(value, Ordering::Relaxed);
        }
        log.publish(base, position, record, bytes.len() as u32, flags);
        Ok(())
    }

    /// Queues a finished event. Body layout (UTF-8 arena bytes):
    /// `start_unix_nanos (u64 LE) || name || 0x00 || attr_count (u8) || attrs…`
    /// where each attr is `kind (u8) || key_len (u16 LE) || key || (text_len+u16 LE+text | bits u64 LE)`.
    /// `record.timestamp_unix_nanos` is the event end time. Sets [`FLAG_EVENT`].
    pub fn emit_event(
        &self,
        shard: usize,
        record: &LogRecord,
        name: &[u16],
        start_unix_nanos: u64,
        attributes: &[crate::metrics::Attr<'_>],
    ) -> Result<(), i32> {
        let log = &self.shards[shard & self.shard_mask].0;
        let (base, position) = match log.reserve() {
            Some(slot) => slot,
            None => {
                log.dropped.fetch_add(1, Ordering::Relaxed);
                return Err(ERR_FULL);
            }
        };
        let body = base + HEADER_WORDS;
        let mut written = 0usize;
        let mut flags = FLAG_EVENT | (record.flags & !FLAG_TRUNCATED & !FLAG_EVENT);
        if !write_event_prefix(log, body, &mut written, self.max_bytes, start_unix_nanos, &mut flags) {
            log.publish(base, position, record, written as u32, flags);
            return Ok(());
        }
        if !write_utf16_as_utf8(log, body, &mut written, self.max_bytes, name, &mut flags) {
            log.publish(base, position, record, written as u32, flags);
            return Ok(());
        }
        if !write_event_name_terminator(log, body, &mut written, self.max_bytes, &mut flags) {
            log.publish(base, position, record, written as u32, flags);
            return Ok(());
        }
        write_event_attrs_borrowed(
            log,
            body,
            &mut written,
            self.max_bytes,
            attributes,
            &mut flags,
        );
        log.publish(base, position, record, written as u32, flags);
        Ok(())
    }

    /// Queues a finished event using registered name and attribute-set ids.
    /// Body is a fixed 16-byte reference (`FLAG_EVENT` | [`FLAG_EVENT_REF`]); export resolves ids.
    /// `attr_set_id` of `0` means no attributes.
    pub fn emit_event_ids(
        &self,
        shard: usize,
        record: &LogRecord,
        name_id: u32,
        start_unix_nanos: u64,
        attr_set_id: u32,
    ) -> Result<(), i32> {
        if !self.event_name_is_registered(name_id) || !self.event_attr_set_is_registered(attr_set_id)
        {
            return Err(ERR_ARGUMENT);
        }
        let log = &self.shards[shard & self.shard_mask].0;
        let (base, position) = match log.reserve() {
            Some(slot) => slot,
            None => {
                log.dropped.fetch_add(1, Ordering::Relaxed);
                return Err(ERR_FULL);
            }
        };
        let body = base + HEADER_WORDS;
        let mut written = 0usize;
        let mut flags =
            FLAG_EVENT | FLAG_EVENT_REF | (record.flags & !FLAG_TRUNCATED & !FLAG_EVENT & !FLAG_EVENT_REF);
        let mut scratch = [0u8; 16];
        scratch[..8].copy_from_slice(&start_unix_nanos.to_le_bytes());
        scratch[8..12].copy_from_slice(&name_id.to_le_bytes());
        scratch[12..16].copy_from_slice(&attr_set_id.to_le_bytes());
        if self.max_bytes < 16 || !write_bytes(log, body, &mut written, self.max_bytes, &scratch) {
            flags |= FLAG_TRUNCATED;
            written = written.min(self.max_bytes);
        }
        log.publish(base, position, record, written as u32, flags);
        Ok(())
    }

    /// Resolves an event body for export. Handles expanded [`FLAG_EVENT`] and id-ref [`FLAG_EVENT_REF`].
    pub fn resolve_event(&self, flags: u32, body: &[u8]) -> Option<OwnedParsedEvent> {
        if flags & FLAG_EVENT == 0 {
            return None;
        }
        if flags & FLAG_EVENT_REF != 0 {
            return self.resolve_event_ref(body);
        }
        parse_event_body_ref(body).map(OwnedParsedEvent::from_borrowed)
    }

    fn resolve_event_ref(&self, body: &[u8]) -> Option<OwnedParsedEvent> {
        if body.len() < 16 {
            return None;
        }
        let mut start_bytes = [0u8; 8];
        start_bytes.copy_from_slice(&body[..8]);
        let start_unix_nanos = u64::from_le_bytes(start_bytes);
        let name_id = u32::from_le_bytes([body[8], body[9], body[10], body[11]]);
        let attr_set_id = u32::from_le_bytes([body[12], body[13], body[14], body[15]]);
        if !self.event_name_is_registered(name_id) || !self.event_attr_set_is_registered(attr_set_id)
        {
            return None;
        }
        let name = {
            let names = lock(&self.names);
            let bytes = names.0.get((name_id as usize).wrapping_sub(1))?;
            std::str::from_utf8(bytes).ok()?.to_owned()
        };
        let attributes = if attr_set_id == 0 {
            Vec::new()
        } else {
            let sets = lock(&self.attr_sets);
            let (owned, _) = sets.get((attr_set_id as usize).wrapping_sub(1))?;
            owned
                .iter()
                .map(|attr| match &attr.value {
                    OwnedValue::Str(value) => (0u32, attr.key.clone(), Some(value.clone()), 0u64),
                    OwnedValue::Int(value) => (1u32, attr.key.clone(), None, *value as u64),
                    OwnedValue::Double(value) => (2u32, attr.key.clone(), None, value.to_bits()),
                    OwnedValue::Bool(value) => (3u32, attr.key.clone(), None, if *value { 1 } else { 0 }),
                })
                .collect()
        };
        Some(OwnedParsedEvent {
            start_unix_nanos,
            name,
            attributes,
        })
    }

    /// Stores a message given as UTF-16, the way .NET strings are laid out. The conversion
    /// happens while copying, so the caller does not allocate a byte array. Unpaired surrogates
    /// become U+FFFD.
    pub fn emit_utf16(&self, shard: usize, record: &LogRecord, text: &[u16]) -> Result<(), i32> {
        let log = &self.shards[shard & self.shard_mask].0;
        let (base, position) = match log.reserve() {
            Some(slot) => slot,
            None => {
                log.dropped.fetch_add(1, Ordering::Relaxed);
                return Err(ERR_FULL);
            }
        };
        let body = base + HEADER_WORDS;
        let mut accumulator = 0u64;
        let mut written = 0usize;
        let mut flags = record.flags & !FLAG_TRUNCATED;
        let mut index = 0usize;
        while index < text.len() {
            // Eight ASCII units make one full word: pack them in one step.
            if written & 7 == 0 {
                while index + 8 <= text.len() && written + 8 <= self.max_bytes {
                    let chunk = &text[index..index + 8];
                    if chunk.iter().fold(0u16, |all, &unit| all | unit) >= 0x80 {
                        break;
                    }
                    let mut word = 0u64;
                    for (position, &unit) in chunk.iter().enumerate() {
                        word |= (unit as u64) << (8 * position);
                    }
                    log.cells[body + (written >> 3)].store(word, Ordering::Relaxed);
                    written += 8;
                    index += 8;
                }
                if index >= text.len() {
                    break;
                }
            }
            let unit = text[index];
            let (character, consumed) = if (0xD800..0xDC00).contains(&unit)
                && index + 1 < text.len()
                && (0xDC00..0xE000).contains(&text[index + 1])
            {
                let high = (unit as u32 - 0xD800) << 10;
                let low = text[index + 1] as u32 - 0xDC00;
                (char::from_u32(0x10000 + high + low).unwrap_or('\u{FFFD}'), 2)
            } else if (0xD800..0xE000).contains(&unit) {
                ('\u{FFFD}', 1)
            } else {
                (char::from_u32(unit as u32).unwrap_or('\u{FFFD}'), 1)
            };
            let mut buffer = [0u8; 4];
            let encoded = character.encode_utf8(&mut buffer).as_bytes();
            if written + encoded.len() > self.max_bytes {
                flags |= FLAG_TRUNCATED;
                break;
            }
            for &byte in encoded {
                accumulator |= (byte as u64) << (8 * (written & 7));
                written += 1;
                if written & 7 == 0 {
                    log.cells[body + (written >> 3) - 1].store(accumulator, Ordering::Relaxed);
                    accumulator = 0;
                }
            }
            index += consumed;
        }
        if written & 7 != 0 {
            log.cells[body + (written >> 3)].store(accumulator, Ordering::Relaxed);
        }
        log.publish(base, position, record, written as u32, flags);
        Ok(())
    }

    /// Takes the next record and copies up to `body.len()` bytes of its text.
    pub fn pop(&self, body: &mut [u8]) -> Option<LogRecord> {
        let mut next = lock(&self.consumer);
        for _ in 0..self.shards.len() {
            let index = *next & self.shard_mask;
            *next = (*next + 1) & self.shard_mask;
            if let Some(record) = self.pop_from(index, body) {
                return Some(record);
            }
        }
        None
    }

    fn pop_from(&self, shard: usize, body: &mut [u8]) -> Option<LogRecord> {
        let log = &self.shards[shard].0;
        let position = log.head.0.load(Ordering::Relaxed);
        let base = ((position as usize) & log.mask) * log.stride;
        if log.cells[base].load(Ordering::Acquire) != position + 1 {
            return None;
        }
        let meta = log.cells[base + 5].load(Ordering::Relaxed);
        let record = LogRecord {
            timestamp_unix_nanos: log.cells[base + 1].load(Ordering::Relaxed),
            trace_high: log.cells[base + 2].load(Ordering::Relaxed),
            trace_low: log.cells[base + 3].load(Ordering::Relaxed),
            span_id: log.cells[base + 4].load(Ordering::Relaxed),
            severity: meta as u8 as u32,
            flags: ((meta >> 8) & 0xff) as u32,
            body_len: (meta >> 32) as u32,
        };
        let length = (record.body_len as usize).min(body.len());
        let words = &log.cells[base + HEADER_WORDS..];
        for (index, byte) in body[..length].iter_mut().enumerate() {
            let word = words[index >> 3].load(Ordering::Relaxed);
            *byte = (word >> (8 * (index & 7))) as u8;
        }
        log.cells[base].store(position + log.mask as u64 + 1, Ordering::Release);
        log.head.0.store(position + 1, Ordering::Relaxed);
        Some(record)
    }

    pub fn stats(&self) -> LogStats {
        let mut total = LogStats::default();
        for shard in self.shards.iter() {
            total.emitted += shard.0.emitted.load(Ordering::Relaxed);
            total.dropped += shard.0.dropped.load(Ordering::Relaxed);
            total.truncated += shard.0.truncated.load(Ordering::Relaxed);
        }
        total
    }
}

impl LogShard {
    /// Claims the next cell. Returns `None` when the queue is full. Never waits.
    #[inline]
    fn reserve(&self) -> Option<(usize, u64)> {
        let mut position = self.tail.0.load(Ordering::Relaxed);
        for _ in 0..MAX_RESERVE_ATTEMPTS {
            let base = ((position as usize) & self.mask) * self.stride;
            let sequence = self.cells[base].load(Ordering::Acquire);
            let difference = sequence as i64 - position as i64;
            if difference == 0 {
                match self.tail.0.compare_exchange_weak(
                    position,
                    position + 1,
                    Ordering::Relaxed,
                    Ordering::Relaxed,
                ) {
                    Ok(_) => return Some((base, position)),
                    Err(observed) => position = observed,
                }
            } else if difference < 0 {
                return None;
            } else {
                position = self.tail.0.load(Ordering::Relaxed);
            }
        }
        None
    }

    #[inline]
    fn publish(&self, base: usize, position: u64, record: &LogRecord, body_len: u32, flags: u32) {
        let meta = (record.severity as u8 as u64)
            | ((flags as u64 & 0xff) << 8)
            | ((body_len as u64) << 32);
        self.cells[base + 1].store(record.timestamp_unix_nanos, Ordering::Relaxed);
        self.cells[base + 2].store(record.trace_high, Ordering::Relaxed);
        self.cells[base + 3].store(record.trace_low, Ordering::Relaxed);
        self.cells[base + 4].store(record.span_id, Ordering::Relaxed);
        self.cells[base + 5].store(meta, Ordering::Relaxed);
        self.emitted.fetch_add(1, Ordering::Relaxed);
        if flags & FLAG_TRUNCATED != 0 {
            self.truncated.fetch_add(1, Ordering::Relaxed);
        }
        self.cells[base].store(position + 1, Ordering::Release);
    }
}

pub fn validate_severity(severity: u32) -> Result<(), i32> {
    if (1..=24).contains(&severity) {
        Ok(())
    } else {
        Err(ERR_ARGUMENT)
    }
}

fn write_event_prefix(
    log: &LogShard,
    body: usize,
    written: &mut usize,
    max_bytes: usize,
    start_unix_nanos: u64,
    flags: &mut u32,
) -> bool {
    let mut scratch = [0u8; 8];
    scratch.copy_from_slice(&start_unix_nanos.to_le_bytes());
    if !write_bytes(log, body, written, max_bytes, &scratch) {
        *flags |= FLAG_TRUNCATED;
        return false;
    }
    true
}

fn write_event_name_terminator(
    log: &LogShard,
    body: usize,
    written: &mut usize,
    max_bytes: usize,
    flags: &mut u32,
) -> bool {
    if *written >= max_bytes || !write_bytes(log, body, written, max_bytes, &[0u8]) {
        *flags |= FLAG_TRUNCATED;
        return false;
    }
    true
}

fn write_event_attrs_borrowed(
    log: &LogShard,
    body: usize,
    written: &mut usize,
    max_bytes: usize,
    attributes: &[crate::metrics::Attr<'_>],
    flags: &mut u32,
) {
    let count = attributes.len().min(255) as u8;
    if !write_bytes(log, body, written, max_bytes, &[count]) {
        *flags |= FLAG_TRUNCATED;
        return;
    }
    for attr in attributes.iter().take(count as usize) {
        let (kind, text, bits) = match attr.value {
            crate::metrics::AttrValue::Str(value) => (0u8, Some(value.as_bytes()), 0u64),
            crate::metrics::AttrValue::Int(value) => (1u8, None, value as u64),
            crate::metrics::AttrValue::Double(value) => (2u8, None, value.to_bits()),
            crate::metrics::AttrValue::Bool(value) => (3u8, None, if value { 1 } else { 0 }),
        };
        if !write_one_event_attr(log, body, written, max_bytes, kind, attr.key.as_bytes(), text, bits)
        {
            *flags |= FLAG_TRUNCATED;
            return;
        }
    }
}

fn pack_event_attrs(attributes: &[OwnedAttr]) -> Vec<u8> {
    let count = attributes.len().min(255) as u8;
    let mut out = Vec::with_capacity(64);
    out.push(count);
    for attr in attributes.iter().take(count as usize) {
        let (kind, text, bits) = match &attr.value {
            OwnedValue::Str(value) => (0u8, Some(value.as_bytes()), 0u64),
            OwnedValue::Int(value) => (1u8, None, *value as u64),
            OwnedValue::Double(value) => (2u8, None, value.to_bits()),
            OwnedValue::Bool(value) => (3u8, None, if *value { 1 } else { 0 }),
        };
        out.push(kind);
        let key = attr.key.as_bytes();
        let key_len = (key.len().min(u16::MAX as usize)) as u16;
        out.extend_from_slice(&key_len.to_le_bytes());
        out.extend_from_slice(&key[..key_len as usize]);
        if kind == 0 {
            let value = text.unwrap_or(&[]);
            let text_len = (value.len().min(u16::MAX as usize)) as u16;
            out.extend_from_slice(&text_len.to_le_bytes());
            out.extend_from_slice(&value[..text_len as usize]);
        } else {
            out.extend_from_slice(&bits.to_le_bytes());
        }
    }
    out
}

fn write_one_event_attr(
    log: &LogShard,
    body: usize,
    written: &mut usize,
    max_bytes: usize,
    kind: u8,
    key: &[u8],
    text: Option<&[u8]>,
    bits: u64,
) -> bool {
    if !write_bytes(log, body, written, max_bytes, &[kind]) {
        return false;
    }
    let key_len = (key.len().min(u16::MAX as usize)) as u16;
    if !write_bytes(log, body, written, max_bytes, &key_len.to_le_bytes())
        || !write_bytes(log, body, written, max_bytes, &key[..key_len as usize])
    {
        return false;
    }
    if kind == 0 {
        let value = text.unwrap_or(&[]);
        let text_len = (value.len().min(u16::MAX as usize)) as u16;
        write_bytes(log, body, written, max_bytes, &text_len.to_le_bytes())
            && write_bytes(log, body, written, max_bytes, &value[..text_len as usize])
    } else {
        write_bytes(log, body, written, max_bytes, &bits.to_le_bytes())
    }
}

fn write_bytes(
    log: &LogShard,
    body: usize,
    written: &mut usize,
    max_bytes: usize,
    bytes: &[u8],
) -> bool {
    if *written + bytes.len() > max_bytes {
        return false;
    }
    for &byte in bytes {
        let index = *written;
        let cell = body + (index >> 3);
        let shift = 8 * (index & 7);
        let previous = log.cells[cell].load(Ordering::Relaxed);
        let cleared = previous & !(0xffu64 << shift);
        log.cells[cell].store(cleared | ((byte as u64) << shift), Ordering::Relaxed);
        *written += 1;
    }
    true
}

fn write_utf16_as_utf8(
    log: &LogShard,
    body: usize,
    written: &mut usize,
    max_bytes: usize,
    text: &[u16],
    flags: &mut u32,
) -> bool {
    let mut index = 0usize;
    while index < text.len() {
        let unit = text[index];
        let (character, consumed) = if (0xD800..0xDC00).contains(&unit)
            && index + 1 < text.len()
            && (0xDC00..0xE000).contains(&text[index + 1])
        {
            let high = (unit as u32 - 0xD800) << 10;
            let low = text[index + 1] as u32 - 0xDC00;
            (char::from_u32(0x10000 + high + low).unwrap_or('\u{FFFD}'), 2)
        } else if (0xD800..0xE000).contains(&unit) {
            ('\u{FFFD}', 1)
        } else {
            (char::from_u32(unit as u32).unwrap_or('\u{FFFD}'), 1)
        };
        let mut buffer = [0u8; 4];
        let encoded = character.encode_utf8(&mut buffer).as_bytes();
        if *written + encoded.len() > max_bytes {
            *flags |= FLAG_TRUNCATED;
            return false;
        }
        if !write_bytes(log, body, written, max_bytes, encoded) {
            *flags |= FLAG_TRUNCATED;
            return false;
        }
        index += consumed;
    }
    true
}

/// Decoded event payload for OTLP JSON (borrows the expanded arena body).
pub struct ParsedEvent<'a> {
    pub start_unix_nanos: u64,
    pub name: &'a str,
    pub attributes: Vec<(u32, &'a str, Option<&'a str>, u64)>,
}

/// Owned event payload after resolving id-ref or copying an expanded body.
pub struct OwnedParsedEvent {
    pub start_unix_nanos: u64,
    pub name: String,
    pub attributes: Vec<(u32, String, Option<String>, u64)>,
}

impl OwnedParsedEvent {
    fn from_borrowed(event: ParsedEvent<'_>) -> OwnedParsedEvent {
        OwnedParsedEvent {
            start_unix_nanos: event.start_unix_nanos,
            name: event.name.to_owned(),
            attributes: event
                .attributes
                .into_iter()
                .map(|(kind, key, text, bits)| (kind, key.to_owned(), text.map(str::to_owned), bits))
                .collect(),
        }
    }
}

/// Resolves an event for export. Pass `logs` when bodies may use [`FLAG_EVENT_REF`].
pub fn resolve_event_for_export(
    flags: u32,
    body: &[u8],
    logs: Option<&Logs>,
) -> Option<OwnedParsedEvent> {
    if flags & FLAG_EVENT == 0 {
        return None;
    }
    if let Some(table) = logs {
        return table.resolve_event(flags, body);
    }
    if flags & FLAG_EVENT_REF != 0 {
        return None;
    }
    parse_event_body_ref(body).map(OwnedParsedEvent::from_borrowed)
}

/// Parses an expanded event body produced by [`Logs::emit_event`]. Attribute strings borrow from `body`.
pub fn parse_event_body_ref(body: &[u8]) -> Option<ParsedEvent<'_>> {
    if body.len() < 8 {
        return None;
    }
    let mut start_bytes = [0u8; 8];
    start_bytes.copy_from_slice(&body[..8]);
    let start_unix_nanos = u64::from_le_bytes(start_bytes);
    let rest = &body[8..];
    let name_end = rest.iter().position(|&b| b == 0)?;
    let name = std::str::from_utf8(&rest[..name_end]).ok()?;
    let mut cursor = name_end + 1;
    if cursor >= rest.len() {
        return Some(ParsedEvent {
            start_unix_nanos,
            name,
            attributes: Vec::new(),
        });
    }
    let count = rest[cursor] as usize;
    cursor += 1;
    let mut attributes = Vec::with_capacity(count);
    for _ in 0..count {
        if cursor >= rest.len() {
            break;
        }
        let kind = rest[cursor] as u32;
        cursor += 1;
        if cursor + 2 > rest.len() {
            break;
        }
        let key_len = u16::from_le_bytes([rest[cursor], rest[cursor + 1]]) as usize;
        cursor += 2;
        if cursor + key_len > rest.len() {
            break;
        }
        let key = std::str::from_utf8(&rest[cursor..cursor + key_len]).unwrap_or("");
        cursor += key_len;
        if kind == 0 {
            if cursor + 2 > rest.len() {
                break;
            }
            let text_len = u16::from_le_bytes([rest[cursor], rest[cursor + 1]]) as usize;
            cursor += 2;
            if cursor + text_len > rest.len() {
                break;
            }
            let text = std::str::from_utf8(&rest[cursor..cursor + text_len]).unwrap_or("");
            cursor += text_len;
            attributes.push((kind, key, Some(text), 0));
        } else {
            if cursor + 8 > rest.len() {
                break;
            }
            let mut bits = [0u8; 8];
            bits.copy_from_slice(&rest[cursor..cursor + 8]);
            cursor += 8;
            attributes.push((kind, key, None, u64::from_le_bytes(bits)));
        }
    }
    Some(ParsedEvent {
        start_unix_nanos,
        name,
        attributes,
    })
}

fn lock<T>(mutex: &Mutex<T>) -> MutexGuard<'_, T> {
    mutex.lock().unwrap_or_else(|poisoned| poisoned.into_inner())
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::alloc::thread_allocation_count;

    fn logs(shards: usize, queue: usize, max: usize) -> Logs {
        Logs::new(LogConfig { shards, queue_per_shard: queue, max_message_bytes: max })
    }

    fn record(severity: u32) -> LogRecord {
        LogRecord {
            timestamp_unix_nanos: 123,
            trace_high: 1,
            trace_low: 2,
            span_id: 3,
            severity,
            ..LogRecord::default()
        }
    }

    fn read(l: &Logs) -> Option<(LogRecord, String)> {
        let mut body = [0u8; 4096];
        let record = l.pop(&mut body)?;
        let length = (record.body_len as usize).min(body.len());
        Some((record, String::from_utf8(body[..length].to_vec()).unwrap()))
    }

    #[test]
    fn utf8_message_round_trips_with_its_context() {
        let l = logs(2, 4, 64);
        l.emit_utf8(0, &record(17), "load failed: ファイルがありません").unwrap();
        let (got, text) = read(&l).unwrap();
        assert_eq!(text, "load failed: ファイルがありません");
        assert_eq!(
            (got.severity, got.timestamp_unix_nanos, got.trace_high, got.trace_low, got.span_id),
            (17, 123, 1, 2, 3)
        );
        assert_eq!(got.flags, 0);
        assert!(read(&l).is_none());
    }

    #[test]
    fn utf16_and_utf8_store_the_same_bytes() {
        let l = logs(1, 8, 128);
        let message = "Mixed ascii, 日本語, and emoji 🎮 together";
        let units: Vec<u16> = message.encode_utf16().collect();
        l.emit_utf8(0, &record(9), message).unwrap();
        l.emit_utf16(0, &record(9), &units).unwrap();
        let first = read(&l).unwrap().1;
        let second = read(&l).unwrap().1;
        assert_eq!(first, message);
        assert_eq!(second, message);
    }

    #[test]
    fn the_ascii_fast_path_matches_the_general_path_at_every_length_and_cut() {
        let samples = [
            "abcdefghijklmnopqrstuvwxyz0123456789abcdefghijklmnopqrstuvwxyz",
            "abcdefgあhijklmnopqrstuvwxyz🎮0123456789",
            "あabcdefghijklmnop🎮qrstuvwxyzabcdefghijklmn",
        ];
        for max in [8usize, 13, 16, 17, 31, 40, 64, 70] {
            let l = logs(1, 4, max);
            for sample in samples {
                let chars: Vec<char> = sample.chars().collect();
                for length in 0..=chars.len() {
                    let message: String = chars[..length].iter().collect();
                    let units: Vec<u16> = message.encode_utf16().collect();
                    l.emit_utf8(0, &record(9), &message).unwrap();
                    l.emit_utf16(0, &record(9), &units).unwrap();
                    let (first, text8) = read(&l).unwrap();
                    let (second, text16) = read(&l).unwrap();
                    assert_eq!(text8, text16, "max {max} length {length}");
                    assert_eq!(first.body_len, second.body_len, "max {max} length {length}");
                    assert_eq!(first.flags, second.flags, "max {max} length {length}");
                }
            }
        }
    }

    #[test]
    fn unpaired_surrogates_become_the_replacement_character() {
        let l = logs(1, 2, 32);
        l.emit_utf16(0, &record(9), &[0x61, 0xD800, 0x62, 0xDC00]).unwrap();
        assert_eq!(read(&l).unwrap().1, "a\u{FFFD}b\u{FFFD}");
    }

    #[test]
    fn long_messages_are_cut_on_a_character_boundary_and_flagged() {
        let l = logs(1, 4, 10);
        let message = "あいうえお"; // 15 bytes
        l.emit_utf8(0, &record(9), message).unwrap();
        let units: Vec<u16> = message.encode_utf16().collect();
        l.emit_utf16(0, &record(9), &units).unwrap();
        let (utf8, text8) = read(&l).unwrap();
        let (utf16, text16) = read(&l).unwrap();
        assert_eq!(text8, "あいう");
        assert_eq!(text16, "あいう");
        for cut in [utf8, utf16] {
            assert_eq!(cut.flags & FLAG_TRUNCATED, FLAG_TRUNCATED);
            assert_eq!(cut.body_len, 9);
        }
        assert_eq!(l.stats().truncated, 2);
    }

    #[test]
    fn a_full_queue_drops_new_records_without_waiting() {
        let l = logs(1, 2, 16);
        l.emit_utf8(0, &record(9), "a").unwrap();
        l.emit_utf8(0, &record(9), "b").unwrap();
        assert_eq!(l.emit_utf8(0, &record(9), "c"), Err(ERR_FULL));
        assert_eq!(l.emit_utf16(0, &record(9), &[0x63]), Err(ERR_FULL));
        assert_eq!(l.stats(), LogStats { emitted: 2, dropped: 2, truncated: 0 });
        assert_eq!(read(&l).unwrap().1, "a");
        l.emit_utf8(0, &record(9), "d").unwrap();
        assert_eq!(read(&l).unwrap().1, "b");
        assert_eq!(read(&l).unwrap().1, "d");
    }

    #[test]
    fn a_short_output_buffer_gets_a_prefix_and_the_full_length() {
        let l = logs(1, 2, 64);
        l.emit_utf8(0, &record(9), "abcdefghij").unwrap();
        let mut body = [0u8; 4];
        let got = l.pop(&mut body).unwrap();
        assert_eq!(got.body_len, 10);
        assert_eq!(&body, b"abcd");
    }

    #[test]
    fn emitting_does_not_allocate_and_memory_is_the_arena_size() {
        let l = logs(2, 8, 64);
        let units: Vec<u16> = "hello world".encode_utf16().collect();
        let mut body = [0u8; 64];
        // The first use of a standard mutex can allocate on some platforms.
        let _ = l.pop(&mut body);
        let before = thread_allocation_count();
        for _ in 0..100 {
            l.emit_utf8(0, &record(9), "hello world").unwrap();
            l.emit_utf16(1, &record(9), &units).unwrap();
            while l.pop(&mut body).is_some() {}
        }
        assert_eq!(thread_allocation_count(), before);
        let config = LogConfig { shards: 2, queue_per_shard: 8, max_message_bytes: 64 };
        assert!(Logs::memory_bytes(&config) < 2 * 8 * (6 + 8) * 8 + 2 * 1024);
    }

    #[test]
    fn severity_must_be_an_opentelemetry_number() {
        assert!(validate_severity(1).is_ok());
        assert!(validate_severity(24).is_ok());
        assert_eq!(validate_severity(0), Err(ERR_ARGUMENT));
        assert_eq!(validate_severity(25), Err(ERR_ARGUMENT));
    }

    #[test]
    fn event_round_trips_name_and_attributes() {
        use crate::metrics::{Attr, AttrValue};
        let l = logs(1, 4, 256);
        let name: Vec<u16> = "match.load".encode_utf16().collect();
        let attrs = [
            Attr { key: "mode", value: AttrValue::Str("ranked") },
            Attr { key: "score", value: AttrValue::Int(42) },
            Attr { key: "ok", value: AttrValue::Bool(true) },
            Attr { key: "ratio", value: AttrValue::Double(1.5) },
        ];
        let mut record = record(9);
        record.timestamp_unix_nanos = 200;
        l.emit_event(0, &record, &name, 100, &attrs).unwrap();
        let mut body = [0u8; 256];
        let got = l.pop(&mut body).unwrap();
        assert_eq!(got.flags & FLAG_EVENT, FLAG_EVENT);
        assert_eq!(got.timestamp_unix_nanos, 200);
        let length = (got.body_len as usize).min(body.len());
        let parsed = parse_event_body_ref(&body[..length]).unwrap();
        assert_eq!(parsed.start_unix_nanos, 100);
        assert_eq!(parsed.name, "match.load");
        assert_eq!(parsed.attributes.len(), 4);
        assert_eq!(parsed.attributes[0], (0, "mode", Some("ranked"), 0));
        assert_eq!(parsed.attributes[1], (1, "score", None, 42));
        assert_eq!(parsed.attributes[2], (3, "ok", None, 1));
        assert_eq!(parsed.attributes[3].0, 2);
        assert_eq!(parsed.attributes[3].1, "ratio");
        assert_eq!(f64::from_bits(parsed.attributes[3].3), 1.5);
    }

    #[test]
    fn event_ids_resolve_like_utf16_emit() {
        use crate::metrics::{Attr, AttrValue};
        let l = logs(1, 4, 256);
        let name_id = l.register_event_name("match.load").unwrap();
        let attrs = [
            Attr {
                key: "mode",
                value: AttrValue::Str("ranked"),
            },
            Attr {
                key: "ok",
                value: AttrValue::Bool(true),
            },
        ];
        let attr_set = l.register_event_attr_set(&attrs).unwrap();
        assert_eq!(l.register_event_attr_set(&attrs).unwrap(), attr_set);
        let mut record = record(9);
        record.timestamp_unix_nanos = 200;
        l.emit_event_ids(0, &record, name_id, 100, attr_set).unwrap();
        let mut body = [0u8; 256];
        let got = l.pop(&mut body).unwrap();
        assert_eq!(got.flags & FLAG_EVENT, FLAG_EVENT);
        assert_eq!(got.flags & FLAG_EVENT_REF, FLAG_EVENT_REF);
        assert_eq!(got.body_len, 16);
        let length = (got.body_len as usize).min(body.len());
        let parsed = l.resolve_event(got.flags, &body[..length]).unwrap();
        assert_eq!(parsed.start_unix_nanos, 100);
        assert_eq!(parsed.name, "match.load");
        assert_eq!(parsed.attributes.len(), 2);
        assert_eq!(
            parsed.attributes[0],
            (0, "mode".into(), Some("ranked".into()), 0)
        );
        assert_eq!(parsed.attributes[1], (3, "ok".into(), None, 1));
        assert_eq!(l.register_event_attr_set(&[]).unwrap(), 0);
        l.emit_event_ids(0, &record, name_id, 50, 0).unwrap();
        let got = l.pop(&mut body).unwrap();
        let length = (got.body_len as usize).min(body.len());
        let parsed = l.resolve_event(got.flags, &body[..length]).unwrap();
        assert_eq!(parsed.attributes.len(), 0);
        assert_eq!(parsed.start_unix_nanos, 50);
    }

    #[test]
    fn event_ids_emit_does_not_allocate_on_warm_path() {
        let l = logs(1, 8, 64);
        let name_id = l.register_event_name("warm").unwrap();
        let record = record(9);
        let mut drain = [0u8; 64];
        l.emit_event_ids(0, &record, name_id, 1, 0).unwrap();
        let _ = l.pop(&mut drain);
        let before = thread_allocation_count();
        for n in 0..64u64 {
            l.emit_event_ids(0, &record, name_id, n, 0).unwrap();
            let _ = l.pop(&mut drain);
        }
        assert_eq!(crate::alloc::thread_allocation_count(), before);
    }

    #[test]
    fn a_full_queue_allocates_nothing() {
        let l = logs(1, 2, 16);
        l.emit_utf8(0, &record(9), "warm").unwrap();
        let before = crate::alloc::thread_allocation_count();
        for _ in 0..100 {
            let _ = l.emit_utf8(0, &record(9), "dropped");
            let _ = l.emit_utf16(0, &record(9), &[0x61, 0x62]);
        }
        assert_eq!(crate::alloc::thread_allocation_count(), before);
        assert!(l.stats().dropped >= 100);
    }
}
