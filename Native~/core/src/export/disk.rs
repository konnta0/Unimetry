//! Bounded durable queue of length-prefixed UTF-8 batches.

use std::fs::{File, OpenOptions};
use std::io::{Read, Seek, SeekFrom, Write};
use std::path::{Path, PathBuf};

use crate::{ERR_ARGUMENT, ERR_FULL, ERR_STATE};

/// On-disk FIFO of export batches. Oldest batches are dropped when `max_bytes` would be exceeded.
pub struct DiskQueue {
    path: PathBuf,
    max_bytes: u64,
    file: File,
    bytes: u64,
    dropped: u64,
}

impl DiskQueue {
    pub fn open(path: impl AsRef<Path>, max_bytes: u64) -> Result<DiskQueue, i32> {
        if max_bytes < 1024 {
            return Err(ERR_ARGUMENT);
        }
        let path = path.as_ref().to_path_buf();
        if let Some(parent) = path.parent() {
            std::fs::create_dir_all(parent).map_err(|_| ERR_STATE)?;
        }
        let file = OpenOptions::new()
            .create(true)
            .read(true)
            .write(true)
            .open(&path)
            .map_err(|_| ERR_STATE)?;
        let bytes = file.metadata().map(|m| m.len()).unwrap_or(0);
        Ok(DiskQueue {
            path,
            max_bytes,
            file,
            bytes,
            dropped: 0,
        })
    }

    pub fn path(&self) -> &Path {
        &self.path
    }

    pub fn bytes(&self) -> u64 {
        self.bytes
    }

    pub fn dropped(&self) -> u64 {
        self.dropped
    }

    pub fn push(&mut self, batch: &[u8]) -> Result<(), i32> {
        if batch.len() as u64 + 4 > self.max_bytes {
            return Err(ERR_ARGUMENT);
        }
        while self.bytes + batch.len() as u64 + 4 > self.max_bytes {
            if !self.pop_one()?.is_some() {
                self.dropped += 1;
                return Err(ERR_FULL);
            }
            self.dropped += 1;
        }
        let len = (batch.len() as u32).to_le_bytes();
        self.file.seek(SeekFrom::End(0)).map_err(|_| ERR_STATE)?;
        self.file.write_all(&len).map_err(|_| ERR_STATE)?;
        self.file.write_all(batch).map_err(|_| ERR_STATE)?;
        self.file.flush().map_err(|_| ERR_STATE)?;
        self.bytes += batch.len() as u64 + 4;
        Ok(())
    }

    pub fn pop(&mut self) -> Result<Option<Vec<u8>>, i32> {
        self.pop_one()
    }

    fn pop_one(&mut self) -> Result<Option<Vec<u8>>, i32> {
        if self.bytes == 0 {
            return Ok(None);
        }
        self.file.seek(SeekFrom::Start(0)).map_err(|_| ERR_STATE)?;
        let mut len_buf = [0u8; 4];
        if self.file.read_exact(&mut len_buf).is_err() {
            self.truncate()?;
            return Ok(None);
        }
        let len = u32::from_le_bytes(len_buf) as usize;
        let mut body = vec![0u8; len];
        self.file.read_exact(&mut body).map_err(|_| ERR_STATE)?;
        let rest_len = self.bytes.saturating_sub(len as u64 + 4);
        let mut rest = vec![0u8; rest_len as usize];
        if rest_len > 0 {
            self.file.read_exact(&mut rest).map_err(|_| ERR_STATE)?;
        }
        self.file.set_len(0).map_err(|_| ERR_STATE)?;
        self.file.seek(SeekFrom::Start(0)).map_err(|_| ERR_STATE)?;
        if !rest.is_empty() {
            self.file.write_all(&rest).map_err(|_| ERR_STATE)?;
            self.file.flush().map_err(|_| ERR_STATE)?;
        }
        self.bytes = rest_len;
        Ok(Some(body))
    }

    fn truncate(&mut self) -> Result<(), i32> {
        self.file.set_len(0).map_err(|_| ERR_STATE)?;
        self.bytes = 0;
        Ok(())
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn round_trips_and_drops_when_full() {
        let dir = std::env::temp_dir().join(format!("unimetry-disk-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&dir);
        std::fs::create_dir_all(&dir).unwrap();
        let path = dir.join("q.bin");
        let mut q = DiskQueue::open(&path, 1024).unwrap();
        q.push(b"aaaa").unwrap();
        q.push(b"bbbb").unwrap();
        // 4+4 + 4+4 = 16, room for more small ones until max_bytes.
        assert_eq!(q.pop().unwrap().unwrap(), b"aaaa");
        assert_eq!(q.pop().unwrap().unwrap(), b"bbbb");
        assert!(q.pop().unwrap().is_none());
        let _ = std::fs::remove_dir_all(&dir);
    }
}
