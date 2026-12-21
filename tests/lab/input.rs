use crate::source::Source;
#[path = "wpf.rs"]
mod wpf;
#[allow(dead_code)]
mod legacy {
    include!("legacy.rs");
}
use driftwin::Point;
use std::sync::mpsc::{SyncSender, sync_channel};
use std::sync::{
    Arc,
    atomic::{AtomicBool, Ordering},
};
use std::{sync::atomic::AtomicUsize, time::Instant};
use windows::Win32::UI::Accessibility::UIA_ButtonControlTypeId as BUTTON;
use windows::Win32::UI::Accessibility::UIA_DocumentControlTypeId as DOCUMENT;
use windows::Win32::UI::Accessibility::UIA_EditControlTypeId as EDIT;
use windows::Win32::UI::Accessibility::UIA_ListItemControlTypeId as LISTITEM;
use windows::Win32::UI::Accessibility::UIA_MenuItemControlTypeId as MENUITEM;
use windows::Win32::UI::Accessibility::UIA_TextControlTypeId as TEXT;
use windows::Win32::{
    Foundation::{HWND as Handle, POINT as Position, RECT},
    System::Com::*,
    UI::Accessibility::*,
};
use windows::core::Result;
use windows_sys::Win32::Graphics::Gdi::ScreenToClient;
use windows_sys::Win32::System::Threading::*;
use windows_sys::Win32::{
    Foundation::*,
    UI::{Input::KeyboardAndMouse::*, WindowsAndMessaging::*},
};

type Pos = (i32, i32);
fn keep_focus(managed: bool, same: Option<bool>) -> bool {
    managed && same.unwrap_or(true)
}
fn native_route(class: &str, path: &str) -> bool {
    class == "Chrome_WidgetWin_1"
        && path.rsplit('\\').next().is_some_and(|s| {
            s.eq_ignore_ascii_case("chrome.exe") || s.eq_ignore_ascii_case("code.exe")
        })
}
fn chromium(h: HWND) -> bool {
    unsafe {
        let mut class = [0; 64];
        let n = GetClassNameW(h, class.as_mut_ptr(), 64);
        let class = String::from_utf16_lossy(&class[..n as usize]);
        if class != "Chrome_WidgetWin_1" {
            return false;
        }
        let mut pid = 0;
        GetWindowThreadProcessId(h, &mut pid);
        let process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, 0, pid);
        if process.is_null() {
            return false;
        }
        let mut path = [0; 1024];
        let mut len = path.len() as u32;
        let ok = QueryFullProcessImageNameW(process, 0, path.as_mut_ptr(), &mut len);
        CloseHandle(process);
        ok != 0 && native_route(&class, &String::from_utf16_lossy(&path[..len as usize]))
    }
}
fn admit(msg: u32, queued: usize) -> bool {
    match msg {
        WM_MOUSEMOVE => queued < 4,
        WM_LBUTTONUP => queued < 32,
        _ => queued < 31,
    }
}
fn drag_motion(keys: WPARAM) -> bool {
    const MK_LBUTTON: usize = 1;
    keys & MK_LBUTTON != 0
}
fn moved(a: Pos, b: Pos) -> bool {
    a.0.abs_diff(b.0) > 2 || a.1.abs_diff(b.1) > 2
}
fn area(r: RECT, p: Pos) -> Option<i64> {
    ((r.left..r.right).contains(&p.0) && (r.top..r.bottom).contains(&p.1))
        .then(|| (r.right as i64 - r.left as i64) * (r.bottom as i64 - r.top as i64))
}
pub fn unpack(l: LPARAM) -> POINT {
    POINT {
        x: l as i16 as i32,
        y: (l >> 16) as i16 as i32,
    }
}
#[derive(Clone, Copy)]
struct Event {
    at: Instant,
    window: usize,
    pid: u32,
    p: Pos,
    msg: u32,
    delta: i16,
}
struct Active {
    window: usize,
    start: Pos,
    element: IUIAutomationElement,
    range: Option<(IUIAutomationTextPattern, IUIAutomationTextRange)>,
    mapping: Option<wpf::Mapping>,
    thumb: Option<Thumb>,
}
fn scroll_value(min: f64, max: f64, initial: f64, travel: i32, dy: i32) -> Option<f64> {
    (travel > 0 && max > min && min.is_finite() && max.is_finite() && initial.is_finite())
        .then(|| (initial + (max - min) * f64::from(dy) / f64::from(travel)).clamp(min, max))
}
struct Thumb {
    provider: IUIAutomationScrollPattern,
    initial: f64,
    travel: i32,
}
fn vertical_thumb(
    uia: &IUIAutomation,
    bar: &IUIAutomationElement,
    p: Pos,
) -> Result<Option<Thumb>> {
    unsafe {
        let b = bar.CurrentBoundingRectangle()?;
        if b.bottom - b.top <= b.right - b.left {
            return Ok(None);
        }
        let mut top = b.top;
        let mut bottom = b.bottom;
        let mut height = 0;
        let controls = bar.FindAll(TreeScope_Children, &uia.CreateTrueCondition()?)?;
        for i in 0..controls.Length()? {
            let el = controls.GetElement(i)?;
            let kind = el.CurrentControlType()?;
            let r = el.CurrentBoundingRectangle()?;
            if kind == UIA_ThumbControlTypeId && area(r, p).is_some() {
                height = r.bottom - r.top
            }
            if kind == BUTTON && r.top == b.top {
                top = r.bottom
            }
            if kind == BUTTON && r.bottom == b.bottom {
                bottom = r.top
            }
        }
        let travel = bottom - top - height;
        println!(
            "UIA scroll structure children={} thumb={} travel={}",
            controls.Length()?,
            height,
            travel
        );
        if height <= 0 || travel <= 0 {
            return Ok(None);
        }
        let parent = uia.ControlViewWalker()?.GetParentElement(bar)?;
        let provider =
            parent.GetCurrentPatternAs::<IUIAutomationScrollPattern>(UIA_ScrollPatternId)?;
        if !provider.CurrentVerticallyScrollable()?.as_bool() {
            return Ok(None);
        }
        println!("UIA thumb");
        Ok(Some(Thumb {
            initial: provider.CurrentVerticalScrollPercent()?,
            travel,
            provider,
        }))
    }
}

// Resolve a control inside the chosen source. Avoid invoking arbitrary ancestors.
fn hit(uia: &IUIAutomation, event: Event) -> Result<Option<IUIAutomationElement>> {
    unsafe {
        let root = uia.ElementFromHandle(Handle(event.window as _))?;
        // Fetch geometry once per hit, without reusing stale state between presses.
        let cache = uia.CreateCacheRequest()?;
        for id in [
            UIA_BoundingRectanglePropertyId,
            UIA_ControlTypePropertyId,
            UIA_IsEnabledPropertyId,
            UIA_IsOffscreenPropertyId,
        ] {
            cache.AddProperty(id)?;
        }
        let nodes =
            root.FindAllBuildCache(TreeScope_Descendants, &uia.CreateTrueCondition()?, &cache)?;
        let mut candidate = None;
        let mut smallest = i64::MAX;
        for i in 0..nodes.Length()? {
            let Ok(el) = nodes.GetElement(i) else {
                continue;
            };
            let Ok(r) = el.CachedBoundingRectangle() else {
                continue;
            };
            let Some(size) = area(r, event.p) else {
                continue;
            };
            if size >= smallest
                || !el.CachedIsEnabled()?.as_bool()
                || el.CachedIsOffscreen()?.as_bool()
            {
                continue;
            }
            let kind = el.CachedControlType()?;
            if kind != UIA_ScrollBarControlTypeId
                && !matches!(kind, BUTTON | MENUITEM | LISTITEM | EDIT | DOCUMENT)
                && !(kind == TEXT && el.CurrentClassName()? == "TermControl")
            {
                continue;
            }
            if kind == DOCUMENT && el.CurrentClassName()? != "RichEditD2DPT" {
                continue;
            }
            if kind == EDIT
                && el
                    .GetCurrentPatternAs::<IUIAutomationTextPattern>(UIA_TextPatternId)
                    .is_err()
            {
                continue;
            }
            candidate = Some(el);
            smallest = size;
        }
        Ok(candidate)
    }
}
fn dispatch(uia: &IUIAutomation, active: &mut Option<Active>, ev: Event) -> Result<()> {
    use TextPatternRangeEndpoint_End as END;
    use TextPatternRangeEndpoint_Start as START;
    let pos = Position {
        x: ev.p.0,
        y: ev.p.1,
    };
    unsafe {
        let mut pid = 0;
        if GetWindowThreadProcessId(ev.window as HWND, &mut pid) == 0
            || pid != ev.pid
            || IsWindowEnabled(ev.window as HWND) == 0
        {
            *active = None;
            return Ok(());
        }
        if matches!(ev.msg, WM_MOUSEMOVE | WM_LBUTTONUP) {
            let Some(a) = active.as_ref().filter(|a| a.window == ev.window) else {
                return Ok(());
            };
            if let Some(t) = &a.thumb {
                if let Some(value) = scroll_value(0., 100., t.initial, t.travel, ev.p.1 - a.start.1)
                {
                    t.provider.SetScrollPercent(-1., value)?;
                }
            } else if let Some((text, anchor)) = &a.range {
                if moved(a.start, ev.p) {
                    let end = match &a.mapping {
                        Some(m) => m.resolve(text, pos)?,
                        None => text.RangeFromPoint(pos)?,
                    };
                    let range = anchor.Clone()?;
                    if range.CompareEndpoints(START, &end, START)? > 0 {
                        range.MoveEndpointByRange(START, &end, START)?;
                    } else {
                        range.MoveEndpointByRange(END, &end, START)?;
                    }
                    range.Select()?;
                } else if ev.msg == WM_LBUTTONUP {
                    anchor.Select()?;
                }
            } else if ev.msg == WM_LBUTTONUP
                && (a.element.CurrentControlType()? == BUTTON || !moved(a.start, ev.p))
                && area(a.element.CurrentBoundingRectangle()?, ev.p).is_some()
            {
                match a.element.CurrentControlType()? {
                    BUTTON | MENUITEM => {
                        a.element
                            .GetCurrentPatternAs::<IUIAutomationInvokePattern>(UIA_InvokePatternId)?
                            .Invoke()?;
                        println!("UIA Invoke");
                    }
                    LISTITEM => a
                        .element
                        .GetCurrentPatternAs::<IUIAutomationSelectionItemPattern>(
                            UIA_SelectionItemPatternId,
                        )?
                        .Select()?,
                    _ => {}
                }
            }
            return Ok(());
        }
        if ev.msg == WM_LBUTTONDOWN {
            *active = None;
        }
        let Some(el) = hit(uia, ev)? else {
            println!("UIA miss message={}", ev.msg);
            return Ok(());
        };
        match ev.msg {
            WM_RBUTTONUP if matches!(el.CurrentControlType()?, EDIT | DOCUMENT) => {
                if GetForegroundWindow() == ev.window as HWND
                    && el.CurrentHasKeyboardFocus()?.as_bool()
                {
                    let h = ev.window as HWND;
                    PostMessageW(h, WM_KEYDOWN, VK_APPS as usize, 0);
                    PostMessageW(h, WM_KEYUP, VK_APPS as usize, 0);
                }
            }
            WM_MOUSEWHEEL => {
                let scroll =
                    el.GetCurrentPatternAs::<IUIAutomationScrollPattern>(UIA_ScrollPatternId)?;
                scroll.Scroll(
                    ScrollAmount_NoAmount,
                    if ev.delta > 0 {
                        ScrollAmount_SmallDecrement
                    } else {
                        ScrollAmount_SmallIncrement
                    },
                )?;
            }
            WM_LBUTTONDOWN => {
                println!("UIA hit {}", el.CurrentControlType()?.0);
                let thumb = if el.CurrentControlType()? == UIA_ScrollBarControlTypeId {
                    vertical_thumb(uia, &el, ev.p)?
                } else {
                    None
                };
                let mut mapping = None;
                let range = if matches!(el.CurrentControlType()?, EDIT | DOCUMENT | TEXT) {
                    let text =
                        el.GetCurrentPatternAs::<IUIAutomationTextPattern>(UIA_TextPatternId)?;
                    // Focus can scroll a provider to an old caret. Resolve the visible point first.
                    mapping = wpf::Mapping::detect(ev.window as HWND, &el, &text);
                    let anchor = match &mapping {
                        Some(m) => m.resolve(&text, pos)?,
                        None => text.RangeFromPoint(pos)?,
                    };
                    anchor.MoveEndpointByRange(END, &anchor, START)?;
                    if !el.CurrentHasKeyboardFocus()?.as_bool() {
                        el.SetFocus()?;
                    }
                    anchor.Select()?;
                    Some((text, anchor))
                } else {
                    None
                };
                *active = Some(Active {
                    window: ev.window,
                    start: ev.p,
                    element: el,
                    mapping,
                    range,
                    thumb,
                });
            }
            _ => {}
        }
    }
    Ok(())
}

pub struct Mouse {
    requested: Option<HWND>,
    original: legacy::Mouse,
    native_up: Option<u32>,
    queued: Arc<AtomicUsize>,
    coalesced: usize,
    pending_move: Arc<AtomicBool>,
    tx: SyncSender<Event>,
    drag: Option<HWND>,
    pub pan: Option<Point>,
    pub focus_failures: u32,
    pub post_failures: u32,
}
impl Default for Mouse {
    fn default() -> Self {
        let (tx, rx) = sync_channel::<Event>(32);
        let queued = Arc::new(AtomicUsize::new(0));
        let count = queued.clone();
        let pending_move = Arc::new(AtomicBool::new(false));
        let moving = pending_move.clone();
        // Keep synchronous provider calls off the canvas / precision touchpad thread.
        std::thread::spawn(move || unsafe {
            if CoInitializeEx(None, COINIT_MULTITHREADED).is_err() {
                return;
            }
            if let Ok(uia) =
                CoCreateInstance::<_, IUIAutomation>(&CUIAutomation, None, CLSCTX_INPROC_SERVER)
            {
                let mut active = None;
                while let Ok(ev) = rx.recv() {
                    count.fetch_sub(1, Ordering::Relaxed);
                    let start = Instant::now();
                    if ev.msg == WM_MOUSEMOVE {
                        moving.store(false, Ordering::Relaxed);
                    }
                    let result = dispatch(&uia, &mut active, ev);
                    let service = start.elapsed();
                    println!(
                        "completed wait_us={} service_us={} ok={}",
                        start.duration_since(ev.at).as_micros(),
                        service.as_micros(),
                        u8::from(result.is_ok())
                    );
                    if let Err(e) = result {
                        println!("UIA error {:?}", e.code());
                    }
                    if ev.msg == WM_LBUTTONUP {
                        active = None
                    }
                }
            }
            CoUninitialize();
        });
        Self {
            requested: None,
            original: legacy::Mouse::default(),
            native_up: None,
            queued,
            coalesced: 0,
            pending_move,
            tx,
            drag: None,
            pan: None,
            focus_failures: 0,
            post_failures: 0,
        }
    }
}
impl Mouse {
    pub fn retain_focus(&self, host: HWND, sources: &[Source]) -> bool {
        unsafe {
            let current = GetForegroundWindow();
            let managed = sources.iter().any(|s| s.hwnd == current && s.valid());
            let mut cursor = POINT::default();
            if GetCursorPos(&mut cursor) == 0 || ScreenToClient(host, &mut cursor) == 0 {
                return false;
            }
            let p = Point(cursor.x as f64, cursor.y as f64);
            let target = sources
                .iter()
                .rev()
                .find(|s| s.projection.is_some_and(|r| r.hit(p).is_some()));
            keep_focus(
                managed,
                if cursor.y < crate::BAR {
                    None
                } else {
                    target.map(|s| s.hwnd == current)
                },
            )
        }
    }
    pub fn verify_focus(&mut self) {
        if let Some(h) = self.requested.take() {
            unsafe {
                let mut gui = GUITHREADINFO {
                    cbSize: std::mem::size_of::<GUITHREADINFO>() as u32,
                    ..Default::default()
                };
                let fg = GetForegroundWindow() == h;
                let focused = fg
                    && GetGUIThreadInfo(0, &mut gui) != 0
                    && !gui.hwndFocus.is_null()
                    && GetAncestor(gui.hwndFocus, GA_ROOT) == h;
                println!("focus foreground={fg} child={focused}");
            }
        }
    }
    pub fn summary(&self) {
        println!(
            "queue remaining={} motion_coalesced={}",
            self.queued.load(Ordering::Relaxed),
            self.coalesced
        );
    }
    pub fn cancel(&mut self, host: HWND) {
        self.native_up = None;
        self.original.cancel(host);
        self.drag = None;
        self.pan = None;
        unsafe {
            if GetCapture() == host {
                ReleaseCapture();
            }
        }
    }
    pub fn route(&mut self, host: HWND, sources: &[Source], p: Point, msg: u32, keys: WPARAM) {
        if msg == WM_LBUTTONDOWN {
            self.requested = sources
                .iter()
                .rev()
                .find(|s| s.valid() && s.projection.is_some_and(|r| r.hit(p).is_some()))
                .map(|s| s.hwnd);
        }
        let native = self.native_up.is_some()
            || (self.drag.is_none()
                && msg != WM_MOUSEMOVE
                && sources
                    .iter()
                    .rev()
                    .find(|s| s.valid() && s.projection.is_some_and(|r| r.hit(p).is_some()))
                    .is_some_and(|s| chromium(s.hwnd)));
        if native {
            if self.native_up.is_none() {
                self.native_up = match msg {
                    WM_LBUTTONDOWN => Some(WM_LBUTTONUP),
                    WM_RBUTTONDOWN => Some(WM_RBUTTONUP),
                    _ => None,
                };
            }
            self.original.route(host, sources, p, msg, keys);
            self.focus_failures += std::mem::take(&mut self.original.focus_failures);
            self.post_failures += std::mem::take(&mut self.original.post_failures);
            if self.native_up == Some(msg) {
                self.native_up = None
            }
            return;
        }
        if !matches!(
            msg,
            WM_LBUTTONDOWN | WM_LBUTTONUP | WM_MOUSEMOVE | WM_MOUSEWHEEL | WM_RBUTTONUP
        ) {
            return;
        }
        let dragging = matches!(msg, WM_MOUSEMOVE | WM_LBUTTONUP);
        if msg == WM_MOUSEMOVE && !drag_motion(keys) {
            return;
        }
        if dragging && self.drag.is_none() {
            return;
        }
        let s = sources.iter().rev().find(|s| {
            if dragging {
                Some(s.hwnd) == self.drag
            } else {
                s.projection.is_some_and(|r| r.hit(p).is_some())
            }
        });
        if msg == WM_LBUTTONUP {
            self.cancel(host);
        }
        let Some(s) = s else { return };
        let Some(pos) = s.screen(p) else { return };
        if !admit(msg, self.queued.load(Ordering::Relaxed)) {
            if msg == WM_MOUSEMOVE {
                self.coalesced += 1
            } else {
                self.post_failures += 1
            }
            return;
        }
        unsafe {
            if msg == WM_LBUTTONDOWN {
                if IsWindowEnabled(s.hwnd) == 0 || s.child(pos).is_none() {
                    return;
                }
                if GetForegroundWindow() != s.hwnd && SetForegroundWindow(s.hwnd) == 0 {
                    self.focus_failures += 1
                }
                SetCapture(host);
                self.drag = Some(s.hwnd);
            }
            let mut pid = 0;
            GetWindowThreadProcessId(s.hwnd, &mut pid);
            // Bound the queue. Lost commands are reported; discard motion under load.
            let event = Event {
                at: Instant::now(),
                window: s.hwnd as usize,
                pid,
                p: (pos.x, pos.y),
                msg,
                delta: (keys >> 16) as i16,
            };
            if msg == WM_MOUSEMOVE && self.pending_move.swap(true, Ordering::Relaxed) {
                self.coalesced += 1;
                return;
            }
            self.queued.fetch_add(1, Ordering::Relaxed);
            if self.tx.try_send(event).is_err() {
                self.queued.fetch_sub(1, Ordering::Relaxed);
                if msg == WM_MOUSEMOVE {
                    self.pending_move.store(false, Ordering::Relaxed);
                    return;
                }
                self.post_failures += 1
            }
        }
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn keep_keyboard_only_for_same_source_or_canvas_controls() {
        assert!(keep_focus(true, Some(true)));
        assert!(keep_focus(true, None));
        assert!(!keep_focus(true, Some(false)));
        assert!(!keep_focus(false, None));
    }
    #[test]
    fn reserve_release_and_limit_motion_backlog() {
        assert!(admit(WM_LBUTTONUP, 31));
        assert!(!admit(WM_LBUTTONDOWN, 31));
        assert!(!admit(WM_MOUSEWHEEL, 31));
        assert!(!admit(WM_MOUSEMOVE, 4));
        assert!(admit(WM_MOUSEMOVE, 1));
        assert!(admit(WM_LBUTTONDOWN, 30));
    }
    #[test]
    fn native_route_requires_chromium_widget_and_known_image() {
        assert!(native_route("Chrome_WidgetWin_1", "C:\\Apps\\chrome.exe"));
        assert!(native_route("Chrome_WidgetWin_1", "D:\\Code.exe"));
        assert!(!native_route("Chrome_WidgetWin_1", "other.exe"));
        assert!(!native_route("Other", "chrome.exe"));
    }
    #[test]
    fn thumb_uses_track_without_arrows_and_clamps_both_ends() {
        assert_eq!(scroll_value(10., 110., 30., 160, 80), Some(80.));
        assert_eq!(scroll_value(10., 110., 30., 160, -50), Some(10.));
        assert_eq!(scroll_value(10., 110., 30., 160, 200), Some(110.));
        assert_eq!(scroll_value(10., 110., 30., 0, 20), None);
    }
    #[test]
    fn ignore_hover_during_synthetic_or_cancelled_drag() {
        assert!(!drag_motion(0));
        assert!(!drag_motion(2));
        assert!(drag_motion(1));
        assert!(drag_motion(1 | 4));
    }
    #[test]
    fn drag_direction_and_click_dead_zone() {
        assert!(!moved((1, 2), (2, 3)));
        assert!(moved((1, 2), (-10, 2)));
        assert!(moved((100, 5), (100, 35)));
    }
    #[test]
    fn hit_area_excludes_right_bottom_and_outside() {
        let r = RECT {
            left: -60,
            top: 15,
            right: 10,
            bottom: 95,
        };
        assert_eq!(area(r, (-60, 15)), Some(5600));
        assert_eq!(area(r, (10, 20)), None);
        assert_eq!(area(r, (-5, 95)), None);
        assert_eq!(area(r, (0, 1)), None);
    }
}
