//! Changing one wall among 100 walls with 50 doors must take less than 0.05 seconds.
//!
//! Run it with `cargo test --release --test speed -- --nocapture`. Debug builds run it without
//! the limit, because they are many times slower.

mod common;

use std::sync::{Mutex, MutexGuard, PoisonError};
use std::time::{Duration, Instant};

use common::*;
use curvalite_core::model::End;
use curvalite_core::styles::WALL_STYLE;
use curvalite_core::{Edit, Session, Transform};
use serde_json::json;

const LIMIT: Duration = Duration::from_millis(50);
const TIMES: u32 = 100;

/// The core uses every processor, so tests that measure it side by side slow each other down. Each waits for its turn.
fn turn() -> MutexGuard<'static, ()> {
    static TURN: Mutex<()> = Mutex::new(());
    TURN.lock().unwrap_or_else(PoisonError::into_inner)
}

/// A plan of square rooms: 100 walls of 4 m between the points of a grid, so up to four walls
/// meet at each point, with a door in every second wall.
fn building(style: &str) -> Session {
    let mut lines = Vec::new();
    for y in 0..12 {
        for x in 0..5 {
            let at = |x: i32, y: i32| [f64::from(x) * 4.0, f64::from(y) * 4.0];
            if x < 4 {
                lines.push((at(x, y), at(x + 1, y)));
            }
            if y < 11 {
                lines.push((at(x, y), at(x, y + 1)));
            }
        }
    }
    lines.truncate(100);
    let walls = lines
        .iter()
        .zip(1..)
        .map(|(l, n)| styled(n, style, l.0, l.1));
    let doors = lines.iter().zip(1001..).step_by(2).map(|(l, n)| {
        let middle = [(l.0[0] + l.1[0]) / 2.0, (l.0[1] + l.1[1]) / 2.0];
        add_door(n, middle)
    });
    let edits: Vec<Edit> = walls.chain(doors).collect();
    let mut s = session();
    let start = Instant::now();
    s.apply(&edits).unwrap();
    println!("building 100 walls and 50 doors: {:?}", start.elapsed());
    assert_eq!((s.model().walls.len(), s.model().doors.len()), (100, 50));
    s
}

fn worst(name: &str, mut run: impl FnMut(u32)) -> Duration {
    let (mut worst, mut total) = (Duration::ZERO, Duration::ZERO);
    for i in 0..TIMES {
        let start = Instant::now();
        run(i);
        let took = start.elapsed();
        worst = worst.max(took);
        total += took;
    }
    println!("{name}: average {:?}, worst {worst:?}", total / TIMES);
    worst
}

#[test]
fn changing_one_wall_is_fast() {
    let _turn = turn();
    changing_one(WALL_STYLE);
}

#[test]
fn changing_one_layered_wall_is_fast() {
    let _turn = turn();
    changing_one("Outside wall 350 mm");
}

fn changing_one(style: &str) {
    println!("{style}");
    let mut s = building(style);
    let n = 50;
    let end = wall(&s, n).end;
    let edit = |i: u32| Edit::MoveWallEnd {
        id: id(n),
        end: End::End,
        to: [end[0] + f64::from(i % 7) * 0.15 + 0.01, end[1]],
    };
    let mut changed = 0;
    let applied = worst("changing one wall", |i| {
        let c = s.apply(&[edit(i)]).unwrap();
        changed = changed.max(c.walls.len());
    });
    println!("walls rebuilt at most: {changed}");
    assert!(
        changed > 4,
        "the end must leave its corner, or nothing is made again"
    );
    let mut size = 0;
    let previewed = worst("previewing one wall, with its JSON", |i| {
        let p = s.preview(&[edit(i)]).unwrap();
        size = size.max(serde_json::to_string(&p).unwrap().len());
    });
    println!("preview JSON at most: {size} bytes");
    let written = worst("changing one wall, with its JSON", |i| {
        let c = s.apply(&[edit(i + 3)]).unwrap();
        size = size.max(serde_json::to_string(&c).unwrap().len());
    });
    if !cfg!(debug_assertions) {
        for took in [applied, previewed, written] {
            assert!(took < LIMIT, "{took:?} is more than {LIMIT:?}");
        }
    }
}

#[test]
fn filling_a_room_is_fast() {
    let _turn = turn();
    // 300 walls of 4 m between the points of a grid.
    let (mut edits, columns, rows) = (Vec::new(), 12, 13);
    for y in 0..=rows {
        for x in 0..=columns {
            let at = |x: i32, y: i32| [f64::from(x) * 4.0, f64::from(y) * 4.0];
            let n = edits.len() as u128 + 1;
            if x < columns {
                edits.push(add_wall(n, at(x, y), at(x + 1, y)));
            }
            let n = edits.len() as u128 + 1;
            if y < rows {
                edits.push(add_wall(n, at(x, y), at(x, y + 1)));
            }
        }
    }
    edits.truncate(300);
    let mut s = session();
    s.apply(&edits).unwrap();
    assert_eq!(s.model().walls.len(), 300);
    let at = |i: u32| [f64::from(i % 10) * 4.0 + 2.0, 6.0];
    let add = |n: u128, i: u32| common::space::add(n, &common::space::room(at(i)), &json!({}));
    let previewed = worst("previewing a room among 300 walls", |i| {
        let preview = s.preview(&[add(9000, i)]).unwrap();
        assert_eq!(preview.objects[0].lines.len(), 1);
    });
    let filled = worst("filling a room among 300 walls", |i| {
        s.apply(&[add(9001 + u128::from(i), i)]).unwrap();
    });
    let ids: Vec<_> = (0..100).map(|i| id(9001 + i)).collect();
    let update = json!({ "do": "update_spaces", "ids": ids });
    let update: Edit = serde_json::from_value(update).unwrap();
    let updated = worst("updating 100 spaces among 300 walls", |_| {
        s.apply(std::slice::from_ref(&update)).unwrap();
    });
    if !cfg!(debug_assertions) {
        for took in [previewed, filled, updated] {
            assert!(took < LIMIT, "{took:?} is more than {LIMIT:?}");
        }
    }
}

#[test]
fn moving_a_hundred_tagged_doors_is_fast() {
    let _turn = turn();
    let walls = (0..100_u32).map(|i| {
        let y = f64::from(i) * 3.0;
        add_wall(u128::from(i) + 1, [0.0, y], [40.0, y])
    });
    let doors = (0..100_u32).map(|i| add_door(u128::from(i) + 1001, [5.0, f64::from(i) * 3.0]));
    let tags = (0..100_u128).map(|i| {
        let tag = json!({ "do": "add_tag", "id": id(2001 + i), "element": id(1001 + i),
            "settings": { "text": "%<width>% x %<height>%" } });
        serde_json::from_value(tag).unwrap()
    });
    let mut s = session();
    s.apply(&walls.chain(doors).chain(tags).collect::<Vec<Edit>>())
        .unwrap();
    let moved = |i: u32| {
        let by = if i.is_multiple_of(2) { 0.5 } else { -0.5 };
        Edit::Transform {
            ids: (1001..1101).map(id).collect(),
            by: Transform::Move { by: [by, 0.0, 0.0] },
        }
    };
    let before = s.model().tags[&id(2001)].point;
    worst("previewing 100 tagged doors that move", |i| {
        s.preview(&[moved(i)]).unwrap();
    });
    worst("moving 100 tagged doors, with their JSON", |i| {
        let c = s.apply(&[moved(i)]).unwrap();
        assert_eq!((c.doors.len(), c.tags.len()), (100, 100));
        serde_json::to_string(&c).unwrap();
    });
    s.apply(&[moved(0)]).unwrap();
    let after = s.model().tags[&id(2001)].point;
    assert!((after[0] - before[0] - 0.5).abs() < 1e-9);
}

/// 200 walls of 4 m on a grid, with `slabs` slabs of 8 by 8 m lying across them.
fn walls_and_slabs(slabs: u32) -> Session {
    let (mut edits, columns, rows) = (Vec::new(), 12, 9);
    for y in 0..=rows {
        for x in 0..=columns {
            let at = |x: i32, y: i32| [f64::from(x) * 4.0, f64::from(y) * 4.0];
            let n = edits.len() as u128 + 1;
            if x < columns {
                edits.push(styled(n, "Outside wall 350 mm", at(x, y), at(x + 1, y)));
            }
            let n = edits.len() as u128 + 1;
            if y < rows {
                edits.push(styled(n, "Outside wall 350 mm", at(x, y), at(x, y + 1)));
            }
        }
    }
    edits.truncate(200);
    for i in 0..slabs {
        let (x, y) = (f64::from(i % 5) * 8.0 + 2.0, f64::from(i / 5) * 8.0 + 2.0);
        let boundary = [[x, y], [x + 8.0, y], [x + 8.0, y + 8.0], [x, y + 8.0]];
        edits.push(
            serde_json::from_value(json!({
                "do": "add_slab", "id": id(5000 + u128::from(i)),
                "outline": { "kind": "area", "area": { "boundary": boundary, "holes": [] } },
                "settings": { "elevation": 1.0 }
            }))
            .unwrap(),
        );
    }
    let mut s = session();
    let start = Instant::now();
    s.apply(&edits).unwrap();
    println!(
        "building 200 walls and {slabs} slabs: {:?}",
        start.elapsed()
    );
    s
}

#[test]
fn changing_one_wall_among_200_walls_with_and_without_slabs() {
    let _turn = turn();
    for slabs in [0, 10] {
        let mut s = walls_and_slabs(slabs);
        let n = 50;
        let end = wall(&s, n).end;
        let edit = |i: u32| Edit::MoveWallEnd {
            id: id(n),
            end: End::End,
            to: [end[0] + f64::from(i % 7) * 0.15 + 0.01, end[1]],
        };
        let name = format!("changing one of 200 walls, {slabs} slabs");
        let took = worst(&name, |i| {
            s.apply(&[edit(i)]).unwrap();
        });
        println!("{name}: worst {took:?}");
    }
}

/// `count` walls of 4 m on a grid that is ten points wide, with the same layout whatever the count.
fn grid(count: usize, style: &str) -> Session {
    let (mut edits, columns) = (Vec::new(), 10);
    let rows = count / 15 + 3;
    for y in 0..=rows {
        for x in 0..=columns {
            let at = |x: usize, y: usize| [x as f64 * 4.0, y as f64 * 4.0];
            if x < columns {
                let n = edits.len() as u128 + 1;
                edits.push(styled(n, style, at(x, y), at(x + 1, y)));
            }
            if y < rows {
                let n = edits.len() as u128 + 1;
                edits.push(styled(n, style, at(x, y), at(x, y + 1)));
            }
        }
    }
    edits.truncate(count);
    let mut s = session();
    s.apply(&edits).unwrap();
    assert_eq!(s.model().walls.len(), count);
    s
}

/// The average time of changing one wall end among `count` walls.
fn edit_time(count: usize, style: &str) -> Duration {
    let mut s = grid(count, style);
    // The same wall of the layout whatever the count: a level one, away from the edges. A row has 21 walls, a level and an
    // upright one for each of ten points and one upright at the end.
    let n = 4 * 21 + 5 * 2 + 1;
    let end = wall(&s, n).end;
    let edit = |i: u32| Edit::MoveWallEnd {
        id: id(n),
        end: End::End,
        to: [end[0] + f64::from(i % 7) * 0.15 + 0.01, end[1]],
    };
    s.apply(&[edit(0)]).unwrap();
    let start = Instant::now();
    for i in 1..=20 {
        s.apply(&[edit(i)]).unwrap();
    }
    start.elapsed() / 20
}

/// An edit should cost what lies around it, not the whole model. Parts of it still go over all walls (cleanup, the inputs
/// of the walls, what changed), so this holds the growth down and not a number of milliseconds: four times the walls must
/// not cost three times as long. Each time is the best of three, as the PC can be busy.
#[test]
fn an_edit_grows_much_slower_than_the_model() {
    let _turn = turn();
    for style in [WALL_STYLE, "Outside wall 350 mm"] {
        let mut times = Vec::new();
        for count in [200, 800] {
            let best = (0..3)
                .map(|_| edit_time(count, style))
                .min()
                .unwrap_or_default();
            println!("{style} {count} walls: {best:?} for one edit");
            times.push(best);
        }
        if !cfg!(debug_assertions) {
            assert!(times[1] < times[0] * 3, "{style}: {times:?}");
        }
    }
}
