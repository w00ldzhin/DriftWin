use crate::{App, BAR, SCALES};
use windows_sys::Win32::UI::WindowsAndMessaging::GetClientRect;
use windows_sys::Win32::{Foundation::*, Graphics::Gdi::*};

unsafe fn fill(dc: HDC, r: RECT, color: u32) {
    unsafe {
        let brush = CreateSolidBrush(color);
        FillRect(dc, &r, brush);
        DeleteObject(brush);
    }
}
unsafe fn label(dc: HDC, text: &str, mut r: RECT, color: u32, format: u32) {
    let text: Vec<u16> = text.encode_utf16().collect();
    unsafe {
        SetTextColor(dc, color);
        DrawTextW(
            dc,
            text.as_ptr(),
            text.len() as i32,
            &mut r,
            format | DT_NOPREFIX | DT_SINGLELINE | DT_VCENTER | DT_END_ELLIPSIS,
        );
    }
}
pub fn draw(hwnd: HWND, app: &App) {
    unsafe {
        let mut ps = PAINTSTRUCT::default();
        let dc = BeginPaint(hwnd, &mut ps);
        let mut r = RECT::default();
        GetClientRect(hwnd, &mut r);
        fill(dc, r, 0x211810);
        let origin = app.camera.world(Default::default());
        let scale = app.camera.scale();
        let spacing = (80. * scale).clamp(28., 160.);
        let mut x = (-origin.0 * scale).rem_euclid(spacing);
        let brush = CreateSolidBrush(0x564133);
        while x < r.right as f64 {
            let mut y = (-origin.1 * scale).rem_euclid(spacing);
            while y < r.bottom as f64 {
                FillRect(
                    dc,
                    &RECT {
                        left: x as i32,
                        top: y as i32,
                        right: x as i32 + 2,
                        bottom: y as i32 + 2,
                    },
                    brush,
                );
                y += spacing;
            }
            x += spacing;
        }
        DeleteObject(brush);
        SetBkMode(dc, TRANSPARENT as i32);
        let font = CreateFontW(
            -17,
            0,
            0,
            0,
            500,
            0,
            0,
            0,
            DEFAULT_CHARSET as u32,
            0,
            0,
            CLEARTYPE_QUALITY as u32,
            0,
            windows_sys::core::w!("Segoe UI"),
        );
        let old = SelectObject(dc, font);
        fill(dc, RECT { bottom: BAR, ..r }, 0x302318);
        for (i, text) in ["25%", "50%", "100%", "150%", "Reset"].iter().enumerate() {
            let x = i as i32 * 72;
            let rect = RECT {
                left: x + 6,
                right: x + 70,
                top: 8,
                bottom: BAR - 8,
            };
            let on = SCALES.get(i) == Some(&scale);
            fill(dc, rect, if on { 0xd7d86b } else { 0x49382a });
            label(
                dc,
                text,
                rect,
                if on { 0x211810 } else { 0xfff8ed },
                DT_CENTER,
            );
        }
        let status = format!(
            "{:.0}%    |    {} windows    |    {}    {} frames    |    {}",
            scale * 100.,
            app.sources.len(),
            app.pad.status,
            app.pad.frames,
            app.notice
        );
        if r.right > 385 {
            label(
                dc,
                &status,
                RECT {
                    left: 380,
                    bottom: BAR,
                    ..r
                },
                0xfff8ed,
                DT_LEFT,
            );
        }
        if app.sources.is_empty() {
            for (i, line) in [
                "DRIFTWIN    /    TECHNICAL PREVIEW",
                "Switch to an application and press Ctrl + Alt + D to add its window.",
                "Repeat for a second app. Keep the originals open and restored.",
                "Pan with two fingers or middle drag. Pinch or use the scale buttons.",
                "Use the mouse wheel over a window to scroll. Ctrl + Alt + Q exits.",
            ]
            .iter()
            .enumerate()
            {
                let y = (r.bottom / 2 - 90).max(BAR) + i as i32 * 38;
                label(
                    dc,
                    line,
                    RECT {
                        top: y,
                        bottom: y + 32,
                        ..r
                    },
                    if i == 0 { 0xd7d86b } else { 0xfff8ed },
                    DT_CENTER,
                );
            }
        }
        SelectObject(dc, old);
        DeleteObject(font);
        EndPaint(hwnd, &ps);
    }
}
