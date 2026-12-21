use driftwin::{Camera, Gesture, Point};
use windows_sys::{
    Win32::{
        Foundation::*,
        Graphics::Gdi::ScreenToClient,
        System::LibraryLoader::*,
        UI::{
            Input::Pointer::*,
            WindowsAndMessaging::{GetCursorPos, PT_TOUCHPAD},
        },
    },
    core::{s, w},
};

type Register = unsafe extern "system" fn(HWND, i32) -> i32;
type Frame = unsafe extern "system" fn(u32, *mut u32, *mut POINTER_TOUCH_INFO) -> i32;

#[derive(Default)]
pub struct Touchpad {
    read: Option<Frame>,
    gesture: Gesture,
    last: Option<u32>,
    pub frames: u64,
    pub errors: u64,
    pub status: String,
    pub measure: bool,
    pub pairs: u64,
    pub changes: u64,
    pub starts: u64,
    pub offset_starts: u64,
    cursor: Option<(i32, i32)>,
}
impl Touchpad {
    pub fn register(&mut self, hwnd: HWND) {
        unsafe {
            // The installed SDK may predate these optional User32 entry points.
            let module = GetModuleHandleW(w!("user32.dll"));
            let reg = GetProcAddress(module, s!("RegisterTouchpadCapableWindow"));
            let frame = GetProcAddress(module, s!("GetPointerFrameTouchpadInfo"));
            let single = GetProcAddress(module, s!("GetPointerTouchpadInfo")).is_some();
            self.status = format!(
                "PTP unavailable (register={} frame={} single={single})",
                reg.is_some(),
                frame.is_some()
            );
            if let (Some(reg), Some(frame)) = (reg, frame) {
                let register: Register = std::mem::transmute(reg);
                if register(hwnd, 1) != 0 {
                    self.read = Some(std::mem::transmute::<
                        unsafe extern "system" fn() -> isize,
                        Frame,
                    >(frame));
                    self.status = format!("PTP registered (single={single})");
                } else {
                    self.status = format!("PTP error {}", GetLastError());
                }
            }
        }
    }

    pub fn handle(&mut self, hwnd: HWND, id: u32, camera: &mut Camera) -> bool {
        let Some(read) = self.read else { return false };
        unsafe {
            let mut kind = 0;
            if GetPointerType(id, &mut kind) == 0 || kind != PT_TOUCHPAD {
                return false;
            }
            let mut data = [POINTER_TOUCH_INFO::default(); 16];
            let mut n = data.len() as u32;
            if read(id, &mut n, data.as_mut_ptr()) == 0 || n == 0 || n as usize > data.len() {
                self.errors += 1;
                self.reset();
                return true;
            }
            let first = data[0].pointerInfo;
            if self.last == Some(first.frameId) {
                return true;
            }
            self.last = Some(first.frameId);
            self.frames += 1;
            let mut anchor = first.ptPixelLocation;
            if ScreenToClient(hwnd, &mut anchor) == 0
                || n != 2
                || data[..2].iter().any(|d| {
                    d.pointerInfo.pointerFlags & (POINTER_FLAG_INCONTACT | POINTER_FLAG_CANCELED)
                        != POINTER_FLAG_INCONTACT
                })
            {
                self.gesture = Gesture::default();
                self.cursor = None;
                return true;
            }
            if self.measure {
                let mut pos = POINT::default();
                if GetCursorPos(&mut pos) != 0 {
                    let current = (pos.x, pos.y);
                    if let Some(previous) = self.cursor.replace(current) {
                        self.pairs += 1;
                        self.changes += u64::from(previous != current);
                    } else {
                        self.starts += 1;
                        self.offset_starts += u64::from(
                            current != (first.ptPixelLocation.x, first.ptPixelLocation.y),
                        );
                    }
                }
            }
            let point = |p: POINT| Point(p.x as f64, p.y as f64);
            self.gesture.update(
                camera,
                point(anchor),
                Some([
                    point(first.ptHimetricLocation),
                    point(data[1].pointerInfo.ptHimetricLocation),
                ]),
            );
            true
        }
    }
    pub fn reset(&mut self) {
        self.cursor = None;
        self.last = None;
        self.gesture = Gesture::default();
    }
}
