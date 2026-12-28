//! Every way into OPO's joining of walls goes through here. The polygon library under it can go on for ever on
//! some sets of walls (target/opo-join-never-ends.md), so it runs in a thread of its own with a time limit.

use std::panic::{AssertUnwindSafe, catch_unwind};
use std::sync::Arc;
use std::time::Duration;

use opo_engine::{Context, Scene, SceneInput, build_scene_with};
use opo_model::Lod;
use opo_recipe::joins::JoinOverride;

use crate::cuts::{FAILED, TOO_LONG, Watch, key_of, seconds};
use crate::opo::{Engine, WallPlan};
use crate::{Error, Result};

/// The longest that a join is waited for, and what each wall adds to it. A large storey that does end takes about
/// a second here; one that takes longer on a slow computer gets its corners by itself once it has ended.
const DEADLINE: Duration = seconds(3);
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
    /// These walls joined by OPO, each set of them that shares height by itself.
    ///
    /// OPO closes the gaps of a corner by what all the walls that it is given cover, at any height, so the
    /// walls of a storey above would change the corners below. A wall that shares
    /// height with walls of two storeys puts them in one set, and they are joined as before.
    pub(crate) fn join(
        &self,
        walls: &[WallPlan],
        overrides: &[JoinOverride],
        context: &Context,
    ) -> Result<Scene> {
        let groups = by_height(walls);
        if groups.len() < 2 {
            return self.join_together(walls, overrides, context);
        }
        let mut joined: Vec<_> = walls.iter().map(|_| None).collect();
        let mut scene = None;
        for group in &groups {
            let here: Vec<WallPlan> = group.iter().map(|&i| walls[i].clone()).collect();
            let chosen: Vec<JoinOverride> = overrides
                .iter()
                .filter_map(|o| {
                    let wall = group.iter().position(|&i| i == o.wall)?;
                    Some(JoinOverride::new(wall, o.end, o.kind))
                })
                .collect();
            let mut made = self.join_together(&here, &chosen, context)?;
            for (&i, wall) in group.iter().zip(std::mem::take(&mut made.walls)) {
                joined[i] = Some(wall);
            }
            scene.get_or_insert(made);
        }
        // There are two groups at least, so there is a scene.
        let mut scene = scene.ok_or_else(|| Error::new(FAILED))?;
        scene.walls = joined.into_iter().flatten().collect();
        Ok(scene)
    }

    /// These walls joined in one call of OPO. One wall meets no other, so it needs no time limit.
    fn join_together(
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
        let exact = key_of(&format!("{values:?}{overrides:?}{context:?}"));
        // A joint of curved walls is refused before this, so one object serves the whole call.
        let object = if walls.iter().any(|w| w.through.is_some()) {
            Arc::clone(&self.wall_curved)
        } else {
            Arc::clone(&self.wall)
        };
        let library = Arc::clone(&self.library);
        let (overrides, context) = (overrides.to_vec(), *context);
        let join = move || -> Result<Arc<Scene>> {
            let made = values
                .iter()
                .map(|(values, line)| object.evaluate_in(&library, values, line, None, &context))
                .collect::<std::result::Result<Vec<_>, _>>()?;
            let walls = made.iter().collect::<Vec<_>>();
            let input = SceneInput::new(Lod::High)
                .with_walls(&walls)
                .with_joins(&overrides);
            Ok(Arc::new(build_scene_with(&input)?))
        };
        if walls.len() < 2 {
            let made = catch_unwind(AssertUnwindSafe(join)).map_err(|_| Error::new(FAILED))??;
            return Ok(Arc::unwrap_or_clone(made));
        }
        let count = u32::try_from(walls.len()).unwrap_or(u32::MAX);
        let made = JOINS.run(key, exact, DEADLINE + PER_WALL.saturating_mul(count), join)??;
        Ok(Arc::unwrap_or_clone(made))
    }
}

/// The places, in order, of the walls of the sets of [`Engine::join`] in which a wall stands between these
/// heights. The other sets are joined apart from these, so without them these join as they do with them.
pub(crate) fn sets_between(walls: &[WallPlan], low: f64, high: f64) -> Vec<usize> {
    let stands = |&i: &usize| {
        walls[i].bottom < high - 1e-9 && walls[i].bottom + walls[i].height > low + 1e-9
    };
    let sets = by_height(walls).into_iter();
    let mut places: Vec<usize> = sets
        .filter(|set| set.iter().any(stands))
        .flatten()
        .collect();
    places.sort_unstable();
    places
}

/// The walls in sets that share no height with each other, each set in the order of the list.
fn by_height(walls: &[WallPlan]) -> Vec<Vec<usize>> {
    let mut order: Vec<usize> = (0..walls.len()).collect();
    order.sort_by(|&a, &b| walls[a].bottom.total_cmp(&walls[b].bottom));
    let mut groups: Vec<Vec<usize>> = Vec::new();
    let mut top = f64::NEG_INFINITY;
    for i in order {
        let wall = &walls[i];
        match groups.last_mut() {
            // As OPO tells whether two walls share height.
            Some(group) if wall.bottom < top - 1e-9 => group.push(i),
            _ => groups.push(vec![i]),
        }
        top = top.max(wall.bottom + wall.height);
    }
    groups.iter_mut().for_each(|g| g.sort_unstable());
    groups
}

#[cfg(test)]
mod tests {
    use std::path::Path;

    use super::*;
    use crate::styles::LayerKind::{self, Core, Finish};

    #[test]
    fn only_the_sets_with_a_wall_between_the_heights_are_taken() {
        let wall = |bottom: f64, height: f64| WallPlan {
            line: [[0.0, 0.0], [1.0, 0.0]],
            through: None,
            layers: vec![(0.3, Core)],
            wraps: Vec::new(),
            bottom,
            height,
            scale: 1.0,
            id: None,
            meets: Vec::new(),
        };
        // A slab from 2.7 to 3.0 over one storey, with a second storey on it.
        let storeys = [wall(3.0, 3.0), wall(0.0, 3.0), wall(0.0, 2.0)];
        assert_eq!(sets_between(&storeys, 2.7, 3.0), [1, 2]);
        // A wall that only comes up to the heights, or starts where they end, takes nothing there.
        assert!(sets_between(&[wall(3.0, 3.0), wall(0.0, 2.7)], 2.7, 3.0).is_empty());
        // A tall wall beside both storeys: all are taken.
        let tall = [wall(3.0, 3.0), wall(0.0, 3.0), wall(0.0, 6.0)];
        assert_eq!(sets_between(&tall, 2.7, 3.0), [0, 1, 2]);
    }

    #[test]
    fn walls_are_joined_with_those_that_they_share_height_with() {
        let wall = |bottom: f64, height: f64| WallPlan {
            line: [[0.0, 0.0], [1.0, 0.0]],
            through: None,
            layers: vec![(0.3, Core)],
            wraps: Vec::new(),
            bottom,
            height,
            scale: 1.0,
            id: None,
            meets: Vec::new(),
        };
        let storeys = [
            wall(3.0, 3.0),
            wall(0.0, 3.0),
            wall(3.0, 3.0),
            wall(0.0, 2.7),
        ];
        assert_eq!(by_height(&storeys), [vec![1, 3], vec![0, 2]]);
        // A tall wall beside both storeys: all in one, as when the list is joined as it is.
        let tall = [wall(3.0, 3.0), wall(0.0, 3.0), wall(0.0, 6.0)];
        assert_eq!(by_height(&tall), [vec![0, 1, 2]]);
    }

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
                through: None,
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

    /// Walls of a random plan on which the polygon library stops with a panic as OPO joins them, with the
    /// wrapping of their layers and without. The edit goes on: the wall that is asked for is shown.
    #[test]
    fn walls_that_opo_stops_on_with_a_panic_are_still_shown() {
        use crate::styles::Wrap;
        let folder = Path::new(env!("CARGO_MANIFEST_DIR")).join("../../opo");
        let engine = Engine::open(&folder).unwrap();
        // The line, the bottom, the height, the style, and whether the faces wrap.
        let list: [([f64; 4], f64, f64, u8, bool); 12] = [
            (
                [1.984093242, -8.876344562, 3.378172815, -1.556928199],
                0.0,
                3.367856049,
                4,
                true,
            ),
            (
                [3.151246282, -2.077881895, 3.918100626, 1.277885921],
                -2.41,
                2.583696787,
                4,
                true,
            ),
            ([0.0, 0.0, 4.340765857, 0.0], 0.0, 2.723411669, 4, true),
            (
                [4.437060239, 0.0, 5.803594675, -2.009555351],
                0.29,
                3.576022994,
                4,
                false,
            ),
            (
                [10.41857371, 14.362388169, 1.567654542, -0.576132029],
                -3.0,
                3.126280672,
                4,
                false,
            ),
            (
                [3.918100626, 1.277885921, 4.993610946, -1.973811627],
                -2.71,
                2.796070118,
                1,
                false,
            ),
            (
                [5.739860512, -2.00674283, -2.157124476, -0.50265768],
                -2.41,
                3.311128999,
                1,
                false,
            ),
            (
                [3.228647958, 4.40984287, 16.309207169, -13.471383106],
                -2.71,
                2.867561736,
                1,
                false,
            ),
            (
                [5.803594675, -2.009555351, 4.196199321, -1.938622697],
                -2.71,
                3.104581316,
                1,
                false,
            ),
            (
                [4.057421519, -5.336330988, 1.592420971, -0.45877427],
                0.29,
                3.166060347,
                3,
                false,
            ),
            (
                [2.914435536, 5.805700506, 1.275184503, -1.962025371],
                0.005612764,
                3.258763222,
                3,
                false,
            ),
            (
                [1.275184503, -1.962025371, 0.733197272, -4.807652184],
                -2.71,
                2.747907364,
                5,
                false,
            ),
        ];
        let walls: Vec<WallPlan> = list
            .iter()
            .enumerate()
            .map(|(i, &([a, b, c, d], bottom, height, style, wraps))| {
                let layers: Vec<(f64, LayerKind)> = match style {
                    4 => vec![(0.02, Finish), (0.12, Finish), (0.2, Core), (0.01, Finish)],
                    3 => vec![(0.015, Finish), (0.07, Core), (0.015, Finish)],
                    5 => vec![(0.005, Finish), (0.05, Core), (0.005, Finish)],
                    _ => vec![(0.3, Core)],
                };
                WallPlan {
                    line: [[a, b], [c, d]],
                    through: None,
                    layers,
                    wraps: if wraps {
                        vec![Wrap::Both, Wrap::None, Wrap::None, Wrap::Ends]
                    } else {
                        Vec::new()
                    },
                    bottom,
                    height,
                    scale: 1.0,
                    id: Some(crate::model::Id::from_u128(1 + i as u128)),
                    meets: Vec::new(),
                }
            })
            .collect();
        for which in 0..walls.len() {
            assert!(engine.wall_shape(&walls, which).is_ok());
        }
    }
}
