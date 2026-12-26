//! Owns both child processes. No window discovery or input injection.
use std::{
    env, fs,
    path::Path,
    process::{self, Child, Command},
    ptr::null_mut,
    thread::sleep,
    time::{Duration, Instant},
};
use windows_sys::Win32::{
    Foundation::{HWND, RECT},
    UI::{HiDpi::*, WindowsAndMessaging::*},
};
type Rect = (i32, i32, i32, i32);
fn wait(ms: u64, mut f: impl FnMut() -> bool) -> bool {
    let start = Instant::now();
    while start.elapsed() < Duration::from_millis(ms) {
        if f() {
            return true;
        }
        sleep(Duration::from_millis(10));
    }
    false
}
struct Owned(Child);
impl Owned {
    fn alive(&mut self) -> bool {
        matches!(self.0.try_wait(), Ok(None))
    }
    fn end(&mut self) {
        if self.alive() {
            let _ = self.0.kill();
            wait(1500, || !self.alive());
        }
    }
}
impl Drop for Owned {
    fn drop(&mut self) {
        self.end()
    }
}
struct Target {
    h: HWND,
    id: u32,
    key: Vec<u16>,
}
impl Target {
    fn read(key: &str) -> Self {
        let info = fs::read_to_string("ready").unwrap();
        let mut fields = info.split_whitespace();
        Self {
            id: fields.next().unwrap().parse().unwrap(),
            h: fields.next().unwrap().parse::<usize>().unwrap() as HWND,
            key: key.encode_utf16().chain([0]).collect(),
        }
    }
    fn rect(&self) -> Option<Rect> {
        let mut pid = 0;
        let mut r = RECT::default();
        // SAFETY: read-only USER handles checked against both PID and a per-run property.
        unsafe {
            if GetWindowThreadProcessId(self.h, &mut pid) == 0
                || pid != self.id
                || GetPropW(self.h, self.key.as_ptr()) as usize != 1
                || GetWindowRect(self.h, &mut r) == 0
            {
                return None;
            }
        }
        Some((r.left, r.top, r.right, r.bottom))
    }
    fn place(&self, x: i32, y: i32) -> bool {
        self.rect().is_some()
            && unsafe {
                SetWindowPos(
                    self.h,
                    null_mut(),
                    x,
                    y,
                    0,
                    0,
                    SWP_ASYNCWINDOWPOS | SWP_NOZORDER | SWP_NOSIZE | SWP_NOACTIVATE,
                ) != 0
            }
    }
}
fn child(path: &Path, role: &str, key: &str) -> Owned {
    Owned(
        Command::new(path)
            .args([role, key, &process::id().to_string()])
            .spawn()
            .unwrap(),
    )
}
fn exists(s: &str) -> bool {
    Path::new(s).exists()
}
fn main() {
    unsafe {
        SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
    }
    let args: Vec<_> = env::args().collect();
    let mode = &args[1][..];
    if mode == "_panic" {
        let t = Target::read(&args[2]);
        let (x, y, ..) = t.rect().unwrap();
        assert!(t.place(x + 72, y + 42));
        assert!(wait(800, || t.rect().is_some_and(|r| r.0 == x + 72)));
        panic!("controlled worker crash");
    }
    let exe = env::current_exe().unwrap();
    let trial = exe.with_file_name("Trial.exe");
    let root = exe.parent().unwrap().parent().unwrap().parent().unwrap();
    assert!(root.ends_with("stage15"));
    let key = format!(
        "Drift15-{}-{}",
        process::id(),
        std::time::SystemTime::now()
            .duration_since(std::time::UNIX_EPOCH)
            .unwrap()
            .as_nanos()
    );
    let dir = root.join(&key);
    fs::create_dir(&dir).unwrap();
    env::set_current_dir(&dir).unwrap();
    let mut app = child(&trial, "fixture", &key);
    assert!(
        wait(5500, || exists("ready") || !app.alive()) && app.alive(),
        "fixture unavailable"
    );
    let t = Target::read(&key);
    assert_eq!(app.0.id(), t.id);
    let home = t.rect().unwrap();
    assert_eq!((home.2 - home.0, home.3 - home.1), (360, 196));
    fs::write("home", format!("{home:?}")).unwrap();
    let start = Instant::now();
    let mut worker = if mode == "panic" {
        child(&exe, "_panic", &key)
    } else {
        child(&trial, mode, &key)
    };
    let mut aborted = false;
    let deadline = if mode == "hang" {
        2700
    } else if mode == "optics" {
        25000
    } else if mode.starts_with("bench") {
        50000
    } else {
        12000
    };
    let done = wait(deadline, || {
        aborted = root.join("STOP").exists() || (!app.alive() && mode != "close");
        aborted || !worker.alive() || (matches!(mode, "kill" | "captureKill") && exists("moved"))
    });
    let forced = worker.alive();
    worker.end();
    let status = worker
        .0
        .try_wait()
        .unwrap()
        .and_then(|s| s.code())
        .unwrap_or(-1);
    let start_restore = Instant::now();
    let moved = app.alive() && t.rect().is_some_and(|r| r != home);
    // The fixture's timer cancels its own interaction, never that of another thread.
    fs::write("cancel", "").unwrap();
    let safe = wait(1200, || exists("released") || !app.alive());
    let gone = !app.alive();
    let restored = !gone
        && app.0.id() == t.id
        && t.place(home.0, home.1)
        && wait(1200, || app.alive() && t.rect() == Some(home));
    let ms = start_restore.elapsed().as_millis();
    fs::write("quit", "").unwrap();
    let clean = wait(1500, || !app.alive());
    let expected = match mode {
        "kill" => done && forced && exists("moved"),
        "captureKill" => done && forced && exists("moved") && exists("held"),
        "unhandled" => status == 53,
        "hang" => !done && forced && exists("moved"),
        "panic" => status == 101,
        "exception" => status == 51,
        "close" => gone && status == 0,
        _ => status == 0 && !forced && done,
    };
    let ok = !aborted
        && expected
        && safe
        && clean
        && (if mode == "close" {
            gone
        } else {
            moved && restored && exists("released")
        });
    let row = format!(
        "{mode},{},{status},{forced},{moved},{restored},{gone},{ms},{clean},{ok}",
        start.elapsed().as_millis()
    );
    println!("{row}");
    fs::write("result.csv", row).unwrap();
    if !ok {
        drop(worker);
        drop(app);
        process::exit(2)
    }
}
