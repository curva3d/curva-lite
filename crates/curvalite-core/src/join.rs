//! Every way into OPO's joining of walls goes through here. The polygon library under it can go on for ever on
//! some sets of walls (target/opo-join-never-ends.md), so it runs in a thread of its own with a time limit.

use std::sync::Arc;
use std::time::Duration;

use opo_engine::{Context, Scene, build_scene_with_joins};
use opo_model::Lod;
use opo_recipe::joins::JoinOverride;

use crate::cuts::{FAILED, TOO_LONG, Watch, key_of, seconds};
use crate::opo::{Engine, WallPlan};
use crate::{Error, Result};

/// The longest that a join may take, and what each wall adds to it. A large storey that does end takes a few
/// seconds on a slow computer.
const DEADLINE: Duration = seconds(5);
const PER_WALL: Duration = Duration::from_millis(50);

/// The joins have a watch of their own, so that a cut that does not end takes no corners away.
pub(crate) static JOINS: Watch = Watch::new(6);

/// A set of walls, known by the walls themselves: as they lie to the one with the lowest id, to a micrometre.
/// So it is the same set whichever of its walls it is asked for, as each sees it in its own frame.
fn known_as(walls: &[WallPlan], overrides: &[JoinOverride], context: &Context) -> u64 {
    let mut order: Vec<&WallPlan> = walls.iter().collect();
    order.sort_by_key(|w| w.id);
    let Some(first) = order.first() else {
        return 0;
    };
    let [from, to] = first.line;
    let length = (to[0] - from[0]).hypot(to[1] - from[1]).max(1e-9);
    let (x, y) = ((to[0] - from[0]) / length, (to[1] - from[1]) / length);
    let whole = |v: f64| (v * 1e6).round() as i64;
    let written: Vec<String> = order
        .iter()
        .map(|w| {
            let line = w.line.map(|p| {
                let (a, b) = (p[0] - from[0], p[1] - from[1]);
                [whole(a * x + b * y), whole(b * x - a * y)]
            });
            let up = [
                whole(w.bottom - first.bottom),
                whole(w.height),
                whole(w.scale),
            ];
            format!(
                "{:?}{line:?}{up:?}{:?}{:?}{:?}",
                w.id, w.layers, w.wraps, w.meets
            )
        })
        .collect();
    let chosen: Vec<_> = overrides
        .iter()
        .map(|o| (walls.get(o.wall).and_then(|w| w.id), o.end, o.kind))
        .collect();
    key_of(&format!("{written:?}{chosen:?}{context:?}"))
}

/// Whether an error says that something could not be worked out at all, and not that the walls are wrong.
pub(crate) fn gave_up(error: &Error) -> bool {
    error.0 == TOO_LONG || error.0 == FAILED
}

impl Engine {
    /// These walls joined by OPO. One wall meets no other, so it needs no time limit, and can always be had.
    pub(crate) fn join(
        &self,
        walls: &[WallPlan],
        overrides: &[JoinOverride],
        context: &Context,
    ) -> Result<Scene> {
        let values = walls
            .iter()
            .map(|w| self.wall_values(w))
            .collect::<Result<Vec<_>>>()?;
        let key = known_as(walls, overrides, context);
        let (object, library) = (Arc::clone(&self.wall), Arc::clone(&self.library));
        let (overrides, context) = (overrides.to_vec(), *context);
        let join = move || -> Result<Scene> {
            let made = values
                .iter()
                .map(|(values, line)| object.evaluate_in(&library, values, line, None, &context))
                .collect::<std::result::Result<Vec<_>, _>>()?;
            let walls = made.iter().collect::<Vec<_>>();
            Ok(build_scene_with_joins(&walls, &[], Lod::High, &overrides)?)
        };
        if walls.len() < 2 {
            return join();
        }
        let count = u32::try_from(walls.len()).unwrap_or(u32::MAX);
        JOINS.run(key, DEADLINE + PER_WALL.saturating_mul(count), join)?
    }
}

#[cfg(test)]
mod tests {
    use std::path::Path;

    use super::*;
    use crate::styles::LayerKind::{self, Core, Finish};

    /// The walls of one storey of a plan of the stress test, after some hundred edits. OPO never ends joining
    /// them.
    #[test]
    fn walls_that_opo_never_ends_joining_are_given_up() {
        let folder = Path::new(env!("CARGO_MANIFEST_DIR")).join("../../opo");
        let engine = Engine::open(&folder).unwrap();
        let wall = |[a, b, c, d]: [f64; 4], style: u8| {
            let layers: Vec<(f64, LayerKind)> = match style {
                4 => vec![(0.02, Finish), (0.12, Finish), (0.2, Core), (0.01, Finish)],
                3 => vec![(0.015, Finish), (0.07, Core), (0.015, Finish)],
                _ => vec![(0.3, Core)],
            };
            WallPlan {
                line: [[a, b], [c, d]],
                layers,
                wraps: Vec::new(),
                bottom: -3.0,
                height: 3.0,
                scale: 1.0,
                id: None,
                meets: Vec::new(),
            }
        };
        let walls = [
            ([0.260928358, -0.006114892, 5.841396156, -0.136893923], 4),
            ([13.224369049, -0.309914908, 13.30899474, 2.788953029], 4),
            ([6.289311578, 10.055409682, 0.459695864, 10.192027529], 4),
            ([0.333557343, 3.09303419, 0.242771112, -0.780902162], 4),
            ([5.841396156, -0.136893923, 10.025247417, -0.234943053], 4),
            ([13.163034816, 2.79237362, 13.235663801, 5.891522702], 4),
            ([10.51333959, 9.836386057, 6.422283004, 10.185329996], 4),
            ([0.376100546, 6.316922382, 0.379943307, 2.980916652], 4),
            ([10.025247417, -0.234943053, 13.224369049, -0.309914908], 4),
            ([13.362743817, 10.161717506, 9.482833464, 9.924282389], 4),
            ([0.459695864, 10.192027529, 2.356698909, 6.339188849], 4),
            ([5.899174286, 2.968795044, 5.977699051, 6.319522767], 1),
            ([10.170505387, 5.963355111, 13.685424979, 5.880982487], 3),
            ([5.899174286, 2.968795044, 9.856613993, 2.793812062], 3),
            ([9.856613993, 2.793812062, 12.000906814, 3.568813899], 1),
            ([5.920594338, 2.967847931, 8.659475837, 3.633526549], 1),
            ([10.170505387, 5.963355111, 11.673518929, 7.397535118], 1),
        ];
        let mut walls: Vec<WallPlan> = walls.iter().map(|(l, s)| wall(*l, *s)).collect();
        for (i, w) in walls.iter_mut().enumerate() {
            w.id = Some(crate::model::Id::from_u128(1 + i as u128));
        }
        let meet = crate::meetings::arrange(&walls, 0);
        let start = std::time::Instant::now();
        let joined = engine.join(&meet.walls, &meet.overrides, &Context::default());
        assert!(start.elapsed() < 3 * DEADLINE, "it was not given up");
        // A newer OPO may end; then the walls are joined.
        let Err(e) = joined else {
            return;
        };
        assert!(gave_up(&e), "{e}");
        // Asked for from another of its walls, moved and turned, it is known and fails at once.
        let mut seen = walls.clone();
        for w in &mut seen {
            w.line = w.line.map(|p| [7.0 - p[1], p[0] + 2.0]);
            w.bottom += 3.0;
        }
        let again = crate::meetings::arrange(&seen, 5);
        let at = std::time::Instant::now();
        let again = engine.join(&again.walls, &again.overrides, &Context::default());
        // Without optimisation, OPO stops with a panic before the time is up. Only what took too long is known.
        assert!(e.0 != TOO_LONG || again.is_err());
        assert!(
            e.0 != TOO_LONG || at.elapsed() < Duration::from_secs(1),
            "it was waited for again"
        );
        // The walls of another storey keep their corners.
        let square = [[0.0, 0.0], [6.0, 0.0], [6.0, 5.0], [0.0, 5.0]];
        let good: Vec<WallPlan> = (0..4)
            .map(|i| {
                let (a, b) = (square[i], square[(i + 1) % 4]);
                let mut w = wall([a[0], a[1], b[0], b[1]], 1);
                w.id = Some(crate::model::Id::from_u128(100 + i as u128));
                w
            })
            .collect();
        let meet = crate::meetings::arrange(&good, 0);
        for _ in 0..2 {
            assert!(
                engine
                    .join(&meet.walls, &meet.overrides, &Context::default())
                    .is_ok()
            );
        }
    }
}
