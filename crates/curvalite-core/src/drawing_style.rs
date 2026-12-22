//! The styles of plan and section drawings: how their title looks, and what they change about the look of
//! what is in them. Each attribute of an override starts as "no override": the object keeps its own.
//!
//! Hatches where things are cut are another step (docs/behaviour 31, "The section style"): the
//! cut part of an override has room for them, and nothing here draws one.

use serde::{Deserialize, Serialize};

use crate::drawing::DrawingKind;
use crate::fields::FieldList;
use crate::section_style::Alignment;
use crate::{Error, Result};

/// What a style changes about the lines that are seen beyond the cut.
#[derive(Debug, Clone, Default, PartialEq, Serialize, Deserialize)]
#[serde(default, deny_unknown_fields)]
pub struct SeenOverride {
    /// A colour as `#rrggbb`, or nothing for no override.
    pub colour: String,
    /// A line type, or nothing for no override.
    pub line_type: String,
    /// A print width in millimetres, or none for no override.
    pub print_width: Option<f64>,
}

/// What a style changes about what is cut. Room is left here for the hatch.
#[derive(Debug, Clone, Default, PartialEq, Serialize, Deserialize)]
#[serde(default, deny_unknown_fields)]
pub struct CutOverride {
    /// Whether the outline is shown, or none for no override.
    pub outline_visible: Option<bool>,
    /// A colour for the outline as `#rrggbb`, or nothing for no override.
    pub colour: String,
    /// A line type for the outline, or nothing for no override.
    pub line_type: String,
    /// A print width for the outline in millimetres, or none for no override.
    pub print_width: Option<f64>,
    /// A print colour as `#rrggbb`, or nothing for no override.
    pub print_colour: String,
}

/// A style of plan drawings or of section drawings.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(default, deny_unknown_fields)]
pub struct DrawingStyle {
    /// Name. No other style of the same kind has it.
    pub name: String,
    /// What it is for: plans or sections.
    pub of: DrawingKind,
    /// The layer of the title and the boundary, or nothing for the current layer.
    pub layer: String,
    /// Whether they are shown.
    pub visible: bool,
    /// The colour of the title as `#rrggbb`, or nothing for that of the layer.
    pub colour: String,
    /// The line type of the boundary, or nothing for that of the layer.
    pub line_type: String,
    /// The print colour as `#rrggbb`, or nothing.
    pub print_colour: String,
    /// The print width in millimetres, or none for that of the layer.
    pub print_width: Option<f64>,
    /// The annotation style of the title, or nothing for the first one.
    pub annotation_style: String,
    /// The height of the letters of the title.
    pub text_height: f64,
    /// How the title stands under the drawing.
    pub alignment: Alignment,
    /// What it changes about what is seen beyond the cut.
    pub seen: SeenOverride,
    /// What it changes about what is cut.
    pub cut: CutOverride,
    /// The own fields of the style and the values that its drawings have of them, for their titles.
    #[serde(skip_serializing_if = "FieldList::is_empty")]
    pub fields: FieldList,
}

impl DrawingStyle {
    /// Whether it has something that the published 0.1.3 does not know. See `versions`.
    pub(crate) fn needs_next(&self) -> bool {
        !self.fields.is_empty()
    }
}

impl Default for DrawingStyle {
    fn default() -> Self {
        DrawingStyle {
            name: "Default".into(),
            of: DrawingKind::Plan,
            layer: String::new(),
            visible: true,
            colour: String::new(),
            line_type: String::new(),
            print_colour: String::new(),
            print_width: None,
            annotation_style: String::new(),
            text_height: 0.25,
            alignment: Alignment::Centre,
            seen: SeenOverride::default(),
            cut: CutOverride::default(),
            fields: FieldList::default(),
        }
    }
}

impl DrawingStyle {
    /// The style that every file starts with for plans or for sections.
    pub fn starting(of: DrawingKind) -> DrawingStyle {
        DrawingStyle {
            of,
            ..DrawingStyle::default()
        }
    }

    /// Whether its values can be used.
    pub fn check(&self) -> Result<()> {
        if self.name.trim().is_empty() {
            return Err(Error::new("A style needs a name."));
        }
        if !matches!(self.of, DrawingKind::Plan | DrawingKind::Section) {
            return Err(Error::new("A drawing style is for plans or for sections."));
        }
        if !self.text_height.is_finite() || self.text_height <= 0.0 {
            return Err(Error::new("The text height must be more than zero."));
        }
        self.fields.check()?;
        let widths = [
            self.print_width,
            self.seen.print_width,
            self.cut.print_width,
        ];
        if widths.iter().flatten().any(|w| !w.is_finite() || *w < 0.0) {
            return Err(Error::new("A print width must be zero or more."));
        }
        let colours = [
            &self.colour,
            &self.print_colour,
            &self.seen.colour,
            &self.cut.colour,
            &self.cut.print_colour,
        ];
        let is_colour = |c: &&String| {
            c.is_empty()
                || (c.len() == 7
                    && c.starts_with('#')
                    && c[1..].chars().all(|d| d.is_ascii_hexdigit()))
        };
        if !colours.iter().all(is_colour) {
            return Err(Error::new("A colour is written like #1a2b3c."));
        }
        Ok(())
    }

    /// Whether it changes nothing about the objects in a drawing.
    pub fn is_plain(&self) -> bool {
        self.seen == SeenOverride::default() && self.cut == CutOverride::default()
    }
}
