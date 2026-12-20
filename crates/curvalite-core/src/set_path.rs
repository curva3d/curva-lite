//! Giving an object another path. Its settings, style and tags stay, and the doors in a wall go to the nearest point of
//! the new path.

use crate::hosting::edges_of;
use crate::model::{Id, Model};
use crate::plan::{dot, flat, sub};
use crate::profile::MemberKind;
use crate::{Error, Result, rules};

const LEVEL: f64 = 1e-6;

const CURVED: &str =
    "Only a straight line can be a path for now: walls with a curve wait on OPO (issue 70).";

fn straight(path: &[[f64; 3]], what: &str) -> Result<[[f64; 3]; 2]> {
    match path {
        [a, b] => Ok([*a, *b]),
        _ => Err(Error(format!("{CURVED} A {what} takes one straight line."))),
    }
}

fn level(line: [[f64; 3]; 2]) -> Result<f64> {
    if (line[0][2] - line[1][2]).abs() > LEVEL {
        return Err(Error::new(
            "The curve is not flat and level, so a wall cannot follow it.",
        ));
    }
    Ok(line[0][2])
}

/// Give an object the shape and place of a path.
pub(crate) fn apply(model: &mut Model, id: Id, path: &[[f64; 3]]) -> Result<()> {
    if path.iter().flatten().any(|v| !v.is_finite()) {
        return Err(Error::new("The curve has an unusable point."));
    }
    if model.walls.contains_key(&id) {
        let line = straight(path, "wall")?;
        let z = level(line)?;
        let wall = model
            .walls
            .get_mut(&id)
            .ok_or_else(|| Error::new("The wall is not in the model."))?;
        wall.start = flat(line[0]);
        wall.end = flat(line[1]);
        wall.settings.elevation = z;
        let (start, direction, length) = (wall.start, wall.direction(), wall.length());
        for door in model.doors.values_mut() {
            if door.host.as_ref().is_none_or(|h| h.wall != id) {
                continue;
            }
            let at = dot(sub(door.place(), start), direction);
            let (left, right) = edges_of(door);
            // Past the end of a much shorter path the door stays where it was, beside the wall.
            if at + right <= 1e-6 || at + left >= length - 1e-6 {
                door.host = None;
                continue;
            }
            if let Some(host) = door.host.as_mut() {
                host.at = at;
            }
            if dot(door.direction, direction) < -1e-9 {
                rules::turn_door(&mut door.settings);
            }
        }
    } else if let Some(w) = model.curtain_walls.get_mut(&id) {
        let line = straight(path, "curtain wall")?;
        let z = level(line)?;
        (w.start, w.end, w.settings.elevation) = (flat(line[0]), flat(line[1]), z);
    } else if let Some(m) = model
        .members
        .get_mut(&id)
        .filter(|m| m.kind == MemberKind::Beam)
    {
        m.set_ends(straight(path, "beam")?);
    } else if let Some(r) = model.railings.get_mut(&id) {
        if path.len() < 2 {
            return Err(Error::new("A railing needs a path of at least two points."));
        }
        r.set_points(path);
    } else {
        return Err(Error::new(
            "Only walls, curtain walls, beams and railings can have another path.",
        ));
    }
    Ok(())
}
