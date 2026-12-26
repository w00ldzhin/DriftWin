use validate152::feasible;
fn main() {
    println!("width,rounding,cases,exact,nonzero,worst,bad");
    for d in [90i64, 180, 270, 359, 360, 361, 409, 540, 720] {
        for tie in [0, 1] {
            let q = |x: i64| (720 * x + tie * d) / (2 * d);
            let (mut n, mut exact, mut worst, mut bad) = (0, 0, 0, 0);
            for x in 0..d {
                for dx in -4..=4 {
                    for dl in -3..=3 {
                        let next = x + dx - dl;
                        if !(0..d).contains(&next) || q(x) >= 360 || q(next) >= 360 {
                            continue;
                        }
                        let s = [(x, q(x)), (x + dx, q(next))];
                        let (a, b) = (x - q(x), x + dx - q(next));
                        let radius = ((a - b).abs() + 1) / 2;
                        let oracle = (a.min(b) - 1..=a.max(b) + 1)
                            .map(|h| s.iter().map(|(p, c)| (p - h - c).abs()).max().unwrap())
                            .min()
                            .unwrap();
                        n += 1;
                        exact += i32::from(oracle == 0);
                        worst = worst.max(oracle);
                        bad += i32::from(
                            radius != oracle
                                || feasible(&s, oracle).is_none()
                                || feasible(&s, oracle - 1).is_some(),
                        );
                    }
                }
            }
            println!("{d},{tie},{n},{exact},{},{worst},{bad}", n - exact);
            assert_eq!(bad, 0);
        }
    }
}
