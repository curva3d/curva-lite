//! Guides: lines with a label, such as structural axes. Objects that lie on one move with it; that
//! is in `guide_follow`. OPO has nothing for them, so they are a drawing object of Curva Lite itself.

use std::sync::LazyLock;

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json};

use crate::attributes::{self, StyleAttributes};
use crate::edit::changed;
use crate::guide_curve::CURVED_END;
use crate::guide_edit::GuideEdit;
use crate::levels::LevelList;
use crate::model::{End, Id, Model, check_place, check_place_at, check_scale, check_size};
use crate::plan::{Point, sub, unit};
use crate::styles::{self, Style, Styled, check_name};
use crate::tag::TagFrame;
use crate::{Error, Result};

/// The newest version of a saved guide that can be read.
pub(crate) const VERSION: u32 = 2;
/// The version of a record that has what the published 0.1.2 does not know, so that 0.1.2 refuses it and drops nothing.
pub(crate) const LATEST: u32 = VERSION + 1;
/// The version of a guide whose style has no attributes of its own. An older Curva Lite can read it.
pub(crate) const PLAIN: u32 = 1;

/// The starting guide style.
pub const GUIDE_STYLE: &str = "Guide";

const NO_GUIDE: &str = "The guide is not in the model.";

/// The shortest guide.
const SHORTEST: f64 = 0.01;

/// How far a new guide reaches above the highest level, and below the lowest.
const ABOVE: f64 = 4.0;
const BELOW: f64 = 1.0;

/// The most rows or columns of a grid.
const MOST: u32 = 500;

/// How far the guides of a grid reach beyond it, in metres, so that the labels of its rows and
/// columns do not lie on each other at the corners.
const BEYOND: f64 = 1.0;

/// Which way the text of a label runs.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum TextDirection {
    /// From left to right.
    #[default]
    Horizontal,
    /// From bottom to top.
    Vertical,
    /// Along the guide, never upside down.
    Along,
}

/// Where the labels are.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum TextPlace {
    /// At both ends.
    #[default]
    Both,
    /// At the start.
    Start,
    /// At the end.
    End,
}

/// Where guides show.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Shows {
    /// In no view.
    Nowhere,
    /// In the plans of every level.
    #[default]
    EveryLevel,
    /// Only in the plan of the level that the construction plane is at.
    CurrentPlane,
}

/// Which kinds of objects move with a guide.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
#[serde(default)]
pub struct Holds {
    /// Walls.
    pub walls: bool,
    /// Curtain walls.
    pub curtain_walls: bool,
    /// Columns.
    pub columns: bool,
    /// Beams.
    pub beams: bool,
    /// Slabs.
    pub slabs: bool,
    /// Stairs.
    pub stairs: bool,
    /// Railings.
    pub railings: bool,
    /// Plain Rhino objects.
    pub others: bool,
    /// Furniture. Not saved while it is on, so that an older Curva Lite reads the style as before.
    #[serde(skip_serializing_if = "is_on")]
    pub furniture: bool,
    /// Elements.
    #[serde(skip_serializing_if = "is_on")]
    pub elements: bool,
    /// Annotations.
    #[serde(skip_serializing_if = "is_on")]
    pub annotations: bool,
    /// Spaces with an outline of their own. Not saved while it is on, so that an older Curva Lite reads the style as before.
    #[serde(skip_serializing_if = "is_on")]
    pub spaces: bool,
    /// Roofs. Not saved while it is on, so that an older Curva Lite reads the style as before.
    #[serde(skip_serializing_if = "is_on")]
    pub roofs: bool,
}

fn is_on(on: &bool) -> bool {
    *on
}

impl Holds {
    /// Whether every kind of object moves with the guide, as it did before furniture, elements, annotations and roofs.
    pub(crate) fn is_all(&self) -> bool {
        self.furniture && self.elements && self.annotations && self.spaces && self.roofs
    }
}

impl Default for Holds {
    fn default() -> Self {
        Holds {
            walls: true,
            curtain_walls: true,
            columns: true,
            beams: true,
            slabs: true,
            stairs: true,
            railings: true,
            others: true,
            furniture: true,
            elements: true,
            annotations: true,
            spaces: true,
            roofs: true,
        }
    }
}

/// A guide style.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct GuideStyle {
    /// Name. No other guide style in the file has it.
    pub name: String,
    /// Which way the labels run.
    pub text_direction: TextDirection,
    /// Where the labels are.
    pub text_place: TextPlace,
    /// What is drawn around a label.
    pub label: TagFrame,
    /// The height of the letters.
    pub text_height: f64,
    /// Which kinds of objects move with its guides.
    #[serde(default)]
    pub holds: Holds,
    /// Where its guides show.
    #[serde(default)]
    pub shows: Shows,
    /// Whether its guides are drawn over the objects in front of them.
    #[serde(default)]
    pub in_front: bool,
    /// How near to a guide a point has to be to lie on it, in metres. It starts as a millimetre.
    #[serde(default = "snap", skip_serializing_if = "is_snap")]
    pub snap_radius: f64,
    /// The font of its labels, or none for the file's own.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub font: Option<String>,
    /// The name of a Rhino annotation style whose font and text height the labels take, or none.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub annotation_style: Option<String>,
    /// How its objects look, where that is not as the object itself says.
    #[serde(default, skip_serializing_if = "StyleAttributes::is_plain")]
    pub attributes: StyleAttributes,
}

static STARTING: LazyLock<[GuideStyle; 1]> = LazyLock::new(|| {
    [GuideStyle {
        name: GUIDE_STYLE.into(),
        text_direction: TextDirection::Horizontal,
        text_place: TextPlace::Both,
        label: TagFrame::Rounded,
        text_height: 0.25,
        holds: Holds::default(),
        shows: Shows::EveryLevel,
        in_front: false,
        snap_radius: SNAP,
        font: None,
        annotation_style: None,
        attributes: StyleAttributes::default(),
    }]
});

/// The guide styles that a new file has.
pub fn starting_guide_styles() -> &'static [GuideStyle] {
    &*STARTING
}

impl Style for GuideStyle {
    const VERSION: u32 = VERSION;
    const LATEST: u32 = LATEST;
    const PLAIN: u32 = PLAIN;
    const HAS_BODY: bool = false;
    const PART: &'static str = "values";

    fn of(&self) -> &'static str {
        "guide"
    }

    fn starting_like(&self) -> &'static [GuideStyle] {
        starting_guide_styles()
    }

    fn name(&self) -> &str {
        &self.name
    }

    fn set_name(&mut self, name: String) {
        self.name = name;
    }

    fn attributes(&self) -> &StyleAttributes {
        &self.attributes
    }

    fn needs_newest(&self) -> bool {
        !is_snap(&self.snap_radius) || self.font.is_some()
    }

    fn needs_latest(&self) -> bool {
        self.annotation_style.is_some() || !self.holds.is_all()
    }

    fn needs_next(&self) -> bool {
        !self.holds.spaces
    }

    fn attributes_mut(&mut self) -> &mut StyleAttributes {
        &mut self.attributes
    }

    fn check(&self) -> Result<()> {
        check_name(&self.name)?;
        attributes::check(self)?;
        check_size("The text height", Some(self.text_height))?;
        check_size("The snap radius", Some(self.snap_radius))?;
        check_place(&[self.text_height * 100.0])
    }
}

/// The settings of a guide.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct GuideSettings {
    /// Name, which is also the text of its labels.
    pub name: String,
    /// Description.
    pub description: String,
    /// Style name.
    pub style: String,
    /// Whether the objects on it move with it.
    pub enabled: bool,
    /// Which way its labels run, or `None` for as its style says. That is saved as `by_style`.
    #[serde(with = "by_style")]
    pub text_direction: Option<TextDirection>,
    /// Where its labels are, or `None` for as its style says.
    #[serde(with = "by_style")]
    pub text_place: Option<TextPlace>,
    /// The height of the level that it lies on.
    pub elevation: f64,
    /// How high up it reaches in elevations and sections.
    pub top: f64,
    /// How far down.
    pub bottom: f64,
}

impl Default for GuideSettings {
    fn default() -> Self {
        GuideSettings {
            name: String::new(),
            description: String::new(),
            style: GUIDE_STYLE.into(),
            enabled: true,
            text_direction: None,
            text_place: None,
            elevation: 0.0,
            top: ABOVE,
            bottom: -BELOW,
        }
    }
}

fn one() -> f64 {
    1.0
}

/// The snap radius that a style starts with, and that older files have: a millimetre.
pub(crate) const SNAP: f64 = 1e-3;

fn snap() -> f64 {
    SNAP
}

fn is_snap(radius: &f64) -> bool {
    (*radius - SNAP).abs() < f64::EPSILON
}

/// A choice that can be left to the style. It is one more value, so that a user picks it from the
/// same list as the others.
mod by_style {
    use serde::{Deserialize, Deserializer, Serialize, Serializer};

    #[derive(Deserialize)]
    #[serde(untagged)]
    enum Read<T> {
        Own(T),
        ByStyle(Option<Word>),
    }

    #[derive(Deserialize)]
    #[serde(rename_all = "snake_case")]
    enum Word {
        ByStyle,
    }

    pub(super) fn serialize<T: Serialize, S: Serializer>(
        value: &Option<T>,
        to: S,
    ) -> Result<S::Ok, S::Error> {
        match value {
            Some(own) => own.serialize(to),
            None => to.serialize_str("by_style"),
        }
    }

    pub(super) fn deserialize<'de, T: Deserialize<'de>, D: Deserializer<'de>>(
        from: D,
    ) -> Result<Option<T>, D::Error> {
        Ok(match Read::<T>::deserialize(from)? {
            Read::Own(own) => Some(own),
            Read::ByStyle(Some(Word::ByStyle) | None) => None,
        })
    }
}

/// A guide as it is saved.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Guide {
    /// Own fields and their values. Empty unless the user gave some.
    #[serde(default, skip_serializing_if = "crate::fields::ObjectValues::is_empty")]
    pub fields: crate::fields::ObjectValues,
    /// Version of the saved data.
    pub version: u32,
    /// Id.
    pub id: Id,
    /// Start of its line.
    pub start: Point,
    /// End of its line.
    pub end: Point,
    /// The points of its line from start to end when it is curved, close enough together to look smooth. Empty for a straight guide, which
    /// is saved as before.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub path: Vec<Point>,
    /// How many times larger its labels are than its style says. It is not 1 after the file got
    /// another unit and kept its numbers.
    #[serde(default = "one")]
    pub scale: f64,
    /// Settings.
    pub settings: GuideSettings,
    /// Its style, so that it comes along to another file.
    pub style: GuideStyle,
}

impl Guide {
    /// Its direction, from start to end.
    pub fn direction(&self) -> Point {
        unit(sub(self.end, self.start)).unwrap_or([1.0, 0.0])
    }

    /// Which way its labels run.
    pub fn text_direction(&self) -> TextDirection {
        let own = self.settings.text_direction;
        own.unwrap_or(self.style.text_direction)
    }

    /// Where its labels are.
    pub fn text_place(&self) -> TextPlace {
        self.settings.text_place.unwrap_or(self.style.text_place)
    }

    /// Whether its saved values can be used.
    pub fn check(&self) -> Result<()> {
        if self.version > crate::versions::GUIDE {
            return Err(Error::new(crate::model::NEWER));
        }
        if self.style.name != self.settings.style {
            return Err(Error(format!(
                "There is no guide style named “{}”.",
                self.settings.style
            )));
        }
        self.style.check()?;
        check_scale(self.scale)?;
        let s = &self.settings;
        let places = [self.start, self.end, [s.elevation, s.top], [s.bottom, 0.0]];
        check_place_at(self.scale, places.as_flattened())?;
        self.check_path()?;
        if self.length() < SHORTEST * self.scale {
            return Err(Error::new("The guide is too short."));
        }
        if s.top <= s.bottom {
            return Err(Error::new(
                "The top elevation of a guide must be higher than its bottom elevation.",
            ));
        }
        Ok(())
    }

    /// Make everything about it this many times larger, as after another unit.
    pub(crate) fn enlarge(&mut self, factor: f64, scale: f64) {
        self.scale = scale;
        self.path.iter_mut().flatten().for_each(|v| *v *= factor);
        let s = &mut self.settings;
        let heights = [&mut s.elevation, &mut s.top, &mut s.bottom];
        let points = self.start.iter_mut().chain(&mut self.end);
        points.chain(heights).for_each(|v| *v *= factor);
    }
}

impl Styled for Guide {
    type Style = GuideStyle;

    fn style_name(&self) -> &str {
        &self.settings.style
    }

    fn own_style(&self) -> Result<&GuideStyle> {
        Ok(&self.style)
    }

    fn set_style(&mut self, style: &GuideStyle) {
        self.settings.style.clone_from(&style.name);
        self.style = style.clone();
        self.version = crate::styles::record_version(style);
    }
}

/// The label after this one: 1 after none, 2 after 1, B after A, AA after Z and G4 after G3.
pub fn next_label(label: &str) -> String {
    let text = label.trim();
    let front = text.trim_end_matches(|c: char| c.is_ascii_digit());
    if front.len() < text.len() {
        let digits = &text[front.len()..];
        let mut next: Vec<u8> = digits.bytes().collect();
        if !count_up(&mut next, b'0', b'9') {
            next.insert(0, b'1');
        }
        return format!("{front}{}", String::from_utf8_lossy(&next));
    }
    let front = text.trim_end_matches(|c: char| c.is_ascii_alphabetic());
    if front.len() < text.len() {
        let letters = &text[front.len()..];
        let mut next: Vec<u8> = letters.bytes().collect();
        let first = if next[0].is_ascii_lowercase() {
            b'a'
        } else {
            b'A'
        };
        if !count_up(&mut next, first, first + 25) {
            next.insert(0, first);
        }
        return format!("{front}{}", String::from_utf8_lossy(&next));
    }
    if text.is_empty() {
        "1".into()
    } else {
        format!("{text}2")
    }
}

/// Add one to a number written with the characters from `low` to `high`. False when it needs one
/// more character in front.
fn count_up(number: &mut [u8], low: u8, high: u8) -> bool {
    for c in number.iter_mut().rev() {
        let (lowest, highest) = if c.is_ascii_lowercase() {
            (low.to_ascii_lowercase(), high.to_ascii_lowercase())
        } else {
            (low.to_ascii_uppercase(), high.to_ascii_uppercase())
        };
        if *c < highest {
            *c += 1;
            return true;
        }
        *c = lowest;
    }
    false
}

impl Model {
    /// The label for a new guide: the next one after `after` that no guide has, or the first of
    /// 1, 2, 3 that is free.
    pub fn next_guide_label(&self, after: Option<&str>) -> String {
        let used = |name: &str| {
            let mut all = self.guides.values();
            all.any(|g| g.settings.name.trim().eq_ignore_ascii_case(name.trim()))
        };
        // VisualARQ 3.2 starts a new file at G1 (as tried).
        let mut label = after.map_or_else(|| "G1".to_owned(), next_label);
        // One more than there are always finds one that is free.
        for _ in 0..=self.guides.len() {
            if !used(&label) {
                break;
            }
            label = next_label(&label);
        }
        label
    }

    /// Give a copy of a guide the next free label after its own, when another guide has its label.
    pub(crate) fn renumber_guide(&mut self, id: &Id) {
        let Some(guide) = self.guides.get(id) else {
            return;
        };
        let name = guide.settings.name.trim().to_lowercase();
        let same = |g: &&Guide| g.settings.name.trim().to_lowercase() == name;
        if self.guides.values().filter(same).count() < 2 {
            return;
        }
        let next = self.next_guide_label(Some(guide.settings.name.trim()));
        if let Some(guide) = self.guides.get_mut(id) {
            guide.settings.name = next;
        }
    }
}

fn guide_mut(model: &mut Model, id: Id) -> Result<&mut Guide> {
    model
        .guides
        .get_mut(&id)
        .ok_or_else(|| Error::new(NO_GUIDE))
}

/// Apply an edit that is about guides or their styles.
pub(crate) fn apply(model: &mut Model, edit: &GuideEdit) -> Result<()> {
    let (guides, known) = (&mut model.guides, &mut model.guide_styles);
    match edit {
        GuideEdit::AddGuideStyle { style } => styles::add(known, style)?,
        GuideEdit::ChangeGuideStyle { name, style } => {
            styles::change(known, guides.values_mut(), name, style)?;
        }
        GuideEdit::DeleteGuideStyle { name } => styles::delete(known, guides.values(), name)?,
        _ => apply_to_guides(model, edit)?,
    }
    Ok(())
}

fn apply_to_guides(model: &mut Model, edit: &GuideEdit) -> Result<()> {
    match edit {
        GuideEdit::AddGuide {
            id,
            start,
            end,
            path,
            levels,
            settings,
        } => {
            let mut guide = new_guide(model, *id, levels.as_ref(), settings)?;
            (guide.start, guide.end) = (*start, *end);
            guide.path.clone_from(path);
            if let (Some(first), Some(last)) = (path.first(), path.last()) {
                (guide.start, guide.end) = (*first, *last);
            }
            if guide.settings.name.trim().is_empty() {
                guide.settings.name = model.next_guide_label(None);
            }
            model.guides.insert(*id, guide);
        }
        GuideEdit::AddGuideGrid { .. } => add_grid(model, edit)?,
        GuideEdit::ChangeGuides { ids, settings } => {
            for id in ids {
                change(model, *id, settings)?;
            }
        }
        GuideEdit::MoveGuideEnd { id, end, to } => {
            check_place(to)?;
            let guide = guide_mut(model, *id)?;
            if guide.is_curved() {
                return Err(Error::new(CURVED_END));
            }
            match end {
                End::Start => guide.start = *to,
                End::End => guide.end = *to,
            }
        }
        GuideEdit::MoveGuideTop { id, z } => {
            check_place(&[*z])?;
            guide_mut(model, *id)?.settings.top = *z;
        }
        GuideEdit::MoveGuideBottom { id, z } => {
            check_place(&[*z])?;
            guide_mut(model, *id)?.settings.bottom = *z;
        }
        _ => {}
    }
    Ok(())
}

/// A guide with the starting settings and those given, without a place yet. It reaches from
/// below the lowest level to above the highest.
fn new_guide(
    model: &Model,
    id: Id,
    levels: Option<&LevelList>,
    settings: &Map<String, Json>,
) -> Result<Guide> {
    if levels.is_some_and(|l| !l.is_usable()) {
        return Err(Error::new("The list of levels cannot be used."));
    }
    let mut start = GuideSettings::default();
    let heights = levels.map(|l| l.places().into_iter().map(|p| p.z).collect::<Vec<_>>());
    let heights = heights.filter(|h| !h.is_empty()).unwrap_or(vec![0.0]);
    let lowest = heights.iter().copied().fold(f64::INFINITY, f64::min);
    let highest = heights.iter().copied().fold(f64::NEG_INFINITY, f64::max);
    (start.top, start.bottom) = (highest + ABOVE, lowest - BELOW);
    let settings = changed(&start, settings)?;
    let style = styles::find(&model.guide_styles, &settings.style)?.clone();
    Ok(Guide {
        fields: Default::default(),
        version: crate::styles::record_version(&style),
        id,
        start: [0.0; 2],
        end: [0.0; 2],
        path: Vec::new(),
        scale: 1.0,
        settings,
        style,
    })
}

fn add_grid(model: &mut Model, edit: &GuideEdit) -> Result<()> {
    let GuideEdit::AddGuideGrid {
        ids,
        from,
        to,
        rows,
        columns,
        first_row,
        first_column,
        levels,
        settings,
    } = edit
    else {
        return Ok(());
    };
    check_place(&[from[0], from[1], to[0], to[1]])?;
    if *rows > MOST || *columns > MOST || rows + columns == 0 {
        return Err(Error(format!(
            "A grid needs at least one row or column, and at most {MOST} of each."
        )));
    }
    let different: std::collections::BTreeSet<&Id> = ids.iter().collect();
    if ids.len() != (rows + columns) as usize || different.len() != ids.len() {
        return Err(Error::new("A grid needs one id for each of its guides."));
    }
    let at = |n: u32, i: u32, a: f64, b: f64| {
        let part = if n > 1 {
            f64::from(i) / f64::from(n - 1)
        } else {
            0.0
        };
        a + (b - a) * part
    };
    // Away from the grid at both ends, also when the corners are given the other way round.
    let reach = |a: f64, b: f64| {
        let way = if b < a { -BEYOND } else { BEYOND };
        (a - way, b + way)
    };
    let (low_y, high_y) = reach(from[1], to[1]);
    let (low_x, high_x) = reach(from[0], to[0]);
    let mut lines = Vec::new();
    let mut label = first_column.trim().to_owned();
    for i in 0..*columns {
        let x = at(*columns, i, from[0], to[0]);
        lines.push(([x, low_y], [x, high_y], label.clone()));
        label = next_label(&label);
    }
    label = first_row.trim().to_owned();
    for i in 0..*rows {
        let y = at(*rows, i, from[1], to[1]);
        lines.push(([low_x, y], [high_x, y], label.clone()));
        label = next_label(&label);
    }
    for (id, (start, end, name)) in ids.iter().zip(lines) {
        let mut guide = new_guide(model, *id, levels.as_ref(), settings)?;
        (guide.start, guide.end, guide.settings.name) = (start, end, name);
        model.guides.insert(*id, guide);
    }
    Ok(())
}

fn change(model: &mut Model, id: Id, settings: &Map<String, Json>) -> Result<()> {
    let guide = model.guides.get_mut(&id);
    let guide = guide.ok_or_else(|| Error::new(NO_GUIDE))?;
    guide.settings = changed(&guide.settings, settings)?;
    if settings.contains_key("style") {
        let style = styles::find(&model.guide_styles, &guide.settings.style)?;
        guide.set_style(style);
    }
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn labels_count_on() {
        let next: Vec<String> = ["", "1", "9", "09", "A", "Z", "az", "G3", "G9", "x-"]
            .iter()
            .map(|l| next_label(l))
            .collect();
        let expected = ["1", "2", "10", "10", "B", "AA", "ba", "G4", "G10", "x-2"];
        assert_eq!(next, expected);
    }
}
