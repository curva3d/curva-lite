//! Moving, rotating, mirroring and scaling objects.

use std::collections::{BTreeMap, BTreeSet};

use serde::{Deserialize, Serialize};

use crate::curtain_wall::CurtainWall;
use crate::guide::Guide;
use crate::hole;
use crate::member::Member;
use crate::model::{Alignment, Door, DoorKind, Id, Model, Wall, check_place};
use crate::plan::{
    Point, add, cross, distance, dot, flat, left_of, length, offset, scale, sub, unit,
};
use crate::profile::MemberKind;
use crate::railing::Railing;
use crate::section::Section;
use crate::slab_slope::{self, SlabSlope};
use crate::space::Space;
use crate::stair::Stair;
use crate::{Error, Result, curtain_host, hosting, rules};

/// A way to transform objects. Everything stays upright.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(tag = "kind", rename_all = "snake_case")]
pub enum Transform {
    /// Move by a distance.
    Move {
        /// The distance.
        by: [f64; 3],
    },
    /// Rotate in plan.
    Rotate {
        /// The centre.
        centre: Point,
        /// The angle in degrees, counter-clockwise.
        angle: f64,
    },
    /// Mirror in plan.
    Mirror {
        /// A point on the mirror line.
        point: Point,
        /// The direction of the mirror line.
        direction: Point,
    },
    /// Scale along one direction, which is level or upright.
    Scale {
        /// The point that stays.
        centre: [f64; 3],
        /// The direction.
        direction: [f64; 3],
        /// The factor.
        factor: f64,
    },
}

/// The slope that a slab has after a transform: that of three points of its plane, moved as the slab is.
fn transform_slope(slope: SlabSlope, t: &Ready) -> Option<SlabSlope> {
    let plane = [[0.0, 0.0], [1.0, 0.0], [0.0, 1.0]].map(|p| {
        let [x, y] = t.point(p);
        [x, y, t.level(slope.rise(p))]
    });
    // Three points are flat, and a plane that stays upright is not turned on end.
    let (moved, _) = slab_slope::of_ring(&plane, 1e-9).ok()?;
    moved.map(|m| SlabSlope {
        edge: slope.edge,
        ..m
    })
}

/// A transform, checked and ready to use.
enum Ready {
    Move([f64; 3]),
    Rotate {
        centre: Point,
        cos: f64,
        sin: f64,
    },
    Mirror {
        point: Point,
        direction: Point,
    },
    Stretch {
        centre: Point,
        direction: Point,
        factor: f64,
    },
    Raise {
        centre: f64,
        factor: f64,
    },
}

impl Transform {
    /// Where a point goes.
    pub(crate) fn point(&self, p: [f64; 3]) -> Result<[f64; 3]> {
        let t = self.ready()?;
        let [x, y] = t.point(flat(p));
        Ok([x, y, t.level(p[2])])
    }

    fn ready(&self) -> Result<Ready> {
        Ok(match self {
            Transform::Move { by } => {
                check_place(by)?;
                Ready::Move(*by)
            }
            Transform::Rotate { centre, angle } => {
                check_place(centre)?;
                check_place(&[*angle])?;
                let (sin, cos) = turn(*angle);
                Ready::Rotate {
                    centre: *centre,
                    cos,
                    sin,
                }
            }
            Transform::Mirror { point, direction } => {
                check_place(point)?;
                let direction =
                    unit(*direction).ok_or_else(|| Error::new("The mirror line has no length."))?;
                Ready::Mirror {
                    point: *point,
                    direction,
                }
            }
            Transform::Scale {
                centre,
                direction,
                factor,
            } => {
                check_place(centre)?;
                if !(factor.is_finite() && *factor > 1e-6) {
                    return Err(Error::new("The scale factor must be more than zero."));
                }
                scaling(*centre, *direction, *factor)?
            }
        })
    }
}

/// Sine and cosine of an angle in degrees, exact for quarter turns.
pub(crate) fn turn(angle: f64) -> (f64, f64) {
    let a = angle.rem_euclid(360.0);
    match a {
        0.0 => (0.0, 1.0),
        90.0 => (1.0, 0.0),
        180.0 => (0.0, -1.0),
        270.0 => (-1.0, 0.0),
        _ => a.to_radians().sin_cos(),
    }
}

fn scaling(centre: [f64; 3], d: [f64; 3], factor: f64) -> Result<Ready> {
    let (level, upright) = (length(flat(d)), d[2].abs());
    let size = level.max(upright);
    match unit(flat(d)) {
        Some(direction) if upright <= size * 1e-9 => Ok(Ready::Stretch {
            centre: flat(centre),
            direction,
            factor,
        }),
        _ if upright > 0.0 && upright.is_finite() && level <= size * 1e-9 => Ok(Ready::Raise {
            centre: centre[2],
            factor,
        }),
        _ => Err(Error::new(
            "Curva Lite's objects can only be scaled along a level or an upright direction.",
        )),
    }
}

impl Ready {
    fn vector(&self, v: Point) -> Point {
        match self {
            Ready::Move(_) | Ready::Raise { .. } => v,
            Ready::Rotate { cos, sin, .. } => [v[0] * cos - v[1] * sin, v[0] * sin + v[1] * cos],
            Ready::Mirror { direction, .. } => sub(scale(*direction, 2.0 * dot(v, *direction)), v),
            Ready::Stretch {
                direction, factor, ..
            } => add(v, scale(*direction, (factor - 1.0) * dot(v, *direction))),
        }
    }

    fn point(&self, p: Point) -> Point {
        let about = match self {
            Ready::Move(by) => return add(p, flat(*by)),
            Ready::Raise { .. } => return p,
            Ready::Rotate { centre, .. } | Ready::Stretch { centre, .. } => *centre,
            Ready::Mirror { point, .. } => *point,
        };
        add(about, self.vector(sub(p, about)))
    }

    fn level(&self, z: f64) -> f64 {
        match self {
            Ready::Move(by) => z + by[2],
            Ready::Raise { centre, factor } => centre + (z - centre) * factor,
            _ => z,
        }
    }

    /// How much longer something in this direction becomes.
    fn stretch(&self, direction: Point) -> f64 {
        match self {
            Ready::Stretch { .. } => length(self.vector(direction)),
            _ => 1.0,
        }
    }

    fn height_factor(&self) -> f64 {
        match self {
            Ready::Raise { factor, .. } => *factor,
            _ => 1.0,
        }
    }
}

/// A section line keeps looking at what it looked at.
/// Where a point in space goes: its plan moves as the plan does, and its height as the level does.
fn space(t: &Ready, p: [f64; 3]) -> [f64; 3] {
    let [x, y] = t.point(flat(p));
    [x, y, t.level(p[2])]
}

fn transform_section(section: &mut Section, t: &Ready) {
    let looks = section.looks();
    section.start = t.point(section.start);
    section.end = t.point(section.end);
    section.settings.elevation = t.level(section.settings.elevation);
    section.settings.depth *= t.stretch(looks);
    if let Ready::Mirror { .. } = t {
        section.reverse();
    }
}

/// A guide stays flat on its level, and reaches as far up and down.
fn transform_guide(guide: &mut Guide, t: &Ready) {
    guide.start = t.point(guide.start);
    guide.end = t.point(guide.end);
    guide.path = guide.path.iter().map(|p| t.point(*p)).collect();
    let s = &mut guide.settings;
    for z in [&mut s.elevation, &mut s.top, &mut s.bottom] {
        *z = t.level(*z);
    }
}

/// Furniture keeps its size. Turning and mirroring turn and flip its block; stretching changes its scale.
fn transform_furniture(item: &mut crate::furniture::Furniture, t: &Ready) {
    let [x, y] = item.directions();
    let at = t.point(flat(item.point));
    item.point = [at[0], at[1], t.level(item.point[2])];
    match t {
        Ready::Rotate { .. } | Ready::Mirror { .. } => {
            let (x, y) = (t.vector(x), t.vector(y));
            item.settings.rotation = rotated(0.0, x[1].atan2(x[0]).to_degrees());
            item.mirrored = cross(x, y) < 0.0;
        }
        Ready::Stretch { .. } => {
            item.settings.scale[0] *= t.stretch(x);
            item.settings.scale[1] *= t.stretch(y);
        }
        Ready::Raise { factor, .. } if item.kind.has_height() => item.settings.scale[2] *= factor,
        _ => {}
    }
}

/// Transform the objects in `ids`.
pub fn transform(model: &mut Model, ids: &BTreeSet<Id>, by: &Transform) -> Result<()> {
    let t = by.ready()?;
    for section in model.sections.values_mut() {
        if ids.contains(&section.id) {
            transform_section(section, &t);
        }
    }
    for guide in model.guides.values_mut() {
        if ids.contains(&guide.id) {
            transform_guide(guide, &t);
        }
    }
    for slab in model.slabs.values_mut() {
        if ids.contains(&slab.id) {
            slab.pieces_mut()
                .for_each(|a| *a = a.mapped(|p| t.point(p)));
            if let Some(slope) = slab.settings.slope {
                slab.settings.slope = transform_slope(slope, &t);
            }
            // Its thickness comes from its style, like that of a wall.
            slab.settings.elevation = t.level(slab.settings.elevation);
        }
    }
    for roof in model.roofs.values_mut() {
        if ids.contains(&roof.id) {
            roof.area = roof.area.mapped(|p| t.point(p));
            for face in &mut roof.faces {
                for p in face.iter_mut() {
                    *p = space(&t, *p);
                }
            }
            // The rise is measured from the first edge, which the mirror flips with the rest.
            if let Ready::Mirror { .. } = t {
                roof.settings.rise_direction = (-roof.settings.rise_direction).rem_euclid(360.0);
            }
            roof.settings.elevation = t.level(roof.settings.elevation);
        }
    }
    for item in model.furniture.values_mut() {
        if ids.contains(&item.id) {
            transform_furniture(item, &t);
        }
    }
    for member in model.members.values_mut() {
        if ids.contains(&member.id) {
            transform_member(member, &t);
        }
    }
    for stair in model.stairs.values_mut() {
        if ids.contains(&stair.id) {
            transform_stair(stair, &t);
        }
    }
    for railing in model.railings.values_mut() {
        if ids.contains(&railing.id) {
            transform_railing(railing, &t);
        }
    }
    for wall in model.curtain_walls.values_mut() {
        if ids.contains(&wall.id) {
            transform_curtain_wall(wall, &t);
        }
    }
    for space in model.spaces.values_mut() {
        if ids.contains(&space.id) {
            transform_space(space, &t);
        }
    }
    let walls: Vec<Id> = ids
        .iter()
        .filter(|i| model.walls.contains_key(i))
        .copied()
        .collect();
    for id in &walls {
        if let Some(wall) = model.walls.get_mut(id) {
            let before = wall.length();
            transform_wall(wall, &t)?;
            if matches!(t, Ready::Stretch { .. }) && before > 0.0 {
                let factor = wall.length() / before;
                for door in model.doors.values_mut() {
                    // A door that is scaled itself has its middle in proportion already.
                    let middle = if ids.contains(&door.id) {
                        0.0
                    } else {
                        hosting::middle_along(door)
                    };
                    if let Some(host) = door.host.as_mut().filter(|h| h.wall == *id) {
                        host.at = (host.at + middle) * factor - middle;
                    }
                }
            }
        }
    }
    if let Ready::Mirror { .. } = t {
        for id in &walls {
            turn_round(model, *id);
        }
    }
    let factors = crate::roof_hole::plan_factors(model);
    let Model {
        walls: all,
        doors,
        curtain_walls: curtains,
        ..
    } = model;
    for door in doors.values_mut() {
        let selected = ids.contains(&door.id);
        let with_wall = door.host.as_ref().is_some_and(|h| ids.contains(&h.wall));
        let with_curtain = door
            .curtain
            .as_ref()
            .is_some_and(|h| ids.contains(&h.curtain_wall));
        if with_wall {
            door_with_wall(door, &t, selected);
        } else if with_curtain {
            door_in_curtain_wall(door, &t, selected);
        } else if selected {
            let before = door.clone();
            if door.slab.is_some() || door.roof.is_some() {
                door_in_slab(door, &t, factors.get(&door.id).copied().unwrap_or(1.0));
            } else {
                door_alone(door, &t);
            }
            // Free doors that move together with walls keep their place among them.
            let keeps_place = (before.host.is_none() && !walls.is_empty())
                || before.slab.is_some()
                || before.roof.is_some();
            if !keeps_place {
                snap_again(all, door, &before, &t);
            }
            // A door that landed in an ordinary wall stays out of the curtain walls.
            if door.host.is_some() {
                door.curtain = None;
            } else {
                curtain_host::join_or_free(curtains, door);
            }
        } else if door.slab.as_ref().is_some_and(|h| ids.contains(&h.slab))
            || door.roof.as_ref().is_some_and(|h| ids.contains(&h.roof))
        {
            door_in_slab(door, &t, factors.get(&door.id).copied().unwrap_or(1.0));
        }
    }
    // Doors in a curtain wall that was moved are measured along it again.
    for id in ids {
        if model.curtain_walls.contains_key(id) {
            curtain_host::follow_path(model, *id);
        }
    }
    Ok(())
}

/// Its steps keep their size, like the thickness of a wall. Only its height changes with it.
fn transform_stair(stair: &mut Stair, t: &Ready) {
    stair.start = t.point(stair.start);
    for way in &mut stair.directions {
        *way = unit(t.vector(*way)).unwrap_or(*way);
    }
    let s = &mut stair.settings;
    s.elevation = t.level(s.elevation);
    s.height *= t.height_factor();
    if let Ready::Mirror { .. } = t {
        s.alignment = other_side(s.alignment);
        // A spiral stair turns the other way in the mirror.
        s.clockwise = s.radius.is_some() && !s.clockwise;
    }
}

fn other_side(alignment: Alignment) -> Alignment {
    match alignment {
        Alignment::Left => Alignment::Right,
        Alignment::Centre => Alignment::Centre,
        Alignment::Right => Alignment::Left,
    }
}

/// Its parts keep their size, like the thickness of a wall. Only its height changes with it.
fn transform_railing(railing: &mut Railing, t: &Ready) {
    let (height, factor) = (railing.height(), t.height_factor());
    for point in &mut railing.path {
        let [x, y] = t.point(flat(*point));
        *point = [x, y, point[2] * factor];
    }
    let s = &mut railing.settings;
    s.elevation = t.level(s.elevation);
    if let Ready::Raise { .. } = t {
        s.height = Some(height * factor);
    }
    if let Ready::Mirror { .. } = t {
        s.alignment = other_side(s.alignment);
        s.alignment_offset = -s.alignment_offset;
    }
}

/// Its front stays to the right of its line, so that of a mirror image runs the other way. Then
/// nothing about its alignment changes.
fn transform_curtain_wall(wall: &mut CurtainWall, t: &Ready) {
    let height = wall.height();
    wall.start = t.point(wall.start);
    wall.end = t.point(wall.end);
    wall.settings.elevation = t.level(wall.settings.elevation);
    if let Ready::Raise { factor, .. } = t {
        // Only the upright part of the height is scaled, so a leaning wall leans less or more.
        let (sin, cos) = wall.settings.lean.to_radians().sin_cos();
        let [out, up] = [height * sin, height * cos * factor];
        wall.settings.height = Some(out.hypot(up));
        wall.settings.lean = out.atan2(up).to_degrees();
    }
    if let Ready::Mirror { .. } = t {
        std::mem::swap(&mut wall.start, &mut wall.end);
    }
}

/// Its label stays readable: only the place of it changes.
fn transform_space(space: &mut Space, t: &Ready) {
    space.point = space.point.map(|p| t.point(p));
    space.label = t.point(space.label);
    space.area = space.area.as_ref().map(|a| a.mapped(|p| t.point(p)));
    space.settings.elevation = t.level(space.settings.elevation);
    space.settings.height *= t.height_factor();
}

/// Its profile keeps its size, like the thickness of a wall.
fn transform_member(member: &mut Member, t: &Ready) {
    let before = member.level_direction();
    let is_mirror = matches!(t, Ready::Mirror { .. });
    if is_mirror {
        let s = &mut member.settings;
        s.alignment = s.alignment.mirrored();
        s.horizontal_offset = -s.horizontal_offset;
        s.mirrored = !s.mirrored;
    }
    let angle = member.settings.rotation;
    let degrees = |d: Point| d[1].atan2(d[0]).to_degrees();
    if member.kind == MemberKind::Column {
        let height = member.height();
        member.start = t.point(member.start);
        member.settings.elevation = t.level(member.settings.elevation);
        if let Ready::Raise { factor, .. } = t {
            member.settings.height = Some(height * factor);
        }
        match t {
            Ready::Rotate { cos, sin, .. } => {
                member.settings.rotation = rotated(angle, degrees([*cos, *sin]));
            }
            // What was on the right is on the left of its mirror image.
            Ready::Mirror { direction, .. } => {
                member.settings.rotation = rotated(-angle, 2.0 * degrees(*direction) + 180.0);
            }
            _ => {}
        }
        return;
    }
    let ends = member.ends().map(|p| {
        let at = t.point(flat(p));
        [at[0], at[1], t.level(p[2])]
    });
    member.set_ends(ends);
    if is_mirror {
        member.settings.rotation = rotated(-angle, 0.0);
    }
    // An upright beam has a fixed left side, so what turns it in plan has to turn it around its line.
    if before.is_none() && !matches!(t, Ready::Stretch { .. }) {
        let left = t.vector([0.0, 1.0]);
        let left = if is_mirror { scale(left, -1.0) } else { left };
        let by = cross([0.0, 1.0], left).atan2(left[1]).to_degrees();
        let up = if member.rise < 0.0 { -1.0 } else { 1.0 };
        member.settings.rotation = rotated(member.settings.rotation, by * up);
    }
}

/// An angle in degrees after a turn, at most half a turn either way, without the dust of rounding.
fn rotated(angle: f64, by: f64) -> f64 {
    let turned = (angle + by).rem_euclid(360.0);
    let whole = (turned * 1e9).round() / 1e9;
    if whole > 180.0 { whole - 360.0 } else { whole }
}

/// Let the line of a mirrored wall run the other way, with everything in its place. The first
/// layer is always on the right of a wall, and in the mirror image it has come on the left.
fn turn_round(model: &mut Model, id: Id) {
    let Some(wall) = model.walls.get_mut(&id) else {
        return;
    };
    if wall.style().is_ok_and(|s| s.is_symmetrical()) {
        return;
    }
    std::mem::swap(&mut wall.start, &mut wall.end);
    rules::mirror_wall(&mut wall.settings);
    let length = wall.length();
    for door in model.doors.values_mut() {
        if let Some(host) = door.host.as_mut().filter(|h| h.wall == id) {
            host.at = length - host.at;
            rules::turn_door(&mut door.settings);
        }
    }
}

fn transform_wall(wall: &mut Wall, t: &Ready) -> Result<()> {
    let height = wall.height()?;
    wall.start = t.point(wall.start);
    wall.end = t.point(wall.end);
    wall.settings.elevation = t.level(wall.settings.elevation);
    if let Ready::Raise { factor, .. } = t {
        wall.settings.height = Some(height * factor);
    }
    if let Ready::Mirror { .. } = t {
        rules::mirror_wall(&mut wall.settings);
    }
    Ok(())
}

/// A door whose wall is transformed. Only a selected door changes size with its wall.
fn door_with_wall(door: &mut Door, t: &Ready, selected: bool) {
    if let Ready::Mirror { .. } = t {
        rules::mirror_door(&mut door.settings);
    }
    if selected {
        resize(door, t);
        door.settings.elevation *= t.height_factor();
    }
}

fn resize(door: &mut Door, t: &Ready) {
    let (width, height) = door.size();
    let new = (
        width * t.stretch(door.direction),
        height * t.height_factor(),
    );
    door.set_size(new);
    // A size of its own, no longer that of its style.
    if (new.0 - width).abs() > 1e-9 || (new.1 - height).abs() > 1e-9 {
        door.settings.profile = None;
    }
}

/// A door in a curtain wall that is transformed. It is measured along the wall again afterwards,
/// as a door in a wall is, so only its place, its mirror image and its size change here.
fn door_in_curtain_wall(door: &mut Door, t: &Ready, selected: bool) {
    let place = t.point(door.place());
    door.point = [place[0], place[1], t.level(door.point[2])];
    if let Ready::Mirror { .. } = t {
        rules::mirror_door(&mut door.settings);
    }
    if selected {
        resize(door, t);
        door.settings.elevation *= t.height_factor();
    }
}

/// A door that is transformed without its wall.
fn door_alone(door: &mut Door, t: &Ready) {
    let place = t.point(door.place());
    if let Ready::Mirror { .. } = t {
        rules::mirror_door(&mut door.settings);
    }
    resize(door, t);
    if let Ready::Raise { .. } = t {
        // The door may be in a wall that stays, so its elevation takes all of the change.
        let z = door.point[2];
        door.settings.elevation = t.level(z + door.settings.elevation) - z;
        door.point = [place[0], place[1], z];
    } else {
        door.point = [place[0], place[1], t.level(door.point[2])];
    }
    door.direction = unit(t.vector(door.direction)).unwrap_or(door.direction);
}

/// An opening in a slab: its hole is where the slab goes, and keeps its size in plan when the slab is stretched upwards. The
/// record keeps the middle of the base, with the hole to the left of it, so the hole is moved by its middle. A mirror turns the
/// direction round as well, so that the left is the left of the mirror image, and mirrors a shape that is not symmetric.
fn door_in_slab(door: &mut Door, t: &Ready, plan: f64) {
    let (width, depth) = door.size();
    let centre = add(
        door.place(),
        scale(left_of(door.direction), depth * plan / 2.0),
    );
    let new = (
        width * t.stretch(door.direction),
        depth * t.stretch(left_of(door.direction)),
    );
    let mirrored = matches!(t, Ready::Mirror { .. });
    if mirrored && let Some(shape) = door.outline() {
        door.shape = Some(hole::mirrored(&shape));
    }
    if mirrored && door.kind != DoorKind::Opening {
        door.settings.hinge = rules::other_end(door.settings.hinge);
    }
    door.set_size(new);
    if (new.0 - width).abs() > 1e-9 || (new.1 - depth).abs() > 1e-9 {
        door.settings.profile = None;
    }
    let mut direction = unit(t.vector(door.direction)).unwrap_or(door.direction);
    if mirrored {
        direction = [-direction[0], -direction[1]];
    }
    let middle = t.point(centre);
    let base = sub(middle, scale(left_of(direction), new.1 * plan / 2.0));
    door.point = [base[0], base[1], t.level(door.point[2])];
    door.direction = direction;
}

/// Put a door that was transformed alone into the wall at its new place, at the same height.
fn snap_again(walls: &BTreeMap<Id, Wall>, door: &mut Door, before: &Door, t: &Ready) {
    let moved = door.point;
    // A wall is found from its drawn line, which may not be in the middle of the wall.
    let host = before.host.as_ref();
    let on_line = host.and_then(|h| {
        let wall = walls.get(&h.wall)?;
        Some(t.point(offset(wall.start, wall.direction(), h.at, 0.0)))
    });
    let place = on_line.map_or(moved, |p| [p[0], p[1], moved[2]]);
    if let (Ready::Rotate { .. }, Some(h)) = (t, host) {
        let edges = hosting::edges_of(door);
        let found = hosting::find_wall(walls, place, edges, None, Some(h.wall), None, &[]);
        if found.is_some_and(|f| f.wall == h.wall) {
            door.direction = before.direction;
        }
    }
    hosting::place(walls, door, place, None, None, &[]);
    if door.host.is_none() {
        door.point = moved;
    }
    let change = moved[2] - door.point[2];
    if change.abs() > 1e-9 {
        door.settings.elevation += change;
    }
}

/// Make everything about objects this many times larger: the file got another unit and kept its
/// numbers.
pub fn change_unit(model: &mut Model, ids: &[Id], factor: f64) -> Result<()> {
    if !(factor.is_finite() && factor > 0.0) {
        return Err(Error::new("The new unit cannot be used."));
    }
    let larger = |v: &mut f64| *v *= factor;
    // Going back to the first unit must give the first shape again, whatever the rounding.
    let rescaled = |scale: f64| {
        let new = scale * factor;
        if (new - 1.0).abs() < 1e-9 { 1.0 } else { new }
    };
    for id in ids {
        if let Some(section) = model.sections.get_mut(id) {
            section.enlarge(factor, rescaled(section.scale));
        }
        if let Some(slab) = model.slabs.get_mut(id) {
            slab.enlarge(factor, rescaled(slab.scale));
        }
        if let Some(roof) = model.roofs.get_mut(id) {
            roof.enlarge(factor, rescaled(roof.scale));
        }
        if let Some(member) = model.members.get_mut(id) {
            member.enlarge(factor, rescaled(member.scale));
        }
        if let Some(stair) = model.stairs.get_mut(id) {
            stair.enlarge(factor, rescaled(stair.scale));
        }
        if let Some(railing) = model.railings.get_mut(id) {
            railing.enlarge(factor, rescaled(railing.scale));
        }
        if let Some(wall) = model.curtain_walls.get_mut(id) {
            wall.enlarge(factor, rescaled(wall.scale));
        }
        if let Some(space) = model.spaces.get_mut(id) {
            space.enlarge(factor, rescaled(space.scale));
        }
        if let Some(tag) = model.tags.get_mut(id) {
            tag.enlarge(factor, rescaled(tag.scale));
        }
        if let Some(guide) = model.guides.get_mut(id) {
            guide.enlarge(factor, rescaled(guide.scale));
        }
        if let Some(item) = model.furniture.get_mut(id) {
            item.point.iter_mut().for_each(larger);
            item.unit_scale = rescaled(item.unit_scale);
        }
        if let Some(wall) = model.walls.get_mut(id) {
            wall.scale = rescaled(wall.scale);
            wall.extended.iter_mut().for_each(|x| x.enlarge(factor));
            let s = &mut wall.settings;
            wall.start.iter_mut().chain(&mut wall.end).for_each(larger);
            s.height.iter_mut().for_each(larger);
            s.cleanup_radius.iter_mut().for_each(larger);
            [
                &mut s.elevation,
                &mut s.alignment_offset,
                &mut s.maximum_extension,
            ]
            .into_iter()
            .for_each(larger);
        }
        if let Some(door) = model.doors.get_mut(id) {
            door.scale = rescaled(door.scale);
            door.point.iter_mut().for_each(larger);
            door.host.iter_mut().for_each(|h| larger(&mut h.at));
            let s = &mut door.settings;
            [&mut s.cut_depth, &mut s.width, &mut s.height]
                .into_iter()
                .flatten()
                .chain([
                    &mut s.elevation,
                    &mut s.alignment_offset,
                    &mut s.plan_cut_height,
                ])
                .for_each(larger);
        }
    }
    Ok(())
}

/// Copy the objects in `copies` (from the old id to the new id). A copied door is in the
/// copied wall when its wall is copied too; otherwise it snaps to the wall where it lands.
pub fn copy(model: &mut Model, copies: &[(Id, Id)], by: &Transform) -> Result<()> {
    let new_id = |old: &Id| copies.iter().find(|c| c.0 == *old).map(|c| c.1);
    let mut added = BTreeSet::new();
    for (old, new) in copies {
        if !added.insert(*new) || model.has(new) {
            return Err(Error::new("A copy has the id of another object."));
        }
        if let Some(mut wall) = model.walls.get(old).cloned() {
            wall.id = *new;
            model.walls.insert(*new, wall);
        } else if let Some(mut door) = model.doors.get(old).cloned() {
            door.id = *new;
            if let Some(host) = &mut door.curtain {
                host.curtain_wall = new_id(&host.curtain_wall).unwrap_or(host.curtain_wall);
            }
            if let Some(host) = &mut door.host {
                host.wall = new_id(&host.wall).unwrap_or(host.wall);
            }
            // An opening that lies in a slab that is copied with it lies in the copy, not in the original.
            if let Some(host) = &mut door.slab {
                host.slab = new_id(&host.slab).unwrap_or(host.slab);
            }
            if let Some(host) = &mut door.roof {
                host.roof = new_id(&host.roof).unwrap_or(host.roof);
            }
            model.doors.insert(*new, door);
        } else if let Some(mut slab) = model.slabs.get(old).cloned() {
            slab.id = *new;
            model.slabs.insert(*new, slab);
        } else if let Some(mut roof) = model.roofs.get(old).cloned() {
            roof.id = *new;
            model.roofs.insert(*new, roof);
        } else if let Some(mut member) = model.members.get(old).cloned() {
            member.id = *new;
            model.members.insert(*new, member);
        } else if let Some(mut stair) = model.stairs.get(old).cloned() {
            stair.id = *new;
            model.stairs.insert(*new, stair);
        } else if let Some(mut wall) = model.curtain_walls.get(old).cloned() {
            wall.id = *new;
            model.curtain_walls.insert(*new, wall);
        } else if let Some(mut space) = model.spaces.get(old).cloned() {
            space.id = *new;
            model.spaces.insert(*new, space);
        } else if let Some(mut tag) = model.tags.get(old).cloned() {
            tag.id = *new;
            tag.element = new_id(&tag.element).unwrap_or(tag.element);
            model.tags.insert(*new, tag);
        } else if let Some(mut railing) = model.railings.get(old).cloned() {
            railing.id = *new;
            model.railings.insert(*new, railing);
        } else if let Some(mut section) = model.sections.get(old).cloned() {
            section.id = *new;
            model.sections.insert(*new, section);
        } else if let Some(mut guide) = model.guides.get(old).cloned() {
            guide.id = *new;
            model.guides.insert(*new, guide);
        } else if let Some(mut item) = model.furniture.get(old).cloned() {
            item.id = *new;
            model.furniture.insert(*new, item);
        } else {
            return Err(Error::new("An object to copy is not in the model."));
        }
    }
    model.draw_last(copies);
    model.renumber(&copies.iter().map(|c| c.1).collect::<Vec<_>>());
    transform(model, &added, by)
}

/// Move one end of a wall. Its doors keep their distance from the other end.
pub fn move_end(model: &mut Model, id: Id, end: usize, to: Point) -> Result<()> {
    check_place(&to)?;
    let wall = model
        .walls
        .get_mut(&id)
        .ok_or_else(|| Error::new("The wall is not in the model."))?;
    let before = wall.length();
    if end == 0 {
        if distance(to, wall.start) == 0.0 {
            return Ok(());
        }
        wall.start = to;
        let change = wall.length() - before;
        for host in model.doors.values_mut().filter_map(|d| d.host.as_mut()) {
            if host.wall == id {
                host.at += change;
            }
        }
    } else {
        wall.end = to;
    }
    Ok(())
}
