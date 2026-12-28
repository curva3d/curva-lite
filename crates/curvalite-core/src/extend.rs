//! Extending walls, columns and curtain walls up or down to the slabs they reach, and letting them go again.
//!
//! An extended object keeps its own height next to the one it has now. The one it has now is written into its
//! settings, so everything that reads a height needs no change. After every edit the objects go back to
//! the slabs they reach, so they follow a slab that moves, and go back to their own height when it is gone.

use std::collections::BTreeMap;

use serde::{Deserialize, Serialize};

use crate::area::Area;
use crate::edit_tools::ToolEdit;
use crate::model::{Id, Model, SHORTEST_WALL};
use crate::plan::{Point, add, distance, nearest_on_segment, scale, sub};
use crate::profile::MemberKind;
use crate::slab::{Slab, SlabAlignment};
use crate::stair::Stair;
use crate::stair_layout::stair_undersides;
use crate::top_cut::TopCut;
use crate::{Error, Result};

/// A change of less than this is none.
const SAME: f64 = 1e-6;
/// Points of a path that are checked for being under a slab lie no further apart than this.
const SPACING: f64 = 0.25;
/// A point that is this near the edge of a slab is on it.
const ON_EDGE: f64 = 1e-6;

/// Which end of an object is extended.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum ExtendSide {
    /// Up, to what is above.
    #[default]
    Top,
    /// Down, to what is below.
    Bottom,
}

/// A level face of something that is not a slab, such as a plain Rhino surface or a face of a solid. The caller finds it and
/// tells again when the object changes; the core keeps what it was told, so that the file, undo and copies have it.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Face {
    /// The id of the object it is a face of, in Rhino. Not the id of anything in the model.
    pub id: Id,
    /// Which end it is for: a top reaches the underside of what is above, a bottom the top of what is below.
    pub side: ExtendSide,
    /// Its height.
    pub z: f64,
    /// Its outline in plan.
    pub boundary: Vec<Point>,
    /// The holes in it.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub holes: Vec<Vec<Point>>,
}

/// What an extended object follows, and the height it has when it follows nothing.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Extension {
    /// The slabs that its top reaches.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub top: Vec<Id>,
    /// The slabs that its bottom reaches.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub bottom: Vec<Id>,
    /// The faces of other objects that it reaches.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub faces: Vec<Face>,
    /// The planes that cut its top, where it reaches a sloped thing. Its top is the highest of them over its
    /// footprint, and its solid is cut down to them.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub cuts: Vec<TopCut>,
    /// Its own elevation.
    pub own_elevation: f64,
    /// Its own height, or `None` for that of its style.
    #[serde(default)]
    pub own_height: Option<f64>,
    /// The elevation and the height that were written last. When the settings differ from them, the user changed them.
    pub applied: [f64; 2],
    /// Whether the top follows slabs that slope or cover only a part, as a wall does that was extended since it can.
    #[serde(default, skip_serializing_if = "std::ops::Not::not")]
    pub follows: bool,
}

impl Extension {
    /// Make every size in it this many times larger: the file got another unit and kept its numbers.
    pub(crate) fn enlarge(&mut self, factor: f64) {
        self.own_elevation *= factor;
        self.own_height.iter_mut().for_each(|h| *h *= factor);
        self.applied.iter_mut().for_each(|v| *v *= factor);
        self.cuts = self.cuts.iter().map(|c| c.enlarged(factor)).collect();
        for face in &mut self.faces {
            face.z *= factor;
            let rings = std::iter::once(&mut face.boundary).chain(face.holes.iter_mut());
            rings
                .flatten()
                .for_each(|p| p.iter_mut().for_each(|v| *v *= factor));
        }
    }
}

/// One extendable object: what it stands on, and where.
struct Ends<'a> {
    elevation: &'a mut f64,
    height: &'a mut Option<f64>,
    /// The height of its style.
    style_height: f64,
    /// Points that have to lie under a slab or above one.
    footprint: Vec<Point>,
    /// The area of the object in plan: a column is its bounding rectangle, the same as its footprint for a wall.
    section: Vec<Point>,
    extended: &'a mut Option<Extension>,
    /// For a wall, where it runs and half its thickness, to find what is over it.
    wall: Option<([Point; 2], f64)>,
}

/// The points of a straight line, no further apart than [`SPACING`].
fn along(start: Point, end: Point) -> Vec<Point> {
    let steps = (distance(start, end) / SPACING).ceil().max(1.0);
    let step = scale(sub(end, start), 1.0 / steps);
    (0..=steps as usize)
        .map(|i| add(start, scale(step, i as f64)))
        .collect()
}

fn ends<'a>(model: &'a mut Model, id: &Id) -> Option<Ends<'a>> {
    if let Some(wall) = model.walls.get_mut(id) {
        let style_height = wall.style().ok()?.height * wall.scale;
        let footprint = along(wall.start, wall.end);
        return Some(Ends {
            section: footprint.clone(),
            footprint,
            wall: Some(([wall.start, wall.end], wall.thickness().ok()? / 2.0)),
            elevation: &mut wall.settings.elevation,
            height: &mut wall.settings.height,
            style_height,
            extended: &mut wall.extended,
        });
    }
    if let Some(wall) = model.curtain_walls.get_mut(id) {
        let footprint = along(wall.start, wall.end);
        // The top of a leaning one is not level with what it would reach.
        if wall.settings.lean != 0.0 {
            return None;
        }
        return Some(Ends {
            section: footprint.clone(),
            footprint,
            style_height: wall.style.height * wall.scale,
            elevation: &mut wall.settings.elevation,
            height: &mut wall.settings.height,
            extended: &mut wall.extended,
            wall: None,
        });
    }
    let column = model.members.get_mut(id)?;
    if column.kind != MemberKind::Column {
        return None;
    }
    let style_height = column.style.height? * column.scale;
    Some(Ends {
        footprint: vec![column.start],
        section: column.section(),
        elevation: &mut column.settings.elevation,
        height: &mut column.settings.height,
        style_height,
        extended: &mut column.extended,
        wall: None,
    })
}

/// Whether a point is under a piece of a slab, or on its edge, and not in a hole.
fn is_under(piece: &Area, p: Point) -> bool {
    let near = |ring: &Vec<Point>| {
        crate::area::edges(ring).any(|[a, b]| nearest_on_segment(p, a, b).1 <= ON_EDGE)
    };
    let inside = near(&piece.boundary) || crate::area::contains(&piece.boundary, p);
    let in_hole = piece
        .holes
        .iter()
        .any(|h| !near(h) && crate::area::contains(h, p));
    inside && !in_hole
}

/// Whether a slab lies under or above all of the points.
fn covers(slab: &Slab, points: &[Point]) -> bool {
    points
        .iter()
        .all(|p| slab.pieces().any(|piece| is_under(piece, *p)))
}

/// The heights of the underside and the top of a slab.
pub(crate) fn slab_faces(slab: &Slab) -> (f64, f64) {
    let (at, thickness) = (slab.settings.elevation, slab.thickness());
    match slab.settings.alignment {
        SlabAlignment::Top => (at - thickness, at),
        SlabAlignment::Centre => (at - thickness / 2.0, at + thickness / 2.0),
        SlabAlignment::Bottom => (at, at + thickness),
    }
}

/// The undersides of stairs that cover the whole footprint: the highest height of each over it, with its plane. A
/// stair is only reached from above, as its top is sloped and not taken yet.
fn stair_heights(
    stairs: &BTreeMap<Id, Stair>,
    ids: &[Id],
    side: ExtendSide,
    footprint: &[Point],
) -> Vec<(f64, TopCut)> {
    if side != ExtendSide::Top {
        return Vec::new();
    }
    ids.iter()
        .filter_map(|id| stairs.get(id))
        .filter_map(|s| stair_undersides(s).ok())
        .flatten()
        .filter(|p| footprint.iter().all(|q| is_under(&p.outline, *q)))
        .map(|p| {
            let z = footprint
                .iter()
                .map(|q| p.height(*q))
                .fold(f64::NEG_INFINITY, f64::max);
            (z, TopCut::of(&p))
        })
        .collect()
}

/// The height that an end goes to: of the slabs that cover the whole object, the underside of the nearest one above
/// the bottom, or the top of the nearest one below the top.
fn reach(
    slabs: &BTreeMap<Id, Slab>,
    stairs: &BTreeMap<Id, Stair>,
    (ids, faces): (&[Id], &[Face]),
    footprint: &[Point],
    section: &[Point],
    side: ExtendSide,
    (bottom, top): (f64, f64),
) -> Option<(f64, Option<TopCut>)> {
    let covering = ids
        .iter()
        .filter_map(|id| slabs.get(id))
        .filter(|s| covers(s, footprint))
        .filter_map(|s| {
            let at = footprint.iter().map(|p| crate::slab_hole::faces_at(s, *p));
            match side {
                ExtendSide::Top => at.map(|f| f.0).reduce(f64::min),
                ExtendSide::Bottom => at.map(|f| f.1).reduce(f64::max),
            }
        });
    // A face covers when all of the footprint is inside its outline.
    let own = faces
        .iter()
        .filter(|f| f.side == side)
        .filter(|f| {
            let area = Area {
                boundary: f.boundary.clone(),
                holes: f.holes.clone(),
            };
            footprint.iter().all(|p| is_under(&area, *p))
        })
        .map(|f| f.z);
    let under = stair_heights(stairs, ids, side, section)
        .into_iter()
        .map(|(z, cut)| (z, Some(cut)));
    let all = covering.chain(own).map(|z| (z, None)).chain(under);
    match side {
        ExtendSide::Top => all
            .filter(|(z, _)| *z > bottom + SHORTEST_WALL)
            .reduce(|a, b| if b.0 < a.0 { b } else { a }),
        ExtendSide::Bottom => all
            .filter(|(z, _)| *z < top - SHORTEST_WALL)
            .reduce(|a, b| if b.0 > a.0 { b } else { a }),
    }
}

/// Give one object the height that the slabs it reaches say.
fn settle(e: &mut Ends, slabs: &BTreeMap<Id, Slab>, stairs: &BTreeMap<Id, Stair>) {
    let Some(x) = e.extended.as_mut() else {
        return;
    };
    let height_now = e.height.unwrap_or(e.style_height);
    let [elevation, height] = x.applied;
    // What the user changed since is its own now, each of the two alone: an elevation typed over an extended
    // object must not make the height that it was extended to its own.
    if (*e.elevation - elevation).abs() > SAME {
        x.own_elevation = *e.elevation;
    }
    if (height_now - height).abs() > SAME {
        x.own_height = *e.height;
    }
    x.top
        .retain(|id| slabs.contains_key(id) || stairs.contains_key(id));
    x.bottom
        .retain(|id| slabs.contains_key(id) || stairs.contains_key(id));
    let own_top = x.own_elevation + x.own_height.unwrap_or(e.style_height);
    let own = (x.own_elevation, own_top);
    let bottom = reach(
        slabs,
        stairs,
        (&x.bottom, &x.faces),
        &e.footprint,
        &e.section,
        ExtendSide::Bottom,
        own,
    );
    let bottom = bottom.map_or(own.0, |(z, _)| z);
    let (mut top, cut) = match reach(
        slabs,
        stairs,
        (&x.top, &x.faces),
        &e.footprint,
        &e.section,
        ExtendSide::Top,
        (bottom, own.1),
    ) {
        Some((z, cut)) => (z, cut),
        None => (own.1, None),
    };
    // A wall that follows is made as high as its highest point, and its top is cut where it is lower.
    if let Some((line, half)) = e.wall.filter(|_| x.follows) {
        let all = x.top.iter().filter_map(|id| slabs.get(id));
        let over = crate::wall_tops::over(all, line, half, bottom);
        if over.is_stepped(own.1) {
            top = over.top(own.1);
        }
    }
    let is_own = (bottom - own.0).abs() < SAME && (top - own.1).abs() < SAME;
    if is_own || top - bottom < SHORTEST_WALL {
        (*e.elevation, *e.height) = (x.own_elevation, x.own_height);
        x.applied = [x.own_elevation, x.own_height.unwrap_or(e.style_height)];
        x.cuts = Vec::new();
    } else {
        (*e.elevation, *e.height) = (bottom, Some(top - bottom));
        x.applied = [bottom, top - bottom];
        x.cuts = cut.into_iter().collect();
    }
    if x.top.is_empty() && x.bottom.is_empty() && x.faces.is_empty() {
        *e.extended = None;
    }
}

/// Let every extended object follow the slabs it reaches. A slab that is gone lets go of them.
pub(crate) fn follow(model: &mut Model) {
    let ids: Vec<Id> = model
        .walls
        .values()
        .filter(|w| w.extended.is_some())
        .map(|w| w.id)
        .chain(
            model
                .curtain_walls
                .values()
                .filter(|w| w.extended.is_some())
                .map(|w| w.id),
        )
        .chain(
            model
                .members
                .values()
                .filter(|m| m.extended.is_some())
                .map(|m| m.id),
        )
        .collect();
    if ids.is_empty() {
        return;
    }
    let slabs = std::mem::take(&mut model.slabs);
    let stairs = std::mem::take(&mut model.stairs);
    for id in ids {
        if let Some(mut e) = ends(model, &id) {
            settle(&mut e, &slabs, &stairs);
        }
    }
    model.slabs = slabs;
    model.stairs = stairs;
}

/// The objects of an edit that can be extended, or why not.
fn check(model: &mut Model, ids: &[Id]) -> Result<()> {
    if ids.is_empty() {
        return Err(Error::new(
            "Select walls, columns or curtain walls to extend.",
        ));
    }
    for id in ids {
        if ends(model, id).is_none() {
            return Err(Error::new(
                "Only walls, columns and curtain walls can be extended or unextended.",
            ));
        }
    }
    Ok(())
}

/// Extend objects to slabs, or let go of them.
pub(crate) fn apply(model: &mut Model, edit: &ToolEdit) -> Result<()> {
    match edit {
        ToolEdit::Extend {
            ids,
            side,
            to,
            faces,
        } => {
            check(model, ids)?;
            if to
                .iter()
                .any(|id| !model.slabs.contains_key(id) && !model.stairs.contains_key(id))
            {
                return Err(Error::new(
                    "Only slabs, level surfaces and stairs can be reached for now. Roofs and walls wait on OPO.",
                ));
            }
            check_faces(faces)?;
            for id in ids {
                let Some(e) = ends(model, id) else { continue };
                let x = e.extended.get_or_insert_with(|| Extension {
                    top: Vec::new(),
                    bottom: Vec::new(),
                    faces: Vec::new(),
                    cuts: Vec::new(),
                    own_elevation: *e.elevation,
                    own_height: *e.height,
                    applied: [*e.elevation, e.height.unwrap_or(e.style_height)],
                    follows: false,
                });
                x.follows = true;
                let list = match side {
                    ExtendSide::Top => &mut x.top,
                    ExtendSide::Bottom => &mut x.bottom,
                };
                for slab in to {
                    if !list.contains(slab) {
                        list.push(*slab);
                    }
                }
                // Reaching an object again takes its face as it is now.
                x.faces
                    .retain(|f| !faces.iter().any(|n| n.id == f.id && n.side == f.side));
                x.faces
                    .extend(faces.iter().filter(|f| f.side == *side).cloned());
            }
        }
        ToolEdit::Unextend { ids, to } => {
            check(model, ids)?;
            for id in ids {
                let Some(e) = ends(model, id) else { continue };
                let Some(x) = e.extended.as_mut() else {
                    continue;
                };
                match to {
                    Some(some) => {
                        x.top.retain(|s| !some.contains(s));
                        x.bottom.retain(|s| !some.contains(s));
                        x.faces.retain(|f| !some.contains(&f.id));
                    }
                    None => {
                        (x.top, x.bottom) = (Vec::new(), Vec::new());
                        x.faces.clear();
                    }
                }
            }
        }
        ToolEdit::UpdateReach { objects, faces } => {
            let ids: Vec<Id> = model
                .walls
                .keys()
                .chain(model.curtain_walls.keys())
                .chain(model.members.keys())
                .copied()
                .collect();
            for id in ids {
                let Some(x) = ends(model, &id).and_then(|e| e.extended.as_mut()) else {
                    continue;
                };
                let had: Vec<(Id, ExtendSide)> = x
                    .faces
                    .iter()
                    .filter(|f| objects.contains(&f.id))
                    .map(|f| (f.id, f.side))
                    .collect();
                x.faces.retain(|f| !objects.contains(&f.id));
                x.faces.extend(
                    faces
                        .iter()
                        .filter(|f| had.contains(&(f.id, f.side)))
                        .cloned(),
                );
            }
        }
        _ => {}
    }
    Ok(())
}

/// Whether faces can be kept: a height and an outline that mean something.
fn check_faces(faces: &[Face]) -> Result<()> {
    for f in faces {
        let bad = !f.z.is_finite()
            || f.boundary.len() < 3
            || f.boundary
                .iter()
                .chain(f.holes.iter().flatten())
                .any(|p| !p[0].is_finite() || !p[1].is_finite());
        if bad {
            return Err(Error::new("A face to reach needs a height and an outline."));
        }
    }
    Ok(())
}

/// What the user must be told about an extension: the objects that no slab covers, and those that were not extended.
pub(crate) fn notes(model: &Model, edit: &ToolEdit) -> Vec<String> {
    let mut model = model.clone();
    match edit {
        ToolEdit::Extend {
            ids,
            side,
            to,
            faces: reached,
        } => {
            let slabs = model.slabs.clone();
            let stairs = model.stairs.clone();
            let mut told = Vec::new();
            for id in ids {
                let Some(e) = ends(&mut model, id) else {
                    continue;
                };
                let areas = |f: &Face| Area {
                    boundary: f.boundary.clone(),
                    holes: f.holes.clone(),
                };
                let covered = to
                    .iter()
                    .filter_map(|s| slabs.get(s))
                    .any(|s| covers(s, &e.footprint))
                    || reached.iter().any(|f| {
                        let a = areas(f);
                        e.footprint.iter().all(|p| is_under(&a, *p))
                    })
                    || !stair_heights(&stairs, to, *side, &e.section).is_empty();
                let part = to.iter().filter_map(|s| slabs.get(s)).any(|s| {
                    e.footprint
                        .iter()
                        .any(|p| s.pieces().any(|a| is_under(a, *p)))
                }) || reached.iter().any(|f| {
                    let a = areas(f);
                    e.footprint.iter().any(|p| is_under(&a, *p))
                });
                let at = match side {
                    ExtendSide::Top => "above",
                    ExtendSide::Bottom => "below",
                };
                // The top of a wall steps at the edge of a slab, so one over a part of it is enough.
                let steps = *side == ExtendSide::Top
                    && e.wall.is_some()
                    && to.iter().filter_map(|s| slabs.get(s)).any(|s| {
                        e.footprint
                            .iter()
                            .any(|p| s.pieces().any(|a| is_under(a, *p)))
                    });
                if !covered && !steps && part {
                    told.push(format!(
                        "A slab {at} covers only a part of an object, so it keeps its height: a step at the edge \
                         waits on OPO."
                    ));
                } else if !covered && !steps {
                    told.push(format!(
                        "No slab {at} covers an object, so it keeps its height."
                    ));
                }
            }
            told.sort();
            told.dedup();
            told
        }
        ToolEdit::Unextend { ids, .. } => {
            let none = ids
                .iter()
                .filter(|id| ends(&mut model, id).is_some_and(|e| e.extended.is_none()))
                .count();
            match none {
                0 => Vec::new(),
                1 => vec!["1 object was not extended, so it stays as it is.".into()],
                n => vec![format!(
                    "{n} objects were not extended, so they stay as they are."
                )],
            }
        }
        _ => Vec::new(),
    }
}
