//! Fillet of two walls, curtain walls, beams or railings. With a radius of 0 the two paths meet in a sharp corner. An arc
//! between them waits on curved paths in OPO.

use crate::edit_tools::ToolEdit;
use crate::model::{Id, Model, SHORTEST_WALL};
use crate::plan::flat;
use crate::profile::MemberKind;
use crate::{Error, Result, transform};

type Space = [f64; 3];

const MEET: f64 = 1e-6;

#[derive(Clone, Copy, PartialEq)]
enum Kind {
    Wall,
    CurtainWall,
    Beam,
    Railing,
}

fn kind_of(model: &Model, id: Id) -> Result<Kind> {
    if model.walls.contains_key(&id) {
        Ok(Kind::Wall)
    } else if model.curtain_walls.contains_key(&id) {
        Ok(Kind::CurtainWall)
    } else if model
        .members
        .get(&id)
        .is_some_and(|m| m.kind == MemberKind::Beam)
    {
        Ok(Kind::Beam)
    } else if model.railings.contains_key(&id) {
        Ok(Kind::Railing)
    } else {
        Err(Error::new(
            "Only walls, curtain walls, beams and railings can be filleted.",
        ))
    }
}

/// The path of an object, in the model.
fn path(model: &Model, id: Id) -> Vec<Space> {
    if let Some(w) = model.walls.get(&id) {
        return [w.start, w.end]
            .map(|p| [p[0], p[1], w.settings.elevation])
            .to_vec();
    }
    if let Some(w) = model.curtain_walls.get(&id) {
        return [w.start, w.end]
            .map(|p| [p[0], p[1], w.settings.elevation])
            .to_vec();
    }
    if let Some(m) = model.members.get(&id) {
        return m.ends().to_vec();
    }
    model
        .railings
        .get(&id)
        .map(|r| r.points())
        .unwrap_or_default()
}

fn sub3(a: Space, b: Space) -> Space {
    [a[0] - b[0], a[1] - b[1], a[2] - b[2]]
}

fn dot3(a: Space, b: Space) -> f64 {
    a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
}

fn along(a: Space, d: Space, t: f64) -> Space {
    [a[0] + d[0] * t, a[1] + d[1] * t, a[2] + d[2] * t]
}

/// Where two lines meet, when they are in one plane and not parallel.
fn meet(a: [Space; 2], b: [Space; 2]) -> Result<Space> {
    let unit3 = |p: [Space; 2]| {
        let d = sub3(p[1], p[0]);
        let l = dot3(d, d).sqrt();
        [d[0] / l, d[1] / l, d[2] / l]
    };
    let (d, e) = (unit3(a), unit3(b));
    let w = sub3(a[0], b[0]);
    let (k, f, g) = (dot3(d, e), dot3(d, w), dot3(e, w));
    let denominator = 1.0 - k * k;
    if denominator < 1e-9 {
        return Err(Error::new(
            "The two paths are parallel, so they have no corner to join.",
        ));
    }
    let s = (k * g - f) / denominator;
    let t = (g - k * f) / denominator;
    let (p, q) = (along(a[0], d, s), along(b[0], e, t));
    let gap = sub3(p, q);
    if dot3(gap, gap).sqrt() > MEET {
        return Err(Error::new(
            "The two paths are not in one plane, so they cannot be joined.",
        ));
    }
    Ok(p)
}

/// The end of a path that a point is nearest to: 0 for its start.
fn nearer(path: &[Space], near: Space) -> usize {
    let d = |p: Space| {
        let v = sub3(p, near);
        dot3(v, v)
    };
    usize::from(d(path[path.len() - 1]) < d(path[0]))
}

/// The path with the end that is joined last, and the line of the stretch at that end, pointing outwards.
fn at_end(path: &[Space], end: usize) -> (Vec<Space>, [Space; 2]) {
    let mut p = path.to_vec();
    if end == 0 {
        p.reverse();
    }
    let n = p.len();
    (p.clone(), [p[n - 2], p[n - 1]])
}

fn moved_end(model: &mut Model, id: Id, kind: Kind, end: usize, to: Space) -> Result<()> {
    match kind {
        Kind::Wall => transform::move_end(model, id, end, flat(to)),
        Kind::CurtainWall => {
            let w = model
                .curtain_walls
                .get_mut(&id)
                .ok_or_else(|| Error::new("A curtain wall is not in the model."))?;
            *(if end == 0 { &mut w.start } else { &mut w.end }) = flat(to);
            Ok(())
        }
        Kind::Beam => {
            let m = model
                .members
                .get_mut(&id)
                .ok_or_else(|| Error::new("A beam is not in the model."))?;
            let mut ends = m.ends();
            ends[end] = to;
            m.set_ends(ends);
            Ok(())
        }
        Kind::Railing => {
            let r = model
                .railings
                .get_mut(&id)
                .ok_or_else(|| Error::new("A railing is not in the model."))?;
            let mut points = r.points();
            let n = points.len();
            points[if end == 0 { 0 } else { n - 1 }] = to;
            r.set_points(&points);
            Ok(())
        }
    }
}

pub(crate) fn apply(model: &mut Model, edit: &ToolEdit) -> Result<()> {
    let ToolEdit::Fillet {
        first,
        second,
        near_first,
        near_second,
        radius,
        join,
        trim,
    } = edit
    else {
        return Ok(());
    };
    if first == second {
        return Err(Error::new("Pick two different objects."));
    }
    let (kind, other) = (kind_of(model, *first)?, kind_of(model, *second)?);
    if kind != other {
        return Err(Error::new("The two objects are not of one kind."));
    }
    if !radius.is_finite() || *radius < 0.0 {
        return Err(Error::new("The radius cannot be less than zero."));
    }
    if *radius > 0.0 && !(*join && one_line(model, kind, *first, *second).is_some()) {
        return Err(Error::new(
            "A fillet with a radius needs curved paths, which wait on OPO (issues 65 and 70). Use a radius of 0 for a sharp corner.",
        ));
    }
    let one = *join && one_line(model, kind, *first, *second).is_some_and(|l| l.is_ok());
    if !one && !*trim {
        return Err(Error::new(
            "With a radius of 0 and Trim off nothing changes.",
        ));
    }
    if *join && let Some(line) = one_line(model, kind, *first, *second) {
        return merge(model, kind, *first, *second, line?);
    }
    let (pa, pb) = (path(model, *first), path(model, *second));
    let (ea, eb) = (nearer(&pa, *near_first), nearer(&pb, *near_second));
    let ((full_a, line_a), (full_b, line_b)) = (at_end(&pa, ea), at_end(&pb, eb));
    let x = meet(line_a, line_b)?;
    // The corner must leave something of each, and on the side of the path that it came from.
    for (line, least) in [(line_a, SHORTEST_WALL), (line_b, SHORTEST_WALL)] {
        let d = sub3(line[1], line[0]);
        let to = sub3(x, line[0]);
        if dot3(to, d) <= least * dot3(d, d).sqrt() {
            return Err(Error::new("The corner would leave nothing of an object."));
        }
    }
    moved_end(model, *first, kind, ea, x)?;
    moved_end(model, *second, kind, eb, x)?;
    if *join && kind == Kind::Railing {
        let mut one = full_a;
        let n = one.len();
        one[n - 1] = x;
        let mut rest = full_b;
        rest.reverse();
        one.extend(rest.into_iter().skip(1));
        let railing = model
            .railings
            .get_mut(first)
            .ok_or_else(|| Error::new("A railing is not in the model."))?;
        // Its own start stays its start: a path that was turned round for the join turns back.
        if ea == 0 {
            one.reverse();
        }
        railing.set_points(&one);
        crate::apply::delete(model, &[*second]);
    }
    Ok(())
}

/// Two walls or curtain walls on one line that touch or overlap: the two runs of the line they cover together.
fn one_line(model: &Model, kind: Kind, first: Id, second: Id) -> Option<Result<[[f64; 2]; 2]>> {
    if !matches!(kind, Kind::Wall | Kind::CurtainWall) {
        return None;
    }
    let (a, b) = (path(model, first), path(model, second));
    let d = crate::plan::unit(crate::plan::sub(flat(a[1]), flat(a[0])))?;
    let e = crate::plan::unit(crate::plan::sub(flat(b[1]), flat(b[0])))?;
    let off = crate::plan::cross(d, crate::plan::sub(flat(b[0]), flat(a[0]))).abs();
    let level = (a[0][2] - b[0][2]).abs() < MEET;
    if crate::plan::cross(d, e).abs() > 1e-9 || off > MEET || !level {
        return None;
    }
    let t = |p: Space| crate::plan::dot(crate::plan::sub(flat(p), flat(a[0])), d);
    let (lo, hi) = (
        t(a[0]).min(t(b[0])).min(t(b[1])),
        t(a[1]).max(t(b[0])).max(t(b[1])),
    );
    let (a_lo, a_hi) = (t(a[0]), t(a[1]));
    let (b_lo, b_hi) = (t(b[0]).min(t(b[1])), t(b[0]).max(t(b[1])));
    if b_lo > a_hi + MEET || a_lo > b_hi + MEET {
        return Some(Err(Error::new(
            "The two objects are on one line but apart: they must touch or overlap to become one.",
        )));
    }
    let from = flat(a[0]);
    Some(Ok([
        crate::plan::add(from, crate::plan::scale(d, lo)),
        crate::plan::add(from, crate::plan::scale(d, hi)),
    ]))
}

/// Make two objects on one line one, with the first one's id and settings. Doors go with it.
fn merge(model: &mut Model, kind: Kind, first: Id, second: Id, line: [[f64; 2]; 2]) -> Result<()> {
    if kind == Kind::CurtainWall {
        let w = model
            .curtain_walls
            .get_mut(&first)
            .ok_or_else(|| Error::new("A curtain wall is not in the model."))?;
        (w.start, w.end) = (line[0], line[1]);
        crate::apply::delete(model, &[second]);
        return Ok(());
    }
    let (mut a, b) = (
        model.walls.get(&first).cloned(),
        model.walls.get(&second).cloned(),
    );
    let (Some(wall), Some(other)) = (a.as_mut(), b) else {
        return Err(Error::new("A wall is not in the model."));
    };
    let mut same = other.settings.clone();
    same.name.clone_from(&wall.settings.name);
    if same != wall.settings || other.style != wall.style {
        return Err(Error::new(
            "Walls with other settings or another style cannot become one wall.",
        ));
    }
    let before = wall.direction();
    (wall.start, wall.end) = (line[0], line[1]);
    let (start, direction) = (wall.start, wall.direction());
    model.walls.insert(first, wall.clone());
    for door in model.doors.values_mut() {
        let Some(was) = door.host.as_ref().map(|h| h.wall) else {
            continue;
        };
        if was != first && was != second {
            continue;
        }
        let at = crate::plan::dot(crate::plan::sub(door.place(), start), direction);
        door.host = Some(crate::door::Host { wall: first, at });
        // A door of the second wall that now runs the other way turns with it.
        let way = if was == second {
            other.direction()
        } else {
            before
        };
        if crate::plan::dot(way, direction) < -1e-9 {
            crate::rules::turn_door(&mut door.settings);
        }
    }
    crate::apply::delete(model, &[second]);
    Ok(())
}

/// What to tell the user: walls and curtain walls that meet in a corner stay two objects, as a wall is one straight run.
pub(crate) fn notes(model: &Model, edit: &ToolEdit) -> Vec<String> {
    let ToolEdit::Fillet {
        first,
        second,
        join: true,
        ..
    } = edit
    else {
        return Vec::new();
    };
    match (kind_of(model, *first), kind_of(model, *second)) {
        (Ok(a @ (Kind::Wall | Kind::CurtainWall)), Ok(b)) if a == b => {
            if one_line(model, a, *first, *second).is_none() {
                vec![
                    "They meet in a corner but stay two objects: one wall is one straight run, and a wall with a corner waits on OPO."
                        .into(),
                ]
            } else {
                Vec::new()
            }
        }
        _ => Vec::new(),
    }
}
