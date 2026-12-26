//! Independent feasibility test. A state is an event pixel and an intended client cell.
pub fn feasible(states: &[(i64, i64)], epsilon: i64) -> Option<(i64, i64)> {
    if states.is_empty() || epsilon < 0 {
        return None;
    }
    let mut low = i64::MIN as i128;
    let mut high = i64::MAX as i128;
    for &(x, q) in states {
        let v = x as i128 - q as i128;
        low = low.max(v - epsilon as i128);
        high = high.min(v + epsilon as i128);
    }
    (low <= high).then_some((low as i64, high as i64))
}
#[derive(Debug, Clone, Copy, Eq, PartialEq)]
pub struct Scene {
    pub id: u64,
    pub handle: u32,
    pub incarnation: u64,
    pub lease: u64,
    pub active: bool,
    pub captured: bool,
    pub left: i64,
    pub width: i64,
}
impl Scene {
    pub fn valid(&self, current: &Self) -> bool {
        self.id <= current.id
            && self.handle != 0
            && self.handle == current.handle
            && self.incarnation == current.incarnation
            && self.lease == current.lease
            && self.active
            && current.active
            && self.captured
            && current.captured
            && self.width > 0
            && current.width > 0
    }
    pub fn point(&self, x: i64) -> i64 {
        ((x - self.left) * 360).div_euclid(self.width)
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn aba_and_capture() {
        let a = Scene {
            id: 1,
            handle: 7,
            incarnation: 1,
            lease: 3,
            active: true,
            captured: true,
            left: -10,
            width: 90,
        };
        assert!(a.valid(&Scene {
            id: 2,
            width: 720,
            ..a
        }));
        for b in [
            Scene {
                incarnation: 2,
                ..a
            },
            Scene { lease: 5, ..a },
            Scene { active: false, ..a },
            Scene {
                captured: false,
                ..a
            },
            Scene { handle: 0, ..a },
        ] {
            assert!(!a.valid(&b));
        }
    }
    #[test]
    fn correlated_motion_is_a_counterexample_to_blanket_impossibility() {
        assert_eq!(feasible(&[(100, 80), (104, 84)], 0), Some((20, 20)));
        assert_eq!(feasible(&[(100, 80), (100, 76)], 1), None);
        assert_eq!(feasible(&[(100, 80), (100, 76)], 2), Some((22, 22)));
    }
    #[test]
    fn independent_raster_oracle() {
        use routes151::{Frame, range};
        for width in [
            1, 3, 7, 89, 90, 179, 180, 359, 360, 361, 409, 540, 719, 720, 721, 1439,
        ] {
            for x in 0..width {
                // Locate by inequalities rather than using either production inverse.
                let q = (0..360)
                    .find(|c| c * width <= 360 * x && 360 * x < (c + 1) * width)
                    .unwrap();
                let f = Frame {
                    left: -2000,
                    p: -2000 + x,
                    width,
                };
                assert_eq!(range(f, f), Some((f.p - q, f.p - q)));
            }
        }
    }
}
