//! Where a tag goes: beside its object at first, and along with it afterwards.

use std::collections::{BTreeMap, BTreeSet};

use crate::edit::Edit;
use crate::guide_edit::GuideEdit;
use crate::label::{self, LINE};
use crate::levels::LevelList;
use crate::model::{Alignment, DoorKind, Id, Model, Side, Wall};
use crate::placeholder::{Format, fill};
use crate::plan::{Point, add, cross, dot, flat, left_of, offset, scale, sub, unit};
use crate::rebuild::Built;
use crate::tag::{Orientation, Tag};
use crate::tag_values::Values;
use crate::transform::Transform;
use crate::{Result, hosting, rules};

/// The least width that a new tag keeps free for its text, in heights of its letters. Its values can change later.
const WIDTH: f64 = 4.0;

/// How far a tag stands out from its wall face, beam axis or column face, in metres at scale 1 (500 mm, the trial).
const TAG_OUT: f64 = 0.5;

/// Where an object is, as far as its tags need to know.
#[derive(Debug, Clone, Copy, PartialEq)]
pub(crate) struct Place {
    /// A point of it that a tag goes along with.
    at: [f64; 3],
    /// The direction of its path, when it has one.
    along: Option<Point>,
    /// The wall that it is in.
    host: Option<Id>,
    /// The height of its base, which says on which level it is.
    pub(crate) base: f64,
}

impl Place {
    fn new([x, y]: Point, z: f64, along: Option<Point>) -> Place {
        Place {
            at: [x, y, z],
            along,
            host: None,
            base: z,
        }
    }

    /// Halfway between two points.
    fn between(a: Point, b: Point, z: f64) -> Place {
        Place::new(middle(a, b), z, unit(sub(b, a)))
    }

    /// The direction of a text, so that it can be read from below or from the right.
    pub(crate) fn text_direction(place: Option<&Place>, orientation: Orientation) -> Point {
        let [x, y] = match orientation {
            Orientation::Horizontal => [1.0, 0.0],
            Orientation::Vertical => [0.0, 1.0],
            Orientation::Aligned => place.and_then(|p| p.along).unwrap_or([1.0, 0.0]),
        };
        // Rounding must not turn one that runs straight up.
        if x < -1e-9 || (x < 1e-9 && y < 0.0) {
            [-x, -y]
        } else {
            [x, y]
        }
    }
}

fn middle(a: Point, b: Point) -> Point {
    scale(add(a, b), 0.5)
}

impl Model {
    /// Where an object is. `None` when it is not in the model.
    pub(crate) fn place_of(&self, id: &Id) -> Option<Place> {
        if let Some(door) = self.doors.get(id) {
            let (along, up) = hosting::middle_of_opening(door);
            let at = offset(door.place(), door.direction, along, 0.0);
            return Some(Place {
                host: door.host.as_ref().map(|h| h.wall),
                base: door.point[2] + up,
                ..Place::new(at, door.point[2], Some(door.direction))
            });
        }
        if let Some(wall) = self.walls.get(id) {
            let z = wall.settings.elevation;
            return Some(Place::between(wall.start, wall.end, z));
        }
        if let Some(wall) = self.curtain_walls.get(id) {
            let z = wall.settings.elevation;
            return Some(Place::between(wall.start, wall.end, z));
        }
        if let Some(line) = self.sections.get(id) {
            let z = line.settings.elevation;
            return Some(Place::between(line.start, line.end, z));
        }
        if let Some(member) = self.members.get(id) {
            let at = middle(member.start, member.end.unwrap_or(member.start));
            let z = member.settings.elevation;
            return Some(Place::new(at, z, member.level_direction()));
        }
        if let Some(stair) = self.stairs.get(id) {
            let along = stair.directions.first().copied();
            return Some(Place::new(stair.start, stair.settings.elevation, along));
        }
        if let Some(railing) = self.railings.get(id) {
            // The middle piece of its path.
            let pieces = railing.path.windows(2);
            let piece = pieces.clone().nth(pieces.len().saturating_sub(1) / 2)?;
            let z = railing.settings.elevation;
            return Some(Place::between(flat(piece[0]), flat(piece[1]), z));
        }
        if let Some(slab) = self.slabs.get(id) {
            let at = lowest_side(&slab.area.boundary)?;
            return Some(Place::new(at, slab.settings.elevation, None));
        }
        if let Some(roof) = self.roofs.get(id) {
            let at = lowest_side(&roof.area.boundary)?;
            return Some(Place::new(at, roof.settings.elevation, None));
        }
        if let Some(item) = self.furniture.get(id) {
            let [x, y] = item.directions()[0];
            let at = [item.point[0], item.point[1]];
            return Some(Place::new(at, item.point[2], Some([x, y])));
        }
        let space = self.spaces.get(id)?;
        Some(Place::new(space.anchor(), space.settings.elevation, None))
    }

    /// Where a new tag goes: to a point that the user gave, or else beside its object and clear of other tags.
    /// It lies on the floor of its level, so that a plan shows it. `None` when its object is not in the model.
    pub(crate) fn beside(
        &self,
        tag: &Tag,
        at: Option<Point>,
        levels: Option<&LevelList>,
    ) -> Option<[f64; 3]> {
        let place = self.place_of(&tag.element)?;
        let floor = levels.and_then(|l| l.floor_of(place.base));
        let z = floor.unwrap_or(place.at[2]);
        if let Some([x, y]) = at {
            return Some([x, y, z]);
        }
        if let Some(place) = self.trial_place(&tag.element, z) {
            // Where another tag is already there, the place is worked out below, so that the tags do not lie on each other.
            if self.clear_of_other_tags(tag, place) {
                return Some(place);
            }
        }
        let (from, towards, reach) = self.side_of(&tag.element, &place)?;
        let half = self.reach_of(tag, &place, towards);
        // Some space between the two, also with a frame around the text.
        let apart = tag.style.text_height;
        let mut away = reach + half + 1.5 * apart;
        let own = self.tags.values().filter(|t| t.element == tag.element);
        let mut own: Vec<(f64, f64)> = own
            .filter_map(|t| {
                let from = sub(flat(t.point), from);
                let is_in_the_way = cross(towards, from).abs() < apart;
                is_in_the_way.then(|| (dot(towards, from), self.reach_of(t, &place, towards)))
            })
            .collect();
        own.sort_by(|a, b| a.0.total_cmp(&b.0));
        for (at, its_half) in own {
            let least = its_half + half + apart;
            if (at - away).abs() < least {
                away = at + least;
            }
        }
        let point = add(from, scale(towards, away));
        let along = place.along.unwrap_or_else(|| left_of(towards));
        let [x, y] = self.clear_place(tag, point, z, along);
        Some([x, y, z])
    }

    /// About how far a tag reaches from its middle in a direction.
    fn reach_of(&self, tag: &Tag, place: &Place, towards: Point) -> f64 {
        let runs = Place::text_direction(Some(place), tag.settings.orientation);
        // Only the volume needs the shapes, and those of this edit are not made yet.
        let values = Values::of(self, &Built::default(), &tag.element);
        let lines = fill(tag.text(), &Format::default(), |name| values.get(name));
        let width = lines.iter().map(|l| label::width(l)).fold(WIDTH, f64::max);
        let up = dot(towards, left_of(runs)).abs() * lines.len().max(1) as f64 * LINE;
        (dot(towards, runs).abs() * width + up) * tag.style.text_height * tag.scale / 2.0
    }

    /// Where the tags of an object go: from a point, in a direction, and how far the object reaches there.
    /// The place VisualARQ gives a tag by itself, where the trial of 23 December 2026 found one: a wall, a beam or a
    /// curtain wall at the middle of its length, and a column 500 out from its face on its own right side.
    fn trial_place(&self, id: &Id, z: f64) -> Option<[f64; 3]> {
        if let Some(wall) = self.walls.get(id) {
            return on_wall(wall, z);
        }
        if let Some(door) = self.doors.get(id) {
            // In the middle of its width, 500 out from the face of its wall, on the side away from where it opens.
            let place = self.place_of(id)?;
            let (from, towards, reach) = self.side_of(id, &place)?;
            let [x, y] = add(from, scale(towards, reach + TAG_OUT * door.scale));
            return Some([x, y, z]);
        }
        if let Some(space) = self.spaces.get(id) {
            // In the middle of its outline's box, and clear of its label, which is set just under its anchor.
            let corners: &[Point] = &space.area.as_ref()?.boundary;
            let low = corners
                .iter()
                .fold([f64::MAX; 2], |m, p| [m[0].min(p[0]), m[1].min(p[1])]);
            let high = corners
                .iter()
                .fold([f64::MIN; 2], |m, p| [m[0].max(p[0]), m[1].max(p[1])]);
            let mid = [(low[0] + high[0]) / 2.0, (low[1] + high[1]) / 2.0];
            let lines = space
                .label_lines(&Format::default(), &crate::fields::FieldList::default(), "")
                .len() as f64;
            let half = lines * LINE * space.style.text_height * space.scale / 2.0;
            let gap = TAG_OUT * space.scale;
            let y = if (mid[1] - space.label[1]).abs() < half + gap {
                space.label[1] - half - gap
            } else {
                mid[1]
            };
            return Some([mid[0], y, z]);
        }
        if let Some(slab) = self.slabs.get(id) {
            // The middle of the box in x, and 500 beyond its low edge in y.
            let [x, y] = lowest_side(&slab.area.boundary)?;
            return Some([x, y - TAG_OUT * slab.scale, z]);
        }
        if let Some(roof) = self.roofs.get(id) {
            let [x, y] = lowest_side(&roof.area.boundary)?;
            return Some([x, y - TAG_OUT * roof.scale, z]);
        }
        if let Some(stair) = self.stairs.get(id) {
            // On its axis, 500 before its start.
            let [dx, dy] = stair.directions.first().copied()?;
            let out = TAG_OUT * stair.scale;
            return Some([stair.start[0] - dx * out, stair.start[1] - dy * out, z]);
        }
        if let Some(railing) = self.railings.get(id) {
            // Exactly at its first point.
            let [x, y] = flat(*railing.path.first()?);
            return Some([x, y, z]);
        }
        let member = self.members.get(id)?;
        let [dx, dy] = member.level_direction().unwrap_or([1.0, 0.0]);
        match member.end {
            Some(end) => {
                let [mx, my] = middle(member.start, end);
                Some([mx - dy * TAG_OUT, my + dx * TAG_OUT, z])
            }
            None => {
                let [_, depth] = member.profile_size();
                let out = depth / 2.0 + TAG_OUT;
                Some([member.start[0] + dy * out, member.start[1] - dx * out, z])
            }
        }
    }

    /// Whether a tag at this place lies clear of the other tags.
    fn clear_of_other_tags(&self, tag: &Tag, [x, y, _]: [f64; 3]) -> bool {
        let apart = tag.style.text_height;
        self.tags.values().filter(|t| t.id != tag.id).all(|t| {
            let [tx, ty] = flat(t.point);
            (tx - x).hypot(ty - y) > 3.0 * apart
        })
    }

    fn side_of(&self, id: &Id, place: &Place) -> Option<(Point, Point, f64)> {
        const DOWN: Point = [0.0, -1.0];
        let at = flat(place.at);
        if let Some(space) = self.spaces.get(id) {
            // Outside the room it would seem to belong to the next one, so it goes under the label.
            let lines = space
                .label_lines(&Format::default(), &crate::fields::FieldList::default(), "")
                .len() as f64;
            let label = lines * LINE * space.style.text_height * space.scale;
            return Some((space.label, DOWN, label / 2.0));
        }
        if let Some(stair) = self.stairs.get(id) {
            let way = place.along?;
            let half = stair.settings.width / 2.0;
            let aside = match stair.settings.alignment {
                Alignment::Left => -half,
                Alignment::Centre => 0.0,
                Alignment::Right => half,
            };
            return Some((offset(at, way, 0.0, aside), scale(way, -1.0), 0.0));
        }
        if let Some(column) = self.members.get(id).filter(|m| m.end.is_none()) {
            let [width, depth] = column.profile_size();
            let s = &column.settings;
            let moved = s.horizontal_offset.hypot(s.vertical_offset);
            // Its point can be at a corner of it.
            return Some((at, DOWN, width.hypot(depth) + moved));
        }
        let Some(along) = place.along else {
            return Some((at, DOWN, 0.0));
        };
        let left = left_of(along);
        // Below what runs from left to right, and to the right of what runs up.
        let is_below = left[1] < -1e-9 || (left[1] < 1e-9 && left[0] > 0.0);
        let below = if is_below { left } else { scale(left, -1.0) };
        if let Some(door) = self.doors.get(id) {
            let wall = place.host.and_then(|h| self.walls.get(&h));
            let thickness = wall.and_then(|w| w.thickness().ok()).unwrap_or(0.0);
            // Clear of where the leaf opens.
            let side = match door.settings.opens_to {
                _ if door.kind == DoorKind::Opening => below,
                Side::Left => scale(left, -1.0),
                Side::Right => left,
            };
            return Some((at, side, thickness / 2.0));
        }
        let (middle, half) = self.width_of(id);
        // A wall's tag stands on its left side, seen from its start to its end, as VisualARQ puts it.
        let beam = self.members.get(id).is_some_and(|m| m.end.is_some());
        let side = if self.walls.contains_key(id) || beam {
            left
        } else {
            below
        };
        Some((at, side, half + middle * dot(side, left)))
    }

    /// How far the middle of something long is to the left of its line, and half its width.
    fn width_of(&self, id: &Id) -> (f64, f64) {
        if let Some(wall) = self.walls.get(id) {
            let thickness = wall.thickness().unwrap_or(0.0);
            let middle = rules::middle_of_wall(&wall.settings, thickness);
            return (middle, thickness / 2.0);
        }
        if let Some(wall) = self.curtain_walls.get(id) {
            // Whichever way it is aligned, all of it is within its depth of the line.
            let depth = (wall.style.mullion_depth + wall.style.cap_depth) * wall.scale;
            return (wall.settings.alignment_offset, depth);
        }
        if let Some(beam) = self.members.get(id) {
            let aside = beam.settings.horizontal_offset.abs();
            return (0.0, beam.profile_size()[0] + aside);
        }
        if let Some(item) = self.furniture.get(id) {
            let [w, d, _] = item.scaled_size();
            return (0.0, w.hypot(d) / 2.0);
        }
        let railing = self.railings.get(id);
        (railing.map_or(0.0, |r| r.settings.alignment_offset), 0.0)
    }
}

/// The middle of the lowest side of the box around these corners.
fn lowest_side(corners: &[Point]) -> Option<Point> {
    let all = |i: usize| corners.iter().map(move |p| p[i]);
    let left = all(0).reduce(f64::min)?;
    Some([
        (left + all(0).reduce(f64::max)?) / 2.0,
        all(1).reduce(f64::min)?,
    ])
}

/// Where the objects of tags are before an edit. Nothing for an edit that tags do not follow: records that are put
/// back have the right places already, and so has everything in a file that gets another unit.
pub(crate) fn places(model: &Model, edit: &Edit) -> BTreeMap<Id, Place> {
    if matches!(
        edit,
        Edit::Restore(_)
            | Edit::ChangeUnit { .. }
            | Edit::AddTag { .. }
            | Edit::ChangeTags { .. }
            | Edit::Guide(GuideEdit::MoveWithGuides { .. })
    ) {
        return BTreeMap::new();
    }
    let elements = model.tags.values().map(|t| t.element);
    let places = elements.filter_map(|id| Some((id, model.place_of(&id)?)));
    places.collect()
}

/// Let tags go along with their objects after an edit.
pub(crate) fn follow(model: &mut Model, before: &BTreeMap<Id, Place>, edit: &Edit) -> Result<()> {
    let (moved, by): (BTreeSet<Id>, _) = match edit {
        Edit::Transform { ids, by } => (ids.iter().copied().collect(), Some(by)),
        Edit::Copy { ids, by } => (ids.iter().map(|c| c.1).collect(), Some(by)),
        _ => (BTreeSet::new(), None),
    };
    let mut points = Vec::new();
    for tag in model.tags.values() {
        let point = match by {
            // One that the user moves itself goes there, and not once more with its object.
            Some(by) if moved.contains(&tag.id) => Some(by.point(tag.point)?),
            _ => beside_again(model, before, tag, &moved, by)?,
        };
        points.extend(point.map(|p| (tag.id, p)));
    }
    for (id, point) in points {
        if let Some(tag) = model.tags.get_mut(&id) {
            tag.point = point;
        }
    }
    Ok(())
}

/// Where a tag goes because its object moved, when it did.
fn beside_again(
    model: &Model,
    before: &BTreeMap<Id, Place>,
    tag: &Tag,
    moved: &BTreeSet<Id>,
    by: Option<&Transform>,
) -> Result<Option<[f64; 3]>> {
    let (Some(old), Some(new)) = (before.get(&tag.element), model.place_of(&tag.element)) else {
        return Ok(None);
    };
    if tag.settings.fixed_position || *old == new {
        return Ok(None);
    }
    let with_wall = new.host.is_some_and(|h| moved.contains(&h));
    let by = by.filter(|_| with_wall || moved.contains(&tag.element));
    // A door that is moved by itself can jump to a wall, so its tag goes to where it landed.
    let lands = model.doors.contains_key(&tag.element) && !with_wall;
    if let Some(by) = by.filter(|b| !lands && !matches!(b, Transform::Scale { .. })) {
        return by.point(tag.point).map(Some);
    }
    let away = sub(flat(tag.point), flat(old.at));
    let away = match (by, old.along, new.along) {
        (Some(by @ Transform::Mirror { .. }), ..) => {
            let [a, b] = [by.point([away[0], away[1], 0.0])?, by.point([0.0; 3])?];
            sub(flat(a), flat(b))
        }
        (_, Some(a), Some(b)) => {
            // In a wall that runs the other way, a door still opens to the same side of the room.
            let jumps = old.host != new.host && dot(a, b) < 0.0;
            let b = if jumps { scale(b, -1.0) } else { b };
            let (cos, sin) = (dot(a, b), cross(a, b));
            [away[0] * cos - away[1] * sin, away[0] * sin + away[1] * cos]
        }
        _ => away,
    };
    let [x, y] = add(flat(new.at), away);
    Ok(Some([x, y, tag.point[2] + (new.at[2] - old.at[2])]))
}

/// Where a tag stands on a wall: the middle of its length, 500 out from its left face, seen from its start to its end.
fn on_wall(wall: &Wall, z: f64) -> Option<[f64; 3]> {
    let [dx, dy] = wall.direction();
    let out = wall.thickness().ok()? / 2.0 + TAG_OUT * wall.scale;
    let mid = [
        (wall.start[0] + wall.end[0]) / 2.0,
        (wall.start[1] + wall.end[1]) / 2.0,
    ];
    Some([mid[0] - dy * out, mid[1] + dx * out, z])
}
