//! Keeping a new tag clear of the tags around it: of its own object and of others.

use crate::label::{self, LINE};
use crate::model::{Id, Model};
use crate::placeholder::{Format, fill};
use crate::plan::{Point, add, distance, dot, flat, left_of, scale, sub};
use crate::rebuild::Built;
use crate::tag::Tag;
use crate::tag_follow::Place;
use crate::tag_values::Values;

/// About the box of a tag with its frame, flat in plan.
#[derive(Debug, Clone, Copy)]
struct Area {
    middle: Point,
    /// The direction of its text.
    runs: Point,
    /// Half its size along its text and across it.
    half: [f64; 2],
}

impl Area {
    /// Whether two boxes come closer than a distance. Two boxes are apart when one of their four sides keeps them so.
    fn is_near(&self, other: &Area, gap: f64) -> bool {
        let axes = [
            self.runs,
            left_of(self.runs),
            other.runs,
            left_of(other.runs),
        ];
        axes.iter().all(|axis| {
            let reach = |a: &Area| {
                a.half[0] * dot(*axis, a.runs).abs() + a.half[1] * dot(*axis, left_of(a.runs)).abs()
            };
            dot(*axis, sub(self.middle, other.middle)).abs() < reach(self) + reach(other) + gap
        })
    }
}

impl Model {
    /// About the box of a tag at a point. The width of its letters is a guess, as only Rhino knows the font.
    fn area_of(&self, tag: &Tag, at: Point) -> Area {
        let place = self.place_of(&tag.element);
        let runs = Place::text_direction(place.as_ref(), tag.settings.orientation);
        // Only the volume needs the shapes, and those of this edit are not made yet.
        let values = Values::of(self, &Built::default(), &tag.element);
        let lines = fill(tag.text(), &Format::default(), |name| values.get(name));
        let widest = lines.iter().map(|l| label::width(l)).fold(0.0, f64::max);
        let height = tag.style.text_height * tag.scale;
        // As the frames of Rhino: half a letter around the text, and the ends of a hexagon or a rounded frame beyond.
        let across = (lines.len().max(1) - 1) as f64 * LINE / 2.0 + 1.0;
        let along = (widest / 2.0 + 0.5).max(across) + across / 2.0;
        Area {
            middle: at,
            runs,
            half: [along * height, across * height],
        }
    }

    /// The nearest place to a point where a new tag lies clear of the other tags on its floor. It goes along its object,
    /// and no further than half that object beyond its middle. The point itself when there is none.
    pub(crate) fn clear_place(&self, tag: &Tag, at: Point, z: f64, along: Point) -> Point {
        let gap = tag.style.text_height * tag.scale / 4.0;
        let mine = self.area_of(tag, at);
        let reach = mine.half[0].max(mine.half[1]);
        let others: Vec<Area> = self
            .tags
            .values()
            .filter(|t| (t.point[2] - z).abs() < 1e-6 && distance(flat(t.point), at) < 50.0 * reach)
            .map(|t| self.area_of(t, flat(t.point)))
            .collect();
        let is_free = |p: Point| {
            !others
                .iter()
                .any(|o| Area { middle: p, ..mine }.is_near(o, gap))
        };
        let step = tag.style.text_height * tag.scale / 2.0;
        let span = self.half_length(&tag.element).max(3.0 * reach);
        let steps = (span / step).ceil().min(1000.0) as usize;
        let tries = (0..=steps)
            .flat_map(|k| [1.0, -1.0].map(|side| add(at, scale(along, side * k as f64 * step))));
        tries.into_iter().find(|p| is_free(*p)).unwrap_or(at)
    }

    /// Half the length of what an object runs along, or 0 for one that does not run anywhere.
    fn half_length(&self, id: &Id) -> f64 {
        let line = |a: Point, b: Point| distance(a, b) / 2.0;
        if let Some(wall) = self.walls.get(id) {
            return line(wall.start, wall.end);
        }
        if let Some(wall) = self.curtain_walls.get(id) {
            return line(wall.start, wall.end);
        }
        if let Some(section) = self.sections.get(id) {
            return line(section.start, section.end);
        }
        if let Some(door) = self.doors.get(id) {
            return door.size().0 / 2.0;
        }
        if let Some(beam) = self.members.get(id) {
            return beam.end.map_or(0.0, |end| line(beam.start, end));
        }
        self.railings.get(id).map_or(0.0, |r| r.length() / 2.0)
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn area(middle: Point, runs: Point, half: [f64; 2]) -> Area {
        Area { middle, runs, half }
    }

    #[test]
    fn boxes_are_near_only_when_no_side_keeps_them_apart() {
        let flat = area([0.0, 0.0], [1.0, 0.0], [1.0, 0.2]);
        assert!(flat.is_near(&area([1.5, 0.0], [1.0, 0.0], [1.0, 0.2]), 0.0));
        assert!(!flat.is_near(&area([2.5, 0.0], [1.0, 0.0], [1.0, 0.2]), 0.0));
        assert!(flat.is_near(&area([2.5, 0.0], [1.0, 0.0], [1.0, 0.2]), 0.6));
        // One that stands up beside the end.
        assert!(!flat.is_near(&area([1.5, 0.0], [0.0, 1.0], [1.0, 0.2]), 0.2));
        assert!(flat.is_near(&area([1.1, 0.0], [0.0, 1.0], [1.0, 0.2]), 0.0));
        // Turned by 45 degrees, its corner does not reach.
        let h = std::f64::consts::FRAC_1_SQRT_2;
        assert!(!flat.is_near(&area([1.0, 1.1], [h, h], [0.5, 0.2]), 0.0));
    }
}
