//! What a user sees of guides: lying flat on their level from above and in 3D, and as an upright
//! line with a label in an elevation or a section that looks along them.

use serde::Serialize;

use crate::attributes::{Looks, same_looks};
use crate::drawing::DrawingView;
use crate::guide::{Guide, Shows, TextDirection, TextPlace};
use crate::label;
use crate::model::{Id, Model};
use crate::plan::{Point, cross, distance, dot, flat, left_of, sub, unit};
use crate::preview::Line;
use crate::rebuild::Frame;
use crate::session::{PreviewObject, Session, State};
use crate::styles::Style;
use crate::tag::{TagAlignment, TagFrame};
use crate::tag_view::DrawnTag;

/// The space between a label's text and its frame, in heights of its letters, as Rhino draws it.
const MARGIN: f64 = 0.5;

/// Directions closer than this run the same way.
const PARALLEL: f64 = 1e-6;

/// A label of a guide.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct GuideLabel {
    /// Where its middle is, and which way its text runs: in the frame of its guide, or in the
    /// model for a guide seen from aside.
    pub frame: Frame,
    /// What to draw, in that frame.
    pub drawn: DrawnTag,
}

/// The points a user drags on a guide, in the model.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct GuideHandles {
    /// The start of its line.
    pub start: [f64; 3],
    /// The end of its line.
    pub end: [f64; 3],
    /// The arrow for its top elevation.
    pub top: [f64; 3],
    /// The arrow for its bottom elevation.
    pub bottom: [f64; 3],
    /// Whether it follows a curve, so that its ends are not dragged alone.
    #[serde(skip_serializing_if = "std::ops::Not::not")]
    pub curved: bool,
}

/// A guide that changed: what to save and what to draw.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct ChangedGuide {
    /// What to save.
    pub record: Guide,
    /// Where it lies: at its start on its level, along its line.
    pub frame: Frame,
    /// False when it looks as it did.
    pub shape_changed: bool,
    /// Its line, in the frame.
    pub lines: Vec<Line>,
    /// Its labels, in the frame.
    pub labels: Vec<GuideLabel>,
    /// Control points.
    pub handles: GuideHandles,
    /// Where it shows.
    pub shows: Shows,
    /// Whether it is drawn over what is in front of it.
    pub in_front: bool,
    /// How it looks, where that is not as the object itself says.
    #[serde(skip_serializing_if = "Looks::is_empty")]
    pub looks: Looks,
}

/// A guide in a drawing, or seen from aside: its lines and labels in the model.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct DrawnGuide {
    /// The guide.
    pub id: Id,
    /// Its lines.
    pub lines: Vec<Line>,
    /// Its labels, with frames in the model.
    pub labels: Vec<GuideLabel>,
    /// Whether it is drawn over what is in front of it.
    pub in_front: bool,
}

impl Guide {
    /// The height of its letters.
    fn text_height(&self) -> f64 {
        self.style.text_height * self.scale
    }

    /// Its length, rounded so that a guide that only moved keeps its shape.
    fn rounded_length(&self) -> f64 {
        (distance(self.start, self.end) * 1e9).round() / 1e9
    }

    /// The label and half its size: across its text and up it.
    fn label(&self) -> (DrawnTag, f64, f64) {
        let height = self.text_height();
        let name = self.settings.name.trim();
        let half = label::width(name) * height / 2.0;
        let up = height / 2.0 + MARGIN * height;
        let drawn = DrawnTag {
            texts: label::lines(vec![name.to_owned()], [0.0, 0.0], height),
            frame: self.style.label,
            block: None,
            font: self.style.font.clone(),
            annotation_style: self.style.annotation_style.clone(),
            alignment: TagAlignment::Centre,
            height,
        };
        // As Rhino draws it: never narrower than high, and round or pointed ends are beside the
        // text.
        let text = half + MARGIN * height;
        let across = match self.style.label {
            TagFrame::Rounded | TagFrame::Hexagon => text.max(up / 2.0) + up / 2.0,
            // A guide label has no block of its own, so it is as tall as a rectangle.
            TagFrame::None | TagFrame::Rectangle | TagFrame::Block => text.max(up),
        };
        (drawn, across, up)
    }

    /// Which way the text of its labels runs, in the model.
    fn text_runs(&self) -> Point {
        self.text_runs_at(self.direction())
    }

    /// The same where its line runs this way.
    fn text_runs_at(&self, way: Point) -> Point {
        match self.text_direction() {
            TextDirection::Horizontal => [1.0, 0.0],
            TextDirection::Vertical => [0.0, 1.0],
            TextDirection::Along => {
                // Never upside down.
                let turned = way[0] < -PARALLEL || (way[0] < PARALLEL && way[1] < 0.0);
                if turned { [-way[0], -way[1]] } else { way }
            }
        }
    }

    /// Its labels in its frame: just beyond its ends, so that their edge touches the line.
    fn labels(&self) -> Vec<GuideLabel> {
        if self.is_curved() {
            return self.curved_labels();
        }
        let (drawn, across, up) = self.label();
        let way = self.direction();
        let runs = self.text_runs();
        // The text's direction in the frame of the guide, whose x axis runs along it.
        let x_axis = [dot(runs, way), dot(runs, left_of(way))];
        let reach = x_axis[0].abs() * across + x_axis[1].abs() * up;
        let place = self.text_place();
        let mut at = Vec::new();
        if place != TextPlace::End {
            at.push(-reach);
        }
        if place != TextPlace::Start {
            at.push(self.rounded_length() + reach);
        }
        let label = |x: f64| GuideLabel {
            frame: Frame::upright([x, 0.0, 0.0], x_axis),
            drawn: drawn.clone(),
        };
        at.into_iter().map(label).collect()
    }

    /// Where it lies.
    pub(crate) fn frame(&self) -> Frame {
        let origin = [self.start[0], self.start[1], self.settings.elevation];
        Frame::upright(origin, self.direction())
    }

    fn lines(&self) -> Vec<Line> {
        if self.is_curved() {
            return vec![self.curved_line()];
        }
        vec![vec![[0.0; 3], [self.rounded_length(), 0.0, 0.0]]]
    }

    fn handles(&self) -> GuideHandles {
        let s = &self.settings;
        let at = |p: Point, z: f64| [p[0], p[1], z];
        GuideHandles {
            start: at(self.start, s.elevation),
            end: at(self.end, s.elevation),
            top: at(self.start, s.top),
            bottom: at(self.start, s.bottom),
            curved: self.is_curved(),
        }
    }

    /// What to save and draw, after it was `before`.
    pub(crate) fn changed(&self, before: Option<&Guide>) -> ChangedGuide {
        let (lines, labels) = (self.lines(), self.labels());
        let same = before.is_some_and(|b| b.lines() == lines && b.labels() == labels);
        ChangedGuide {
            record: self.clone(),
            frame: self.frame(),
            shape_changed: !(same && same_looks(before.map(|b| &b.style), &self.style)),
            lines,
            labels,
            handles: self.handles(),
            shows: self.style.shows,
            in_front: self.style.in_front,
            looks: self.style.looks(),
        }
    }

    /// Its line and labels in the model, lying flat.
    fn drawn_flat(&self) -> DrawnGuide {
        let z = self.settings.elevation;
        let in_model = |l: &GuideLabel| {
            let [x, y, _] = l.frame.origin;
            let way = self.direction();
            let left = left_of(way);
            let origin = [
                self.start[0] + way[0] * x + left[0] * y,
                self.start[1] + way[1] * x + left[1] * y,
                z,
            ];
            let [a, b] = l.frame.x_axis;
            let x_axis = [way[0] * a + left[0] * b, way[1] * a + left[1] * b];
            GuideLabel {
                frame: Frame::upright(origin, x_axis),
                drawn: l.drawn.clone(),
            }
        };
        DrawnGuide {
            id: self.id,
            lines: vec![self.line().iter().map(|p| [p[0], p[1], z]).collect()],
            labels: self.labels().iter().map(in_model).collect(),
            in_front: self.style.in_front,
        }
    }

    /// Seen from aside, looking in `looks`: an upright line between its bottom and top
    /// elevation, with its label above. Only a guide that runs straight away from the viewer is
    /// seen, and only the part of it behind `cut`, a depth along `looks`.
    fn drawn_upright(&self, looks: Point, cut: Option<f64>) -> Option<DrawnGuide> {
        if self.is_curved() {
            // Only a guide that runs straight away from the viewer is seen from aside.
            return None;
        }
        if cross(self.direction(), looks).abs() > PARALLEL {
            return None;
        }
        let (near, far) = {
            let [a, b] = [dot(self.start, looks), dot(self.end, looks)];
            (a.min(b), a.max(b))
        };
        let depth = cut.map_or(near, |c| c.max(near));
        if depth > far + PARALLEL {
            return None;
        }
        let along = |d: f64| {
            let start = dot(self.start, looks);
            [
                self.start[0] + looks[0] * (d - start),
                self.start[1] + looks[1] * (d - start),
            ]
        };
        let [x, y] = along(depth);
        let s = &self.settings;
        let (drawn, _, up) = self.label();
        let right = [looks[1], -looks[0]];
        let label = GuideLabel {
            frame: Frame {
                origin: [x, y, s.top + up],
                x_axis: right,
                axes: Some([[right[0], right[1], 0.0], [0.0, 0.0, 1.0]]),
            },
            drawn,
        };
        Some(DrawnGuide {
            id: self.id,
            lines: vec![vec![[x, y, s.bottom], [x, y, s.top]]],
            labels: vec![label],
            in_front: self.style.in_front,
        })
    }
}

impl Model {
    /// The guides that a view from aside shows, looking in a level direction. With a `cut`, a
    /// point on the plane of a section, only what is behind it.
    pub fn seen_guides(&self, looks: Point, cut: Option<[f64; 3]>) -> Vec<DrawnGuide> {
        let Some(looks) = unit(looks) else {
            return Vec::new();
        };
        let depth = cut.map(|c| dot(flat(c), looks));
        let shown = self
            .guides
            .values()
            .filter(|g| g.style.shows != Shows::Nowhere);
        shown
            .filter_map(|g| g.drawn_upright(looks, depth))
            .collect()
    }
}

impl Session {
    /// The guides that a drawing shows. A plan shows them flat, as from above; a section shows
    /// those that run straight away from it, between its ends.
    pub(crate) fn guides_in(&self, view: &DrawingView) -> Vec<DrawnGuide> {
        let model = self.model();
        let shown = model.guides.values().filter(|g| match g.style.shows {
            Shows::Nowhere => false,
            Shows::EveryLevel => true,
            Shows::CurrentPlane => !view.is_plan() || view.is_on_level(g.settings.elevation),
        });
        if view.is_plan() {
            return shown.map(Guide::drawn_flat).collect();
        }
        let looks = flat(view.cut.keeps);
        let along = flat(view.x_axis);
        let from = dot(flat(view.origin), along);
        let depth = view
            .depth
            .map(|d| dot(sub(flat(d.point), flat(view.cut.point)), looks));
        let between = |g: &&Guide| {
            let at = dot(g.start, along) - from;
            let [a, b] = [g.start, g.end].map(|p| dot(sub(p, flat(view.cut.point)), looks));
            let seen = a.max(b) > PARALLEL && depth.is_none_or(|d| a.min(b) < d - PARALLEL);
            at > -PARALLEL && at < view.width + PARALLEL && seen
        };
        let cut = Some(dot(flat(view.cut.point), looks));
        let seen = shown.filter(between);
        seen.filter_map(|g| g.drawn_upright(looks, cut)).collect()
    }
}

/// The guides that are new or changed.
pub(crate) fn changed_guides(before: &State, after: &State) -> Vec<ChangedGuide> {
    let all = after.model.guides.iter();
    let changed = all.filter(|(id, g)| before.model.guides.get(id) != Some(*g));
    let out = changed.map(|(id, g)| g.changed(before.model.guides.get(id)));
    out.collect()
}

/// The guides that change. Their details are about the edges of their labels.
pub(crate) fn guides_preview(before: &State, after: &State) -> Vec<PreviewObject> {
    let object = |guide: ChangedGuide| {
        let edge = |l: &GuideLabel| -> Line {
            let edge = label::about(&l.drawn.texts).unwrap_or_default();
            let [cos, sin] = l.frame.x_axis;
            let [x, y, _] = l.frame.origin;
            let turned = edge.iter().map(|p| {
                [
                    x + p[0] * cos - p[1] * sin,
                    y + p[0] * sin + p[1] * cos,
                    0.0,
                ]
            });
            turned.collect()
        };
        PreviewObject {
            id: guide.record.id,
            frame: guide.frame,
            lines: guide.lines,
            details: guide.labels.iter().map(edge).collect(),
            length: Some(distance(guide.record.start, guide.record.end)),
            space: None,
            labels: guide.labels,
        }
    };
    changed_guides(before, after)
        .into_iter()
        .map(object)
        .collect()
}

impl Guide {
    /// The points of its curve in its frame, whose x axis runs from its start to its end.
    fn curved_line(&self) -> Line {
        let (way, here) = (self.direction(), self.start);
        let left = left_of(way);
        let round = |v: f64| (v * 1e9).round() / 1e9;
        let local = |p: &Point| {
            let d = sub(*p, here);
            [round(dot(d, way)), round(dot(d, left)), 0.0]
        };
        self.path.iter().map(local).collect()
    }

    /// The labels of a curved guide: beyond each end, where the line runs there. A closed curve has one, at its start.
    fn curved_labels(&self) -> Vec<GuideLabel> {
        let (drawn, across, up) = self.label();
        let (way, (first, last)) = (self.direction(), self.tangents());
        let left = left_of(way);
        let local = |v: Point| [dot(v, way), dot(v, left)];
        let place = self.text_place();
        let label = |at: [f64; 2], outward: Point, line: Point| {
            let x_axis = local(self.text_runs_at(line));
            let reach = x_axis[0].abs() * across + x_axis[1].abs() * up;
            let o = local(outward);
            GuideLabel {
                frame: Frame::upright([at[0] + o[0] * reach, at[1] + o[1] * reach, 0.0], x_axis),
                drawn: drawn.clone(),
            }
        };
        let mut out = Vec::new();
        if place != TextPlace::End {
            out.push(label([0.0, 0.0], [-first[0], -first[1]], first));
        }
        if place != TextPlace::Start && !self.is_closed() {
            out.push(label([self.rounded_length(), 0.0], last, last));
        }
        out
    }
}
