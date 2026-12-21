//! What a user sees of tags: those that an edit changed, and their previews.

use serde::Serialize;

use crate::attributes::Looks;
use crate::guide_view::GuideLabel;
use crate::label::{self, Text};
use crate::model::Id;
use crate::placeholder::fill;
use crate::preview::Line;
use crate::rebuild::Frame;
use crate::session::{Changes, PreviewObject, Session, State};
use crate::styles::Style;
use crate::tag::{Tag, TagAlignment, TagFrame};
use crate::tag_follow::Place;
use crate::tag_values::Values;

/// The start, left out of what is saved and stamped so that drawings of earlier versions stay up to date.
fn is_centre(alignment: &TagAlignment) -> bool {
    *alignment == TagAlignment::Centre
}

/// What is drawn of a tag, in its frame.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct DrawnTag {
    /// The lines of its text.
    pub texts: Vec<Text>,
    /// What is around them.
    pub frame: TagFrame,
    /// The block that is drawn around them when the frame is a block, or none when the file has no such block.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub block: Option<String>,
    /// The font of the letters, or none for the file's own.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub font: Option<String>,
    /// The Rhino annotation style whose font and text height the tag takes.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub annotation_style: Option<String>,
    /// How the lines lie against each other.
    #[serde(skip_serializing_if = "is_centre")]
    pub alignment: TagAlignment,
    /// The height of its letters, also when it shows none.
    pub height: f64,
}

/// A tag that changed: what to save and what to draw.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct ChangedTag {
    /// What to save.
    pub record: Tag,
    /// Where it lies. Its text runs along the x axis.
    pub frame: Frame,
    /// False when it looks as it did.
    pub shape_changed: bool,
    /// What to draw.
    pub drawn: DrawnTag,
    /// The height of the base of its object: a plan only shows the tags of objects on its level.
    pub base: f64,
    /// How it looks, where that is not as the object itself says.
    #[serde(skip_serializing_if = "Looks::is_empty")]
    pub looks: Looks,
}

/// A tag in a plan drawing.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct PlacedTag {
    /// The tag.
    pub id: Id,
    /// Where it lies.
    pub frame: Frame,
    /// What to draw.
    pub drawn: DrawnTag,
}

impl DrawnTag {
    /// About where its edge is. Only Rhino knows how wide the letters are.
    fn edge(&self) -> Option<Line> {
        let letter = || label::lines(vec!["X".into()], [0.0, 0.0], self.height);
        label::about(&self.texts).or_else(|| label::about(&letter()))
    }
}

/// A tag as it looks in a model.
fn look(tag: &Tag, state: &State) -> ChangedTag {
    let place = state.model.place_of(&tag.element);
    let values = Values::of(&state.model, &state.built, &tag.element);
    let runs = Place::text_direction(place.as_ref(), tag.settings.orientation);
    let height = tag.style.text_height * tag.scale;
    let texts = fill(tag.text(), &state.format, |name| values.get(name));
    ChangedTag {
        record: tag.clone(),
        frame: Frame::upright(tag.point, runs),
        shape_changed: false,
        drawn: DrawnTag {
            texts: label::lines(texts, [0.0, 0.0], height),
            frame: tag.style.frame,
            block: tag.style.block.clone(),
            font: tag.style.font.clone(),
            annotation_style: tag.style.annotation_style.clone(),
            alignment: tag.style.alignment,
            height,
        },
        base: place.map_or(tag.point[2], |p| p.base),
        looks: tag.style.looks(),
    }
}

/// The tags that are new, and those that changed or look different because their objects changed.
fn changed(before: &State, after: &State) -> Vec<ChangedTag> {
    let tags = after.model.tags.iter();
    let new = tags.filter_map(|(id, tag)| {
        let old = before.model.tags.get(id).map(|t| look(t, before));
        let new = look(tag, after);
        let shape_changed = old
            .as_ref()
            .is_none_or(|o| o.drawn != new.drawn || o.looks != new.looks);
        (old.as_ref() != Some(&new)).then_some(ChangedTag {
            shape_changed,
            ..new
        })
    });
    new.collect()
}

pub(crate) fn changed_tags(before: &State, after: &State, out: &mut Changes) {
    out.tags = changed(before, after);
}

/// About the edges of the tags that change.
pub(crate) fn tags_preview(before: &State, after: &State) -> Vec<PreviewObject> {
    let object = |tag: ChangedTag| PreviewObject {
        id: tag.record.id,
        frame: tag.frame,
        lines: Vec::new(),
        details: tag.drawn.edge().into_iter().collect(),
        length: None,
        space: None,
        labels: vec![GuideLabel {
            frame: Frame::upright([0.0; 3], [1.0, 0.0]),
            drawn: tag.drawn,
        }],
    };
    changed(before, after).into_iter().map(object).collect()
}

impl Session {
    /// The tags of objects whose base is at a height that counts.
    pub(crate) fn placed_tags(&self, is_here: impl Fn(f64) -> bool) -> Vec<PlacedTag> {
        let state = self.state();
        let tags = state.model.tags.values().map(|t| look(t, state));
        let placed = tags.filter(|t| is_here(t.base)).map(|t| PlacedTag {
            id: t.record.id,
            frame: t.frame,
            drawn: t.drawn,
        });
        placed.collect()
    }
}
