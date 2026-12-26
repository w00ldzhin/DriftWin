//! Integer pixels on one physical axis. The child's logical extent is unchanged.
use native15::cell;
pub const W: i32 = 360;
#[derive(Copy, Clone, Debug)]
pub struct Frame {
    pub p: i32,
    pub left: i32,
    pub width: i32,
}
impl Frame {
    pub fn required(self) -> i32 {
        self.p - cell(self.p, self.left, self.width, W)
    }
}
/// Independent closed ranges. Only valid while the full box stays inside one target.
pub fn range(a: Frame, b: Frame) -> Option<(i32, i32)> {
    // Physical desktops fit comfortably. Reject invalid extremes before subtraction.
    if [a.p, b.p, a.left, b.left, a.width, b.width]
        .iter()
        .any(|v| v.unsigned_abs() > 1_000_000)
        || a.width <= 0
        || a.p > b.p
        || a.left > b.left
        || a.width > b.width
        || a.p < b.left
        || b.p >= a.left + a.width
    {
        return None;
    }
    let mut lo = i32::MAX;
    let mut hi = i32::MIN;
    for p in [a.p, b.p] {
        lo = lo.min(Frame { p, ..a }.required());
        hi = hi.max(Frame { p, ..b }.required());
    }
    Some((lo, hi))
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn brute_force_bounds() {
        for x in [-1200, 32] {
            for width in [90, 179, 358, 360, 407, 720] {
                let a = Frame {
                    p: x + 22,
                    left: x,
                    width,
                };
                let b = Frame {
                    p: a.p + 6,
                    left: x + 2,
                    width: width + 4,
                };
                let mut brute = vec![];
                for p in a.p..=b.p {
                    for left in a.left..=b.left {
                        for width in a.width..=b.width {
                            brute.push(Frame { p, left, width }.required());
                        }
                    }
                }
                let lo = *brute.iter().min().unwrap();
                let hi = *brute.iter().max().unwrap();
                assert_eq!(range(a, b), Some((lo, hi)));
                let minimax = (lo..=hi)
                    .map(|h| brute.iter().map(|v| (h - v).abs()).max().unwrap())
                    .min()
                    .unwrap();
                assert_eq!(minimax, (hi - lo + 1) / 2);
            }
        }
    }
    #[test]
    fn reject_possible_exit() {
        let a = Frame {
            left: 0,
            p: 2,
            width: 100,
        };
        assert_eq!(range(a, Frame { left: 3, ..a }), None);
        assert_eq!(range(a, Frame { p: 100, ..a }), None);
    }
    #[test]
    fn translation_invariant_at_identity() {
        let a = Frame {
            left: -50,
            p: -25,
            width: W,
        };
        assert_eq!(range(a, Frame { p: 300, ..a }), Some((-50, -50)));
    }
}
