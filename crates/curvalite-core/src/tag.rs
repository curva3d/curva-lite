//! Tags: small labels that belong to an object and show something about it. OPO has nothing for them, so they
//! are a drawing object of Curva Lite itself. How they follow their object is in `tag_follow`.

use std::sync::LazyLock;

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json};

use crate::attributes::{self, StyleAttributes};
use crate::edit::{Edit, changed};
use crate::model::{Id, Model, check_place, check_place_at, check_scale, check_size};
use crate::styles::{self, Style, Styled, check_name};
use crate::{Error, Result};

/// The newest version of a saved tag that can be read.
pub(crate) const VERSION: u32 = 2;
/// The version of a record that has what the published 0.1.2 does not know, so that 0.1.2 refuses it and drops nothing.
pub(crate) const LATEST: u32 = VERSION + 1;
/// The version of a tag whose style has no attributes of its own. An older Curva Lite can read it.
pub(crate) const PLAIN: u32 = 1;

/// The starting tag style.
pub const TAG_STYLE: &str = "Door or window tag";

const NO_TAG: &str = "The tag is not in the model.";

/// What is drawn around the text of a tag.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum TagFrame {
    /// Nothing.
    #[default]
    None,
    /// A rectangle with round ends.
    Rounded,
    /// A rectangle.
    Rectangle,
    /// A rectangle with pointed ends.
    Hexagon,
    /// The lines and hatches of a block of the file, drawn around the text.
    Block,
}

/// How the lines of a text lie against each other: their left ends, their middles or their right ends.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum TagAlignment {
    /// Left ends under each other.
    Left,
    /// Middles under each other.
    #[default]
    Centre,
    /// Right ends under each other.
    Right,
}

/// A tag style.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct TagStyle {
    /// Name. No other tag style in the file has it.
    pub name: String,
    /// The text, with values in it.
    pub text: String,
    /// The height of its letters.
    pub text_height: f64,
    /// What is around it.
    pub frame: TagFrame,
    /// The block that frames the text when `frame` is `block`. A block that the file no longer has leaves no frame.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub block: Option<String>,
    /// The font of the letters, or none for the file's own.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub font: Option<String>,
    /// The name of a Rhino annotation style whose font and text height the tag takes, or none.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub annotation_style: Option<String>,
    /// How the lines of the text lie against each other.
    #[serde(default, skip_serializing_if = "is_centre")]
    pub alignment: TagAlignment,
    /// How its objects look, where that is not as the object itself says.
    #[serde(default, skip_serializing_if = "StyleAttributes::is_plain")]
    pub attributes: StyleAttributes,
}

fn is_centre(alignment: &TagAlignment) -> bool {
    *alignment == TagAlignment::Centre
}

static STARTING: LazyLock<[TagStyle; 1]> = LazyLock::new(|| {
    [TagStyle {
        name: TAG_STYLE.into(),
        text: "%<tag>%".into(),
        text_height: 0.15,
        frame: TagFrame::Rounded,
        block: None,
        font: None,
        annotation_style: None,
        alignment: TagAlignment::Centre,
        attributes: StyleAttributes::default(),
    }]
});

/// The tag styles that a new file has.
pub fn starting_tag_styles() -> &'static [TagStyle] {
    &*STARTING
}

impl Style for TagStyle {
    const VERSION: u32 = VERSION;
    const LATEST: u32 = LATEST;
    const PLAIN: u32 = PLAIN;
    const HAS_BODY: bool = false;
    const PART: &'static str = "values";

    fn of(&self) -> &'static str {
        "tag"
    }

    fn starting_like(&self) -> &'static [TagStyle] {
        starting_tag_styles()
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

    fn needs_latest(&self) -> bool {
        self.annotation_style.is_some()
    }

    // 0.1.3 would show nothing where the text names a value that it does not have.
    fn needs_next(&self) -> bool {
        crate::placeholder::names(&self.text)
            .iter()
            .any(|name| crate::tag_values::NEW_VALUE_NAMES.contains(&name.as_str()))
    }

    fn needs_newest(&self) -> bool {
        self.block.is_some()
            || self.font.is_some()
            || !is_centre(&self.alignment)
            || self.frame == TagFrame::Block
    }

    fn attributes_mut(&mut self) -> &mut StyleAttributes {
        &mut self.attributes
    }

    fn check(&self) -> Result<()> {
        check_name(&self.name)?;
        attributes::check(self)?;
        check_size("The text height", Some(self.text_height))?;
        if self.frame == TagFrame::Block
            && self.block.as_deref().is_none_or(|b| b.trim().is_empty())
        {
            return Err(Error::new(
                "A tag with a block frame needs the block that frames it.",
            ));
        }
        check_place(&[self.text_height * 100.0])
    }
}

/// Which way the text of a tag runs.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Orientation {
    /// From left to right.
    #[default]
    Horizontal,
    /// From bottom to top.
    Vertical,
    /// Along the path of its object. It is horizontal for an object without one.
    Aligned,
}

/// The settings of a tag.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct TagSettings {
    /// Name.
    pub name: String,
    /// Description.
    pub description: String,
    /// Style name.
    pub style: String,
    /// Whether it stays when its object moves.
    pub fixed_position: bool,
    /// Which way its text runs.
    pub orientation: Orientation,
    /// A text of its own, or `None` for that of its style.
    pub text: Option<String>,
}

impl Default for TagSettings {
    fn default() -> Self {
        TagSettings {
            name: String::new(),
            description: String::new(),
            style: TAG_STYLE.into(),
            fixed_position: false,
            orientation: Orientation::Horizontal,
            text: None,
        }
    }
}

fn one() -> f64 {
    1.0
}

/// A tag as it is saved.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Tag {
    /// Own fields and their values. Empty unless the user gave some.
    #[serde(default, skip_serializing_if = "crate::fields::ObjectValues::is_empty")]
    pub fields: crate::fields::ObjectValues,
    /// Version of the saved data.
    pub version: u32,
    /// Id.
    pub id: Id,
    /// The object that it belongs to.
    pub element: Id,
    /// The middle of its text.
    pub point: [f64; 3],
    /// How many times larger it is than its style says. It is not 1 after the file got another
    /// unit and kept its numbers.
    #[serde(default = "one")]
    pub scale: f64,
    /// Settings.
    pub settings: TagSettings,
    /// Its style, so that it comes along to another file.
    pub style: TagStyle,
}

impl Tag {
    /// The text that it shows, with values in it.
    pub(crate) fn text(&self) -> &str {
        self.settings.text.as_deref().unwrap_or(&self.style.text)
    }

    /// Whether its saved values can be used.
    pub fn check(&self) -> Result<()> {
        if self.version > crate::versions::TAG {
            return Err(Error::new(crate::model::NEWER));
        }
        if self.style.name != self.settings.style {
            return Err(Error(format!(
                "There is no tag style named “{}”.",
                self.settings.style
            )));
        }
        self.style.check()?;
        check_scale(self.scale)?;
        check_place_at(self.scale, &self.point)
    }

    /// Make everything about it this many times larger, as after another unit.
    pub(crate) fn enlarge(&mut self, factor: f64, scale: f64) {
        self.scale = scale;
        self.point.iter_mut().for_each(|v| *v *= factor);
    }

    /// A text that is empty or that of its style is none of its own, so it goes along with the style.
    fn tidy_text(&mut self) {
        let own = self.settings.text.take();
        self.settings.text = own.filter(|t| !t.trim().is_empty() && *t != self.style.text);
    }
}

impl Styled for Tag {
    type Style = TagStyle;

    fn style_name(&self) -> &str {
        &self.settings.style
    }

    fn own_style(&self) -> Result<&TagStyle> {
        Ok(&self.style)
    }

    fn set_style(&mut self, style: &TagStyle) {
        self.settings.style.clone_from(&style.name);
        self.style = style.clone();
        self.version = crate::styles::record_version(style);
    }
}

/// Apply an edit that is about tags or their styles.
pub(crate) fn apply(model: &mut Model, edit: &Edit) -> Result<()> {
    let (tags, known) = (&mut model.tags, &mut model.tag_styles);
    match edit {
        Edit::AddTagStyle { style } => styles::add(known, style)?,
        Edit::ChangeTagStyle { name, style } => {
            styles::change(known, tags.values_mut(), name, style)?;
        }
        Edit::DeleteTagStyle { name } => styles::delete(known, tags.values(), name)?,
        Edit::AddTag { .. } => add(model, edit)?,
        Edit::ChangeTags { ids, settings } => {
            for id in ids {
                change(model, *id, settings)?;
            }
        }
        _ => {}
    }
    Ok(())
}

fn add(model: &mut Model, edit: &Edit) -> Result<()> {
    let Edit::AddTag {
        id,
        element,
        at,
        levels,
        settings,
    } = edit
    else {
        return Ok(());
    };
    if model.tags.contains_key(element) {
        return Err(Error::new("A tag cannot have a tag."));
    }
    if levels.as_ref().is_some_and(|l| !l.is_usable()) {
        return Err(Error::new("The list of levels cannot be used."));
    }
    let sets_text = settings.contains_key("text");
    let settings = changed(&TagSettings::default(), settings)?;
    if sets_text {
        check_own_text(&settings)?;
    }
    let style = styles::find(&model.tag_styles, &settings.style)?.clone();
    let mut tag = Tag {
        fields: Default::default(),
        version: crate::styles::record_version(&style),
        id: *id,
        element: *element,
        point: [0.0; 3],
        scale: 1.0,
        settings,
        style,
    };
    tag.tidy_text();
    tag.point = model
        .beside(&tag, *at, levels.as_ref())
        .ok_or_else(|| Error::new("The object for the tag is not in the model."))?;
    model.tags.insert(*id, tag);
    Ok(())
}

/// A text of its own must use only values that exist, so that a mistake is said at once and not shown as typed.
fn check_own_text(settings: &TagSettings) -> Result<()> {
    settings
        .text
        .as_deref()
        .map_or(Ok(()), crate::tag_values::check_text)
}

fn change(model: &mut Model, id: Id, settings: &Map<String, Json>) -> Result<()> {
    let tag = model.tags.get_mut(&id);
    let tag = tag.ok_or_else(|| Error::new(NO_TAG))?;
    let mut settings = settings.clone();
    if let Some(position) = settings.remove("position") {
        let read = serde_json::from_value(position);
        tag.point = read.map_err(|_| Error::new("The position needs an X, a Y and a Z."))?;
    }
    let next = changed(&tag.settings, &settings)?;
    if settings.contains_key("text") {
        check_own_text(&next)?;
    }
    tag.settings = next;
    if settings.contains_key("style") {
        let style = styles::find(&model.tag_styles, &tag.settings.style)?;
        tag.set_style(style);
    }
    tag.tidy_text();
    Ok(())
}
