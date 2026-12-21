//! Styles of opening elevations: the colours and print widths of the lines of the drawing, and the height of the letters
//! of its sizes. A drawing keeps the name of its style; the drawings themselves are not in the model, so no style is
//! ever "in use" by a drawing that the core can see.

use std::sync::LazyLock;

use serde::{Deserialize, Serialize};

use crate::attributes::{self, StyleAttributes};
use crate::edit::Edit;
use crate::model::{Model, check_place, check_size};
use crate::opening_drawing::LineKind;
use crate::styles::{self, Style, Styled, check_name};
use crate::{Error, Result};

/// The style that every file has, and that a drawing without a style of its own takes.
pub const ELEVATION_STYLE: &str = "Standard";

/// The newest version of a saved list that can be read.
const VERSION: u32 = 1;

/// The thickest line, in millimetres on paper.
const THICKEST: f64 = 5.0;

/// A style of opening elevations.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct ElevationStyle {
    /// Name. No other style of opening elevations in the file has it.
    pub name: String,
    /// The height of the letters of the sizes.
    pub text_height: f64,
    /// The colour, `#rrggbb`, of the outside of the frame, or nothing for the colour of the layer.
    pub cut_colour: String,
    /// The same for the edges inside it.
    pub beyond_colour: String,
    /// The same for the signs that show how a leaf opens.
    pub symbol_colour: String,
    /// The same for the lines of the sizes.
    pub dimension_colour: String,
    /// The print width of the outside of the frame, in millimetres. 0 is the usual width of such a line.
    pub cut_width: f64,
    /// The same for the edges inside it.
    pub beyond_width: f64,
    /// The same for the signs that show how a leaf opens.
    pub symbol_width: f64,
    /// The same for the lines of the sizes.
    pub dimension_width: f64,
    /// How its drawings look as objects.
    #[serde(default, skip_serializing_if = "StyleAttributes::is_plain")]
    pub attributes: StyleAttributes,
}

impl Default for ElevationStyle {
    fn default() -> Self {
        ElevationStyle {
            name: ELEVATION_STYLE.into(),
            text_height: 0.1,
            cut_colour: String::new(),
            beyond_colour: String::new(),
            symbol_colour: String::new(),
            dimension_colour: String::new(),
            cut_width: 0.0,
            beyond_width: 0.0,
            symbol_width: 0.0,
            dimension_width: 0.0,
            attributes: StyleAttributes::default(),
        }
    }
}

static STARTING: LazyLock<[ElevationStyle; 2]> = LazyLock::new(|| {
    [
        ElevationStyle::default(),
        ElevationStyle {
            name: "Large text".into(),
            text_height: 0.15,
            ..ElevationStyle::default()
        },
    ]
});

/// The styles that a new file has.
pub fn starting_elevation_styles() -> &'static [ElevationStyle] {
    &*STARTING
}

impl ElevationStyle {
    /// The colour and width that a kind of line gets, each `None` for the usual one.
    pub(crate) fn of_line(&self, kind: LineKind) -> (Option<String>, Option<f64>) {
        let (colour, width) = match kind {
            LineKind::Cut => (&self.cut_colour, self.cut_width),
            LineKind::Beyond => (&self.beyond_colour, self.beyond_width),
            LineKind::Symbol => (&self.symbol_colour, self.symbol_width),
            LineKind::Dimension => (&self.dimension_colour, self.dimension_width),
        };
        let colour = Some(colour.clone()).filter(|c| !c.is_empty());
        (colour, Some(width).filter(|w| *w > 0.0))
    }
}

fn is_colour(text: &str) -> bool {
    text.is_empty()
        || (text.len() == 7
            && text.starts_with('#')
            && text[1..].chars().all(|c| c.is_ascii_hexdigit()))
}

impl Style for ElevationStyle {
    const VERSION: u32 = VERSION;
    const PLAIN: u32 = VERSION;
    const HAS_BODY: bool = false;
    const PART: &'static str = "lines and letters";

    fn of(&self) -> &'static str {
        "opening elevation"
    }

    fn starting_like(&self) -> &'static [ElevationStyle] {
        starting_elevation_styles()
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

    fn check(&self) -> Result<()> {
        check_name(&self.name)?;
        attributes::check(self)?;
        check_size("The height of the letters", Some(self.text_height))?;
        check_place(&[self.text_height * 100.0])?;
        let widths = [
            ("outer", self.cut_width),
            ("inner", self.beyond_width),
            ("sign", self.symbol_width),
            ("size", self.dimension_width),
        ];
        for (what, width) in widths {
            if !width.is_finite() || !(0.0..=THICKEST).contains(&width) {
                return Err(Error(format!(
                    "The print width of the {what} lines must be between 0 and {THICKEST} mm."
                )));
            }
        }
        let colours = [
            &self.cut_colour,
            &self.beyond_colour,
            &self.symbol_colour,
            &self.dimension_colour,
        ];
        if !colours.iter().all(|c| is_colour(c)) {
            return Err(Error::new("A colour is written like #1a2b3c."));
        }
        Ok(())
    }
}

/// What would use a style of opening elevations. Drawings are not in the model, so nothing does.
pub(crate) struct NoUser;

impl Styled for NoUser {
    type Style = ElevationStyle;

    fn style_name(&self) -> &str {
        ""
    }

    fn own_style(&self) -> Result<&ElevationStyle> {
        Err(Error::new("A drawing is not in the model."))
    }

    fn set_style(&mut self, _: &ElevationStyle) {}
}

/// Apply an edit of the styles of opening elevations.
pub(crate) fn apply(model: &mut Model, edit: &Edit) -> Result<()> {
    let known = &mut model.opening_elevation_styles;
    match edit {
        Edit::AddOpeningElevationStyle { style } => styles::add(known, style),
        Edit::ChangeOpeningElevationStyle { name, style } => {
            styles::change(known, std::iter::empty::<&mut NoUser>(), name, style)
        }
        Edit::DeleteOpeningElevationStyle { name } => {
            styles::delete(known, std::iter::empty::<&NoUser>(), name)
        }
        _ => Ok(()),
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn colours_and_widths_are_checked() {
        let mut style = ElevationStyle::default();
        assert!(style.check().is_ok());
        style.cut_colour = "red".into();
        assert!(style.check().is_err());
        style.cut_colour = "#aa00ff".into();
        style.dimension_width = 9.0;
        assert!(style.check().is_err());
    }

    #[test]
    fn a_line_has_the_colour_and_width_of_its_kind() {
        let style = ElevationStyle {
            symbol_colour: "#ff0000".into(),
            symbol_width: 0.35,
            ..ElevationStyle::default()
        };
        assert_eq!(
            style.of_line(LineKind::Symbol),
            (Some("#ff0000".into()), Some(0.35))
        );
        assert_eq!(style.of_line(LineKind::Cut), (None, None));
    }
}
