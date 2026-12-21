//! Texts with values in them, such as `Area: %<area>% m²`: those of the labels of spaces and of tags.

use serde::{Deserialize, Serialize};

use crate::model::check_scale;
use crate::{Error, Result};

const OPENS: &str = "%<";
const CLOSES: &str = ">%";
/// What can stand before the name of a value, to say that it is one of the object.
const OF_ELEMENT: &str = "element.";
/// The most decimals that are written.
const MOST_DECIMALS: usize = 12;
const FEET_IN_METRE: f64 = 1.0 / 0.3048;
/// How many of these are in a foot: feet, inches, yards, miles, mils and microinches.
const IN_FOOT: [f64; 6] = [1.0, 12.0, 1.0 / 3.0, 1.0 / 5280.0, 12e3, 12e6];

/// How numbers are written in a file.
#[derive(Debug, Clone, Copy, PartialEq, Serialize, Deserialize)]
pub struct Format {
    /// The most decimals of a number.
    pub decimals: usize,
    /// How many of the file's units are in a metre.
    pub unit: f64,
}

impl Default for Format {
    fn default() -> Self {
        Format {
            decimals: 2,
            unit: 1.0,
        }
    }
}

/// A value that a text can have in it. Sizes are in metres.
#[derive(Debug, Clone, PartialEq)]
pub enum Value {
    /// A text.
    Text(String),
    /// A length, which is written in the file's unit.
    Length(f64),
    /// An area or a volume. Nobody measures a room in square millimetres, so these are written in
    /// square and cubic metres. A text that names the unit gets feet in a file in feet, inches or the like.
    Metres(f64),
    /// A number without a unit, such as a price or an angle.
    Plain(f64),
    /// It is known, but this object does not have it.
    Nothing,
}

impl Value {
    /// A text, or nothing when it is empty.
    pub(crate) fn text(text: &str) -> Value {
        Value::Text(text.trim().to_owned())
    }

    fn write(&self, format: &Format) -> String {
        match self {
            Value::Text(text) => text.clone(),
            Value::Length(v) => number(v * format.unit, format.decimals),
            // A file in millimetres often shows no decimals at all.
            Value::Metres(v) => number(*v, format.decimals.max(2)),
            Value::Plain(v) => number(*v, format.decimals),
            Value::Nothing => String::new(),
        }
    }
}

impl Format {
    /// Whether the file is in feet, inches or the like.
    fn is_in_feet(&self) -> bool {
        let in_foot = self.unit / FEET_IN_METRE;
        IN_FOOT.iter().any(|n| (in_foot / n - 1.0).abs() < 1e-6)
    }

    /// An area or a volume with the unit that the text names after it, and what of the text is left.
    /// The number and the unit change together, so that they never contradict each other. Without a
    /// unit there is nothing to change, and the number stays in metres.
    fn with_unit<'a>(&self, metres: f64, after: &'a str) -> Option<(String, &'a str)> {
        let unit = after.trim_start_matches(' ');
        let space = &after[..after.len() - unit.len()];
        let (is_feet, left) = match unit.strip_prefix("ft") {
            Some(left) => (true, left),
            None => (self.is_in_feet(), unit.strip_prefix('m')?),
        };
        let power = left.chars().next().filter(|c| ['²', '³'].contains(c))?;
        let (value, unit) = in_unit(metres, power == '³', is_feet);
        let number = number(value, self.decimals.max(2));
        Some((format!("{number}{space}{unit}"), &left[power.len_utf8()..]))
    }

    /// An area or a volume as a file in this unit shows it, with its unit.
    pub(crate) fn measure(&self, metres: f64, is_volume: bool) -> (f64, &'static str) {
        in_unit(metres, is_volume, self.is_in_feet())
    }

    /// Whether numbers can be written like this.
    pub(crate) fn check(&self) -> Result<()> {
        if self.decimals > MOST_DECIMALS {
            return Err(Error::new("Numbers cannot have so many decimals."));
        }
        check_scale(self.unit)
    }
}

/// An area or a volume in feet or in metres, with its unit.
fn in_unit(metres: f64, is_volume: bool, is_feet: bool) -> (f64, &'static str) {
    match (is_volume, is_feet) {
        (false, false) => (metres, "m²"),
        (true, false) => (metres, "m³"),
        (false, true) => (metres * FEET_IN_METRE.powi(2), "ft²"),
        (true, true) => (metres * FEET_IN_METRE.powi(3), "ft³"),
    }
}

/// A number without zeros at its end.
pub(crate) fn number(v: f64, decimals: usize) -> String {
    let text = format!("{v:.decimals$}");
    let text = match text.contains('.') {
        true => text.trim_end_matches('0').trim_end_matches('.'),
        false => &text,
    };
    if text == "-0" { "0" } else { text }.to_owned()
}

/// The lines of a text with its values in it. `\n` starts a new line. What `value` does not know stays
/// as it was typed, so that a typing mistake is easy to spot. A line without anything is left out.
pub(crate) fn fill(
    text: &str,
    format: &Format,
    value: impl Fn(&str) -> Option<Value>,
) -> Vec<String> {
    let mut rest = text;
    let mut all = String::new();
    while let Some(start) = rest.find(OPENS) {
        let inside = &rest[start + OPENS.len()..];
        let Some(end) = inside.find(CLOSES) else {
            break;
        };
        let name = inside[..end].trim();
        let name = name.strip_prefix(OF_ELEMENT).unwrap_or(name);
        // Only what was typed starts a new line, not what a user calls a room.
        all.push_str(&rest[..start].replace("\\n", "\n"));
        let after = &inside[end + CLOSES.len()..];
        let value = value(name);
        if let Some(Value::Metres(v)) = value
            && let Some((text, left)) = format.with_unit(v, after)
        {
            all.push_str(&text);
            rest = left;
            continue;
        }
        match value {
            Some(value) => all.push_str(&value.write(format)),
            None => all.push_str(&rest[start..start + OPENS.len() + end + CLOSES.len()]),
        }
        rest = after;
    }
    all.push_str(&rest.replace("\\n", "\n"));
    let lines = all.lines().map(str::trim);
    lines.filter(|l| !l.is_empty()).map(str::to_owned).collect()
}

/// The names of the values in a text, without `element.`, in the order in which they come.
pub(crate) fn names(text: &str) -> Vec<String> {
    let mut found = Vec::new();
    let mut rest = text;
    while let Some(start) = rest.find(OPENS) {
        let inside = &rest[start + OPENS.len()..];
        let Some(end) = inside.find(CLOSES) else {
            break;
        };
        let name = inside[..end].trim();
        found.push(name.strip_prefix(OF_ELEMENT).unwrap_or(name).to_owned());
        rest = &inside[end + CLOSES.len()..];
    }
    found
}

/// How a text names an own field: `parameters["Name"]` for the object's, `style.parameters["Name"]` for its style's.
/// Gives whether it is the style's, and the name.
pub(crate) fn parameter_name(name: &str) -> Option<(bool, &str)> {
    let (is_style, rest) = match name.strip_prefix("style.") {
        Some(rest) => (true, rest),
        None => (false, name),
    };
    let inside = rest.strip_prefix("parameters[")?.strip_suffix(']')?.trim();
    let inside = inside.strip_prefix('"')?.strip_suffix('"')?;
    Some((is_style, inside))
}

/// The value of an own field as a text writes it.
pub(crate) fn field_value(
    kind: crate::fields::FieldKind,
    value: &crate::fields::FieldValue,
) -> Value {
    use crate::fields::{FieldKind, FieldValue};
    match (kind, value) {
        (_, FieldValue::Text(t)) => Value::text(t),
        (_, FieldValue::Boolean(b)) => Value::Text(if *b { "Yes" } else { "No" }.into()),
        (_, FieldValue::Integer(i)) => Value::Plain(*i as f64),
        (FieldKind::Length, FieldValue::Number(n)) => Value::Length(*n),
        (FieldKind::Area | FieldKind::Volume, FieldValue::Number(n)) => Value::Metres(*n),
        (_, FieldValue::Number(n)) => Value::Plain(*n),
    }
}

/// What a text shows for `parameters["Name"]` or `style.parameters["Name"]`, from the fields of an object. Nothing
/// when the object has no such field or it is empty. `None` when the name is not of that form.
pub(crate) fn parameter_value(
    name: &str,
    parameters: &[crate::fields::Parameter],
) -> Option<Value> {
    let (is_style, field) = parameter_name(name)?;
    let found = parameters
        .iter()
        .find(|p| p.def.name.eq_ignore_ascii_case(field));
    let value = found.and_then(|p| {
        let v = if is_style { &p.of_style } else { &p.shown };
        v.as_ref().map(|v| field_value(p.def.kind, v))
    });
    Some(value.unwrap_or(Value::Nothing))
}

#[cfg(test)]
mod tests {
    use super::*;

    fn filled(text: &str, format: Format) -> String {
        let value = |name: &str| match name {
            "name" => Some(Value::text("Hall")),
            "area" => Some(Value::Metres(12.34567)),
            "height" => Some(Value::Length(2.5)),
            "width" => Some(Value::Nothing),
            _ => None,
        };
        fill(text, &format, value).join("|")
    }

    #[test]
    fn values_are_put_in() {
        let format = Format::default();
        assert_eq!(filled("Area: %<area>% m²", format), "Area: 12.35 m²");
        assert_eq!(filled("%<name>%%<height>%", format), "Hall2.5");
        assert_eq!(
            filled("%< element.name >%, %<element.width>%", format),
            "Hall,"
        );
        assert_eq!(filled("100%", format), "100%");
        assert_eq!(filled("", format), "");
    }

    #[test]
    fn areas_and_volumes_are_in_feet_in_a_file_in_feet() {
        for in_foot in [1.0, 12.0, 1.0 / 3.0] {
            let feet = Format {
                decimals: 2,
                unit: in_foot / 0.3048,
            };
            assert_eq!(filled("%<area>% m² x", feet), "132.89 ft² x");
            assert_eq!(filled("%<area>%m³", feet), "435.98ft³");
            assert_eq!(filled("%<area>% ft²", feet), "132.89 ft²");
            // Without a unit nobody could tell that the number is another one.
            assert_eq!(filled("%<area>% sq m, %<area>%", feet), "12.35 sq m, 12.35");
            assert_eq!(filled("%<area>% m, %<name>% m²", feet), "12.35 m, Hall m²");
        }
        let metric = Format::default();
        assert_eq!(filled("%<area>% ft²", metric), "132.89 ft²");
        assert_eq!(filled("%<area>% m³", metric), "12.35 m³");
    }

    #[test]
    fn what_is_not_known_stays_as_typed() {
        let format = Format::default();
        assert_eq!(filled("%<aera>% m²", format), "%<aera>% m²");
        assert_eq!(filled("%<element.x>%", format), "%<element.x>%");
        assert_eq!(filled("%<area m²", format), "%<area m²");
        assert_eq!(
            filled("%<a %<name>% >% %<name>%", format),
            "%<a %<name>% >% Hall"
        );
    }

    #[test]
    fn lines_start_where_the_user_says() {
        let format = Format::default();
        assert_eq!(filled("%<name>%\\n%<area>%", format), "Hall|12.35");
        assert_eq!(filled("%<width>%\\n%<name>%\nA", format), "Hall|A");
    }

    #[test]
    fn lengths_are_in_the_unit_of_the_file() {
        let format = Format {
            decimals: 0,
            unit: 1000.0,
        };
        assert_eq!(filled("%<height>% %<area>%", format), "2500 12.35");
        let exact = Format {
            decimals: 4,
            unit: 1.0,
        };
        assert_eq!(filled("%<height>% %<area>%", exact), "2.5 12.3457");
    }
}
