//! Splitting walls, curtain walls, beams and railings at points, and slabs along a line. The part at the start stays the
//! object, with its doors that have their middle in it; the others are new objects with the same settings.

use crate::area::{self, Area};
use crate::hosting::middle_along;
use crate::model::{Id, Model, SHORTEST_WALL};
use crate::plan::{Point, add, flat, nearest_on_segment, scale, sub, unit};
use crate::profile::MemberKind;
use crate::slab::Slab;
use crate::{Error, Result};

/// What kind of path an object has.
#[derive(Clone, Copy, PartialEq)]
enum Kind {
    Wall,
    CurtainWall,
    Beam,
    Railing,
}

/// The points of a path, as they are in the model, and the shortest a part can be.
fn path_of(model: &Model, id: Id) -> Result<(Kind, Vec<[f64; 3]>, f64)> {
    if let Some(w) = model.walls.get(&id) {
        let z = w.settings.elevation;
        let line = [w.start, w.end].map(|p| [p[0], p[1], z]);
        return Ok((Kind::Wall, line.to_vec(), w.shortest()));
    }
    if let Some(w) = model.curtain_walls.get(&id) {
        let z = w.settings.elevation;
        let line = [w.start, w.end].map(|p| [p[0], p[1], z]);
        return Ok((
            Kind::CurtainWall,
            line.to_vec(),
            w.style.shortest() * w.scale,
        ));
    }
    if let Some(m) = model
        .members
        .get(&id)
        .filter(|m| m.kind == MemberKind::Beam)
    {
        return Ok((Kind::Beam, m.ends().to_vec(), SHORTEST_WALL * m.scale));
    }
    if let Some(r) = model.railings.get(&id) {
        return Ok((Kind::Railing, r.points(), SHORTEST_WALL * r.scale));
    }
    Err(Error::new(
        "Only walls, curtain walls, beams, railings and slabs can be split.",
    ))
}

fn run(points: &[[f64; 3]]) -> Vec<f64> {
    let mut s = vec![0.0];
    for p in points.windows(2) {
        let d = crate::plan::distance(flat(p[0]), flat(p[1]));
        s.push(s[s.len() - 1] + d);
    }
    s
}

/// The point at a distance along the path in plan, with its height.
fn at(points: &[[f64; 3]], s: f64) -> [f64; 3] {
    let all = run(points);
    for (i, w) in points.windows(2).enumerate() {
        let (a, b) = (all[i], all[i + 1]);
        if s <= b + 1e-12 || i + 2 == points.len() {
            let t = if b - a > 1e-12 {
                ((s - a) / (b - a)).clamp(0.0, 1.0)
            } else {
                0.0
            };
            return [0, 1, 2].map(|k| w[0][k] + (w[1][k] - w[0][k]) * t);
        }
    }
    points[0]
}

/// The points of the part of a path between two distances.
fn slice(points: &[[f64; 3]], from: f64, to: f64) -> Vec<[f64; 3]> {
    let all = run(points);
    let mut out = vec![at(points, from)];
    for (p, s) in points.iter().zip(&all) {
        if *s > from + 1e-9 && *s < to - 1e-9 {
            out.push(*p);
        }
    }
    out.push(at(points, to));
    out
}

/// The distances along the path where the points cut it: in order, and no part shorter than `least`.
fn cuts(points: &[[f64; 3]], at: &[Point], least: f64) -> Vec<f64> {
    let all = run(points);
    let length = all[all.len() - 1];
    let mut found: Vec<f64> = at
        .iter()
        .map(|p| {
            let mut best = (f64::INFINITY, 0.0);
            for (i, w) in points.windows(2).enumerate() {
                let (t, away) = nearest_on_segment(*p, flat(w[0]), flat(w[1]));
                if away < best.0 - 1e-12 {
                    best = (away, all[i] + t * (all[i + 1] - all[i]));
                }
            }
            best.1
        })
        .collect();
    found.sort_by(f64::total_cmp);
    let mut kept: Vec<f64> = Vec::new();
    for s in found {
        let last = kept.last().copied().unwrap_or(0.0);
        if s - last >= least && length - s >= least {
            kept.push(s);
        }
    }
    kept
}

/// Divide an object at points. Doors and windows go with the part that has their middle.
pub(crate) fn apply(model: &mut Model, id: Id, at_points: &[Point], new_ids: &[Id]) -> Result<()> {
    let (kind, points, least) = path_of(model, id)?;
    let cut = cuts(&points, at_points, least);
    if cut.is_empty() {
        return Err(Error::new(
            "No point divides it: each is too near an end or another point.",
        ));
    }
    if new_ids.len() < cut.len() {
        return Err(Error::new("The new parts have no ids."));
    }
    let length = run(&points)[points.len() - 1];
    let mut at_s = vec![0.0];
    at_s.extend(&cut);
    at_s.push(length);
    let parts: Vec<Vec<[f64; 3]>> = at_s
        .windows(2)
        .map(|w| slice(&points, w[0], w[1]))
        .collect();
    let ids: Vec<Id> = std::iter::once(id).chain(new_ids.iter().copied()).collect();
    match kind {
        Kind::Wall => {
            let original = model.walls[&id].clone();
            for (i, part) in parts.iter().enumerate() {
                let mut w = original.clone();
                (w.id, w.start, w.end) = (ids[i], flat(part[0]), flat(part[part.len() - 1]));
                model.walls.insert(w.id, w);
            }
            for door in model.doors.values_mut() {
                let Some(at) = door.host.as_ref().filter(|h| h.wall == id).map(|h| h.at) else {
                    continue;
                };
                let middle = at + middle_along(door);
                let part = cut.iter().filter(|c| middle > **c + 1e-9).count();
                door.host = Some(crate::model::Host {
                    wall: ids[part],
                    at: at - at_s[part],
                });
            }
        }
        Kind::CurtainWall => {
            let original = model.curtain_walls[&id].clone();
            for (i, part) in parts.iter().enumerate() {
                let mut w = original.clone();
                (w.id, w.start, w.end) = (ids[i], flat(part[0]), flat(part[part.len() - 1]));
                model.curtain_walls.insert(w.id, w);
            }
        }
        Kind::Beam => {
            let original = model.members[&id].clone();
            for (i, part) in parts.iter().enumerate() {
                let mut m = original.clone();
                m.id = ids[i];
                m.set_ends([part[0], part[part.len() - 1]]);
                model.members.insert(m.id, m);
            }
        }
        Kind::Railing => {
            let original = model.railings[&id].clone();
            for (i, part) in parts.iter().enumerate() {
                let mut r = original.clone();
                r.id = ids[i];
                r.set_points(part);
                model.railings.insert(r.id, r);
            }
        }
    }
    Ok(())
}

/// What to say: in how many parts it was divided.
pub(crate) fn notes(model: &Model, id: Id, at: &[Point]) -> Vec<String> {
    let Ok((_, points, least)) = path_of(model, id) else {
        return Vec::new();
    };
    let parts = cuts(&points, at, least).len() + 1;
    let skipped = at.len() + 1 - parts;
    let mut told = vec![format!("Divided in {parts} parts.")];
    if skipped > 0 {
        told.push(format!(
            "{skipped} points were left out: they lie at an end or too near another point."
        ));
    }
    told
}

/// Whether any two edges of a closed ring that do not touch each other cross.
fn crosses_itself(ring: &[Point]) -> bool {
    let edges: Vec<[Point; 2]> = crate::area::edges(ring).collect();
    let turn = |a: Point, b: Point, c: Point| {
        (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
    };
    let n = edges.len();
    (0..n).any(|i| {
        (i + 2..n).filter(|j| !(i == 0 && *j == n - 1)).any(|j| {
            let ([a, b], [c, d]) = (edges[i], edges[j]);
            turn(a, b, c) * turn(a, b, d) < 0.0 && turn(c, d, a) * turn(c, d, b) < 0.0
        })
    })
}

/// The left side of a line of straight pieces, as a big area: the line goes on straight past both ends, and the area closes
/// far away, round the side where the left of the line reaches.
fn left_side(line: &[Point], reach: f64) -> Result<Area> {
    let first = line
        .first()
        .zip(line.get(1))
        .ok_or_else(|| Error::new("The line needs two points."))?;
    let last = line[line.len() - 1];
    let before = line[line.len() - 2];
    let (Some(d0), Some(d1)) = (unit(sub(*first.1, *first.0)), unit(sub(last, before))) else {
        return Err(Error::new("The line has no direction."));
    };
    let (a, b) = (sub(line[0], scale(d0, reach)), add(last, scale(d1, reach)));
    let centre = scale(add(line[0], last), 0.5);
    // The far edge goes round the centre, from the way the line leaves to the way it came, on its left.
    let (from, to) = (d1[1].atan2(d1[0]), (-d0[1]).atan2(-d0[0]));
    let sweep = (to - from).rem_euclid(std::f64::consts::TAU);
    // Both ends run off the same way: the line has no far side to close on.
    if !(1e-6..std::f64::consts::TAU - 1e-6).contains(&sweep) {
        return Err(Error::new(
            "The line bends back on itself, so it does not divide the slab in two.",
        ));
    }
    let steps = (sweep / std::f64::consts::FRAC_PI_2).ceil().max(1.0) as usize;
    let far = |k: usize| {
        let angle = from + sweep * k as f64 / steps as f64;
        add(centre, scale([angle.cos(), angle.sin()], 2.0 * reach))
    };
    let mut boundary = vec![a];
    boundary.extend_from_slice(line);
    boundary.push(b);
    boundary.extend((0..=steps).map(far));
    if crosses_itself(&boundary) {
        return Err(Error::new(
            "The line bends back on itself, so it does not divide the slab in two.",
        ));
    }
    Ok(Area {
        boundary,
        holes: Vec::new(),
    })
}

/// One side of a line of straight pieces: the left, or the right, which is the left of the line the other way round.
fn side_of(line: &[Point], left: bool, reach: f64) -> Result<Area> {
    if left {
        left_side(line, reach)
    } else {
        let mut back = line.to_vec();
        back.reverse();
        left_side(&back, reach)
    }
}

/// Divide a slab along a line of straight pieces. The line goes on in a straight line past both ends.
pub(crate) fn apply_slab(model: &mut Model, id: Id, line: &[Point], new_id: Id) -> Result<()> {
    let slab: Slab = model
        .slabs
        .get(&id)
        .cloned()
        .ok_or_else(|| Error::new(crate::slab::NO_SLAB))?;
    let pieces: Vec<Area> = slab.pieces().cloned().collect();
    let far = slab
        .rings()
        .flatten()
        .flat_map(|p| [p[0].abs(), p[1].abs()])
        .fold(1.0_f64, f64::max);
    let length: f64 = line
        .windows(2)
        .map(|w| crate::plan::distance(w[0], w[1]))
        .sum();
    let reach = 10.0 * (far + length + 1.0);
    let (left, right) = (side_of(line, true, reach)?, side_of(line, false, reach)?);
    let size = slab.scale;
    let on_left = area::minus(&pieces, &[right], size).pieces;
    let on_right = area::minus(&pieces, &[left], size).pieces;
    let both = |p: &Vec<Area>| p.iter().map(Area::size).sum::<f64>() > 1e-9 * size;
    if !both(&on_left) || !both(&on_right) || on_left == pieces || on_right == pieces {
        return Err(Error::new("The line does not cross the slab."));
    }
    let set = |s: &mut Slab, mut pieces: Vec<Area>| {
        s.area = pieces.remove(0);
        s.more = pieces;
    };
    let mut other = slab.clone();
    other.id = new_id;
    set(&mut other, on_right);
    let first = model
        .slabs
        .get_mut(&id)
        .ok_or_else(|| Error::new(crate::slab::NO_SLAB))?;
    set(first, on_left);
    model.slabs.insert(new_id, other);
    Ok(())
}
