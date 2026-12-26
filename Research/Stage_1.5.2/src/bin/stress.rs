//! A cooperating consumer can fence a local commit. It cannot fence USER32.
use std::{
    sync::{Arc, RwLock, mpsc::sync_channel},
    thread,
    time::{Duration, Instant},
};
use validate152::Scene;
const LAST: usize = 129;
struct Packet {
    seq: usize,
    x: i64,
    frame: Arc<Scene>,
    at: Instant,
}
fn step(seed: &mut u64) -> u64 {
    *seed = seed.wrapping_mul(6364136223846793005).wrapping_add(1);
    *seed >> 32
}
fn publish(s: &RwLock<Arc<Scene>>, update: impl FnOnce(&mut Scene)) {
    let mut slot = s.write().unwrap();
    let mut f = **slot;
    f.id += 1;
    update(&mut f);
    *slot = Arc::new(f);
}
fn run(seed: u64) {
    let mut rng = seed;
    let shared = RwLock::new(Arc::new(Scene {
        id: 0,
        handle: 7,
        incarnation: 1,
        lease: 1,
        active: true,
        captured: true,
        left: 0,
        width: 90,
    }));
    for i in 0..60 {
        let fault = i % 6;
        let cut = 16 + (step(&mut rng) % 96) as usize;
        let delay = 20 + step(&mut rng) % 880;
        let (tx, rx) = sync_channel::<Packet>(8);
        let (ack, wait) = sync_channel(0);
        let (resume, go) = sync_channel(0);
        let (mut blocked, mut max_send) = (0, 0);
        let mut jitter = step(&mut rng);
        let s = &shared;
        let stats = thread::scope(|scope| {
            let consumer = scope.spawn(move || {
                let (
                    mut count,
                    mut accepted,
                    mut stale,
                    mut wrong,
                    mut latest,
                    mut max_age,
                    mut errors,
                    mut cancelled,
                ) = (0, 0, 0, 0, 0, 0, 0, false);
                while let Ok(p) = rx.recv_timeout(Duration::from_secs(2)) {
                    assert_eq!(count, p.seq);
                    if count == cut {
                        ack.send(()).unwrap();
                        go.recv_timeout(Duration::from_secs(2)).unwrap();
                    }
                    if step(&mut jitter) % 7 == 1 {
                        thread::sleep(Duration::from_micros(delay));
                    }
                    max_age = max_age.max(p.at.elapsed().as_micros());
                    // Hold the read lock through the local decision and effect.
                    let current = s.read().unwrap();
                    let f = p.frame;
                    let local = f.point(p.x);
                    let u = (p.x - f.left) * 360;
                    errors += usize::from(!(local * f.width <= u && u < (local + 1) * f.width));
                    if current.id != f.id {
                        stale += 1;
                    }
                    if current.handle == f.handle
                        && (!current.captured
                            || !current.active
                            || f.incarnation != current.incarnation
                            || f.lease != current.lease)
                    {
                        wrong += 1;
                    }
                    if !cancelled && f.valid(&current) {
                        accepted += 1;
                        latest += usize::from(current.point(p.x) != local);
                    } else {
                        cancelled = true;
                    }
                    count += 1;
                }
                (
                    count, accepted, stale, wrong, latest, max_age, errors, cancelled,
                )
            });
            for seq in 0..=LAST {
                publish(s, |f| {
                    f.width = [90, 720, 180, 409, 270, 540, 360][(step(&mut rng) % 7) as usize];
                    f.left = if seq % 2 == 0 { 63 } else { -87 } + (step(&mut rng) % 53) as i64;
                });
                let frame = s.read().unwrap().clone();
                let x = frame.left + (step(&mut rng) as i64 % frame.width);
                let t = Instant::now();
                let p = Packet {
                    seq,
                    x,
                    frame,
                    at: t,
                };
                if let Err(e) = tx.try_send(p) {
                    match e {
                        std::sync::mpsc::TrySendError::Full(v) => {
                            blocked += 1;
                            tx.send(v).unwrap();
                        }
                        _ => panic!("lost receiver"),
                    }
                }
                max_send = max_send.max(t.elapsed().as_micros());
                if seq == cut + 4 {
                    wait.recv_timeout(Duration::from_secs(2)).unwrap();
                    publish(s, |f| match fault {
                        1 | 4 => {
                            f.active = false;
                            f.lease += 1;
                        }
                        2 | 5 => {
                            f.captured = false;
                            f.lease += 1;
                        }
                        3 => {
                            f.handle = 0;
                            f.incarnation += 1;
                        }
                        _ => {}
                    });
                    if fault >= 3 {
                        publish(s, |f| {
                            f.active = true;
                            f.captured = true;
                            f.handle = 7;
                        });
                    }
                    resume.send(()).unwrap();
                }
            }
            drop(tx);
            consumer.join().unwrap()
        });
        let (total, n, stale, wrong, latest, age, errors, cancel) = stats;
        println!(
            "{seed},{i},{fault},{cut},{delay},{},{total},{n},{},{stale},{wrong},{latest},{errors},{blocked},{age},{max_send}",
            LAST + 1,
            u8::from(cancel)
        );
        assert_eq!(total, LAST + 1);
        assert_eq!(errors, 0);
        assert_eq!(cancel, fault != 0);
        assert_eq!(n, if cancel { cut } else { total });
        publish(s, |f| {
            f.active = true;
            f.captured = true;
            f.lease += 1;
        });
    }
}
fn main() {
    println!(
        "seed,trial,fault,cut,sleepUs,scheduled,received,applied,cancel,oldFrame,unsafeHandleOnly,wrongLatest,badSnapshot,full,ageUs,sendUs"
    );
    for seed in [15201, 15202, 15203] {
        run(seed);
    }
}
