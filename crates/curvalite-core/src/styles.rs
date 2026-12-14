//! Styles of walls and slabs: their layers, the styles that every file starts with, and what happens
//! to styles when the user edits them or brings objects from another file.

use std::sync::LazyLock;

use serde::{Deserialize, Serialize};

use crate::model::{Model, VERSION, WITH_STYLES, Wall};
use crate::slab::Slab;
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

/// One layer of a style.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Layer {
    /// Name.
    pub name: String,
    /// Thickness.
    pub thickness: f64,
    /// What it is for.
    pub kind: LayerKind,
}

/// A wall style.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct WallStyle {
    /// Name. No other style in the file has it.
    pub name: String,
    /// Height of a wall that has none of its own.
    #[serde(default = "height")]
    pub height: f64,
    /// Layers, from the left of the wall to its right.
    pub layers: Vec<Layer>,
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
}

/// What the styles of every kind of object have in common.
pub trait Style: Clone + PartialEq + 'static {
    /// What has such a style, for the user.
    const OF: &'static str;
    /// The newest version of a saved list that can be read.
    const VERSION: u32;
    /// The styles that a new file has. The first one is in every file.
    fn starting() -> &'static [Self];
    /// Its name.
    fn name(&self) -> &str;
    /// Give it a name.
    fn set_name(&mut self, name: String);
    /// Its layers.
    fn layers(&self) -> &[Layer];
    /// The thinnest and the thickest that a layer can be.
    fn limits() -> [f64; 2];
    /// Whether the values that only this kind of style has can be used.
    fn check_own(&self) -> Result<()>;

    /// Total thickness.
    fn thickness(&self) -> f64 {
        self.layers().iter().map(|l| l.thickness).sum()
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

    /// Whether its values can be used.
    fn check(&self) -> Result<()> {
        if self.name().trim().is_empty() {
            return Err(Error::new("A style needs a name."));
        }
        if self.layers().is_empty() {
            return Err(Error::new("A style needs at least one layer."));
        }
        let [thinnest, thickest] = Self::limits();
        let usable = thinnest..=thickest;
        if !self.layers().iter().all(|l| usable.contains(&l.thickness)) {
            return Err(Error(format!(
                "A layer must be between {} mm and {thickest} m thick.",
                thinnest * 1e3,
            )));
        }
        self.check_own()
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
        StyleList {
            version: S::VERSION,
            styles: styles.to_vec(),
        }
    }
}

fn layers(all: &[(&str, f64, LayerKind)]) -> Vec<Layer> {
    let layer = |&(name, thickness, kind): &(&str, f64, LayerKind)| Layer {
        name: name.into(),
        thickness,
        kind,
    };
    all.iter().map(layer).collect()
}

static STARTING: LazyLock<[WallStyle; 3]> = LazyLock::new(|| {
    use LayerKind::{Core, Finish};
    let style = |name: &str, all: &[(&str, f64, LayerKind)]| WallStyle {
        name: name.into(),
        height: height(),
        layers: layers(all),
    };
    [
        style(WALL_STYLE, &[("Core", 0.3, Core)]),
        style(
            "Outside wall 350 mm",
            &[
                ("Render", 0.02, Finish),
                ("Insulation", 0.12, Finish),
                ("Blocks", 0.2, Core),
                ("Plaster", 0.01, Finish),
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
        Style::thickness(self)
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
    const OF: &'static str = "wall";
    const VERSION: u32 = WITH_STYLES;

    fn starting() -> &'static [WallStyle] {
        starting_styles()
    }

    fn name(&self) -> &str {
        &self.name
    }

    fn set_name(&mut self, name: String) {
        self.name = name;
    }

    fn layers(&self) -> &[Layer] {
        &self.layers
    }

    fn limits() -> [f64; 2] {
        [THINNEST, THICKEST]
    }

    fn check_own(&self) -> Result<()> {
        if !(self.height.is_finite() && self.height > 0.0) {
            return Err(Error::new("The style's height must be more than zero."));
        }
        Ok(())
    }
}

impl Style for SlabStyle {
    const OF: &'static str = "slab";
    const VERSION: u32 = 1;

    fn starting() -> &'static [SlabStyle] {
        &*STARTING_SLABS
    }

    fn name(&self) -> &str {
        &self.name
    }

    fn set_name(&mut self, name: String) {
        self.name = name;
    }

    fn layers(&self) -> &[Layer] {
        &self.layers
    }

    /// Those that OPO declares for the layers of a slab.
    fn limits() -> [f64; 2] {
        [0.001, 3.0]
    }

    fn check_own(&self) -> Result<()> {
        Ok(())
    }
}

/// The style with this name.
pub(crate) fn find<'a, S: Style>(styles: &'a [S], name: &str) -> Result<&'a S> {
    let found = styles.iter().find(|s| s.name() == name);
    found.ok_or_else(|| Error(format!("There is no {} style named “{name}”.", S::OF)))
}

/// Whether a style has this name, or one that looks the same to a user.
fn has<S: Style>(styles: &[S], name: &str) -> bool {
    let same = |s: &S| s.name().to_lowercase() == name.to_lowercase();
    styles.iter().any(same)
}

fn check_new_name<S: Style>(styles: &[S], name: &str) -> Result<()> {
    if has(styles, name) {
        return Err(Error(format!(
            "There is already a {} style named “{name}”.",
            S::OF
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
        check_not_first::<O::Style>(name)?;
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
    check_not_first::<O::Style>(name)?;
    if objects.any(|o| o.style_name() == name) {
        return Err(Error(format!(
            "“{name}” cannot be deleted, because a {} uses it.",
            O::Style::OF
        )));
    }
    styles.retain(|s| s.name() != name);
    Ok(())
}

/// Replace the styles by those of a file. Damaged ones are left out: objects have their style in
/// their own record too.
pub(crate) fn restore<S: Style>(styles: &mut Vec<S>, list: &StyleList<S>) -> Result<()> {
    if list.version > S::VERSION {
        return Err(Error::new(crate::model::NEWER));
    }
    styles.clear();
    for style in list.styles.iter().filter(|s| s.check().is_ok()) {
        if !has(styles, style.name()) {
            styles.push(style.clone());
        }
    }
    if let Some(first) = S::starting().first()
        && find(styles, first.name()).is_err()
    {
        styles.insert(0, first.clone());
    }
    Ok(())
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
        walls.retain(|w| w.version <= VERSION);
        adopt_all(&mut self.styles, walls);
        let mut slabs: Vec<&mut Slab> = self.slabs.values_mut().collect();
        slabs.retain(|s| s.version <= crate::slab::VERSION);
        adopt_all(&mut self.slab_styles, slabs);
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

fn adopt<S: Style>(styles: &mut Vec<S>, mut style: S) -> S {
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
fn tidied<S: Style>(style: &S) -> Result<S> {
    style.check()?;
    let mut style = style.clone();
    style.set_name(style.name().trim().into());
    Ok(style)
}

/// New objects start with this style, and records of walls that have it do not describe it.
fn check_not_first<S: Style>(name: &str) -> Result<()> {
    if S::starting().first().is_some_and(|s| s.name() == name) {
        return Err(Error(format!(
            "“{name}” is the style that new {}s start with, so it keeps its name and cannot be \
             deleted. Its layers can be changed.",
            S::OF
        )));
    }
    Ok(())
}
