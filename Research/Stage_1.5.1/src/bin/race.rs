//! Paired simulation. One unit of time = 1 ms. No Win32 input is generated.
use routes151::{Frame, range};
use std::io::{self, Write};

struct Rng(u64);
impl Rng {
    fn pick(&mut self, n: i32) -> i32 {
        self.0 ^= self.0 << 13;
        self.0 ^= self.0 >> 7;
        self.0 ^= self.0 << 17;
        (self.0 % n as u64) as i32
    }
    fn signed(&mut self, d: i32) -> i32 {
        self.pick(2 * d + 1) - d
    }
}
#[derive(Default, Copy, Clone)]
struct Score {
    exact: usize,
    path: usize,
    worst: i32,
    certified: usize,
}
fn step(x: Frame, d: Frame, t: i32) -> Frame {
    Frame {
        p: x.p + d.p * t,
        left: x.left + d.left * t,
        width: x.width + d.width * t,
    }
}
fn main() -> io::Result<()> {
    let mut out = io::BufWriter::new(io::stdout().lock());
    writeln!(
        out,
        "seed,delay,reverse,n,mode,down,complete,maxError,certifiedEdges"
    )?;
    for seed in 1..=8 {
        for limit in [1, 4, 16, 40] {
            for reverse in [false, true] {
                let mut rng = Rng(0x4517a95a108378d1 ^ (seed * 0xc529));
                let mut stats = [Score::default(); 4];
                let n = 2000;
                for _ in 0..n {
                    let mut path = [true; 4];
                    for edge in 0..3 {
                        // Camera and mouse are independently changing. Each edge has a fresh last observation.
                        let width = [90, 180, 225, 270, 360, 409, 540, 720][rng.pick(8) as usize];
                        let x = Frame {
                            p: 100 + rng.signed(width / 8),
                            left: 100 - width / 2,
                            width,
                        };
                        let v = Frame {
                            p: rng.signed(2),
                            left: rng.signed(2),
                            width: rng.signed(4),
                        };
                        let cap = limit.min((width / 2 - width / 8 - 1) / 8);
                        let delta = rng.pick(cap + 1);
                        let sign = if reverse && rng.pick(2) == 0 { -1 } else { 1 };
                        let actual = step(x, v, sign * delta);
                        let forecast = step(x, v, cap / 2);
                        let span = Frame {
                            p: 2,
                            left: 2,
                            width: 4,
                        };
                        let (lo, hi) = range(step(x, span, -cap), step(x, span, cap)).unwrap();
                        let aim = actual.required();
                        assert!((lo..=hi).contains(&aim));
                        for (k, h) in [
                            x.required(),
                            forecast.required(),
                            (lo + hi).div_euclid(2),
                            aim,
                        ]
                        .into_iter()
                        .enumerate()
                        {
                            let e = (aim - h).abs();
                            if k == 2 {
                                assert!(e <= (hi - lo + 1) / 2);
                            }
                            let s = &mut stats[k];
                            s.worst = s.worst.max(e);
                            s.certified += usize::from(lo == hi && h == lo);
                            if edge == 0 && e == 0 {
                                s.exact += 1
                            }
                            path[k] &= e == 0;
                        }
                    }
                    for (s, ok) in stats.iter_mut().zip(path) {
                        s.path += usize::from(ok)
                    }
                }
                for (m, s) in ["last", "linear", "box", "event"].into_iter().zip(stats) {
                    writeln!(
                        out,
                        "{seed},{limit},{reverse},{n},{m},{},{},{},{}",
                        s.exact, s.path, s.worst, s.certified
                    )?;
                }
            }
        }
    }
    Ok(())
}
