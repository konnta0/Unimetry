//! Head sampling. The decision is made when a span starts and reads two atomics.

use std::sync::atomic::{AtomicU32, AtomicU64, Ordering};

use crate::ERR_ARGUMENT;

pub const ALWAYS_ON: u32 = 0;
pub const ALWAYS_OFF: u32 = 1;
pub const TRACE_ID_RATIO: u32 = 2;
pub const PARENT_BASED_ALWAYS_ON: u32 = 3;
pub const PARENT_BASED_ALWAYS_OFF: u32 = 4;
pub const PARENT_BASED_TRACE_ID_RATIO: u32 = 5;

/// What the sampler needs to know about the parent of a new span.
#[derive(Clone, Copy)]
pub struct ParentFlags {
    pub sampled: bool,
}

pub struct Sampler {
    kind: AtomicU32,
    /// `ratio * 2^63`. A trace is sampled when `lower_trace_id_bits >> 1` is below it.
    bound: AtomicU64,
}

impl Sampler {
    pub fn new() -> Sampler {
        Sampler {
            kind: AtomicU32::new(ALWAYS_ON),
            bound: AtomicU64::new(0),
        }
    }

    /// Replaces the sampler. `ratio` is only read by the ratio-based kinds.
    pub fn set(&self, kind: u32, ratio: f64) -> Result<(), i32> {
        if kind > PARENT_BASED_TRACE_ID_RATIO {
            return Err(ERR_ARGUMENT);
        }
        let uses_ratio = kind == TRACE_ID_RATIO || kind == PARENT_BASED_TRACE_ID_RATIO;
        if uses_ratio && (!ratio.is_finite() || !(0.0..=1.0).contains(&ratio)) {
            return Err(ERR_ARGUMENT);
        }
        let bound = if uses_ratio {
            // 2^63 as f64 is exact, and ratio 1.0 gives 2^63 which exceeds every `lower >> 1`.
            (ratio * 9_223_372_036_854_775_808.0) as u64
        } else {
            0
        };
        // Write the bound first so a reader that sees the new kind never sees a stale bound.
        self.bound.store(bound, Ordering::Relaxed);
        self.kind.store(kind, Ordering::Release);
        Ok(())
    }

    /// Decides whether to record a span in the trace whose low 64 bits are `trace_low`.
    #[inline]
    pub fn should_sample(&self, trace_low: u64, parent: Option<ParentFlags>) -> bool {
        match self.kind.load(Ordering::Acquire) {
            ALWAYS_ON => true,
            ALWAYS_OFF => false,
            TRACE_ID_RATIO => self.ratio(trace_low),
            PARENT_BASED_ALWAYS_ON => parent.map_or(true, |p| p.sampled),
            PARENT_BASED_ALWAYS_OFF => parent.map_or(false, |p| p.sampled),
            PARENT_BASED_TRACE_ID_RATIO => parent.map_or_else(|| self.ratio(trace_low), |p| p.sampled),
            _ => true,
        }
    }

    #[inline]
    fn ratio(&self, trace_low: u64) -> bool {
        (trace_low >> 1) < self.bound.load(Ordering::Relaxed)
    }
}

impl Default for Sampler {
    fn default() -> Self {
        Sampler::new()
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::ids::next_u64;

    #[test]
    fn always_on_and_off() {
        let sampler = Sampler::new();
        assert!(sampler.should_sample(1, None));
        sampler.set(ALWAYS_OFF, 0.0).unwrap();
        assert!(!sampler.should_sample(1, None));
        assert!(!sampler.should_sample(1, Some(ParentFlags { sampled: true })));
    }

    #[test]
    fn parent_based_follows_the_parent() {
        let sampler = Sampler::new();
        sampler.set(PARENT_BASED_ALWAYS_OFF, 0.0).unwrap();
        assert!(!sampler.should_sample(1, None));
        assert!(sampler.should_sample(1, Some(ParentFlags { sampled: true })));
        assert!(!sampler.should_sample(1, Some(ParentFlags { sampled: false })));
        sampler.set(PARENT_BASED_ALWAYS_ON, 0.0).unwrap();
        assert!(sampler.should_sample(1, None));
        assert!(!sampler.should_sample(1, Some(ParentFlags { sampled: false })));
    }

    #[test]
    fn ratio_edges_and_validation() {
        let sampler = Sampler::new();
        sampler.set(TRACE_ID_RATIO, 1.0).unwrap();
        assert!(sampler.should_sample(u64::MAX, None));
        sampler.set(TRACE_ID_RATIO, 0.0).unwrap();
        assert!(!sampler.should_sample(0, None));
        assert_eq!(sampler.set(TRACE_ID_RATIO, 1.5), Err(ERR_ARGUMENT));
        assert_eq!(sampler.set(TRACE_ID_RATIO, f64::NAN), Err(ERR_ARGUMENT));
        assert_eq!(sampler.set(99, 0.0), Err(ERR_ARGUMENT));
        // A failed update keeps the previous sampler.
        assert!(!sampler.should_sample(0, None));
    }

    #[test]
    fn ratio_is_close_to_the_requested_fraction_and_ignores_the_parent() {
        let sampler = Sampler::new();
        sampler.set(TRACE_ID_RATIO, 0.25).unwrap();
        let mut hits = 0;
        let total = 200_000;
        for _ in 0..total {
            if sampler.should_sample(next_u64(), Some(ParentFlags { sampled: true })) {
                hits += 1;
            }
        }
        let fraction = hits as f64 / total as f64;
        assert!((0.24..0.26).contains(&fraction), "fraction {fraction}");

        // The same trace id always gets the same answer, so every service agrees.
        let id = next_u64();
        let first = sampler.should_sample(id, None);
        assert_eq!(sampler.should_sample(id, Some(ParentFlags { sampled: !first })), first);
    }
}
