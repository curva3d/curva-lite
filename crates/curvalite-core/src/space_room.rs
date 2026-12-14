//! Filling spaces: which objects close off the rooms on a floor, and the room that each space gets.

use rayon::iter::{IntoParallelIterator, ParallelIterator};

use crate::Result;
use crate::edit::Edit;
use crate::model::Id;
use crate::plan::{Point, flat};
use crate::preview::outlines;
use crate::profile::MemberKind;
use crate::rebuild::Frame;
use crate::room::{AreaType, Floor, Found, Obstacle, refuse_inside};
use crate::session::State;
use crate::space::{Around, SpacePlace};
use opo_engine::Body;

/// An object that only just reaches a floor does not close off a room there.
const REACHES: f64 = 1e-3;

/// A space to fill.
struct Wanted {
    id: Id,
    at: Point,
    measured: AreaType,
    /// From where to where the floor goes up.
    heights: [f64; 2],
}

/// The spaces that an edit fills, and what it knows about their surroundings.
fn filled_by(edit: &Edit) -> Option<(&[Id], &Around)> {
    match edit {
        Edit::AddSpace {
            id,
            place: SpacePlace::Room { .. },
            around,
            ..
        }
        | Edit::SetSpaceOutline {
            id,
            place: SpacePlace::Room { .. },
            around,
        }
        | Edit::MoveSpacePoint { id, around, .. } => Some((std::slice::from_ref(id), around)),
        Edit::UpdateSpaces { ids, around } => Some((ids, around)),
        _ => None,
    }
}

/// Give the spaces that these edits are about the rooms they are in now.
pub(crate) fn fill(state: &mut State, edits: &[Edit]) -> Result<()> {
    for edit in edits {
        let Some((ids, around)) = filled_by(edit) else {
            continue;
        };
        let wanted = |id: &Id| {
            let space = state.model.spaces.get(id)?;
            let low = space.settings.elevation;
            Some(Wanted {
                id: *id,
                at: space.point?,
                measured: space.settings.area_type,
                heights: [low, low + around.height(low)],
            })
        };
        let mut floors: Vec<([f64; 2], Vec<Wanted>)> = Vec::new();
        for space in ids.iter().filter_map(wanted) {
            match floors.iter_mut().find(|f| f.0 == space.heights) {
                Some((_, spaces)) => spaces.push(space),
                None => floors.push((space.heights, vec![space])),
            }
        }
        for (heights, spaces) in floors {
            let rooms = floor(state, around, heights).closed();
            let find = |space: Wanted| (space.id, rooms.room(space.at, space.measured));
            let found: Vec<(Id, Found)> = spaces.into_par_iter().map(find).collect();
            for (id, found) in found {
                // A wall that now stands on a space must not stop the others from being updated.
                if found == Found::Inside && !matches!(edit, Edit::UpdateSpaces { .. }) {
                    return Err(refuse_inside());
                }
                if let Some(space) = state.model.spaces.get_mut(&id) {
                    space.area = match found {
                        Found::Room(area) => Some(area),
                        Found::Open | Found::Inside => None,
                    };
                }
            }
        }
    }
    Ok(())
}

/// Everything that closes off rooms between two heights.
fn floor(state: &State, around: &Around, [low, high]: [f64; 2]) -> Floor {
    let reaches = |from: f64, to: f64| to.min(high) - from.max(low) > REACHES;
    let mut floor = Floor::default();
    let (model, built) = (&state.model, &state.built);
    for (id, wall) in &model.walls {
        let bottom = wall.settings.elevation;
        let is_here = wall.height().is_ok_and(|h| reaches(bottom, bottom + h));
        if let Some(made) = built.walls.get(id).filter(|_| is_here)
            && let Ok(shape) = made.shape.as_ref()
        {
            let runs = Some(wall.direction());
            add(&mut floor, &shape.solid, &made.frame, made.scale, runs);
        }
    }
    for (id, column) in &model.members {
        let bottom = column.settings.elevation;
        let is_here =
            column.kind == MemberKind::Column && reaches(bottom, bottom + column.height());
        if let Some(made) = built.members.get(id).filter(|_| is_here)
            && let Ok(shape) = made.shape.as_ref()
        {
            add(&mut floor, &shape.solid, &made.frame, made.scale, None);
        }
    }
    for (id, wall) in &model.curtain_walls {
        let bottom = wall.settings.elevation;
        if let Some(made) = built.curtain_walls.get(id)
            && reaches(bottom, bottom + wall.height())
        {
            floor.obstacles.push(Obstacle {
                rings: vec![made.in_plan().to_vec()],
                runs: Some(wall.direction()),
            });
        }
    }
    for barrier in &around.barriers {
        // Something flat belongs to the floor that it lies on.
        let is_flat = barrier.high - barrier.low <= REACHES;
        let lies_here = barrier.low > low - REACHES && barrier.high < high - REACHES;
        if reaches(barrier.low, barrier.high) || (is_flat && lies_here) {
            floor.add(barrier);
        }
    }
    floor
}

fn add(floor: &mut Floor, solid: &Body, frame: &Frame, size: f64, runs: Option<Point>) {
    let place = |p: &[f64; 3]| flat(frame.in_model(p.map(|v| v * size)));
    for line in outlines(solid) {
        let mut ring: Vec<Point> = line.iter().map(place).collect();
        // A closed line ends where it starts.
        ring.pop();
        if ring.len() > 2 {
            floor.obstacles.push(Obstacle {
                rings: vec![ring],
                runs,
            });
        }
    }
}
