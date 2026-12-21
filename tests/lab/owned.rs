use crate::{App, source::Source};
use windows_sys::Win32::Graphics::Dwm::*;
use windows_sys::Win32::{Foundation::*, UI::WindowsAndMessaging::*};

#[test]
fn match_only_the_frame_used_by_the_thumbnail() {
    let window = RECT {
        left: -100,
        top: 0,
        right: 703,
        bottom: 630,
    };
    let visible = RECT {
        left: -91,
        top: 0,
        right: 694,
        bottom: 621,
    };
    assert_eq!(choose_frame(window, visible, [785, 621]).left, -91);
    assert_eq!(choose_frame(window, visible, [785, 630]).left, -100);
    assert_eq!(choose_frame(window, visible, [803, 630]).left, -100);
}

fn choose_frame(window: RECT, visible: RECT, size: [i32; 2]) -> RECT {
    if [visible.right - visible.left, visible.bottom - visible.top] == size {
        visible
    } else {
        window
    }
}

pub fn frame(hwnd: HWND, window: RECT, size: [i32; 2]) -> RECT {
    let mut visible = RECT::default();
    let hr = unsafe {
        DwmGetWindowAttribute(
            hwnd,
            DWMWA_EXTENDED_FRAME_BOUNDS as u32,
            (&raw mut visible).cast(),
            size_of::<RECT>() as u32,
        )
    };
    if hr < 0 {
        window
    } else {
        choose_frame(window, visible, size)
    }
}

unsafe extern "system" fn collect(hwnd: HWND, param: LPARAM) -> i32 {
    unsafe {
        (&mut *(param as *mut Vec<HWND>)).push(hwnd);
    }
    1
}

// Only direct owned windows of an explicitly registered root on its GUI thread.
pub fn discover(app: &mut App, host: HWND) {
    let mut add = Vec::new();
    for parent in &app.sources {
        if !parent.valid() || app.owned.contains(&parent.hwnd) {
            continue;
        }
        unsafe {
            let mut list = Vec::<HWND>::new();
            let tid = GetWindowThreadProcessId(parent.hwnd, std::ptr::null_mut());
            if tid == 0 {
                continue;
            }
            EnumThreadWindows(tid, Some(collect), &mut list as *mut _ as isize);
            for h in list {
                if GetWindow(h, GW_OWNER) != parent.hwnd
                    || IsWindowVisible(h) == 0
                    || app.sources.iter().any(|s| s.hwnd == h)
                {
                    continue;
                }
                let mut a = RECT::default();
                let mut b = RECT::default();
                if GetWindowRect(parent.hwnd, &mut a) == 0 || GetWindowRect(h, &mut b) == 0 {
                    continue;
                }
                if let Ok(mut s) = Source::open(host, h, parent.origin) {
                    let a = frame(parent.hwnd, a, parent.size);
                    let b = frame(h, b, s.size);
                    s.origin.0 += (b.left - a.left) as f64;
                    s.origin.1 += (b.top - a.top) as f64;
                    add.push(s);
                }
            }
        }
    }
    app.owned
        .retain(|h| app.sources.iter().any(|s| s.hwnd == *h));
    if !add.is_empty() {
        println!("owned added={}", add.len());
        app.owned.extend(add.iter().map(|s| s.hwnd));
        app.sources.extend(add);
        app.render(host);
    }
}
