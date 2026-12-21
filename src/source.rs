use driftwin::{Camera, Point, Projection};
use windows_sys::Win32::{
    Foundation::*,
    Graphics::{Dwm::*, Gdi::*},
    UI::WindowsAndMessaging::*,
};

pub struct Source {
    pub hwnd: HWND,
    pid: u32,
    thread: u32,
    thumbnail: isize,
    pub origin: Point,
    pub size: [i32; 2],
    pub projection: Option<Projection>,
}

impl Drop for Source {
    fn drop(&mut self) {
        unsafe {
            DwmUnregisterThumbnail(self.thumbnail);
        }
    }
}

impl Source {
    pub fn open(host: HWND, hwnd: HWND, origin: Point) -> Result<Self, String> {
        unsafe {
            let mut pid = 0;
            let thread = GetWindowThreadProcessId(hwnd, &mut pid);
            if thread == 0
                || hwnd == host
                || hwnd == GetShellWindow()
                || hwnd == GetDesktopWindow()
                || GetAncestor(hwnd, GA_ROOT) != hwnd
                || IsWindowVisible(hwnd) == 0
                || IsIconic(hwnd) != 0
            {
                return Err("Select a visible, restored application".into());
            }
            let mut thumbnail = 0;
            let hr = DwmRegisterThumbnail(host, hwnd, &mut thumbnail);
            if hr < 0 {
                return Err(format!("DWM registration: {hr:#x}"));
            }
            let mut s = Self {
                hwnd,
                pid,
                thread,
                thumbnail,
                origin,
                size: [0, 0],
                projection: None,
            };
            if !s.refresh() {
                return Err("Source size unavailable".into());
            }
            Ok(s)
        }
    }
    pub fn valid(&self) -> bool {
        let mut pid = 0;
        unsafe { GetWindowThreadProcessId(self.hwnd, &mut pid) == self.thread && pid == self.pid }
    }
    pub fn refresh(&mut self) -> bool {
        let mut size = SIZE::default();
        unsafe {
            if !self.valid()
                || IsWindowVisible(self.hwnd) == 0
                || IsIconic(self.hwnd) != 0
                || DwmQueryThumbnailSourceSize(self.thumbnail, &mut size) < 0
                || size.cx <= 0
                || size.cy <= 0
            {
                return false;
            }
        }
        self.size = [size.cx, size.cy];
        true
    }

    pub fn render(&mut self, camera: &Camera, client: RECT, bar: i32) -> bool {
        self.projection = None;
        let mut props = DWM_THUMBNAIL_PROPERTIES {
            dwFlags: DWM_TNP_VISIBLE,
            ..Default::default()
        };
        if let Some(p) = camera.project(self.origin, self.size) {
            let [l, t, r, b] = p.bounds;
            let dest = RECT {
                left: l.max(0),
                top: t.max(bar),
                right: r.min(client.right),
                bottom: b.min(client.bottom),
            };
            if dest.left < dest.right && dest.top < dest.bottom {
                let [x, y] = p.local(Point(dest.left as f64, dest.top as f64));
                let [end_x, end_y] = p.local(Point(dest.right as f64, dest.bottom as f64));
                props.dwFlags |= DWM_TNP_RECTDESTINATION | DWM_TNP_RECTSOURCE;
                props.fVisible = 1;
                props.rcDestination = dest;
                props.rcSource = RECT {
                    left: x,
                    top: y,
                    right: end_x.max(x + 1),
                    bottom: end_y.max(y + 1),
                };
                self.projection = Some(p);
            }
        }
        if unsafe { DwmUpdateThumbnailProperties(self.thumbnail, &props) } < 0 {
            self.projection = None;
            return false;
        }
        true
    }

    // DWM projects the entire source, including its non-client area.
    pub fn screen(&self, p: Point) -> Option<POINT> {
        let [x, y] = self.projection?.local(p);
        let mut rect = RECT::default();
        if !self.valid() || unsafe { GetWindowRect(self.hwnd, &mut rect) } == 0 {
            return None;
        }
        let map = |v: i32, lo: i32, hi: i32, size: i32| {
            (lo as f64 + (v as f64 * (hi - lo) as f64 / size as f64).round()) as i32
        };
        Some(POINT {
            x: map(x, rect.left, rect.right, self.size[0]),
            y: map(y, rect.top, rect.bottom, self.size[1]),
        })
    }

    pub fn child(&self, screen: POINT) -> Option<HWND> {
        let mut target = self.hwnd;
        unsafe {
            for _ in 0..32 {
                let mut local = screen;
                if ScreenToClient(target, &mut local) == 0 {
                    return None;
                }
                let next = ChildWindowFromPointEx(
                    target,
                    local,
                    CWP_SKIPDISABLED | CWP_SKIPINVISIBLE | CWP_SKIPTRANSPARENT,
                );
                if next.is_null() {
                    return None;
                }
                if next == target {
                    return Some(target);
                }
                target = next;
            }
        }
        None
    }
}
