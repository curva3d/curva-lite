//! Scaling the sizes of styles, when the user changes the unit of a file and wants the styles to keep their numbers, not their real sizes.
//!
//! The core keeps every length in metres, so by itself a change of unit keeps the real size of every style. Scaling is for the other
//! choice, and it goes through the list of kinds (`style_kinds`): a number is a length when the name of its field ends with one of
//! [`LENGTHS`]. A new kind of style is scaled by naming its sizes in that way.

use serde_json::Value;

use crate::model::Model;
use crate::style_kinds;
use crate::{Error, Result};

/// The endings of the names of fields that are lengths.
pub const LENGTHS: [&str; 10] = [
    "thickness",
    "height",
    "width",
    "depth",
    "spacing",
    "size",
    "gap",
    "diameter",
    "projection",
    "rail",
];

/// Widths of printed lines. They are sizes on paper, so they never scale.
const ON_PAPER: [&str; 4] = [
    "cut_width",
    "beyond_width",
    "symbol_width",
    "dimension_width",
];

/// Make every length in a value this many times larger. Answers how many numbers changed.
pub(crate) fn scale_value(value: &mut Value, factor: f64) -> usize {
    match value {
        Value::Object(map) => map
            .iter_mut()
            // How things look has multipliers and sizes on paper, not lengths of the object.
            .filter(|(key, _)| key.as_str() != "attributes" && !ON_PAPER.contains(&key.as_str()))
            .map(|(key, inner)| match inner {
                Value::Number(n) if LENGTHS.iter().any(|l| key.ends_with(l)) => {
                    let scaled = n
                        .as_f64()
                        .map(|v| v * factor)
                        .and_then(serde_json::Number::from_f64);
                    scaled.map_or(0, |s| {
                        *inner = Value::Number(s);
                        1
                    })
                }
                // The corners of an own profile have no name that says they are lengths.
                other if key == "outer" || key == "holes" => scale_all(other, factor),
                other => scale_value(other, factor),
            })
            .sum(),
        Value::Array(all) => all.iter_mut().map(|v| scale_value(v, factor)).sum(),
        _ => 0,
    }
}

fn scale_all(value: &mut Value, factor: f64) -> usize {
    match value {
        Value::Number(n) => n
            .as_f64()
            .and_then(|v| serde_json::Number::from_f64(v * factor))
            .map_or(0, |s| {
                *value = Value::Number(s);
                1
            }),
        Value::Array(all) => all.iter_mut().map(|v| scale_all(v, factor)).sum(),
        _ => 0,
    }
}

/// Make the sizes of all styles this many times larger. Objects keep the style that they have in their own record, so they stay
/// as they are.
pub(crate) fn apply(model: &mut Model, factor: f64) -> Result<()> {
    if !(factor.is_finite() && factor > 0.0) {
        return Err(Error::new("The styles cannot be scaled by this number."));
    }
    for kind in style_kinds::kinds() {
        kind.scale(model, factor)?;
    }
    Ok(())
}
