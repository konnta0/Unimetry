//! Log records: bounded per-shard queues whose message bytes live in one preallocated arena.
//!
//! The managed side keeps Unity log and exception capture. It hands each record to the core
//! with a severity, a timestamp, the current trace and span ids, and the message text. The text
//! is copied into the arena (UTF-8, cut at `max_message_bytes` on a character boundary), so
//! nothing the caller passed is kept and memory use is `shards * queue * record_size` by
//! construction. A full queue drops the new record and counts it. The caller never waits.

use std::sync::atomic::{AtomicU64, Ordering};
use std::sync::{Mutex, MutexGuard};

use crate::shard::Padded;
use crate::{ERR_ARGUMENT, ERR_FULL};

/// Retries of the queue claim before a record is dropped. See `spans.rs`.
const MAX_RESERVE_ATTEMPTS: usize = 16;
const HEADER_WORDS: usize = 6;
pub const MAX_MESSAGE_BYTES_LIMIT: usize = 4096;

pub const FLAG_TRUNCATED: u32 = 1;
/// Body carries a finished Unimetry event (start time + name + optional attributes).
pub const FLAG_EVENT: u32 = 2;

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
        let mut scratch = [0u8; 8];
        scratch.copy_from_slice(&start_unix_nanos.to_le_bytes());
        if !write_bytes(log, body, &mut written, self.max_bytes, &scratch) {
            flags |= FLAG_TRUNCATED;
            log.publish(base, position, record, written as u32, flags);
            return Ok(());
        }
        if !write_utf16_as_utf8(log, body, &mut written, self.max_bytes, name, &mut flags) {
            log.publish(base, position, record, written as u32, flags);
            return Ok(());
        }
        if written >= self.max_bytes || !write_bytes(log, body, &mut written, self.max_bytes, &[0u8]) {
            flags |= FLAG_TRUNCATED;
            log.publish(base, position, record, written as u32, flags);
            return Ok(());
        }
        let count = attributes.len().min(255) as u8;
        if !write_bytes(log, body, &mut written, self.max_bytes, &[count]) {
            flags |= FLAG_TRUNCATED;
            log.publish(base, position, record, written as u32, flags);
            return Ok(());
        }
        for attr in attributes.iter().take(count as usize) {
            let (kind, text, bits) = match attr.value {
                crate::metrics::AttrValue::Str(value) => (0u8, Some(value.as_bytes()), 0u64),
                crate::metrics::AttrValue::Int(value) => (1u8, None, value as u64),
                crate::metrics::AttrValue::Double(value) => (2u8, None, value.to_bits()),
                crate::metrics::AttrValue::Bool(value) => (3u8, None, if value { 1 } else { 0 }),
            };
            if !write_bytes(log, body, &mut written, self.max_bytes, &[kind]) {
                flags |= FLAG_TRUNCATED;
                break;
            }
            let key = attr.key.as_bytes();
            let key_len = (key.len().min(u16::MAX as usize)) as u16;
            if !write_bytes(log, body, &mut written, self.max_bytes, &key_len.to_le_bytes())
                || !write_bytes(log, body, &mut written, self.max_bytes, &key[..key_len as usize])
            {
                flags |= FLAG_TRUNCATED;
                break;
            }
            if kind == 0 {
                let value = text.unwrap_or(&[]);
                let text_len = (value.len().min(u16::MAX as usize)) as u16;
                if !write_bytes(log, body, &mut written, self.max_bytes, &text_len.to_le_bytes())
                    || !write_bytes(log, body, &mut written, self.max_bytes, &value[..text_len as usize])
                {
                    flags |= FLAG_TRUNCATED;
                    break;
                }
            } else if !write_bytes(log, body, &mut written, self.max_bytes, &bits.to_le_bytes()) {
                flags |= FLAG_TRUNCATED;
                break;
            }
        }
        log.publish(base, position, record, written as u32, flags);
        Ok(())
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

/// Decoded event payload for OTLP JSON.
pub struct ParsedEvent<'a> {
    pub start_unix_nanos: u64,
    pub name: &'a str,
    pub attributes: Vec<(u32, &'a str, Option<&'a str>, u64)>,
}

/// Parses an event body produced by [`Logs::emit_event`]. Attribute strings borrow from `body`.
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
