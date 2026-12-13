//! The styles that exist in this version. The style editor comes later.

use crate::{Error, Result};

/// The starting wall style.
pub const WALL_STYLE: &str = "Generic 300 mm";
/// The starting door style: one swing leaf in a frame.
pub const DOOR_STYLE: &str = "Hinged";

/// One layer of a wall style.
#[derive(Debug, Clone, PartialEq)]
pub struct Layer {
    /// Material, by its key in the OPO wall object.
    pub material: &'static str,
    /// Thickness.
    pub thickness: f64,
}

/// A wall style.
#[derive(Debug, Clone, PartialEq)]
pub struct WallStyle {
    /// Name.
    pub name: &'static str,
    /// Height of a wall that has none of its own.
    pub height: f64,
    /// Layers, from left to right.
    pub layers: &'static [Layer],
}

static WALL_STYLES: [WallStyle; 1] = [WallStyle {
    name: WALL_STYLE,
    height: 2.7,
    layers: &[Layer {
        material: "concrete_block",
        thickness: 0.3,
    }],
}];

impl WallStyle {
    /// Total thickness.
    pub fn thickness(&self) -> f64 {
        self.layers.iter().map(|l| l.thickness).sum()
    }
}

/// The wall style with this name.
pub fn wall_style(name: &str) -> Result<&'static WallStyle> {
    WALL_STYLES
        .iter()
        .find(|s| s.name == name)
        .ok_or_else(|| Error(format!("There is no wall style named “{name}”.")))
}
