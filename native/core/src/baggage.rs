//! Process-wide baggage, the same model as the managed `TraceContext`.
//!
//! The managed code formats the current baggage into a string when a span completes. Here a span
//! only copies a `u32` set id when it ends, so the hot path allocates nothing. The text of the
//! recent sets is kept in a small ring and read back through `read`. A set that is more than
//! `RING` changes old has been overwritten and reads as expired.

use std::sync::atomic::{AtomicU32, Ordering};
use std::sync::{Mutex, MutexGuard};

pub const MAX_ITEMS: usize = 8;
pub const MAX_KEY_CHARS: usize = 64;
pub const MAX_VALUE_CHARS: usize = 128;
const RING: usize = 256;

/// Returned by `read` when the set was overwritten.
pub const ERR_EXPIRED: i32 = -5;

struct Inner {
    items: Vec<(String, String)>,
    next_id: u32,
    ring: Vec<(u32, String)>,
}

pub struct Baggage {
    /// Id of the current set. Zero is the empty set.
    current: AtomicU32,
    inner: Mutex<Inner>,
}

impl Baggage {
    pub fn new() -> Baggage {
        Baggage {
            current: AtomicU32::new(0),
            inner: Mutex::new(Inner {
                items: Vec::with_capacity(MAX_ITEMS),
                next_id: 1,
                ring: Vec::new(),
            }),
        }
    }

    /// Id of the current set, for a span that is ending.
    #[inline]
    pub fn current_id(&self) -> u32 {
        self.current.load(Ordering::Relaxed)
    }

    pub fn clear(&self) {
        let mut inner = lock(&self.inner);
        inner.items.clear();
        inner.ring.clear();
        self.current.store(0, Ordering::Relaxed);
    }

    /// Sets a key. An empty value removes it. At most eight keys are kept.
    pub fn set(&self, key: &str, value: &str) {
        let key = sanitize(key, MAX_KEY_CHARS);
        if key.is_empty() {
            return;
        }
        let value = sanitize(value, MAX_VALUE_CHARS);
        let mut inner = lock(&self.inner);
        let changed = match inner.items.iter().position(|(existing, _)| *existing == key) {
            Some(index) => {
                if value.is_empty() {
                    inner.items.remove(index);
                } else {
                    inner.items[index] = (key, value);
                }
                true
            }
            None => {
                if value.is_empty() || inner.items.len() >= MAX_ITEMS {
                    false
                } else {
                    inner.items.push((key, value));
                    true
                }
            }
        };
        if !changed {
            return;
        }
        if inner.items.is_empty() {
            self.current.store(0, Ordering::Relaxed);
            return;
        }
        let mut text = String::new();
        for (index, (key, value)) in inner.items.iter().enumerate() {
            if index > 0 {
                text.push('\n');
            }
            text.push_str(key);
            text.push('=');
            text.push_str(value);
        }
        let id = inner.next_id;
        inner.next_id = inner.next_id.wrapping_add(1).max(1);
        let slot = (id as usize) % RING;
        if inner.ring.len() <= slot {
            inner.ring.resize(slot + 1, (0, String::new()));
        }
        inner.ring[slot] = (id, text);
        self.current.store(id, Ordering::Release);
    }

    /// Copies the text of set `id` into `out`. Returns its length, which can exceed `out.len()`.
    pub fn read(&self, id: u32, out: &mut [u8]) -> Result<usize, i32> {
        if id == 0 {
            return Ok(0);
        }
        let inner = lock(&self.inner);
        match inner.ring.get((id as usize) % RING) {
            Some((stored, text)) if *stored == id => {
                let bytes = text.as_bytes();
                let copied = bytes.len().min(out.len());
                out[..copied].copy_from_slice(&bytes[..copied]);
                Ok(bytes.len())
            }
            _ => Err(ERR_EXPIRED),
        }
    }

    /// Key/value pairs for OTLP span attributes. Empty when `id` is zero or the set expired.
    pub fn items(&self, id: u32) -> Vec<(String, String)> {
        if id == 0 {
            return Vec::new();
        }
        let inner = lock(&self.inner);
        match inner.ring.get((id as usize) % RING) {
            Some((stored, text)) if *stored == id => parse_items(text),
            _ => Vec::new(),
        }
    }
}

impl Default for Baggage {
    fn default() -> Self {
        Baggage::new()
    }
}

/// Drops `=`, line breaks and control characters, then keeps at most `max_chars` characters.
fn sanitize(value: &str, max_chars: usize) -> String {
    if value.trim().is_empty() {
        return String::new();
    }
    value
        .chars()
        .filter(|&c| c != '=' && c != '\n' && c != '\r' && (c as u32) >= 32)
        .take(max_chars)
        .collect()
}

fn parse_items(text: &str) -> Vec<(String, String)> {
    let mut items = Vec::new();
    for line in text.lines() {
        let Some(split) = line.find('=') else {
            continue;
        };
        if split == 0 || split >= line.len() - 1 {
            continue;
        }
        items.push((line[..split].to_owned(), line[split + 1..].to_owned()));
    }
    items
}

fn lock<T>(mutex: &Mutex<T>) -> MutexGuard<'_, T> {
    mutex.lock().unwrap_or_else(|poisoned| poisoned.into_inner())
}

#[cfg(test)]
mod tests {
    use super::*;

    fn text(b: &Baggage, id: u32) -> String {
        let mut buffer = [0u8; 2048];
        let length = b.read(id, &mut buffer).unwrap();
        String::from_utf8(buffer[..length].to_vec()).unwrap()
    }

    #[test]
    fn follows_the_managed_rules() {
        let b = Baggage::new();
        assert_eq!(b.current_id(), 0);
        b.set("user.id", "42");
        b.set("session.id", "abc");
        assert_eq!(text(&b, b.current_id()), "user.id=42\nsession.id=abc");
        // Update in place keeps the order.
        b.set("user.id", "43");
        assert_eq!(text(&b, b.current_id()), "user.id=43\nsession.id=abc");
        // Empty value removes the key.
        b.set("user.id", "");
        assert_eq!(text(&b, b.current_id()), "session.id=abc");
        // Unknown key with an empty value is ignored and does not change the id.
        let id = b.current_id();
        b.set("nope", "");
        assert_eq!(b.current_id(), id);
        b.set("session.id", "");
        assert_eq!(b.current_id(), 0);
        assert_eq!(text(&b, 0), "");
    }

    #[test]
    fn sanitizes_keys_and_values_and_limits_entries() {
        let b = Baggage::new();
        b.set("a=b\nc", "x=y\r\nz\u{1}");
        assert_eq!(text(&b, b.current_id()), "abc=xyz");
        b.set("   ", "ignored");
        b.set("k", "  ");
        for index in 0..20 {
            b.set(&format!("key{index}"), "v");
        }
        let current = text(&b, b.current_id());
        assert_eq!(current.lines().count(), MAX_ITEMS);
        b.set(&"k".repeat(100), &"v".repeat(300));
        // The ninth key is dropped because the set is full, so nothing changed.
        assert!(!text(&b, b.current_id()).contains(&"k".repeat(100)));
        b.clear();
        b.set(&"k".repeat(100), &"v".repeat(300));
        assert_eq!(
            text(&b, b.current_id()),
            format!("{}={}", "k".repeat(MAX_KEY_CHARS), "v".repeat(MAX_VALUE_CHARS))
        );
    }

    #[test]
    fn an_old_set_stays_readable_until_it_is_overwritten() {
        let b = Baggage::new();
        b.set("k", "first");
        let first = b.current_id();
        b.set("k", "second");
        assert_eq!(text(&b, first), "k=first");
        for index in 0..RING + 2 {
            b.set("k", &format!("v{index}"));
        }
        let mut buffer = [0u8; 16];
        assert_eq!(b.read(first, &mut buffer), Err(ERR_EXPIRED));
        assert_eq!(b.read(9_999_999, &mut buffer), Err(ERR_EXPIRED));
    }

    #[test]
    fn read_reports_full_length_when_the_buffer_is_short() {
        let b = Baggage::new();
        b.set("key", "value");
        let mut small = [0u8; 4];
        assert_eq!(b.read(b.current_id(), &mut small), Ok(9));
        assert_eq!(&small, b"key=");
    }

    #[test]
    fn items_parses_current_set_and_ignores_expired() {
        let b = Baggage::new();
        assert!(b.items(0).is_empty());
        b.set("user.id", "42");
        b.set("session.id", "abc");
        assert_eq!(
            b.items(b.current_id()),
            vec![
                ("user.id".into(), "42".into()),
                ("session.id".into(), "abc".into())
            ]
        );
        assert!(b.items(9_999_999).is_empty());
    }
}
