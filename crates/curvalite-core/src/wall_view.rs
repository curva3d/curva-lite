//! What a user sees of walls, and of the doors, openings and windows in them: those that an edit
//! changed, and their previews.

use opo_engine::{Body, Part};
use serde::Serialize;

use crate::attributes::{Looks, same_looks};
use crate::door_style::OpeningKind;
use crate::model::{Depth, Door, DoorKind, Model, Wall};
use crate::opo;
use crate::plan::{flat, offset};
use crate::preview::{Line, curve_line, solid_lines};
use crate::rebuild::{BuiltDoor, BuiltWall, Frame};
use crate::session::{Changes, PreviewObject, Problem, State, enlarge, problem};
use crate::styles::{Layered, Style};
use crate::{Result, hosting, rules};

/// The points a user drags on a wall, in the world.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct WallHandles {
    /// The start of the line, also the place of that side's arrow.
    pub start: [f64; 3],
    /// The end of the line, also the place of that side's arrow.
    pub end: [f64; 3],
    /// The top arrow.
    pub top: [f64; 3],
    /// The bottom arrow.
    pub bottom: [f64; 3],
    /// The arrow that lets go of what an extended object reaches, at the middle of its top. It points down.
    pub unextend: Option<[f64; 3]>,
}

/// The points a user drags on a door, in the world.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct DoorHandles {
    /// The insertion point.
    pub point: [f64; 3],
    /// The point on the side it opens to. An opening has none.
    pub opening_side: Option<[f64; 3]>,
    /// The left, the centre and the right of the base of a door or a window.
    pub base: Option<[[f64; 3]; 3]>,
    /// The sides of an opening. A door has none: it is made in the sizes that doors have.
    pub sides: Option<SideHandles>,
}

/// The middle of each side of an opening, in the world.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct SideHandles {
    /// The side towards the start of the wall.
    pub start: [f64; 3],
    /// The side towards the end of the wall.
    pub end: [f64; 3],
    /// The top.
    pub top: [f64; 3],
    /// The bottom.
    pub bottom: [f64; 3],
}

/// A wall that changed: what to save and what to draw.
#[derive(Debug, Clone, Serialize)]
pub struct ChangedWall {
    /// What to save.
    pub record: Wall,
    /// Where it stands.
    pub frame: Frame,
    /// False when only its place or its settings changed, so the solid is as it was.
    pub shape_changed: bool,
    /// The solid is this many times larger than `solid` says.
    pub scale: f64,
    /// The solid, in the frame. `None` when it could not be made.
    pub solid: Option<Body>,
    /// The lines between its layers, on top of the solid, in the frame. A wall of one layer has
    /// none.
    pub layer_lines: Vec<Line>,
    /// For a wall that has a solid of its own: how many times longer and higher it is than when it took it.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub stretch: Option<[f64; 2]>,
    /// The material of the solid: that of its core.
    pub material: &'static str,
    /// Length of the drawn line.
    pub length: f64,
    /// Its length times its height, without what doors and windows take away.
    pub area: f64,
    /// All its layers together.
    pub thickness: f64,
    /// Its volume, without the openings in it.
    pub volume: f64,
    /// Its layers from the right, each with its thickness here.
    pub layers: Vec<crate::slab_view::SlabLayer>,
    /// Control points.
    pub handles: WallHandles,
    /// A solid for each layer, when they look different. Otherwise it is empty.
    pub parts: Vec<Part>,
    /// How its parts look, where that is not as the object itself says.
    #[serde(skip_serializing_if = "Looks::is_empty")]
    pub looks: Looks,
    /// How to run its Grasshopper definition. Rhino then makes the shape, and `solid` and `parts` are not drawn.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub grasshopper: Option<crate::grasshopper::Run>,
    /// What cuts that shape, in the frame, in the sizes of `solid`.
    #[serde(skip_serializing_if = "Vec::is_empty")]
    pub holes: Vec<Body>,
}

/// A door that changed: what to save and what to draw.
#[derive(Debug, Clone, Serialize)]
pub struct ChangedDoor {
    /// What to save.
    pub record: Door,
    /// Where it stands.
    pub frame: Frame,
    /// False when only its place or its settings changed, so the solids are as they were.
    pub shape_changed: bool,
    /// The solids are this many times larger than `parts` says.
    pub scale: f64,
    /// The solids, in the frame. Empty when they could not be made, and for an opening.
    pub parts: Vec<Part>,
    /// The edges of an opening on both faces of the wall, in the frame.
    pub outline: Vec<Line>,
    /// Whether it is in a wall.
    pub in_wall: bool,
    /// Control points.
    pub handles: DoorHandles,
    /// Settings the solids do not show yet.
    pub not_shown: Vec<&'static str>,
    /// The blocks of the file that a window is drawn from. Empty for what is drawn from its parts.
    pub blocks: crate::block_source::BlockSource,
    /// The area of its hole seen from the front, in real sizes.
    pub area: f64,
    /// The volume that its hole takes out of its wall.
    pub volume: f64,
    /// How its parts look, where that is not as the object itself says.
    #[serde(skip_serializing_if = "Looks::is_empty")]
    pub looks: Looks,
    /// How to run the definition of its style, for a door or window of a Grasshopper style. Rhino then makes the shape.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub grasshopper: Option<crate::grasshopper::Run>,
    /// The size of the hole that Rhino gave from the shape, so that it sends it again only when it differs.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub hole_box: Option<[f64; 2]>,
    /// The same for the shape of the hole.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub hole_shape: Option<crate::hole::Shape>,
}

/// The blocks that a door, an opening or a window is drawn from.
fn blocks_of(door: &Door) -> crate::block_source::BlockSource {
    use crate::model::DoorKind;
    match door.kind {
        DoorKind::Window => door.style.as_ref().map(|s| s.blocks.clone()),
        DoorKind::Door => door.door_style().ok().map(|s| s.blocks.clone()),
        DoorKind::Opening => door.opening_style().ok().map(|s| s.blocks.clone()),
    }
    .unwrap_or_default()
}

fn same_wall(old: &BuiltWall, new: &BuiltWall) -> bool {
    old.frame == new.frame && old.same_shape(new)
}

fn same_door(old: &BuiltDoor, new: &BuiltDoor) -> bool {
    old.frame == new.frame && old.in_wall == new.in_wall && old.same_shape(new)
}

pub(crate) fn changed_walls(before: &State, after: &State, out: &mut Changes) -> Result<()> {
    for (id, record) in &after.model.walls {
        let Some(new) = after.built.walls.get(id) else {
            continue;
        };
        let old = before.built.walls.get(id);
        if old.is_some_and(|o| same_wall(o, new)) && before.model.walls.get(id) == Some(record) {
            continue;
        }
        let shape = new.shape.as_ref().as_ref();
        let was = before.model.walls.get(id).and_then(|w| w.style().ok());
        let looks_same = same_looks(was, record.style()?);
        out.problems.extend(problem(*id, shape.err()));
        // Said when it starts, and not again at every edit near it.
        let was_uncut =
            old.is_some_and(|o| o.shape.as_ref().as_ref().is_ok_and(|s| s.uncut.is_some()));
        if let Some(message) = shape.ok().and_then(|s| s.uncut.clone())
            && !was_uncut
        {
            out.problems.push(Problem { id: *id, message });
        }
        let run = record.run();
        let run_changed = before.model.walls.get(id).map(Wall::run) != Some(run.clone());
        out.walls.push(ChangedWall {
            record: record.clone(),
            frame: new.frame,
            shape_changed: run_changed
                || !(looks_same && old.is_some_and(|o| o.same_shape(new)))
                || crate::attached::changed(
                    before.model.walls.get(id).map(|r| &r.solids),
                    &record.solids,
                ),
            scale: record.scale,
            solid: shape.ok().map(|s| s.solid.clone()),
            // The lines between layers of the style do not belong to a solid that was given.
            layer_lines: shape
                .ok()
                .filter(|_| record.solids.base().is_none())
                .map_or(Vec::new(), |s| s.layer_lines.clone()),
            stretch: base_stretch(record),
            material: opo::wall_material(record.style()?.main_kind()),
            length: record.length(),
            area: record.length() * record.height()?,
            thickness: record.thickness()?,
            volume: record.solids.volume(
                shape.ok().map_or(0.0, |s| {
                    crate::preview::volume(&s.solid) * record.scale.powi(3)
                }),
                base_stretch(record),
            ),
            layers: wall_layers(record)?,
            handles: wall_handles(record)?,
            // A solid that was given is one piece, whatever the layers of the style are.
            parts: shape
                .ok()
                .filter(|_| record.solids.base().is_none())
                .map_or(Vec::new(), |s| s.parts.clone()),
            looks: record.style()?.looks(),
            holes: shape
                .ok()
                .filter(|_| run.is_some())
                .map_or(Vec::new(), |s| s.holes.clone()),
            grasshopper: run,
        });
    }
    Ok(())
}

pub(crate) fn changed_doors(before: &State, after: &State, out: &mut Changes) {
    for (id, record) in &after.model.doors {
        let Some(new) = after.built.doors.get(id) else {
            continue;
        };
        let run = record.run(&after.model);
        let old = before.built.doors.get(id);
        let same_run = before
            .model
            .doors
            .get(id)
            .is_none_or(|d| d.run(&before.model) == run);
        if same_run
            && old.is_some_and(|o| same_door(o, new))
            && before.model.doors.get(id) == Some(record)
        {
            continue;
        }
        let looks = record.looks();
        let looks_same = before
            .model
            .doors
            .get(id)
            .is_none_or(|d| d.looks() == looks && blocks_of(d) == blocks_of(record));
        out.problems.extend(problem(*id, new.shape.as_ref().err()));
        out.doors.push(ChangedDoor {
            record: record.clone(),
            frame: new.frame,
            shape_changed: !(looks_same && same_run && old.is_some_and(|o| o.same_shape(new)))
                || crate::attached::changed(
                    before.model.doors.get(id).map(|r| &r.solids),
                    &record.solids,
                ),
            scale: record.scale,
            parts: new.shape.as_ref().map_or(Vec::new(), |s| s.parts.clone()),
            outline: new.shape.as_ref().map_or(Vec::new(), |s| s.outline.clone()),
            in_wall: new.in_wall,
            handles: door_handles(record, &new.frame),
            not_shown: not_shown(record, host_thickness(&after.model, record)),
            area: record.hole_area(),
            volume: record.hole_volume(host_thickness(&after.model, record)),
            blocks: blocks_of(record),
            looks,
            grasshopper: run,
            hole_box: record.hole_box,
            hole_shape: record.hole_shape.clone(),
        });
    }
}

fn wall_handles(wall: &Wall) -> Result<WallHandles> {
    let s = &wall.settings;
    let middle = rules::middle_of_wall(s, wall.thickness()?);
    let m = offset(wall.start, wall.direction(), wall.length() / 2.0, middle);
    Ok(WallHandles {
        start: [wall.start[0], wall.start[1], s.elevation],
        end: [wall.end[0], wall.end[1], s.elevation],
        top: [m[0], m[1], s.elevation + wall.height()?],
        bottom: [m[0], m[1], s.elevation],
        unextend: wall
            .extended
            .as_ref()
            .map(|_| [m[0], m[1], s.elevation + wall.height().unwrap_or(0.0)]),
    })
}

fn door_handles(door: &Door, frame: &Frame) -> DoorHandles {
    let is_opening = door.kind == DoorKind::Opening;
    let (width, height) = door.size();
    let half = width / 2.0;
    // The frame of an opening is at the middle of its bottom.
    let at = |along: f64, up: f64| {
        let p = offset(flat(frame.origin), frame.x_axis, along, 0.0);
        [p[0], p[1], frame.origin[2] + up]
    };
    DoorHandles {
        point: door.point,
        opening_side: (!is_opening).then(|| hosting::opening_side_point(door)),
        base: (!is_opening).then(|| hosting::base_points(door)),
        sides: is_opening.then(|| SideHandles {
            start: at(-half, height / 2.0),
            end: at(half, height / 2.0),
            top: at(0.0, height),
            bottom: at(0.0, 0.0),
        }),
    }
}

/// The thickness of the wall a door is in.
fn host_thickness(model: &Model, door: &Door) -> Option<f64> {
    if let Some(host) = &door.slab {
        return model.slabs.get(&host.slab).map(|s| s.thickness());
    }
    if let Some(host) = &door.roof {
        return model.roofs.get(&host.roof).map(|r| r.thickness());
    }
    let wall = model.walls.get(&door.host.as_ref()?.wall)?;
    wall.thickness().ok()
}

/// The settings that the shape does not show yet, for a door in a wall this thick.
fn not_shown(door: &Door, wall: Option<f64>) -> Vec<&'static str> {
    let s = &door.settings;
    // How far a leaf of a window stands open waits on OPO (library issue 133), but for sashes that slide out of the frame.
    if door.is_window() {
        let slides = door
            .style
            .as_ref()
            .is_some_and(|w| matches!(w.opening, OpeningKind::Awning | OpeningKind::Hopper));
        return (rules::is_open(s) && !slides)
            .then_some("aperture")
            .into_iter()
            .collect();
    }
    // A hole cut part of the way in the middle of a wall would be a hollow inside it, which OPO does not make.
    let part = |t: f64| {
        s.cut_depth
            .is_some_and(|depth| depth > 1e-9 && depth < t - 1e-9)
    };
    let hidden_cut = s.alignment == Depth::Centre && wall.is_some_and(part);
    if door.kind == DoorKind::Opening {
        return hidden_cut.then_some("cut_depth").into_iter().collect();
    }
    [
        // A door of the old look is drawn closed whatever its aperture.
        (rules::is_open(s) && door.door_style.is_none(), "aperture"),
        (hidden_cut, "cut_depth"),
    ]
    .into_iter()
    .filter_map(|(hidden, name)| hidden.then_some(name))
    .collect()
}

/// The walls that would change, and then the doors.
pub(crate) fn walls_preview(before: &State, after: &State) -> Vec<PreviewObject> {
    let mut objects = Vec::new();
    for (id, new) in &after.built.walls {
        if before
            .built
            .walls
            .get(id)
            .is_some_and(|o| same_wall(o, new))
        {
            continue;
        }
        let (mut lines, mut details) = (Vec::new(), Vec::new());
        if let Ok(shape) = new.shape.as_ref() {
            solid_lines(&shape.solid, &mut lines, &mut details);
            details.extend(shape.layer_lines.iter().cloned());
        }
        objects.push(PreviewObject {
            id: *id,
            frame: new.frame,
            lines,
            details,
            length: after.model.walls.get(id).map(Wall::length),
            space: None,
            labels: Vec::new(),
        });
        enlarge(objects.last_mut(), new.scale);
    }
    for (id, new) in &after.built.doors {
        if before
            .built
            .doors
            .get(id)
            .is_some_and(|o| same_door(o, new))
        {
            continue;
        }
        let (mut lines, mut cuts, mut details) = (Vec::new(), Vec::new(), Vec::new());
        if let Ok(shape) = &new.shape {
            for part in &shape.parts {
                solid_lines(&part.body, &mut lines, &mut cuts);
            }
            lines.append(&mut cuts);
            lines.extend(shape.outline.iter().cloned());
            details.extend(shape.swing.iter().map(curve_line));
        }
        objects.push(PreviewObject {
            id: *id,
            frame: new.frame,
            lines,
            details,
            length: None,
            space: None,
            labels: Vec::new(),
        });
        enlarge(objects.last_mut(), new.scale);
    }
    objects
}

/// The layers of a wall from its right, with their thicknesses and whether the wall has typed its own.
fn wall_layers(wall: &Wall) -> Result<Vec<crate::slab_view::SlabLayer>> {
    let is_own = |i: usize| wall.own_thickness.get(i).is_some_and(Option::is_some);
    Ok(wall
        .style()?
        .layers
        .iter()
        .enumerate()
        .map(|(i, l)| crate::slab_view::SlabLayer {
            name: l.name.clone(),
            thickness: l.thickness * wall.scale,
            is_own: is_own(i),
        })
        .collect())
}

/// How much a wall with a solid of its own is stretched, along its line and upwards.
fn base_stretch(wall: &Wall) -> Option<[f64; 2]> {
    let [length, height] = wall.solids.base()?.size?;
    Some([wall.length() / length, wall.height().ok()? / height])
}
