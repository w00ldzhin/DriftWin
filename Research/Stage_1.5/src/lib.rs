//! Coordinates are physical pixels. The destination is the actual rounded rectangle.
#[unsafe(no_mangle)]
pub extern "C" fn cell(pixel: i32, start: i32, extent: i32, source: i32) -> i32 {
    if extent <= 0 || source <= 0 {
        return i32::MIN;
    }
    let rel = i64::from(pixel) - i64::from(start);
    let v = (rel * i64::from(source)).div_euclid(extent.into());
    i32::try_from(v).unwrap_or(i32::MIN)
}

/// Commit only after observing the new geometry and owner. An uncertain
/// transition invalidates the previous target instead of replaying input.
#[derive(Default)]
pub struct Epoch {
    active: Option<(u64, u64)>,
    transaction: Option<u64>,
    last: u64,
}
impl Epoch {
    pub fn publish(&mut self, id: u64, expected: u64, observed: Option<u64>) -> bool {
        self.active = None;
        if id <= self.last || observed != Some(expected) || expected == 0 {
            self.transaction = None;
            self.last = self.last.max(id);
            return false;
        }
        self.last = id;
        if self.transaction.is_some_and(|h| h != expected) {
            self.transaction = None;
        }
        self.active = Some((id, expected));
        true
    }
    pub fn edge(&mut self, id: u64, target: u64, down: bool) -> bool {
        if self.active != Some((id, target)) || down == self.transaction.is_some() {
            self.transaction = None;
            return false;
        }
        self.transaction = down.then_some(target);
        true
    }
}

#[derive(Debug, PartialEq, Eq, Clone, Copy)]
pub enum Step {
    Down,
    Move(i32),
    Up,
    Cancel,
}
/// Admission is transactional. The caller must stop the producer on Full.
pub fn admit(queue: &mut Vec<Step>, limit: usize, path: &[Step], endpoint_only: bool) -> bool {
    if !matches!(path, [Step::Down, .., Step::Up | Step::Cancel])
        || path[1..path.len() - 1]
            .iter()
            .any(|p| !matches!(p, Step::Move(_)))
    {
        return false;
    }
    let n = if endpoint_only {
        path.len().min(3)
    } else {
        path.len()
    };
    if limit.saturating_sub(queue.len()) < n {
        return false;
    }
    queue.push(Step::Down);
    queue.extend_from_slice(&path[path.len() - n + 1..]);
    true
}

#[cfg(test)]
mod tests {
    use super::*;
    use driftwin::{Camera, Point};

    #[test]
    fn refuse_stale_or_cross_target_release() {
        let mut s = Epoch::default();
        assert!(s.publish(1, 4, Some(4)) && s.edge(1, 4, true));
        assert!(s.publish(2, 4, Some(4)) && s.edge(2, 4, false));
        assert!(!s.edge(2, 4, false));
        assert!(s.edge(2, 4, true));
        assert!(s.publish(3, 5, Some(5)));
        assert!(!s.edge(3, 5, false));
        assert!(!s.publish(4, 5, None));
        assert!(!s.publish(3, 4, Some(4)));
        assert!(!s.edge(3, 5, true));
    }
    #[test]
    fn coalescing_can_erase_a_drag_and_admission_never_splits_edges() {
        use Step::*;
        let path = [Down, Move(12), Move(1), Up];
        let mut q = vec![];
        assert!(!admit(&mut q, 3, &path, false));
        assert!(q.is_empty());
        assert!(admit(&mut q, 3, &path, true));
        assert_eq!(q, [Down, Move(1), Up]);
        assert!(!admit(&mut q, 4, &[Down, Cancel], false));
        assert!(admit(&mut q, 5, &[Down, Cancel], false));
        assert_eq!(q[3..], [Down, Cancel]);
        assert!(admit(&mut q, 9, &path, false));
        assert_eq!(q[5..], path);
    }
    #[test]
    fn translation_does_not_follow_a_second_point_or_a_new_camera() {
        for w in [90, 180, 225, 270, 360, 409, 540, 720] {
            let pos = 132;
            let left = pos - cell(pos, 100, w, 360);
            let delta = pos + 12 - left - cell(pos + 12, 100, w, 360);
            assert_eq!(delta == 0, w == 360);
            assert_ne!(pos - left, cell(pos, 108, w, 360));
        }
        assert_eq!(cell(0, 0, 0, 1), i32::MIN);
    }

    #[test]
    fn last_pixel_is_inside_even_at_double_size() {
        assert_eq!(cell(235, -4, 240, 120), 119);
        assert_eq!(cell(236, -4, 240, 120), 120);
    }

    #[test]
    fn dpi_camera_viewport_and_negative_screen() {
        for dpi in [96, 120, 144, 192] {
            let extent = 321 * dpi / 96;
            for zoom in [0.25, 0.5, 0.625, 0.75, 1., 1.137, 1.5, 2.] {
                let mut camera = Camera::default();
                camera.pan(Point(27.125, -3.5));
                camera.zoom(Point(250., 70.), zoom);
                let rect = camera.project(Point(350.125, 77.), [extent, 163]).unwrap();
                let [l, t, r, b] = rect.bounds;
                for x in l - 1..=r {
                    for y in [t - 1, t, b - 1, b] {
                        assert_eq!(
                            rect.local(Point(x as f64, y as f64)),
                            [
                                cell(x - 1920, l - 1920, r - l, extent),
                                cell(y + 37, t + 37, b - t, 163)
                            ]
                        );
                    }
                }
            }
        }
    }
}
