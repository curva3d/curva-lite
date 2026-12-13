//! Wall styles: the layers of a wall, the styles that every file starts with, and what happens
//! to styles when the user edits them or brings walls from another file.

use std::sync::LazyLock;

use serde::{Deserialize, Serialize};

use crate::model::{Model, VERSION, WITH_STYLES, check_version};
use crate::{Error, Result};

/// The starting wall style. It is in every file.
pub const WALL_STYLE: &str = "Generic 300 mm";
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
    /// It carries the wall.
    #[default]
    Core,
    /// It covers the core.
    Finish,
}

/// One layer of a wall style.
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

/// The wall styles of a file, as they are saved in it.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct StyleList {
    /// Version of the saved data.
    pub version: u32,
    /// The styles.
    pub styles: Vec<WallStyle>,
}

impl StyleList {
    /// These styles, to save.
    pub fn new(styles: &[WallStyle]) -> StyleList {
        StyleList {
            version: WITH_STYLES,
            styles: styles.to_vec(),
        }
    }
}

static STARTING: LazyLock<[WallStyle; 3]> = LazyLock::new(|| {
    use LayerKind::{Core, Finish};
    let style = |name: &str, layers: &[(&str, f64, LayerKind)]| WallStyle {
        name: name.into(),
        height: height(),
        layers: layers
            .iter()
            .map(|&(name, thickness, kind)| Layer {
                name: name.into(),
                thickness,
                kind,
            })
            .collect(),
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

/// The styles that a new file has.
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
        self.layers.iter().map(|l| l.thickness).sum()
    }

    /// Whether the two make the same wall, whatever their names.
    fn is_like(&self, other: &WallStyle) -> bool {
        self.height == other.height && self.layers == other.layers
    }

    /// Whether the wall looks the same from both sides.
    pub(crate) fn is_symmetrical(&self) -> bool {
        self.layers.iter().eq(self.layers.iter().rev())
    }

    /// Whether its values can be used.
    pub fn check(&self) -> Result<()> {
        if self.name.trim().is_empty() {
            return Err(Error::new("A style needs a name."));
        }
        if self.layers.is_empty() {
            return Err(Error::new("A style needs at least one layer."));
        }
        let usable = THINNEST..=THICKEST;
        if !self.layers.iter().all(|l| usable.contains(&l.thickness)) {
            return Err(Error(format!(
                "A layer must be between {} mm and {THICKEST} m thick.",
                THINNEST * 1e3,
            )));
        }
        if !(self.height.is_finite() && self.height > 0.0) {
            return Err(Error::new("The style's height must be more than zero."));
        }
        Ok(())
    }
}

impl Model {
    /// The style with this name.
    pub fn style(&self, name: &str) -> Result<&WallStyle> {
        self.styles
            .iter()
            .find(|s| s.name == name)
            .ok_or_else(|| Error(format!("There is no wall style named “{name}”.")))
    }

    /// Whether a style has this name, or one that looks the same to a user.
    fn has_style(&self, name: &str) -> bool {
        let same = |s: &WallStyle| s.name.to_lowercase() == name.to_lowercase();
        self.styles.iter().any(same)
    }

    fn check_new_name(&self, name: &str) -> Result<()> {
        if self.has_style(name) {
            return Err(Error(format!(
                "There is already a wall style named “{name}”."
            )));
        }
        Ok(())
    }

    pub(crate) fn add_style(&mut self, style: &WallStyle) -> Result<()> {
        let style = tidied(style)?;
        self.check_new_name(&style.name)?;
        self.styles.push(style);
        Ok(())
    }

    /// Give a style other layers or another name, also in every wall that has it.
    pub(crate) fn change_style(&mut self, name: &str, style: &WallStyle) -> Result<()> {
        let style = tidied(style)?;
        self.style(name)?;
        if style.name != name {
            check_not_generic(name)?;
            // Only the capitals may change.
            if style.name.to_lowercase() != name.to_lowercase() {
                self.check_new_name(&style.name)?;
            }
        }
        for old in self.styles.iter_mut().filter(|s| s.name == name) {
            *old = style.clone();
        }
        for wall in self.walls.values_mut() {
            if wall.settings.style == name {
                wall.set_style(&style);
            }
        }
        Ok(())
    }

    pub(crate) fn delete_style(&mut self, name: &str) -> Result<()> {
        self.style(name)?;
        check_not_generic(name)?;
        if self.walls.values().any(|w| w.settings.style == name) {
            return Err(Error(format!(
                "“{name}” cannot be deleted, because a wall uses it."
            )));
        }
        self.styles.retain(|s| s.name != name);
        Ok(())
    }

    /// Replace the styles by those of a file. Damaged ones are left out: walls have their style
    /// in their own record too.
    pub(crate) fn restore_styles(&mut self, list: &StyleList) -> Result<()> {
        check_version(list.version)?;
        self.styles.clear();
        for style in list.styles.iter().filter(|s| s.check().is_ok()) {
            if !self.has_style(&style.name) {
                self.styles.push(style.clone());
            }
        }
        if self.style(WALL_STYLE).is_err() {
            self.styles.insert(0, generic().clone());
        }
        Ok(())
    }

    /// Make the styles of walls that came in styles of this model. Where a style here has the
    /// same name but other layers, theirs gets a number after its name.
    pub(crate) fn adopt_styles(&mut self) {
        let ids: Vec<_> = self.in_drawing_order().iter().map(|w| w.id).collect();
        for id in ids {
            let Some(wall) = self.walls.get(&id).filter(|w| w.version <= VERSION) else {
                continue;
            };
            // The check of the wall says what is wrong with a style that cannot be used.
            let Some(style) = wall.style().ok().filter(|s| s.check().is_ok()).cloned() else {
                continue;
            };
            let style = self.adopt(style);
            if let Some(wall) = self.walls.get_mut(&id) {
                wall.set_style(&style);
            }
        }
    }

    fn adopt(&mut self, mut style: WallStyle) -> WallStyle {
        let name = style.name.clone();
        for number in 2.. {
            match self.style(&style.name) {
                Ok(known) if known.is_like(&style) => return known.clone(),
                Err(_) if !self.has_style(&style.name) => break,
                _ => style.name = format!("{name} {number}"),
            }
        }
        self.styles.push(style.clone());
        style
    }
}

/// The style without spaces around its name, when it can be used.
fn tidied(style: &WallStyle) -> Result<WallStyle> {
    style.check()?;
    Ok(WallStyle {
        name: style.name.trim().into(),
        ..style.clone()
    })
}

/// New walls start with this style, and records of walls that have it do not describe it.
fn check_not_generic(name: &str) -> Result<()> {
    if name == WALL_STYLE {
        return Err(Error(format!(
            "“{name}” is the style that new walls start with, so it keeps its name and cannot be \
             deleted. Its layers can be changed."
        )));
    }
    Ok(())
}
