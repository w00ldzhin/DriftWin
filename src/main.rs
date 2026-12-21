#![windows_subsystem = "windows"]
mod input;
mod paint;
mod source;
mod touchpad;

use driftwin::{Camera, Point};
use input::{Mouse, unpack};
use source::Source;
use std::{
    cell::RefCell,
    ptr::{null, null_mut},
    time::Instant,
};
use touchpad::Touchpad;
use windows_sys::{
    Win32::{
        Foundation::*,
        Graphics::{Dwm::DwmFlush, Gdi::*},
        System::LibraryLoader::GetModuleHandleW,
        UI::{HiDpi::*, Input::KeyboardAndMouse::*, WindowsAndMessaging::*},
    },
    core::w,
};

const BAR: i32 = 52;
const SCALES: [f64; 4] = [0.25, 0.5, 1., 1.5];

#[derive(Default)]
struct App {
    camera: Camera,
    sources: Vec<Source>,
    mouse: Mouse,
    pad: Touchpad,
    notice: String,
    errors: u32,
    simultaneous: u64,
    last_contact: Option<Instant>,
    bench: Option<Bench>,
}
struct Bench {
    start: Instant,
    samples: Vec<f64>,
    draw: Vec<f64>,
}
thread_local! { static STATE:RefCell<App>=RefCell::default(); }

impl App {
    fn reset(&mut self) {
        self.camera = Camera::default();
        self.camera.zoom(Point::default(), 0.5);
        self.camera.pan(Point(28., BAR as f64 + 24.));
    }
    fn add(&mut self, host: HWND, hwnd: HWND) {
        if self.sources.iter().any(|s| s.hwnd == hwnd) {
            self.notice = "Already added".into();
            return;
        }
        let left = self
            .sources
            .iter()
            .map(|s| s.origin.0 + s.size[0] as f64 + 48.)
            .fold(0., f64::max);
        match Source::open(host, hwnd, Point(left, 0.)) {
            Ok(src) => {
                self.sources.push(src);
                self.notice = String::new();
            }
            Err(e) => self.notice = e,
        }
    }
    fn render(&mut self, host: HWND) {
        let mut r = RECT::default();
        unsafe {
            GetClientRect(host, &mut r);
        }
        for s in &mut self.sources {
            if !s.render(&self.camera, r, BAR) {
                self.errors += 1;
                self.notice = "DWM update failed".into();
            }
        }
        unsafe {
            InvalidateRect(host, null(), 0);
        }
    }
    fn tick(&mut self, host: HWND) {
        let mut changed = false;
        self.sources.retain_mut(|s| {
            let size = s.size;
            let keep = s.refresh();
            changed |= size != s.size || !keep;
            keep
        });
        if changed {
            self.mouse.cancel(host);
            self.render(host)
        }
    }
    fn benchmark_step(&mut self, host: HWND) {
        let i = self.bench.as_ref().unwrap().samples.len();
        if i >= 240 {
            let b = self.bench.take().unwrap();
            let elapsed = b.start.elapsed().as_secs_f64();
            let stats = |mut v: Vec<f64>| {
                v.sort_by(f64::total_cmp);
                format!(
                    "p50={:.3} p95={:.3} max={:.3}",
                    v[v.len() / 2],
                    v[v.len() * 95 / 100],
                    v[v.len() - 1]
                )
            };
            println!(
                "windows={} errors={} steps={i} seconds={elapsed:.3} steps_per_s={:.2} draw_ms={} step_ms={} {}",
                self.sources.len(),
                self.errors,
                i as f64 / elapsed,
                stats(b.draw),
                stats(b.samples),
                self.pad.status
            );
            unsafe {
                PostMessageW(host, WM_CLOSE, 0, 0);
            }
            return;
        }
        let start = Instant::now();
        self.camera.pan(Point(
            if i % 80 < 40 { 2. } else { -2. },
            if i % 60 < 30 { 1. } else { -1. },
        ));
        self.render(host);
        paint::draw(host, self);
        let draw = start.elapsed().as_secs_f64() * 1000.;
        unsafe {
            if DwmFlush() < 0 {
                self.errors += 1
            }
            let b = self.bench.as_mut().unwrap();
            b.samples.push(start.elapsed().as_secs_f64() * 1000.);
            b.draw.push(draw);
            PostMessageW(host, WM_APP, 0, 0);
        }
    }
    fn event(&mut self, h: HWND, msg: u32, w: WPARAM, l: LPARAM) -> Option<LRESULT> {
        unsafe {
            match msg {
                WM_PAINT => paint::draw(h, self),
                WM_ERASEBKGND => return Some(1),
                WM_SIZE => self.render(h),
                WM_TIMER => self.tick(h),
                WM_APP if self.bench.is_some() => self.benchmark_step(h),
                WM_HOTKEY if w == 1 => {
                    self.add(h, GetForegroundWindow());
                    ShowWindow(h, SW_RESTORE);
                    SetForegroundWindow(h);
                    self.render(h);
                }
                WM_HOTKEY if w == 2 => {
                    PostMessageW(h, WM_CLOSE, 0, 0);
                }
                WM_KEYDOWN if w == VK_ESCAPE as usize => {
                    PostMessageW(h, WM_CLOSE, 0, 0);
                }
                WM_POINTERDOWN | WM_POINTERUPDATE | WM_POINTERUP => {
                    if !self.pad.handle(h, w as u16 as u32, &mut self.camera) {
                        return None;
                    }
                    self.last_contact = Some(Instant::now());
                    self.render(h);
                }
                WM_POINTERCAPTURECHANGED => {
                    self.pad.reset();
                    return None;
                }
                WM_CAPTURECHANGED | WM_CANCELMODE => {
                    self.mouse.cancel(h);
                    return None;
                }
                WM_MOUSEMOVE | WM_MBUTTONDOWN | WM_MBUTTONUP | WM_LBUTTONDOWN | WM_LBUTTONUP
                | WM_RBUTTONDOWN | WM_RBUTTONUP | WM_MOUSEWHEEL | WM_MOUSEHWHEEL => {
                    if self
                        .last_contact
                        .is_some_and(|t| t.elapsed().as_millis() < 50)
                    {
                        self.simultaneous += 1;
                    }
                    let mut pos = unpack(l);
                    let wheel = matches!(msg, WM_MOUSEWHEEL | WM_MOUSEHWHEEL);
                    if wheel {
                        ScreenToClient(h, &mut pos);
                    }
                    let p = Point(pos.x as f64, pos.y as f64);
                    if msg == WM_MBUTTONDOWN {
                        self.mouse.cancel(h);
                        self.mouse.pan = Some(p);
                        SetCapture(h);
                    } else if msg == WM_MBUTTONUP {
                        self.mouse.cancel(h);
                    } else if let Some(old) = self.mouse.pan {
                        if msg == WM_MOUSEMOVE {
                            self.camera.pan(Point(p.0 - old.0, p.1 - old.1));
                            self.mouse.pan = Some(p);
                            self.render(h);
                        }
                    } else if pos.y < BAR && pos.y >= 0 && pos.x >= 0 && msg == WM_LBUTTONDOWN {
                        let index = pos.x as usize / 72;
                        if let Some(scale) = SCALES.get(index) {
                            self.camera
                                .zoom(Point(28., BAR as f64 + 24.), scale / self.camera.scale());
                        } else if index == 4 {
                            self.reset();
                        }
                        self.render(h);
                    } else if wheel && pos.y < BAR {
                        self.camera.zoom(
                            Point(28., BAR as f64 + 24.),
                            1.12f64.powf((w >> 16) as i16 as f64 / 120.),
                        );
                        self.render(h);
                    } else if pos.y >= BAR || matches!(msg, WM_LBUTTONUP | WM_RBUTTONUP) {
                        let errors = (self.mouse.focus_failures, self.mouse.post_failures);
                        self.mouse.route(h, &self.sources, p, msg, w);
                        if errors != (self.mouse.focus_failures, self.mouse.post_failures) {
                            self.notice = format!(
                                "Focus errors: {}   Post errors: {}",
                                self.mouse.focus_failures, self.mouse.post_failures
                            );
                            InvalidateRect(h, null(), 0);
                        }
                    }
                }
                _ => return None,
            }
        }
        Some(0)
    }
}

unsafe extern "system" fn window_proc(h: HWND, msg: u32, w: WPARAM, l: LPARAM) -> LRESULT {
    unsafe {
        if msg == WM_DESTROY {
            STATE.with_borrow_mut(|app| {
                if app.pad.measure {
                    println!("two_contact_starts={} anchor_mismatches={} adjacent_pairs={} cursor_changes={}",app.pad.starts,app.pad.offset_starts,app.pad.pairs,app.pad.changes);
                }
                println!("ptp_frames={} read_errors={} mouse_within_50ms={} scale={:.3} focus_denials={} post_errors={} dwm_errors={}",app.pad.frames,app.pad.errors,app.simultaneous,app.camera.scale(),app.mouse.focus_failures,app.mouse.post_failures,app.errors);
                app.mouse.cancel(h);
                app.sources.clear();
            });
            UnregisterHotKey(h, 1);
            UnregisterHotKey(h, 2);
            PostQuitMessage(0);
            return 0;
        }
        // Win32 can synchronously re-enter the window procedure while activating a source.
        let result = STATE.with(|cell| cell.try_borrow_mut().ok()?.event(h, msg, w, l));
        result.unwrap_or_else(|| DefWindowProcW(h, msg, w, l))
    }
}

fn main() {
    unsafe {
        SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        let class = WNDCLASSW {
            lpfnWndProc: Some(window_proc),
            hInstance: GetModuleHandleW(null()),
            hCursor: LoadCursorW(null_mut(), IDC_ARROW),
            lpszClassName: w!("DriftWinCanvas"),
            ..Default::default()
        };
        if RegisterClassW(&class) == 0 {
            std::process::exit(1)
        }
        let h = CreateWindowExW(
            WS_EX_TOPMOST,
            class.lpszClassName,
            w!(
                "DriftWin    /    Ctrl + Alt + D   Add foreground window      |      Ctrl + Alt + Q   Exit"
            ),
            WS_OVERLAPPEDWINDOW,
            CW_USEDEFAULT,
            CW_USEDEFAULT,
            GetSystemMetrics(SM_CXSCREEN) * 4 / 5,
            GetSystemMetrics(SM_CYSCREEN) * 4 / 5,
            null_mut(),
            null_mut(),
            class.hInstance,
            null(),
        );
        if h.is_null() {
            std::process::exit(2)
        }
        let mods = MOD_CONTROL | MOD_ALT | MOD_NOREPEAT;
        if RegisterHotKey(h, 2, mods, VK_Q as u32) == 0 {
            MessageBoxW(
                h,
                w!("Ctrl + Alt + Q unavailable. Closing safely."),
                w!("DriftWin"),
                MB_ICONERROR,
            );
            DestroyWindow(h);
            std::process::exit(3)
        }
        let add = RegisterHotKey(h, 1, mods, VK_D as u32) != 0;
        STATE.with_borrow_mut(|app| {
            app.reset();
            app.pad.register(h);
            let mut bench = false;
            for arg in std::env::args().skip(1) {
                if arg == "--measure" {
                    app.pad.measure = true;
                } else if arg == "--bench" {
                    bench = true
                } else if let Ok(id) = arg.parse::<usize>() {
                    app.add(h, id as HWND)
                }
            }
            if !add {
                app.notice = "Ctrl + Alt + D unavailable".into();
            }
            app.render(h);
            println!(
                "{} sources={} add_hotkey={add}",
                app.pad.status,
                app.sources.len()
            );
            if bench {
                app.bench = Some(Bench {
                    start: Instant::now(),
                    samples: Vec::new(),
                    draw: Vec::new(),
                });
                PostMessageW(h, WM_APP, 0, 0);
            }
        });
        SetTimer(h, 1, 500, None);
        ShowWindow(h, SW_SHOW);
        let mut msg = MSG::default();
        while GetMessageW(&mut msg, null_mut(), 0, 0) > 0 {
            TranslateMessage(&msg);
            DispatchMessageW(&msg);
        }
    }
}
