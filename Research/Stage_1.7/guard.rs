//! Paired Stage 1.7 variant of Stage 1.5 guard. No window discovery or input injection.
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
    fn read(key: &str, role: &str) -> Self {
        let info = fs::read_to_string(format!("ready{role}")).unwrap();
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

struct App {
    process: Owned,
    target: Target,
    home: Rect,
    role: &'static str,
}
fn start(path: &Path, role: &'static str, key: &str) -> App {
    let mut process = child(path, role, key);
    let ready = format!("ready{role}");
    assert!(wait(4000, || exists(&ready) || !process.alive()) && process.alive());
    let target = Target::read(key, role);
    assert_eq!(target.id, process.0.id());
    let home = target.rect().unwrap();
    assert_eq!((home.2 - home.0, home.3 - home.1), (360, 196));
    App {
        process,
        target,
        home,
        role,
    }
}
impl App {
    fn restore(&mut self) -> bool {
        let flag = format!("released{}", self.role);
        wait(1200, || exists(&flag))
            && self.process.alive()
            && self.target.place(self.home.0, self.home.1)
            && wait(1200, || {
                self.process.alive() && self.target.rect() == Some(self.home)
            })
    }
}
fn allowed(s: &str) -> bool {
    matches!(
        s,
        "probe"
            | "life"
            | "fault"
            | "live"
            | "motion"
            | "fenced"
            | "joined"
            | "paced"
            | "early"
            | "follow"
    ) || (s.len() == 2 && b"ABCDE".contains(&s.as_bytes()[0]) && b"1234".contains(&s.as_bytes()[1]))
}
fn main() {
    unsafe {
        SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
    }
    let mode = env::args().nth(1).unwrap();
    assert!(allowed(&mode));
    let path = env::current_exe().unwrap().with_file_name("Trial.exe");
    let root = path.ancestors().nth(3).unwrap();
    assert!(root.ends_with("stage17/stage15") && !root.join("STOP").exists());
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
    let mut a = start(&path, "a", &key);
    let mut b = start(&path, "b", &key);
    let begin = Instant::now();
    let mut worker = child(&path, &mode, &key);
    let mut replaced = false;
    let mut stop = false;
    let done = wait(if mode == "live" { 47000 } else { 24000 }, || {
        if mode == "life" && !replaced && exists("restart") && !b.process.alive() {
            b = start(&path, "c", &key);
            replaced = true;
        }
        stop = root.join("STOP").exists()
            || !a.process.alive()
            || (!b.process.alive() && !(mode == "life" && !replaced && exists("restart")));
        stop || !worker.alive() || (mode == "fault" && exists("held"))
    });
    let forced = worker.alive();
    worker.end();
    let status = worker
        .0
        .try_wait()
        .unwrap()
        .and_then(|s| s.code())
        .unwrap_or(-1);
    let restore = Instant::now();
    fs::write("cancel", "").unwrap();
    let ra = a.restore();
    let rb = b.restore();
    let ms = restore.elapsed().as_millis();
    fs::write("quit", "").unwrap();
    let clean = wait(1600, || {
        !a.process.alive() && !b.process.alive() && !worker.alive()
    });
    let expected = if mode == "fault" {
        forced && exists("held")
    } else {
        !forced && status == 0
    };
    let ok = expected && done && !stop && ra && rb && clean && (mode != "life" || replaced);
    let row = format!(
        "{mode},{},{status},{forced},{replaced},{ra},{rb},{ms},{clean},{ok}",
        begin.elapsed().as_millis()
    );
    fs::write("result.csv", &row).unwrap();
    println!("{row}");
    assert!(ok, "incomplete trial");
}
#[test]
fn restricted_roles() {
    for s in ["a", "b", "c", "A5", "live1", "", "A1x", "A/"] {
        assert!(!allowed(s))
    }
    for s in ["live", "D1", "E4", "life", "probe", "fault", "motion"] {
        assert!(allowed(s))
    }
}
