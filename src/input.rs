use crate::source::Source;
use driftwin::Point;
use windows_sys::Win32::{
    Foundation::*,
    Graphics::Gdi::ScreenToClient,
    UI::{Input::KeyboardAndMouse::*, WindowsAndMessaging::*},
};

pub fn unpack(l: LPARAM) -> POINT {
    POINT {
        x: l as i16 as i32,
        y: (l >> 16) as i16 as i32,
    }
}
fn pack(p: POINT) -> Option<LPARAM> {
    let x = i16::try_from(p.x).ok()? as u16;
    let y = i16::try_from(p.y).ok()? as u16;
    Some(((y as u32) << 16 | x as u32) as isize)
}

struct Drag {
    root: HWND,
    child: HWND,
    up: u32,
    last: LPARAM,
}

#[derive(Default)]
pub struct Mouse {
    drag: Option<Drag>,
    pub pan: Option<Point>,
    pub focus_failures: u32,
    pub post_failures: u32,
}

impl Mouse {
    pub fn cancel(&mut self, host: HWND) {
        unsafe {
            self.pan = None;
            if let Some(d) = self.drag.take()
                && GetAncestor(d.child, GA_ROOT) == d.root
            {
                PostMessageW(d.child, d.up, 0, d.last);
            }
            if GetCapture() == host {
                ReleaseCapture();
            }
        }
    }

    pub fn route(&mut self, host: HWND, sources: &[Source], p: Point, msg: u32, keys: WPARAM) {
        let wheel = matches!(msg, WM_MOUSEWHEEL | WM_MOUSEHWHEEL);
        let down = matches!(msg, WM_LBUTTONDOWN | WM_RBUTTONDOWN);
        let up = matches!(msg, WM_LBUTTONUP | WM_RBUTTONUP);
        if up && self.drag.as_ref().is_none_or(|d| d.up != msg) {
            return;
        }
        if down && self.drag.is_some() {
            return;
        }
        let drag = self.drag.as_ref().filter(|_| !wheel);
        let target = sources.iter().rev().find(|s| match drag {
            Some(d) => s.hwnd == d.root,
            None => s.projection.is_some_and(|r| r.hit(p).is_some()),
        });
        let result = target.and_then(|s| {
            let mut pos = s.screen(p)?;
            let child = match drag {
                Some(d) => d.child,
                None => s.child(pos)?,
            };
            unsafe {
                if GetAncestor(child, GA_ROOT) != s.hwnd {
                    return None;
                }
                if !wheel && ScreenToClient(child, &mut pos) == 0 {
                    return None;
                }
            }
            Some((s.hwnd, child, pack(pos)?))
        });
        let Some((root, child, coords)) = result else {
            if up {
                self.cancel(host)
            }
            return;
        };
        unsafe {
            if down {
                if GetForegroundWindow() != root && SetForegroundWindow(root) == 0 {
                    self.focus_failures += 1;
                }
                SetCapture(host);
                self.drag = Some(Drag {
                    root,
                    child,
                    up: if msg == WM_LBUTTONDOWN {
                        WM_LBUTTONUP
                    } else {
                        WM_RBUTTONUP
                    },
                    last: coords,
                });
            }
            if !wheel && let Some(d) = self.drag.as_mut() {
                d.last = coords
            }
            if PostMessageW(child, msg, keys, coords) == 0 {
                self.post_failures += 1;
            }
            if up {
                self.drag = None;
                if GetCapture() == host {
                    ReleaseCapture();
                }
            }
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn signed_coordinates_survive_packing() {
        for (x, y) in [(-32768, 32767), (0, -100), (-55, -24)] {
            let p = unpack(pack(POINT { x, y }).unwrap());
            assert_eq!((p.x, p.y), (x, y));
        }
        assert!(pack(POINT { x: 32768, y: 0 }).is_none());
    }
}
