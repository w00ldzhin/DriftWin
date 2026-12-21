#[derive(Copy, Clone, Debug, Default, PartialEq)]
pub struct Point(pub f64, pub f64);

#[derive(Copy, Clone)]
pub struct Projection {
    pub bounds: [i32; 4],
    size: [i32; 2],
}

impl Projection {
    // Use the rounded DWM rectangle for both drawing and input.
    pub fn local(self, Point(x, y): Point) -> [i32; 2] {
        let [l, t, r, b] = self.bounds;
        let map = |p: f64, a: i32, b: i32, n: i32| {
            ((p - a as f64) * n as f64 / (b - a) as f64).floor() as i32
        };
        [map(x, l, r, self.size[0]), map(y, t, b, self.size[1])]
    }
    pub fn hit(self, p: Point) -> Option<[i32; 2]> {
        let [x, y] = self.local(p);
        ((0..self.size[0]).contains(&x) && (0..self.size[1]).contains(&y)).then_some([x, y])
    }
}

pub struct Camera {
    origin: Point,
    scale: f64,
}
impl Default for Camera {
    fn default() -> Self {
        Self {
            origin: Point::default(),
            scale: 1.,
        }
    }
}

impl Camera {
    pub fn scale(&self) -> f64 {
        self.scale
    }
    pub fn world(&self, Point(x, y): Point) -> Point {
        Point(
            self.origin.0 + x / self.scale,
            self.origin.1 + y / self.scale,
        )
    }
    pub fn pan(&mut self, Point(x, y): Point) {
        self.origin = self.world(Point(-x, -y));
    }
    pub fn zoom(&mut self, anchor: Point, factor: f64) {
        if factor.is_finite() && factor > 0. {
            self.origin = self.world(anchor);
            self.scale = (self.scale * factor).clamp(0.05, 4.);
            self.pan(anchor);
        }
    }
    pub fn project(&self, Point(x, y): Point, size: [i32; 2]) -> Option<Projection> {
        let screen = |v: f64| (v * self.scale).round() as i32;
        let (x, y) = (x - self.origin.0, y - self.origin.1);
        let (l, t, r, b) = (
            screen(x),
            screen(y),
            screen(x + size[0] as f64),
            screen(y + size[1] as f64),
        );
        // Cull before passing remote world coordinates to the compositor.
        (l < r && t < b && r > 0 && b > 0 && l < 65536 && t < 65536).then_some(Projection {
            bounds: [l, t, r, b],
            size,
        })
    }
}

#[derive(Default)]
pub struct Gesture(Option<(Point, f64)>);

impl Gesture {
    pub fn update(&mut self, camera: &mut Camera, anchor: Point, contacts: Option<[Point; 2]>) {
        let Some([a, b]) = contacts else {
            self.0 = None;
            return;
        };
        let center = Point((a.0 + b.0) * 0.5, (a.1 + b.1) * 0.5);
        let span = (a.0 - b.0).hypot(a.1 - b.1);
        if span < 1. {
            self.0 = None;
            return;
        }
        if let Some((prev, old)) = self.0.replace((center, span)) {
            camera.zoom(anchor, span / old);
            // Contact units are 0.01 mm, independent of the screen cursor.
            camera.pan(Point((center.0 - prev.0) * 0.1, (center.1 - prev.1) * 0.1));
        }
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn exact_source_coordinates_at_acceptance_scales() {
        for scale in [0.25, 0.5, 1., 1.5] {
            let mut c = Camera::default();
            c.zoom(Point(0., 0.), scale);
            let r = c.project(Point(-40., 16.), [800, 600]).unwrap();
            assert_eq!(r.hit(Point(60. * scale, 216. * scale)), Some([100, 200]));
            assert_eq!(r.hit(Point(760. * scale, 100. * scale)), None);
            assert_eq!(r.hit(Point(0., 616. * scale)), None);
            assert_eq!(r.local(Point(-44. * scale, 16. * scale)), [-4, 0]);
        }
    }

    #[test]
    fn zoom_preserves_anchor_after_long_pan() {
        let mut c = Camera::default();
        c.pan(Point(-1e8, 1e8));
        let p = Point(162., 212.);
        let before = c.world(p);
        c.zoom(p, 1.5);
        assert_eq!(before, c.world(p));
        assert!(c.project(Point(0., 0.), [640, 480]).is_none());
        c.pan(Point(15., -30.));
        assert_eq!(before, c.world(Point(177., 182.)));
    }

    #[test]
    fn bad_zoom_and_empty_sources_are_ignored() {
        let mut c = Camera::default();
        for bad in [0., -1., f64::NAN, f64::INFINITY] {
            c.zoom(Point(50., 50.), bad);
        }
        assert_eq!(c.scale(), 1.);
        assert!(c.project(Point(0., 0.), [0, 500]).is_none());
    }

    #[test]
    fn gesture_separates_translation_and_distance_and_resets() {
        let mut g = Gesture::default();
        let mut c = Camera::default();
        let p = Point(30., 40.);
        g.update(&mut c, p, Some([Point(0., 0.), Point(1000., 0.)]));
        g.update(&mut c, p, Some([Point(1100., -100.), Point(100., -100.)]));
        assert_eq!(c.scale(), 1.);
        let anchor = c.world(p);
        assert!(anchor.0 < p.0 && anchor.1 > p.1);
        g.update(&mut c, p, Some([Point(-150., -100.), Point(1350., -100.)]));
        assert_eq!(c.scale(), 1.5);
        assert_eq!(c.world(p), anchor);
        g.update(&mut c, p, None);
        g.update(&mut c, p, Some([Point(0., 0.), Point(500., 0.)]));
        assert_eq!(c.scale(), 1.5);
    }
}
