//! The doors, windows and openings of an IFC file. OPO's writer puts doors and windows in walls only, and makes them as
//! OPO does: what Curva Lite changes afterwards, and what stands elsewhere, is named in the message.

use std::collections::BTreeMap;

use crate::hosting::middle_of_opening;
use crate::ifc_export::{HostWall, count};
use crate::ifc_things::Gathered;
use crate::model::{Door, DoorKind, Id};
use crate::opo_ifc::IfcDoor;
use crate::plan::{dot, left_of, offset, sub, unit};
use crate::rebuild::Frame;
use crate::session::Session;
use crate::window::Leaf;

/// The doors and windows of a file.
#[derive(Default)]
pub(crate) struct IfcDoors {
    /// Those that go to the writer.
    pub(crate) made: Vec<(DoorKind, IfcDoor)>,
    /// What of one of them the file does not show as the model does: its place in `made` and what.
    changed: Vec<(usize, Change)>,
    /// How many stay out, by kind and reason.
    out: BTreeMap<(&'static str, &'static str), usize>,
}

/// What OPO's writer does not know of a door or a window.
#[derive(Debug, Clone, Copy, PartialEq, Eq, PartialOrd, Ord)]
enum Change {
    Parts,
    Leaves,
    Open,
    CutDepth,
    Side,
}

impl Change {
    fn explained(self, n: usize) -> String {
        let of = if n == 1 {
            "1 door or window".to_string()
        } else {
            format!("{n} doors and windows")
        };
        match self {
            Change::Parts => {
                format!("the frame, glass or handle taken away from {of}: the file shows them")
            }
            Change::Leaves => {
                format!("the place of the leaves of {of}: the file has them at the interior side")
            }
            Change::Open => format!("the open leaves of {of}: the file shows them closed"),
            Change::CutDepth => {
                format!("the cut depth of {of}: the file cuts right through the wall")
            }
            Change::Side => {
                format!(
                    "the side that {of} opens to: OPO's window cannot be turned round in the file"
                )
            }
        }
    }
}

/// The doors and windows in those walls, and those that are in none of them.
pub(crate) fn gather(
    session: &Session,
    hosts: &[HostWall<'_>],
    wanted: &impl Fn(&Id) -> bool,
    all: &mut Gathered<'_>,
) -> IfcDoors {
    let mut doors = IfcDoors::default();
    for door in session.model().doors.values().filter(|d| wanted(&d.id)) {
        let wall = door
            .host
            .as_ref()
            .and_then(|h| hosts.iter().position(|w| w.wall.id == h.wall));
        let in_hole_of = door
            .slab
            .as_ref()
            .map(|h| h.slab)
            .or_else(|| door.roof.as_ref().map(|h| h.roof))
            .is_some_and(|id| all.owners.iter().any(|(_, o)| *o == id));
        match wall {
            Some(i) if door.kind != DoorKind::Opening && !door.uses_grasshopper() => {
                all.note(door.id, &door.fields, !door.solids.is_empty());
                let n = doors.made.len();
                let thickness = hosts[i].wall.thickness().ok();
                let drawn = session.built().doors.get(&door.id).map(|b| b.frame);
                let written = ifc_door(door, drawn, &hosts[i], i);
                // A fixed pane opens to neither side.
                let opens = written
                    .values
                    .window
                    .as_ref()
                    .is_some_and(|w| w.style.leaves.iter().any(|l| *l != Leaf::Fixed));
                let side = written.turned && opens;
                let changes = changes(door, thickness)
                    .into_iter()
                    .chain(side.then_some(Change::Side));
                doors.changed.extend(changes.map(|c| (n, c)));
                doors.made.push((door.kind, written));
            }
            _ => {
                let why = why_out(door, wall.is_some(), in_hole_of);
                *doors.out.entry((kind_name(door.kind), why)).or_default() += 1;
            }
        }
    }
    doors
}

fn why_out(door: &Door, in_wall: bool, in_hole_of: bool) -> &'static str {
    match (door.uses_grasshopper(), in_wall, in_hole_of) {
        (true, true, _) => {
            "made from a Grasshopper file, which OPO's writer cannot take; the wall is written without its hole"
        }
        (true, false, true) => {
            "made from a Grasshopper file, which OPO's writer cannot take; the slab or roof has its hole"
        }
        (true, false, false) => "made from a Grasshopper file, which OPO's writer cannot take",
        (false, _, true) => {
            "in a slab or roof, which is written with the hole only, as OPO's writer puts these only in walls"
        }
        (false, true, false) => "OPO's writer takes none, so the wall is written without the hole",
        (false, false, false) if door.kind == DoorKind::Opening => "openings are not written yet",
        (false, false, false) => "free, or in a wall that is not in the file",
    }
}

/// What the model does to a door or window after OPO made it, or does not tell the writer.
fn changes(door: &Door, wall: Option<f64>) -> Vec<Change> {
    let values = crate::rebuild::door_values(door, wall);
    let window = values.window.as_ref();
    let parts = match (window, &door.door_style) {
        (Some(w), _) => !(w.style.frame && w.style.glass && w.style.glass_frame && w.style.handle),
        (None, Some(style)) => !(style.frame && style.handle),
        (None, None) => false,
    };
    let leaves = match (window, &values.plan) {
        (Some(w), _) => !w.style.leaf_place.is_interior(),
        (None, Some(plan)) => !plan.leaf_place.is_interior(),
        (None, None) => false,
    };
    let cut = door.settings.cut_depth == Some(0.0)
        || values.recess.is_some()
        || window.is_some_and(|w| w.recess.is_some());
    [
        (parts, Change::Parts),
        (leaves, Change::Leaves),
        (values.open > 0.0, Change::Open),
        (cut, Change::CutDepth),
    ]
    .into_iter()
    .filter_map(|(is, change)| is.then_some(change))
    .collect()
}

fn ifc_door(door: &Door, drawn: Option<Frame>, host: &HostWall<'_>, index: usize) -> IfcDoor {
    let wall = host.wall;
    let (along, up) = middle_of_opening(door);
    let at_wall = door.host.as_ref().map_or(0.0, |h| h.at) + along;
    let point = offset(wall.start, wall.direction(), at_wall, 0.0);
    let path = host.ends;
    let direction = unit(sub(path[1], path[0])).unwrap_or(wall.direction());
    // Where the model draws it: how far from the middle line of the wall, and which way round.
    let (across, turned) = drawn.map_or((0.0, false), |f| {
        let from = sub([f.origin[0], f.origin[1]], path[0]);
        (
            dot(from, left_of(direction)),
            dot(f.x_axis, direction) < 0.0,
        )
    });
    let s = &door.settings;
    IfcDoor {
        across,
        turned,
        values: crate::rebuild::door_values(door, wall.thickness().ok()),
        wall: index,
        at: dot(sub(point, path[0]), direction),
        height: door.point[2] + up - wall.settings.elevation,
        info: crate::ifc_export::info_of(&s.name, &s.description, &s.tag, door.id),
    }
}

pub(crate) fn kind_name(kind: DoorKind) -> &'static str {
    match kind {
        DoorKind::Door => "door",
        DoorKind::Opening => "opening",
        DoorKind::Window => "window",
    }
}

impl IfcDoors {
    /// What the message says of them, when the writer could not make those at these places.
    pub(crate) fn explained(&self, refused: &[usize]) -> Vec<String> {
        let out = self.out.iter();
        let mut all: Vec<String> = out
            .map(|((kind, why), n)| format!("{}: {why}", count(*n, kind)))
            .collect();
        let mut changed = BTreeMap::new();
        for (_, change) in self.changed.iter().filter(|(n, _)| !refused.contains(n)) {
            *changed.entry(*change).or_insert(0) += 1;
        }
        all.extend(changed.into_iter().map(|(c, n)| c.explained(n)));
        all
    }
}
