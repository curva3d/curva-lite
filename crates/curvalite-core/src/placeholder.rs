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
    /// square and cubic metres in every file.
    Metres(f64),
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
            Value::Nothing => String::new(),
        }
    }
}

impl Format {
    /// Whether numbers can be written like this.
    pub(crate) fn check(&self) -> Result<()> {
        if self.decimals > MOST_DECIMALS {
            return Err(Error::new("Numbers cannot have so many decimals."));
        }
        check_scale(self.unit)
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
        match value(name) {
            Some(value) => all.push_str(&value.write(format)),
            None => all.push_str(&rest[start..start + OPENS.len() + end + CLOSES.len()]),
        }
        rest = &inside[end + CLOSES.len()..];
    }
    all.push_str(&rest.replace("\\n", "\n"));
    let lines = all.lines().map(str::trim);
    lines.filter(|l| !l.is_empty()).map(str::to_owned).collect()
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
