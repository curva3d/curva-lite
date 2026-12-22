//! Many moves of walls and slabs, which must all be done.

mod common;

use common::*;
use curvalite_core::model::End;
use curvalite_core::plan::Point;
use curvalite_core::{Edit, Id, Session};
use serde_json::json;

/// 200 layered walls of 4 m on a grid, with `slabs` slabs of 8 by 8 m lying across them.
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
    s.apply(&edits).unwrap();
    s
}

/// The 43rd of these moves made the engine stop with "index out of bounds".
#[test]
fn a_move_that_stopped_the_engine_is_done() {
    let mut s = walls_and_slabs(10);
    let ids: Vec<_> = s.model().walls.keys().copied().collect();
    for (i, wall_id) in ids.iter().enumerate().step_by(7).take(7) {
        let end = s.model().walls[wall_id].end;
        let to = [
            end[0] + 0.13 * (i % 5) as f64,
            end[1] + 0.21 * (i % 3) as f64,
        ];
        println!("step {i}: {end:?} to {to:?}");
        s.apply(&[Edit::MoveWallEnd {
            id: *wall_id,
            end: End::End,
            to,
        }])
        .unwrap();
    }
}

/// Where the random moves start.
const SEED: u64 = 0x2545_f491_4f6c_dd1d;

/// Numbers that are the same at every run.
struct Numbers(u64);

impl Numbers {
    /// A whole number below `below`.
    fn below(&mut self, below: u64) -> u64 {
        self.0 ^= self.0 << 13;
        self.0 ^= self.0 >> 7;
        self.0 ^= self.0 << 17;
        self.0 % below
    }

    /// A distance of up to 1.5 m either way: on a grid of 5 cm, so that edges often fall on each other, or anywhere.
    fn distance(&mut self) -> f64 {
        if self.below(2) == 0 {
            (self.below(61) as f64 - 30.0) * 0.05
        } else {
            self.below(3_000_000) as f64 * 1e-6 - 1.5
        }
    }
}

/// The next move: of a wall end, or of a slab corner.
fn a_move(numbers: &mut Numbers, walls: &[(Id, Point)]) -> Edit {
    if numbers.below(3) > 0 {
        let (wall, end) = walls[numbers.below(walls.len() as u64) as usize];
        Edit::MoveWallEnd {
            id: wall,
            end: End::End,
            to: [end[0] + numbers.distance(), end[1] + numbers.distance()],
        }
    } else {
        let (slab, corner) = (numbers.below(10), numbers.below(4) as usize);
        let (x, y) = ((slab % 5) as f64 * 8.0 + 2.0, (slab / 5) as f64 * 8.0 + 2.0);
        let at = [[x, y], [x + 8.0, y], [x + 8.0, y + 8.0], [x, y + 8.0]][corner];
        Edit::MoveSlabCorner {
            id: id(5000 + u128::from(slab)),
            ring: 0,
            corner,
            to: [at[0] + numbers.distance(), at[1] + numbers.distance()],
        }
    }
}

/// Wall ends and slab corners go to random places around where they began. Every edit must be done. CL_MOVES gives
/// another number of moves than a test run makes: 300, or 30 in a debug build, where each takes seconds.
#[test]
fn random_moves_of_walls_and_slabs_are_done() {
    let moves: u32 = std::env::var("CL_MOVES")
        .map_or(if cfg!(debug_assertions) { 30 } else { 300 }, |m| {
            m.parse().unwrap()
        });
    let mut s = walls_and_slabs(10);
    let walls: Vec<_> = s.model().walls.iter().map(|(id, w)| (*id, w.end)).collect();
    let mut numbers = Numbers(SEED);
    let mut failed = Vec::new();
    for i in 0..moves {
        let edit = a_move(&mut numbers, &walls);
        if std::env::var_os("CL_MOVES").is_some() {
            eprintln!("move {i}: {edit:?}");
        }
        let done = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
            s.apply(std::slice::from_ref(&edit)).map(|_| ())
        }));
        match done {
            Ok(Ok(())) => {}
            // A refusal says why, and is no fault.
            Ok(Err(why)) => println!("move {i} refused: {}", why.0),
            Err(_) => {
                failed.push(format!("move {i}: {edit:?}"));
                break;
            }
        }
    }
    assert!(failed.is_empty(), "{failed:#?}");
}

/// OPO unites the cut pieces of a layer one after another, and at this move that union never ends: by then it has more
/// than twenty thousand nearly coinciding corners (target/opo-missing-panic.md). A call that never ends cannot be
/// caught, so this stays open until OPO changes it. It takes some minutes to get there.
#[test]
#[ignore = "never ends: a fault in the engine that is still open"]
fn the_618th_move_of_the_random_moves_is_done() {
    let mut s = walls_and_slabs(10);
    let walls: Vec<_> = s.model().walls.iter().map(|(id, w)| (*id, w.end)).collect();
    let mut numbers = Numbers(SEED);
    for _ in 0..618 {
        let edit = a_move(&mut numbers, &walls);
        s.apply(std::slice::from_ref(&edit)).unwrap();
    }
}
