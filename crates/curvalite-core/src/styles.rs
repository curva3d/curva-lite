//! Styles: the layers of those of walls and slabs, the ones that every file starts with, and what
//! happens to styles when the user edits them or brings objects from another file.

use std::sync::LazyLock;

use serde::{Deserialize, Serialize};

use crate::attributes::{self, Attributes, Looks, StyleAttributes};
use crate::curtain_wall::CurtainWall;
use crate::guide::Guide;
use crate::member::Member;
use crate::model::{Door, FIRST_LAYER_RIGHT, Model, VERSION_OF_LOOKS, Wall};
use crate::railing::Railing;
use crate::slab::Slab;
use crate::slab_slope::EdgeCut;
use crate::space::Space;
use crate::stair::Stair;
use crate::tag::Tag;
use crate::{Error, Result};

/// The starting wall style. It is in every file.
pub const WALL_STYLE: &str = "Generic 300 mm";
/// The starting slab style: the layers that OPO's slab starts with.
pub const SLAB_STYLE: &str = "Floor 290 mm";
/// The starting door style: one swing leaf in a frame.
pub const DOOR_STYLE: &str = "Hinged";

/// The thinnest layer, a tenth of a millimetre: thinner than any sheet in a wall. OPO lets layers
/// overlap by a hundredth of a millimetre where walls meet.
const THINNEST: f64 = 1e-4;
/// The thickest layer.
const THICKEST: f64 = 10.0;

/// What a layer is for.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum LayerKind {
    /// It carries the wall or slab.
    #[default]
    Core,
    /// It covers the core.
    Finish,
}

/// What a layer does in the building, for information only: it changes no shape and no cut (docs/behaviour/38).
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum LayerFunction {
    /// Nothing is said. It is what a layer starts with.
    #[default]
    None,
    /// It carries.
    Structure,
    /// It keeps heat or sound.
    Insulation,
    /// It is a surface.
    Finish,
    /// It is for looks.
    Decoration,
}

impl LayerFunction {
    /// Whether nothing is said.
    pub fn is_none(&self) -> bool {
        *self == LayerFunction::None
    }
}

/// Where a layer turns round the edge of the wall and covers the layers inside it (docs/behaviour/03, "Ends and openings").
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Wrap {
    /// It does not.
    #[default]
    None,
    /// Round openings.
    Openings,
    /// Round the ends of the wall.
    Ends,
    /// Both.
    Both,
}

impl Wrap {
    /// Whether it does not wrap.
    pub fn is_none(&self) -> bool {
        *self == Wrap::None
    }

    /// The word that OPO knows it by.
    pub fn key(self) -> &'static str {
        match self {
            Wrap::None => "none",
            Wrap::Openings => "openings",
            Wrap::Ends => "ends",
            Wrap::Both => "both",
        }
    }
}

/// One layer of a style.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Layer {
    /// Name.
    pub name: String,
    /// Thickness.
    pub thickness: f64,
    /// What it is for.
    pub kind: LayerKind,
    /// How it looks, where that is not as its style says.
    #[serde(default, skip_serializing_if = "Attributes::is_empty")]
    pub attributes: Attributes,
    /// Where it wraps. Not for a core.
    #[serde(default, skip_serializing_if = "Wrap::is_none")]
    pub wrap: Wrap,
    /// What it does, for information. Files from before it have none.
    #[serde(default, skip_serializing_if = "LayerFunction::is_none")]
    pub function: LayerFunction,
}

/// A wall style.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct WallStyle {
    /// Name. No other style in the file has it.
    pub name: String,
    /// Height of a wall that has none of its own.
    #[serde(default = "height")]
    pub height: f64,
    /// Layers from the inside to the outside: from the right of the wall to its left, seen from its
    /// start to its end.
    pub layers: Vec<Layer>,
    /// How its objects look, where that is not as the object itself says.
    #[serde(default, skip_serializing_if = "StyleAttributes::is_plain")]
    pub attributes: StyleAttributes,
    /// A Grasshopper definition in a file of 0.1.5 or older. A style that has one is refused.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub grasshopper: Option<crate::removed::Definition>,
}

fn height() -> f64 {
    2.7
}

/// A slab style.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct SlabStyle {
    /// Name. No other slab style in the file has it.
    pub name: String,
    /// Layers, from the top of the slab to its bottom.
    pub layers: Vec<Layer>,
    /// How its objects look, where that is not as the object itself says.
    #[serde(default, skip_serializing_if = "StyleAttributes::is_plain")]
    pub attributes: StyleAttributes,
    /// How the outer edges of a sloped slab that takes its edge from this style are cut. Plumb is not saved.
    #[serde(default, skip_serializing_if = "is_plumb_edge")]
    pub edge: EdgeCut,
    /// A Grasshopper definition in a file of 0.1.5 or older. A style that has one is refused.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub grasshopper: Option<crate::removed::Definition>,
}

/// Whether an edge is the plumb one, which a style does not save.
fn is_plumb_edge(edge: &EdgeCut) -> bool {
    *edge == EdgeCut::Plumb
}

/// What the styles of every kind of object have in common.
pub trait Style: Clone + PartialEq + 'static {
    /// The newest version of a saved list that can be read.
    const VERSION: u32;
    /// The version of a list or record with what the published 0.1.2 does not know. Only styles that have such things raise it.
    const LATEST: u32 = Self::VERSION;
    /// The version of a list or record with what the published 0.1.3 does not know.
    const NEXT: u32 = Self::LATEST + 1;
    /// The version of a list or record with what the published 0.1.4 does not know.
    const V015: u32 = Self::NEXT + 1;
    /// The version of a list with what the published 0.1.5 does not know.
    const V016: u32 = Self::V015 + 1;
    /// The version of a list in which no style has attributes of its own. An older Curva Lite can
    /// read it. It would drop the attributes without a word.
    const PLAIN: u32;
    /// Whether this style needs the newest version for other reasons than attributes.
    fn needs_newest(&self) -> bool {
        false
    }
    /// Whether it has something that the published 0.1.2 does not know. Its list and the records that copy it then have
    /// `LATEST`, so that 0.1.2 refuses them and does not drop it without a word.
    fn needs_latest(&self) -> bool {
        false
    }
    /// Whether it has something that the published 0.1.3 does not know. See `versions`.
    fn needs_next(&self) -> bool {
        false
    }
    /// Whether it has something that the published 0.1.4 does not know. See `versions`.
    fn needs_015(&self) -> bool {
        false
    }
    /// Whether it has something that the published 0.1.5 does not know. See `versions`.
    fn needs_016(&self) -> bool {
        false
    }
    /// A part that looks like another one while it has no attributes of its own, as the pair of their names.
    fn follows_part(&self) -> Option<(&'static str, &'static str)> {
        None
    }
    /// Whether its objects are solids, which have a material and can be cut.
    const HAS_BODY: bool = true;
    /// What it is made of, for the user.
    const PART: &'static str;
    /// What has such a style, for the user.
    fn of(&self) -> &'static str;
    /// The styles for the same kind of object that a new file has. The first one is in every file.
    fn starting_like(&self) -> &'static [Self];
    /// Its name.
    fn name(&self) -> &str;
    /// Give it a name.
    fn set_name(&mut self, name: String);
    /// Whether its values can be used.
    fn check(&self) -> Result<()>;
    /// Whether it draws its objects from blocks of the file. An older Curva Lite would draw something else.
    fn has_blocks(&self) -> bool {
        false
    }

    /// How its objects look.
    fn attributes(&self) -> &StyleAttributes;
    /// The same, to change it.
    fn attributes_mut(&mut self) -> &mut StyleAttributes;

    /// All its attributes, with whether they are those of a part.
    fn all_attributes(&self) -> Vec<(bool, &Attributes)> {
        let StyleAttributes { own, parts, .. } = self.attributes();
        let parts = parts.values().map(|part| (true, part));
        std::iter::once((false, own)).chain(parts).collect()
    }

    /// The same, to change them.
    fn all_attributes_mut(&mut self) -> Vec<(bool, &mut Attributes)> {
        let StyleAttributes { own, parts, .. } = self.attributes_mut();
        let parts = parts.values_mut().map(|part| (true, part));
        std::iter::once((false, own)).chain(parts).collect()
    }

    /// How an object of this style looks, part by part.
    fn looks(&self) -> Looks {
        attributes::looks(self)
    }

    /// This style as it was saved by a version, so that it means the same now.
    fn updated(self, _version: u32) -> Self {
        self
    }
}

/// Whether a style can have this name.
pub(crate) fn check_name(name: &str) -> Result<()> {
    if name.trim().is_empty() {
        return Err(Error::new("A style needs a name."));
    }
    Ok(())
}

/// A style that is made of layers.
pub trait Layered: Style {
    /// Its layers.
    fn layers(&self) -> &[Layer];
    /// The thinnest and the thickest that a layer can be.
    fn limits() -> [f64; 2];

    /// Total thickness.
    fn thickness(&self) -> f64 {
        self.layers().iter().map(|l| l.thickness).sum()
    }

    /// Whether its layers look different, so that each is a solid of its own.
    fn is_split(&self) -> bool {
        self.layers().iter().any(|l| !l.wrap.is_none())
            || attributes::is_split(&self.attributes().own, &layer_attributes(self.layers()))
    }

    /// What most of it is: its core, when it has one.
    fn main_kind(&self) -> LayerKind {
        let has_core = self.layers().iter().any(|l| l.kind == LayerKind::Core);
        if has_core {
            LayerKind::Core
        } else {
            LayerKind::Finish
        }
    }

    /// Whether its name and its layers can be used.
    fn check_layers(&self) -> Result<()> {
        check_name(self.name())?;
        attributes::check(self)?;
        if self.layers().is_empty() {
            return Err(Error::new("A style needs at least one layer."));
        }
        Self::check_thickness(self.layers().iter().map(|l| l.thickness))
    }

    /// Whether layers can have these thicknesses.
    fn check_thickness(all: impl IntoIterator<Item = f64>) -> Result<()> {
        let [thinnest, thickest] = Self::limits();
        let usable = thinnest..=thickest;
        if !all.into_iter().all(|t| usable.contains(&t)) {
            return Err(Error(format!(
                "A layer must be between {} mm and {thickest} m thick.",
                thinnest * 1e3,
            )));
        }
        Ok(())
    }
}

/// An object that has a style. Its record has the style too, so that it comes along to another
/// file.
pub(crate) trait Styled {
    type Style: Style;
    /// The name of its style.
    fn style_name(&self) -> &str;
    /// The style in its record.
    fn own_style(&self) -> Result<&Self::Style>;
    /// Give it a style.
    fn set_style(&mut self, style: &Self::Style);
}

/// The version of a record that copies a style: the latest when the style has what 0.1.2 does not know.
pub(crate) fn record_version<S: Style>(style: &S) -> u32 {
    if style.needs_016() {
        S::V016
    } else if style.needs_015() {
        S::V015
    } else if style.needs_next() {
        S::NEXT
    } else if style.needs_latest() {
        S::LATEST
    } else {
        S::VERSION
    }
}

/// The styles of one kind of object in a file, as they are saved in it.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct StyleList<S = WallStyle> {
    /// Version of the saved data.
    pub version: u32,
    /// The styles.
    pub styles: Vec<S>,
}

impl<S: Style> StyleList<S> {
    /// These styles, to save.
    pub fn new(styles: &[S]) -> StyleList<S> {
        let version = if styles.iter().any(Style::needs_016) {
            S::V016
        } else if styles.iter().any(Style::needs_015) {
            S::V015
        } else if styles.iter().any(Style::needs_next) {
            S::NEXT
        } else if styles.iter().any(Style::needs_latest) {
            S::LATEST
        } else if styles
            .iter()
            .all(|s| attributes::is_plain(s) && !s.needs_newest())
        {
            S::PLAIN
        } else {
            S::VERSION
        };
        StyleList {
            version,
            styles: styles.to_vec(),
        }
    }
}

fn layers(all: &[(&str, f64, LayerKind)]) -> Vec<Layer> {
    let layer = |&(name, thickness, kind): &(&str, f64, LayerKind)| Layer {
        name: name.into(),
        thickness,
        kind,
        attributes: Attributes::new(),
        wrap: Wrap::None,
        function: LayerFunction::None,
    };
    all.iter().map(layer).collect()
}

static STARTING: LazyLock<[WallStyle; 3]> = LazyLock::new(|| {
    use LayerKind::{Core, Finish};
    let style = |name: &str, all: &[(&str, f64, LayerKind)]| WallStyle {
        name: name.into(),
        height: height(),
        layers: layers(all),
        attributes: StyleAttributes::default(),
        grasshopper: None,
    };
    [
        style(WALL_STYLE, &[("Core", 0.3, Core)]),
        style(
            "Outside wall 350 mm",
            &[
                ("Plaster", 0.01, Finish),
                ("Blocks", 0.2, Core),
                ("Insulation", 0.12, Finish),
                ("Render", 0.02, Finish),
            ],
        ),
        style(
            "Partition 100 mm",
            &[
                ("Board", 0.015, Finish),
                ("Studs", 0.07, Core),
                ("Board", 0.015, Finish),
            ],
        ),
    ]
});

static STARTING_SLABS: LazyLock<[SlabStyle; 2]> = LazyLock::new(|| {
    use LayerKind::{Core, Finish};
    let style = |name: &str, all: &[(&str, f64, LayerKind)]| SlabStyle {
        name: name.into(),
        layers: layers(all),
        attributes: StyleAttributes::default(),
        edge: EdgeCut::Plumb,
        grasshopper: None,
    };
    [
        style(
            SLAB_STYLE,
            &[
                ("Screed", 0.06, Finish),
                ("Insulation", 0.03, Finish),
                ("Concrete", 0.2, Core),
            ],
        ),
        style("Concrete 200 mm", &[("Concrete", 0.2, Core)]),
    ]
});

/// The wall styles that a new file has.
pub fn starting_styles() -> &'static [WallStyle] {
    &*STARTING
}

/// The style of a wall whose record has no style of its own.
pub(crate) fn generic() -> &'static WallStyle {
    &STARTING[0]
}

impl WallStyle {
    /// Total thickness.
    pub fn thickness(&self) -> f64 {
        Layered::thickness(self)
    }

    /// Whether the wall looks the same from both sides.
    pub(crate) fn is_symmetrical(&self) -> bool {
        self.layers.iter().eq(self.layers.iter().rev())
    }

    /// Whether its values can be used.
    pub fn check(&self) -> Result<()> {
        Style::check(self)
    }
}

impl Style for WallStyle {
    const VERSION: u32 = VERSION_OF_LOOKS;
    const PLAIN: u32 = FIRST_LAYER_RIGHT;
    const PART: &'static str = "layers";

    fn needs_next(&self) -> bool {
        self.layers.iter().any(|l| !l.function.is_none())
    }

    fn of(&self) -> &'static str {
        "wall"
    }

    fn starting_like(&self) -> &'static [WallStyle] {
        starting_styles()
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

    fn attributes_mut(&mut self) -> &mut StyleAttributes {
        &mut self.attributes
    }

    fn all_attributes(&self) -> Vec<(bool, &Attributes)> {
        let layers = self.layers.iter().map(|l| (true, &l.attributes));
        std::iter::once((false, &self.attributes.own))
            .chain(layers)
            .collect()
    }

    fn all_attributes_mut(&mut self) -> Vec<(bool, &mut Attributes)> {
        let layers = self.layers.iter_mut().map(|l| (true, &mut l.attributes));
        std::iter::once((false, &mut self.attributes.own))
            .chain(layers)
            .collect()
    }

    fn looks(&self) -> Looks {
        attributes::looks_of_layers(&self.attributes.own, &layer_attributes(&self.layers))
    }

    fn check(&self) -> Result<()> {
        crate::removed::refuse_removed(self.grasshopper.as_ref())?;
        self.check_layers()?;
        if !(self.height.is_finite() && self.height > 0.0) {
            return Err(Error::new("The style's height must be more than zero."));
        }
        Ok(())
    }

    /// Until version 5 the first layer was on the left of a wall.
    fn updated(mut self, version: u32) -> WallStyle {
        if version < FIRST_LAYER_RIGHT {
            self.layers.reverse();
        }
        self
    }
}

impl Layered for WallStyle {
    fn layers(&self) -> &[Layer] {
        &self.layers
    }

    fn limits() -> [f64; 2] {
        [THINNEST, THICKEST]
    }
}

/// The slab styles that a new file has.
pub fn starting_slab_styles() -> &'static [SlabStyle] {
    &*STARTING_SLABS
}

impl Style for SlabStyle {
    const VERSION: u32 = 2;
    // A list with a layer function is 3; a list with an edge cut, which 0.1.5 does not know, is 5 (V016).
    const PLAIN: u32 = 1;
    const PART: &'static str = "layers";

    fn needs_next(&self) -> bool {
        self.layers.iter().any(|l| !l.function.is_none())
    }

    fn check(&self) -> Result<()> {
        crate::removed::refuse_removed(self.grasshopper.as_ref())?;
        self.check_layers()
    }

    /// 0.1.5 would drop an edge cut without a word.
    fn needs_016(&self) -> bool {
        self.edge != EdgeCut::Plumb
    }

    fn of(&self) -> &'static str {
        "slab"
    }

    fn starting_like(&self) -> &'static [SlabStyle] {
        starting_slab_styles()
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

    fn attributes_mut(&mut self) -> &mut StyleAttributes {
        &mut self.attributes
    }

    fn all_attributes(&self) -> Vec<(bool, &Attributes)> {
        let layers = self.layers.iter().map(|l| (true, &l.attributes));
        std::iter::once((false, &self.attributes.own))
            .chain(layers)
            .collect()
    }

    fn all_attributes_mut(&mut self) -> Vec<(bool, &mut Attributes)> {
        let layers = self.layers.iter_mut().map(|l| (true, &mut l.attributes));
        std::iter::once((false, &mut self.attributes.own))
            .chain(layers)
            .collect()
    }

    fn looks(&self) -> Looks {
        attributes::looks_of_layers(&self.attributes.own, &layer_attributes(&self.layers))
    }
}

impl Layered for SlabStyle {
    fn layers(&self) -> &[Layer] {
        &self.layers
    }

    /// Those that OPO declares for the layers of a slab.
    fn limits() -> [f64; 2] {
        [0.001, 3.0]
    }
}

fn layer_attributes(layers: &[Layer]) -> Vec<&Attributes> {
    layers.iter().map(|l| &l.attributes).collect()
}

/// What has the styles of a list. A list always has its first style.
pub(crate) fn of<S: Style>(styles: &[S]) -> &'static str {
    styles.first().map_or("", Style::of)
}

/// The style with this name.
pub(crate) fn find<'a, S: Style>(styles: &'a [S], name: &str) -> Result<&'a S> {
    let found = styles.iter().find(|s| s.name() == name);
    found.ok_or_else(|| Error(format!("There is no {} style named “{name}”.", of(styles))))
}

/// Whether a style has this name, or one that looks the same to a user.
pub(crate) fn has<S: Style>(styles: &[S], name: &str) -> bool {
    let same = |s: &S| s.name().to_lowercase() == name.to_lowercase();
    styles.iter().any(same)
}

pub(crate) fn check_new_name<S: Style>(styles: &[S], name: &str) -> Result<()> {
    if has(styles, name) {
        return Err(Error(format!(
            "There is already a {} style named “{name}”.",
            of(styles)
        )));
    }
    Ok(())
}

pub(crate) fn add<S: Style>(styles: &mut Vec<S>, style: &S) -> Result<()> {
    let style = tidied(style)?;
    check_new_name(styles, style.name())?;
    styles.push(style);
    Ok(())
}

/// Give a style other layers or another name, also in every object that has it.
pub(crate) fn change<'a, O: Styled + 'a>(
    styles: &mut [O::Style],
    objects: impl Iterator<Item = &'a mut O>,
    name: &str,
    style: &O::Style,
) -> Result<()> {
    let style = tidied(style)?;
    find(styles, name)?;
    if style.name() != name {
        check_not_first(styles, name)?;
        // Only the capitals may change.
        if style.name().to_lowercase() != name.to_lowercase() {
            check_new_name(styles, style.name())?;
        }
    }
    for old in styles.iter_mut().filter(|s| s.name() == name) {
        *old = style.clone();
    }
    for object in objects.filter(|o| o.style_name() == name) {
        object.set_style(&style);
    }
    Ok(())
}

pub(crate) fn delete<'a, O: Styled + 'a>(
    styles: &mut Vec<O::Style>,
    mut objects: impl Iterator<Item = &'a O>,
    name: &str,
) -> Result<()> {
    find(styles, name)?;
    check_not_first(styles, name)?;
    if objects.any(|o| o.style_name() == name) {
        return Err(Error(format!(
            "“{name}” cannot be deleted, because a {} uses it.",
            of(styles)
        )));
    }
    styles.retain(|s| s.name() != name);
    Ok(())
}

/// Replace the styles by those of a file. Damaged ones are left out, as objects have their style in their own record too.
/// Answers a message for each of those, so that none goes without a word.
pub(crate) fn restore<S: Style>(styles: &mut Vec<S>, list: &StyleList<S>) -> Result<Vec<String>> {
    if list.version > S::V016 {
        return Err(Error::new(crate::model::NEWER));
    }
    let mut left_out = Vec::new();
    for style in &list.styles {
        if let Err(error) = style.check() {
            // A style made with Grasshopper refuses the whole file, also when no object uses it.
            if error.to_string().contains(crate::removed::REMOVED) {
                return Err(error);
            }
            left_out.push(format!(
                "The {} style “{}” of this file is damaged and was left out of the list. {error}",
                style.of(),
                style.name()
            ));
        }
    }
    let first = styles.first().and_then(|s| s.starting_like().first());
    styles.clear();
    for style in list.styles.iter().filter(|s| s.check().is_ok()) {
        if !has(styles, style.name()) {
            styles.push(style.clone().updated(list.version));
        }
    }
    if let Some(first) = first
        && find(styles, first.name()).is_err()
    {
        styles.insert(0, first.clone());
    }
    Ok(left_out)
}

impl Model {
    /// The wall style with this name.
    pub fn style(&self, name: &str) -> Result<&WallStyle> {
        find(&self.styles, name)
    }

    /// Make the styles of objects that came in styles of this model. Where a style here has the
    /// same name but other layers, theirs gets a number after its name.
    pub(crate) fn adopt_styles(&mut self) {
        let mut walls: Vec<&mut Wall> = self.walls.values_mut().collect();
        walls.sort_by_key(|w| (w.order, w.id));
        walls.retain(|w| w.version <= crate::versions::reads::WALL && w.own_thickness.is_empty());
        // A wall with a thickness of its own keeps the copy that carries it, and the style under its name.
        adopt_all(&mut self.styles, walls);
        let mut slabs: Vec<&mut Slab> = self.slabs.values_mut().collect();
        slabs.retain(|s| s.version <= crate::versions::reads::SLAB);
        adopt_all(&mut self.slab_styles, slabs);
        let mut roofs: Vec<&mut crate::roof::Roof> = self.roofs.values_mut().collect();
        roofs.retain(|r| r.version <= crate::versions::reads::ROOF);
        adopt_all(&mut self.roof_styles, roofs);
        let members = self.members.values_mut();
        let (beams, columns): (Vec<&mut Member>, Vec<&mut Member>) = members
            .filter(|m| m.version <= crate::versions::reads::MEMBER && m.style.of == m.kind)
            .partition(|m| m.end.is_some());
        adopt_all(&mut self.column_styles, columns);
        adopt_all(&mut self.beam_styles, beams);
        let mut stairs: Vec<&mut Stair> = self.stairs.values_mut().collect();
        stairs.retain(|s| s.version <= crate::versions::reads::STAIR);
        adopt_all(&mut self.stair_styles, stairs);
        let mut railings: Vec<&mut Railing> = self.railings.values_mut().collect();
        railings.retain(|r| r.version <= crate::versions::reads::RAILING);
        adopt_all(&mut self.railing_styles, railings);
        let mut walls: Vec<&mut CurtainWall> = self.curtain_walls.values_mut().collect();
        walls.retain(|w| w.version <= crate::versions::reads::CURTAIN_WALL);
        adopt_all(&mut self.curtain_wall_styles, walls);
        let mut spaces: Vec<&mut Space> = self.spaces.values_mut().collect();
        spaces.retain(|s| s.version <= crate::versions::SPACE);
        adopt_all(&mut self.space_styles, spaces);
        let mut tags: Vec<&mut Tag> = self.tags.values_mut().collect();
        tags.retain(|t| t.version <= crate::versions::TAG);
        adopt_all(&mut self.tag_styles, tags);
        let mut guides: Vec<&mut Guide> = self.guides.values_mut().collect();
        guides.retain(|g| g.version <= crate::versions::GUIDE);
        adopt_all(&mut self.guide_styles, guides);
        let mut windows: Vec<&mut Door> = self.doors.values_mut().collect();
        windows.retain(|d| d.is_window() && d.version <= crate::versions::reads::DOOR);
        adopt_all(&mut self.window_styles, windows);
        let all = self.furniture.values_mut();
        let (mut things, mut others): (Vec<&mut crate::furniture::Furniture>, Vec<_>) =
            all.partition(|f| f.kind == crate::furniture::FurnitureKind::Furniture);
        things.retain(|f| f.version <= crate::versions::FURNITURE);
        adopt_all(&mut self.furniture_styles, things);
        let (elements, notes): (Vec<_>, Vec<_>) = others
            .drain(..)
            .partition(|f| f.kind == crate::furniture::FurnitureKind::Element);
        adopt_all(&mut self.element_styles, elements);
        adopt_all(&mut self.annotation_styles, notes);
        crate::hole_edit::adopt_styles(self);
    }
}

fn adopt_all<O: Styled>(styles: &mut Vec<O::Style>, objects: Vec<&mut O>) {
    for object in objects {
        // The check of the object says what is wrong with a style that cannot be used.
        let own = object.own_style().ok().filter(|s| s.check().is_ok());
        if let Some(style) = own.cloned() {
            object.set_style(&adopt(styles, style));
        }
    }
}

pub(crate) fn adopt<S: Style>(styles: &mut Vec<S>, mut style: S) -> S {
    let name = style.name().to_owned();
    for number in 2.. {
        match find(styles, style.name()) {
            // With the same name, only the rest can differ.
            Ok(known) if *known == style => return style,
            Err(_) if !has(styles, style.name()) => break,
            _ => style.set_name(format!("{name} {number}")),
        }
    }
    styles.push(style.clone());
    style
}

/// The style without spaces around its name, when it can be used.
pub(crate) fn tidied<S: Style>(style: &S) -> Result<S> {
    style.check()?;
    let mut style = style.clone();
    style.set_name(style.name().trim().into());
    attributes::tidy(&mut style);
    Ok(style)
}

/// New objects start with this style, and records of walls that have it do not describe it.
pub(crate) fn check_not_first<S: Style>(styles: &[S], name: &str) -> Result<()> {
    let first = styles.first().and_then(|s| s.starting_like().first());
    if first.is_some_and(|s| s.name() == name) {
        return Err(Error(format!(
            "“{name}” is the style that new {}s start with, so it keeps its name and cannot be \
             deleted. Its {} can be changed.",
            of(styles),
            S::PART
        )));
    }
    Ok(())
}
