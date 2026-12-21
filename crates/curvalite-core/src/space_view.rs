//! What a user sees of spaces: those that an edit changed, and their previews.

use serde::Serialize;

use crate::area::Area;
use crate::attributes::{Looks, same_looks};
use crate::fields::FieldList;
use crate::label::{self, Text};
use crate::model::Id;
use crate::placeholder::Format;
use crate::plan::{Point, flat, sub};
use crate::preview::Line;
use crate::rebuild::{Frame, round};
use crate::session::{Changes, PreviewObject, Session, State};
use crate::space::{Hatch, Space};
use crate::styles::Style;

/// What is drawn of a space, in its frame.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct DrawnSpace {
    /// Its outline and then its holes, as closed lines. Empty when nothing closes off the room.
    pub rings: Vec<Line>,
    /// How it is filled.
    pub hatch: Hatch,
    /// Whether a plan shows its outline.
    pub outline_in_plan: bool,
    /// Whether other views show it.
    pub outline_elsewhere: bool,
    /// The lines of its label.
    pub texts: Vec<Text>,
    /// Whether the label has a border.
    pub border: bool,
    /// Whether the hatch goes on below the label.
    pub hatch_below_label: bool,
    /// The Rhino annotation style whose font and text height the label takes.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub annotation_style: Option<String>,
}

/// The control points of a space.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct SpaceHandles {
    /// In the room that it fills. An outline that the user gave has none.
    pub point: Option<[f64; 3]>,
    /// The middle of its label.
    pub label: [f64; 3],
    /// The corners of an outline that the user gave: those of its boundary and then of each hole.
    pub corners: Vec<Vec<[f64; 3]>>,
}

/// A space that changed: what to save and what to draw.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct ChangedSpace {
    /// What to save.
    pub record: Space,
    /// Where it lies.
    pub frame: Frame,
    /// False when it looks as it did.
    pub shape_changed: bool,
    /// What to draw.
    pub drawn: DrawnSpace,
    /// Its area.
    pub area: f64,
    /// The length of all its edges.
    pub perimeter: f64,
    /// Its volume.
    pub volume: f64,
    /// Control points.
    pub handles: SpaceHandles,
    /// How it looks, where that is not as the object itself says.
    #[serde(skip_serializing_if = "Looks::is_empty")]
    pub looks: Looks,
}

/// A space in a plan drawing.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct PlacedSpace {
    /// The space.
    pub id: Id,
    /// Where it lies.
    pub frame: Frame,
    /// What to draw.
    pub drawn: DrawnSpace,
}

impl Session {
    /// Every space with what is drawn of it.
    pub(crate) fn placed_spaces(&self) -> Vec<PlacedSpace> {
        let spaces = self.model().spaces.values();
        let placed = spaces.map(|s| PlacedSpace {
            id: s.id,
            frame: s.frame(),
            drawn: s.drawn(
                &self.format(),
                &self.model().document_fields,
                layer_of(self.model(), &s.id),
            ),
        });
        placed.collect()
    }
}

impl Space {
    fn frame(&self) -> Frame {
        let first = self.area.as_ref().and_then(|a| a.boundary.first().copied());
        let [x, y] = self.point.or(first).unwrap_or(self.label);
        Frame::upright([x, y, self.settings.elevation], [1.0, 0.0])
    }

    /// What is drawn of it, in its frame.
    pub(crate) fn drawn(&self, format: &Format, document: &FieldList, layer: &str) -> DrawnSpace {
        let origin = flat(self.frame().origin);
        let near = |p: Point| sub(p, origin).map(round);
        let style = &self.style;
        let rings = self.area.iter().flat_map(Area::rings);
        DrawnSpace {
            rings: rings.map(|r| closed(r, near, 0.0)).collect(),
            hatch: Hatch {
                scale: style.hatch.scale * self.scale,
                ..style.hatch.clone()
            },
            outline_in_plan: style.outline_in_plan,
            outline_elsewhere: style.outline_elsewhere,
            texts: label::lines(
                self.label_lines(format, document, layer),
                near(self.label),
                style.text_height * self.scale,
            ),
            border: style.border,
            hatch_below_label: style.hatch_below_label,
            annotation_style: style.annotation_style.clone(),
        }
    }

    fn handles(&self) -> SpaceHandles {
        let z = self.settings.elevation;
        let place = |p: Point| [p[0], p[1], z];
        let own = self.area.iter().filter(|_| self.point.is_none());
        let rings = own.flat_map(Area::rings);
        SpaceHandles {
            point: self.point.map(place),
            label: place(self.label),
            corners: rings
                .map(|r| r.iter().map(|p| place(*p)).collect())
                .collect(),
        }
    }

    fn changed(
        &self,
        format: &Format,
        document: &FieldList,
        layer: &str,
        old: Option<DrawnSpace>,
    ) -> ChangedSpace {
        let drawn = self.drawn(format, document, layer);
        ChangedSpace {
            record: self.clone(),
            frame: self.frame(),
            shape_changed: old.as_ref() != Some(&drawn),
            drawn,
            area: self.size(),
            perimeter: self.perimeter(),
            volume: self.volume(),
            handles: self.handles(),
            looks: self.style.looks(),
        }
    }
}

/// A ring as a line that ends where it starts.
fn closed(ring: &[Point], to: impl Fn(Point) -> Point, z: f64) -> Line {
    let points = ring.iter().chain(ring.first());
    points.map(|p| to(*p)).map(|[x, y]| [x, y, z]).collect()
}

/// The Rhino layer of an object, as far as the caller told; empty when it did not.
fn layer_of<'a>(model: &'a crate::model::Model, id: &Id) -> &'a str {
    model.object_layers.get(id).map_or("", String::as_str)
}

pub(crate) fn changed_spaces(before: &State, after: &State, out: &mut Changes) {
    for (id, space) in &after.model.spaces {
        let old = before.model.spaces.get(id);
        let was = || {
            old.map(|o| {
                o.drawn(
                    &before.format,
                    &before.model.document_fields,
                    layer_of(&before.model, id),
                )
            })
        };
        if old != Some(space) {
            let layer = layer_of(&after.model, id);
            let mut new = space.changed(&after.format, &after.model.document_fields, layer, was());
            new.shape_changed |= !same_looks(old.map(|o| &o.style), &space.style);
            out.spaces.push(new);
        } else if before.format != after.format
            || before.model.document_fields != after.model.document_fields
            || layer_of(&before.model, id) != layer_of(&after.model, id)
        {
            let layer = layer_of(&after.model, id);
            let new = space.changed(&after.format, &after.model.document_fields, layer, was());
            out.spaces.extend(new.shape_changed.then_some(new));
        }
    }
}

/// The outline and the label of the spaces that change.
pub(crate) fn spaces_preview(before: &State, after: &State) -> Vec<PreviewObject> {
    let new = after.model.spaces.iter();
    let changed = new.filter(|(id, s)| before.model.spaces.get(id) != Some(*s));
    let object = |(id, s): (&Id, &Space)| {
        let drawn = s.drawn(
            &after.format,
            &after.model.document_fields,
            layer_of(&after.model, id),
        );
        PreviewObject {
            id: *id,
            frame: s.frame(),
            lines: drawn.rings.clone(),
            details: label::about(&drawn.texts).into_iter().collect(),
            length: None,
            space: Some(drawn),
            labels: Vec::new(),
        }
    };
    changed.map(object).collect()
}
