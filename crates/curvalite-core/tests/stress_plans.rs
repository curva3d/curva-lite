//! Ordinary plans, edited many times, each edit with a time limit. Every seed runs in a process of its own, which is killed
//! when an edit does not finish in time and started again without that edit. Run it with
//! `cargo test --release -p curvalite-core --test stress_plans -- --ignored --nocapture`; ST_SEEDS, ST_FIRST and ST_EDITS
//! say how many seeds, from which one, and how many edits each makes.

mod common;

use std::io::{BufRead, BufReader, Write};
use std::process::{Command, Stdio};
use std::sync::atomic::{AtomicU32, Ordering};
use std::sync::mpsc;
use std::time::{Duration, Instant};

use common::*;
use curvalite_core::model::End;
use curvalite_core::{Edit, Session, Transform};
use serde_json::{Value, json};

/// An edit that takes longer than this is stalled.
const LIMIT: Duration = Duration::from_secs(20);

struct Numbers(u64);

impl Numbers {
    fn below(&mut self, below: u64) -> u64 {
        self.0 ^= self.0 << 13;
        self.0 ^= self.0 >> 7;
        self.0 ^= self.0 << 17;
        self.0 % below
    }

    fn within(&mut self, low: f64, high: f64) -> f64 {
        low + (high - low) * self.below(1 << 30) as f64 / f64::from(1 << 30)
    }

    fn chance(&mut self, percent: u64) -> bool {
        self.below(100) < percent
    }
}

fn mm(v: f64) -> f64 {
    (v * 1000.0).round() / 1000.0
}

/// What the edits are made of: where everything stood when the plan was drawn.
#[derive(Default)]
struct Plan {
    walls: Vec<(u128, [f64; 2], [f64; 2])>,
    slabs: Vec<(u128, Vec<Vec<[f64; 2]>>)>,
    doors: Vec<(u128, [f64; 3], [f64; 2])>,
    columns: Vec<(u128, [f64; 3])>,
}

fn from_json(value: Value) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// Draw a building of 1 to 4 storeys with 20 to 100 walls as an architect would: a grid of rooms, a few walls at 15, 30 or
/// 45 degrees, a slab for each storey with a stair hole, columns and doors.
fn draw(numbers: &mut Numbers) -> (Session, Plan) {
    let mut s = session();
    let mut plan = Plan::default();
    let storeys = 1 + numbers.below(4) as usize;
    let wanted = 20 + numbers.below(81) as usize;
    let per_storey = (wanted / storeys).max(12);
    // The grid of rooms is the same on every storey.
    let mut xs = vec![0.0];
    let mut ys = vec![0.0];
    let cells = ((per_storey as f64 / 2.0).sqrt().ceil() as usize).max(2);
    for _ in 0..cells {
        xs.push(mm(
            xs[xs.len() - 1] + (numbers.within(3.0, 6.0) * 10.0).round() / 10.0
        ));
        ys.push(mm(
            ys[ys.len() - 1] + (numbers.within(3.0, 5.0) * 10.0).round() / 10.0
        ));
    }
    let (width, depth) = (xs[cells], ys[cells]);
    let mut next = 1u128;
    for storey in 0..storeys {
        let z = storey as f64 * 3.0;
        let mut lines: Vec<([f64; 2], [f64; 2], &str)> = Vec::new();
        for i in 0..cells {
            for (a, b) in [
                ([xs[i], 0.0], [xs[i + 1], 0.0]),
                ([width, ys[i]], [width, ys[i + 1]]),
                ([xs[i + 1], depth], [xs[i], depth]),
                ([0.0, ys[i + 1]], [0.0, ys[i]]),
            ] {
                lines.push((a, b, "Outside wall 350 mm"));
            }
        }
        let mut inside = Vec::new();
        for i in 1..cells {
            for j in 0..cells {
                inside.push(([xs[i], ys[j]], [xs[i], ys[j + 1]]));
                inside.push(([xs[j], ys[i]], [xs[j + 1], ys[i]]));
            }
        }
        while lines.len() + 3 < per_storey && !inside.is_empty() {
            let (a, b) = inside.swap_remove(numbers.below(inside.len() as u64) as usize);
            let style = if numbers.chance(50) {
                "Generic 300 mm"
            } else {
                "Partition 100 mm"
            };
            lines.push((a, b, style));
        }
        for _ in 0..1 + numbers.below(3) {
            let from = [
                xs[1 + numbers.below(cells as u64 - 1) as usize],
                ys[1 + numbers.below(cells as u64 - 1) as usize],
            ];
            let angle =
                [15.0_f64, 30.0, 45.0][numbers.below(3) as usize] + 90.0 * numbers.below(4) as f64;
            let long = numbers.within(1.5, 4.0);
            let to = [
                mm(from[0] + long * angle.to_radians().cos()),
                mm(from[1] + long * angle.to_radians().sin()),
            ];
            lines.push((from, to, "Generic 300 mm"));
        }
        for (start, end, style) in lines {
            let wall = from_json(json!({
                "do": "add_wall", "id": id(next), "start": start, "end": end,
                "settings": { "style": style, "elevation": z, "height": 3.0 }
            }));
            if s.apply(&[wall]).is_err() {
                continue;
            }
            plan.walls.push((next, start, end));
            next += 1;
            if numbers.chance(30) {
                let at = [
                    mm((start[0] + end[0]) / 2.0),
                    mm((start[1] + end[1]) / 2.0),
                    z,
                ];
                let door = from_json(
                    json!({ "do": "add_door", "id": id(next), "at": at, "settings": {} }),
                );
                if s.apply(&[door]).is_ok() {
                    let along = [end[0] - start[0], end[1] - start[1]];
                    let long = along[0].hypot(along[1]);
                    plan.doors
                        .push((next, at, [along[0] / long, along[1] / long]));
                    next += 1;
                }
            }
        }
        for _ in 0..2 + numbers.below(5) {
            let at = [
                xs[numbers.below(cells as u64 + 1) as usize],
                ys[numbers.below(cells as u64 + 1) as usize],
                z,
            ];
            let column = from_json(json!({
                "do": "add_member", "id": id(next), "kind": "column", "start": at, "settings": {}
            }));
            if s.apply(&[column]).is_ok() {
                plan.columns.push((next, at));
                next += 1;
            }
        }
        let boundary = vec![[0.0, 0.0], [width, 0.0], [width, depth], [0.0, depth]];
        let mut rings = vec![boundary];
        if storey > 0 {
            let (i, j) = (
                numbers.below(cells as u64) as usize,
                numbers.below(cells as u64) as usize,
            );
            let (x, y) = (mm(xs[i] + 0.3), mm(ys[j] + 0.3));
            rings.push(vec![[x, y], [x + 1.2, y], [x + 1.2, y + 2.4], [x, y + 2.4]]);
        }
        let slab = from_json(json!({
            "do": "add_slab", "id": id(next),
            "outline": { "kind": "area", "area": { "boundary": rings[0], "holes": rings[1..] } },
            "settings": { "elevation": z }
        }));
        s.apply(&[slab]).unwrap();
        plan.slabs.push((next, rings));
        next += 1;
    }
    (s, plan)
}

/// A move of a corner or a wall: on a grid of 1 mm or freely, mostly short, and often back to where it was drawn.
fn by(numbers: &mut Numbers, along: [f64; 2]) -> [f64; 2] {
    let far = if numbers.chance(80) { 0.3 } else { 1.2 };
    let d = if numbers.chance(35) {
        [0.0, 0.0]
    } else if numbers.chance(65) {
        // Along the line or across it.
        let t = numbers.within(-far, far);
        if numbers.chance(50) {
            [along[0] * t, along[1] * t]
        } else {
            [-along[1] * t, along[0] * t]
        }
    } else {
        [numbers.within(-far, far), numbers.within(-far, far)]
    };
    if numbers.chance(60) {
        [mm(d[0]), mm(d[1])]
    } else {
        d
    }
}

/// The next edit. It takes the same numbers whatever the model holds, so that leaving an edit out leaves the others.
fn edit(numbers: &mut Numbers, plan: &Plan, s: &Session) -> Edit {
    let what = numbers.below(100);
    if what < 80 {
        let (n, start, end) = plan.walls[numbers.below(plan.walls.len() as u64) as usize];
        let long = (end[0] - start[0]).hypot(end[1] - start[1]);
        let along = [(end[0] - start[0]) / long, (end[1] - start[1]) / long];
        let d = by(numbers, along);
        if what < 40 {
            let (which, from) = if numbers.chance(50) {
                (End::Start, start)
            } else {
                (End::End, end)
            };
            Edit::MoveWallEnd {
                id: id(n),
                end: which,
                to: [from[0] + d[0], from[1] + d[1]],
            }
        } else {
            let now = s.model().walls[&id(n)].start;
            let by = [start[0] + d[0] - now[0], start[1] + d[1] - now[1], 0.0];
            Edit::Transform {
                ids: vec![id(n)],
                by: Transform::Move { by },
            }
        }
    } else if what < 90 {
        let (n, rings) = &plan.slabs[numbers.below(plan.slabs.len() as u64) as usize];
        let ring = numbers.below(rings.len() as u64) as usize;
        let corner = numbers.below(4) as usize;
        let d = by(numbers, [1.0, 0.0]);
        let at = rings[ring][corner];
        Edit::MoveSlabCorner {
            id: id(*n),
            ring,
            corner,
            to: [at[0] + d[0], at[1] + d[1]],
        }
    } else if what < 95 && !plan.doors.is_empty() {
        let (n, at, along) = plan.doors[numbers.below(plan.doors.len() as u64) as usize];
        let t = mm(numbers.within(-0.8, 0.8));
        from_json(
            json!({ "do": "move_door", "id": id(n), "to": [at[0] + along[0] * t, at[1] + along[1] * t, at[2]] }),
        )
    } else {
        let (n, at) = plan.columns[numbers.below(plan.columns.len() as u64) as usize];
        let d = by(numbers, [1.0, 0.0]);
        let now = s.model().members[&id(n)].start;
        let by = [at[0] + d[0] - now[0], at[1] + d[1] - now[1], 0.0];
        Edit::Transform {
            ids: vec![id(n)],
            by: Transform::Move { by },
        }
    }
}

/// One seed, in the process that may be killed.
fn child(seed: u64, edits: u32, skip: &[u32], from: u32) {
    static PANICS: AtomicU32 = AtomicU32::new(0);
    std::panic::set_hook(Box::new(|info| {
        PANICS.fetch_add(1, Ordering::SeqCst);
        eprintln!("{info}");
    }));
    let say = |line: String| {
        let mut out = std::io::stdout();
        writeln!(out, "\n{line}").unwrap();
        out.flush().unwrap();
    };
    let mut numbers = Numbers(0x9e37_79b9_7f4a_7c15_u64.wrapping_mul(seed + 1) | 1);
    let (mut s, plan) = draw(&mut numbers);
    say(format!(
        "@P {} {} {}",
        plan.walls.len(),
        plan.slabs.len(),
        plan.doors.len()
    ));
    for i in 0..edits {
        let next = edit(&mut numbers, &plan, &s);
        if skip.contains(&i) {
            continue;
        }
        say(format!("@B {i}"));
        PANICS.store(0, Ordering::SeqCst);
        let start = Instant::now();
        let done = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
            s.apply(std::slice::from_ref(&next)).map(|_| ())
        }));
        let took = start.elapsed().as_millis();
        let outcome = match done {
            Ok(Ok(())) => "done",
            Ok(Err(_)) => "refused",
            Err(_) => "broke",
        };
        if i >= from {
            say(format!(
                "@A {i} {took} {} {outcome}",
                PANICS.load(Ordering::SeqCst)
            ));
        }
    }
    say("@E".to_string());
}

#[derive(Default)]
struct Count {
    edits: u32,
    stalled: u32,
    panicked: u32,
    broke: u32,
    refused: u32,
    slow: u32,
    very_slow: u32,
    longest: u64,
    walls: u32,
}

/// Start the process of a seed again and again until it has made all its edits.
fn seed_run(seed: u64, edits: u32) -> Count {
    let mut count = Count::default();
    let (mut skip, mut from) = (Vec::<u32>::new(), 0u32);
    loop {
        let skipped: Vec<String> = skip.iter().map(u32::to_string).collect();
        let mut process = Command::new(std::env::current_exe().unwrap())
            .args(["ordinary_plans", "--exact", "--ignored", "--nocapture"])
            .env(
                "ST_CHILD",
                format!("{seed}/{edits}/{from}/{}", skipped.join(",")),
            )
            .stdout(Stdio::piped())
            .stderr(Stdio::null())
            .spawn()
            .unwrap();
        let lines = BufReader::new(process.stdout.take().unwrap()).lines();
        let (send, receive) = mpsc::channel();
        std::thread::spawn(move || {
            for line in lines.map_while(Result::ok) {
                if line.starts_with('@') && send.send(line).is_err() {
                    break;
                }
            }
        });
        let mut now = None;
        let again = loop {
            // Drawing the plan takes long too.
            let limit = if now.is_some() { LIMIT } else { LIMIT * 6 };
            match receive.recv_timeout(limit) {
                Ok(line) => {
                    let part: Vec<&str> = line.split(' ').collect();
                    match part[0] {
                        "@P" => count.walls = part[1].parse().unwrap(),
                        "@B" => now = Some(part[1].parse::<u32>().unwrap()),
                        "@A" => {
                            count.edits += 1;
                            let took = part[2].parse::<u64>().unwrap();
                            count.slow += u32::from(took > 500);
                            count.very_slow += u32::from(took > 2000);
                            count.longest = count.longest.max(took);
                            count.panicked += u32::from(part[3] != "0");
                            count.broke += u32::from(part[4] == "broke");
                            count.refused += u32::from(part[4] == "refused");
                            from = now.unwrap_or(from) + 1;
                        }
                        _ => break false,
                    }
                }
                Err(mpsc::RecvTimeoutError::Timeout) => {
                    let at = now.expect("the plan was not drawn in time");
                    println!("seed {seed}: edit {at} stalled");
                    count.edits += 1;
                    count.stalled += 1;
                    skip.push(at);
                    from = at + 1;
                    break true;
                }
                Err(mpsc::RecvTimeoutError::Disconnected) => {
                    println!("seed {seed}: the process ended at edit {now:?}");
                    break false;
                }
            }
        };
        let _ = process.kill();
        let _ = process.wait();
        if !again {
            return count;
        }
    }
}

#[test]
#[ignore = "takes long; see the head of this file"]
fn ordinary_plans() {
    if let Ok(order) = std::env::var("ST_CHILD") {
        let part: Vec<&str> = order.split('/').collect();
        let skip: Vec<u32> = part[3].split(',').filter_map(|p| p.parse().ok()).collect();
        child(
            part[0].parse().unwrap(),
            part[1].parse().unwrap(),
            &skip,
            part[2].parse().unwrap(),
        );
        return;
    }
    let number = |name: &str, or: u64| std::env::var(name).map_or(or, |v| v.parse().unwrap());
    let (seeds, first, edits) = (
        number("ST_SEEDS", 8),
        number("ST_FIRST", 0),
        number("ST_EDITS", 1000) as u32,
    );
    let next = AtomicU32::new(0);
    let mut all = Count::default();
    std::thread::scope(|scope| {
        let workers: Vec<_> = (0..number("ST_AT_ONCE", 4))
            .map(|_| {
                scope.spawn(|| {
                    let mut mine = Vec::new();
                    loop {
                        let seed = first + u64::from(next.fetch_add(1, Ordering::SeqCst));
                        if seed >= first + seeds {
                            return mine;
                        }
                        let c = seed_run(seed, edits);
                        println!(
                            "seed {seed}: {} walls, {} edits, {} stalled, {} panicked, {} broke, {} over 500 ms, {} over 2 s, longest {} ms, {} refused",
                            c.walls, c.edits, c.stalled, c.panicked, c.broke, c.slow, c.very_slow, c.longest, c.refused
                        );
                        mine.push(c);
                    }
                })
            })
            .collect();
        for worker in workers {
            for c in worker.join().unwrap() {
                all.edits += c.edits;
                all.stalled += c.stalled;
                all.panicked += c.panicked;
                all.broke += c.broke;
                all.refused += c.refused;
                all.slow += c.slow;
                all.very_slow += c.very_slow;
                all.longest = all.longest.max(c.longest);
            }
        }
    });
    println!(
        "ALL: {} edits, {} stalled, {} panicked, {} broke, {} over 500 ms, {} over 2 s, longest {} ms, {} refused",
        all.edits,
        all.stalled,
        all.panicked,
        all.broke,
        all.slow,
        all.very_slow,
        all.longest,
        all.refused
    );
}
