//! The choices that decide how walls and doors behave. Each is here once, so it can change
//! without touching anything else.

use crate::model::{
    Alignment, Depth, Door, DoorKind, DoorSettings, End, Horizontal, Side, WallSettings,
};
use crate::opo::Mirrored;
use crate::plan::{Point, add, distance, dot, scale, sub, unit};

/// Whether two walls, given by their bottoms and tops, can join. They can when they overlap in
/// height; a wall that only stands on another does not join it.
pub fn join_in_height(a: (f64, f64), b: (f64, f64)) -> bool {
    a.1.min(b.1) - a.0.max(b.0) > 1e-6
}

/// How far a wall's end may be from another wall's line to join it: both radii together.
pub fn joining_distance(radius: f64, other: f64) -> f64 {
    // The margin keeps a gap of exactly this size joined, whatever the rounding.
    radius + other + 1e-9
}

/// How far a point may be from a wall's line for a door to snap into it, when Rhino gives no
/// distance of its own: one wall thickness.
pub fn snap_distance(thickness: f64) -> f64 {
    thickness + 1e-9
}

/// Whether `shortest` is left of something when an end of it goes to `along`, measured from its start.
pub(crate) fn keeps_length(which: End, along: f64, length: f64, shortest: f64) -> bool {
    match which {
        End::Start => along <= length - shortest,
        End::End => along >= shortest,
    }
}

/// Where an end of a line goes when it is dragged along that line. `None` when less than `shortest`
/// is left of it.
pub(crate) fn stretched(
    [start, end]: [Point; 2],
    which: End,
    to: Point,
    shortest: f64,
) -> Option<Point> {
    let out = unit(sub(end, start)).unwrap_or([1.0, 0.0]);
    let along = dot(sub(to, start), out);
    let is_long_enough = keeps_length(which, along, distance(start, end), shortest);
    is_long_enough.then(|| add(start, scale(out, along)))
}

/// The distance from a wall's line to the middle of its thickness, positive to the left.
pub fn middle_of_wall(settings: &WallSettings, thickness: f64) -> f64 {
    let aligned = match settings.alignment {
        Alignment::Left => -thickness / 2.0,
        Alignment::Centre => 0.0,
        Alignment::Right => thickness / 2.0,
    };
    aligned + settings.alignment_offset
}

/// The distance from the middle of a wall to the middle of a door of this `depth`, positive to
/// the left. The wall's left side is its exterior.
pub fn door_in_thickness(settings: &DoorSettings, thickness: f64, depth: f64) -> f64 {
    let room = (thickness - depth) / 2.0;
    let aligned = match settings.alignment {
        Depth::Exterior => room,
        Depth::Centre => 0.0,
        Depth::Interior => -room,
    };
    aligned + settings.alignment_offset
}

/// The hole of an opening that does not go right through the wall: how deep it is, and whether
/// it is cut from the exterior (left) or the interior. `None` for a hole right through.
///
/// An opening in the middle touches neither face, so it is cut right through: OPO makes no
/// hollow inside a wall, and nobody could see it.
pub fn recess(settings: &DoorSettings, thickness: f64) -> Option<(f64, Side)> {
    // A depth of 0 cuts no hole, so there is nothing to make part way.
    let depth = settings.cut_depth.filter(|d| *d > 0.0)?;
    let middle = door_in_thickness(settings, thickness, depth);
    let (side, deep) = match settings.alignment {
        Depth::Exterior => (Side::Left, (thickness + depth) / 2.0 - middle),
        Depth::Interior => (Side::Right, (thickness + depth) / 2.0 + middle),
        Depth::Centre => return None,
    };
    (deep >= 0.001 && deep < thickness - 1e-9).then_some((deep, side))
}

/// How far a door can open, in degrees, which is what its swing in a plan shows. The maximum aperture
/// is a share of a half turn.
pub fn swing_angle(settings: &DoorSettings) -> f64 {
    180.0 * settings.maximum_aperture / 100.0
}

/// How many degrees the leaf stands open in the model. At 100% a swing leaf has turned half around, and the
/// maximum aperture is the limit of the aperture (description 29 and 38).
pub fn open_degrees(settings: &DoorSettings) -> f64 {
    180.0 * settings.aperture.min(settings.maximum_aperture) / 100.0
}

/// Whether the leaf stands open. The aperture is a share of the maximum.
pub fn is_open(settings: &DoorSettings) -> bool {
    settings.maximum_aperture > 0.0 && settings.aperture > 0.0
}

/// The side that the leaf of a door opens to: that of the object, or the other when its style turns the leaf round.
pub(crate) fn leaf_side(door: &Door) -> Side {
    let turned =
        door.kind == DoorKind::Door && door.door_style.as_ref().is_some_and(|s| s.invert_opening);
    match (door.settings.opens_to, turned) {
        (Side::Left, true) => Side::Right,
        (Side::Right, true) => Side::Left,
        (side, false) => side,
    }
}

/// Which mirror image a door is. An opening is the same from all sides.
pub fn mirrored(door: &Door) -> Mirrored {
    match (door.kind, leaf_side(door), door.settings.hinge) {
        (DoorKind::Door, Side::Left, End::End) => Mirrored::Along,
        (DoorKind::Door, Side::Right, End::Start) => Mirrored::Across,
        _ => Mirrored::No,
    }
}

/// Whether it is OPO's object turned half a turn. Of a door, that is the one with both its hinge and
/// its side the other way round. OPO's window opens to the right.
pub fn is_turned(door: &Door) -> bool {
    let s = &door.settings;
    match door.kind {
        DoorKind::Door => (leaf_side(door), s.hinge) == (Side::Right, End::End),
        DoorKind::Opening => false,
        DoorKind::Window => s.opens_to == Side::Left,
    }
}

/// The other side.
pub fn other_side(side: Side) -> Side {
    match side {
        Side::Left => Side::Right,
        Side::Right => Side::Left,
    }
}

/// Change a wall's settings for its mirror image, whose line runs the mirrored way.
pub fn mirror_wall(s: &mut WallSettings) {
    s.alignment = match s.alignment {
        Alignment::Left => Alignment::Right,
        Alignment::Centre => Alignment::Centre,
        Alignment::Right => Alignment::Left,
    };
    s.alignment_offset = -s.alignment_offset;
}

/// Change a door's settings for its mirror image: what was on the left is now on the right.
pub fn mirror_door(s: &mut DoorSettings) {
    s.opens_to = other_side(s.opens_to);
    s.alignment = match s.alignment {
        Depth::Exterior => Depth::Interior,
        Depth::Centre => Depth::Centre,
        Depth::Interior => Depth::Exterior,
    };
    s.alignment_offset = -s.alignment_offset;
}

/// The other end of a wall.
pub fn other_end(end: End) -> End {
    match end {
        End::Start => End::End,
        End::End => End::Start,
    }
}

/// Change a door's settings for a wall whose line runs the other way, so that it stays the same.
pub fn turn_door(s: &mut DoorSettings) {
    mirror_door(s);
    s.hinge = other_end(s.hinge);
    s.horizontal_alignment = match s.horizontal_alignment {
        Horizontal::Left => Horizontal::Right,
        Horizontal::Centre => Horizontal::Centre,
        Horizontal::Right => Horizontal::Left,
    };
}
