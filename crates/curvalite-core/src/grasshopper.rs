//! Styles that are made from a Grasshopper definition. The core keeps the data: the file itself, what the
//! wizard read from it, the values of the style and the values of each object. Rhino runs the definition
//! and makes the shape; the core only says which values to run it with.

use std::collections::BTreeMap;

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json};

use crate::member::Member;
use crate::profile::MemberKind;
use crate::{Error, Result};

/// The input of a beam style that gets the length of each beam.
pub const BEAM_LENGTH: &str = "Length";

/// A value of an input: a switch, or a number.
#[derive(Debug, Clone, Copy, PartialEq, Serialize, Deserialize)]
#[serde(untagged)]
pub enum Value {
    /// A boolean toggle.
    Flag(bool),
    /// A slider, a number or an integer.
    Number(f64),
}

/// What kind of input the file has. The first version reads only these.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum InputKind {
    /// A number slider.
    Slider,
    /// A boolean toggle.
    Toggle,
    /// A number parameter.
    Number,
    /// An integer parameter.
    Integer,
    /// A value list: the value is the number of the chosen item, from 0.
    List,
}

impl InputKind {
    fn is_flag(self) -> bool {
        self == InputKind::Toggle
    }
}

/// Who can change an input.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum EditableBy {
    /// Nobody: it is the value of the file.
    #[default]
    Definition,
    /// Each object has its own value, and the style's where it has none.
    Object,
    /// The style, for all its objects.
    Style,
}

/// An input of the definition.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Input {
    /// Its name in the file.
    pub name: String,
    /// What it is.
    pub kind: InputKind,
    /// Who can change it.
    #[serde(default)]
    pub editable: EditableBy,
    /// The value that the file has.
    pub default: Value,
    /// The value of the style, where it differs from the file's.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub value: Option<Value>,
    /// The lowest value of a slider.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub min: Option<f64>,
    /// The highest value of a slider.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub max: Option<f64>,
    /// The names of the items of a value list, in the order of the list.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub items: Vec<String>,
}

impl Input {
    /// The value of the style: its own, or the file's.
    pub fn of_style(&self) -> Value {
        self.value.unwrap_or(self.default)
    }

    fn check_value(&self, value: Value) -> Result<()> {
        let name = &self.name;
        match value {
            Value::Flag(_) if self.kind.is_flag() => Ok(()),
            Value::Number(n) if !self.kind.is_flag() => {
                let (low, high) = (self.min.unwrap_or(f64::MIN), self.max.unwrap_or(f64::MAX));
                if !n.is_finite() || n < low || n > high {
                    return Err(Error(format!("“{name}” has a value that it cannot have.")));
                }
                if matches!(self.kind, InputKind::Integer | InputKind::List) && n.fract() != 0.0 {
                    return Err(Error(format!("“{name}” needs a whole number.")));
                }
                if self.kind == InputKind::List && n >= self.items.len() as f64 {
                    return Err(Error(format!("“{name}” has no item {n}.")));
                }
                Ok(())
            }
            _ => Err(Error(format!("“{name}” has the wrong kind of value."))),
        }
    }
}

/// What an output number shows.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Output {
    /// Its name in the file.
    pub name: String,
    /// Whether the properties of each object show it, read only.
    #[serde(default)]
    pub shown: bool,
}

/// A piece of geometry that the definition makes, and where it shows.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Piece {
    /// Its name: that of the output in the file.
    pub name: String,
    /// Whether 3D views show it.
    #[serde(default = "yes")]
    pub model: bool,
    /// Whether plan views show it.
    #[serde(default)]
    pub plan: bool,
    /// Whether it shows while the object is put in place or moved.
    #[serde(default = "yes")]
    pub preview: bool,
}

fn yes() -> bool {
    true
}

/// The style's part that comes from a Grasshopper file.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct GrasshopperStyle {
    /// The name of the file it came from, to show.
    pub file_name: String,
    /// The file itself, as base64, so that the style comes along to another computer.
    pub file: String,
    /// The parameter that gives the insertion point, or `None` for the origin of the file.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub insert_point: Option<String>,
    /// The geometry.
    pub pieces: Vec<Piece>,
    /// The inputs.
    pub inputs: Vec<Input>,
    /// The number outputs.
    #[serde(default)]
    pub outputs: Vec<Output>,
}

impl GrasshopperStyle {
    /// Whether its values can be used.
    pub fn check(&self) -> Result<()> {
        if self.file.is_empty() {
            return Err(Error::new("The style has no Grasshopper file."));
        }
        if self.inputs.is_empty() || self.pieces.is_empty() && self.outputs.is_empty() {
            return Err(Error::new(
                "The definition needs at least one input and one output.",
            ));
        }
        if self.insert_point.is_some() {
            return Err(Error::new(
                "This version places a Grasshopper style at the origin of its file only.",
            ));
        }
        if !self.pieces.is_empty() && !self.pieces.iter().any(|p| p.preview) {
            return Err(Error::new("Tick at least one piece for Preview."));
        }
        let names = self.pieces.iter().map(|p| &p.name);
        let names = names.chain(self.inputs.iter().map(|i| &i.name));
        let mut seen = Vec::new();
        for name in names.chain(self.outputs.iter().map(|o| &o.name)) {
            if name.trim().is_empty() || seen.contains(&name) {
                return Err(Error::new(
                    "The parameters of a definition need names that differ.",
                ));
            }
            seen.push(name);
        }
        for input in &self.inputs {
            input.check_value(input.default)?;
            input.check_value(input.of_style())?;
        }
        Ok(())
    }

    pub(crate) fn input(&self, name: &str) -> Option<&Input> {
        self.inputs.iter().find(|i| i.name == name)
    }

    /// The value that each input has for an object that has these of its own.
    pub fn resolved(&self, own: &BTreeMap<String, Value>) -> BTreeMap<String, Value> {
        let value = |i: &Input| match i.editable {
            EditableBy::Definition => i.default,
            EditableBy::Style => i.of_style(),
            EditableBy::Object => own.get(&i.name).copied().unwrap_or_else(|| i.of_style()),
        };
        self.inputs
            .iter()
            .map(|i| (i.name.clone(), value(i)))
            .collect()
    }
}

/// What Rhino needs to run the definition for one object.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct Run {
    /// The same for the same file and values, so that equal objects share one run.
    pub key: String,
    /// The value of each input.
    pub values: BTreeMap<String, Value>,
}

/// A hash that is the same on every computer.
fn fnv(bytes: &[u8], mut hash: u64) -> u64 {
    for byte in bytes {
        hash = (hash ^ u64::from(*byte)).wrapping_mul(0x0100_0000_01b3);
    }
    hash
}

impl Member {
    /// How to run the definition of its style, or `None` for an object that Rhino does not make.
    pub fn run(&self) -> Option<Run> {
        let style = self.style.grasshopper.as_ref()?;
        let mut values = style.resolved(&self.values);
        if self.kind == MemberKind::Beam && style.input(BEAM_LENGTH).is_some() {
            // The definition is told how long the beam is, in the unit of the document.
            values.insert(
                BEAM_LENGTH.to_owned(),
                Value::Number(self.length() / self.scale),
            );
        }
        let text = serde_json::to_string(&values).unwrap_or_default();
        let hash = fnv(
            text.as_bytes(),
            fnv(style.file.as_bytes(), 0xcbf2_9ce4_8422_2325),
        );
        Some(Run {
            key: format!("{hash:016x}"),
            values,
        })
    }

    /// Whether its own values can be used.
    pub(crate) fn check_values(&self) -> Result<()> {
        let style = self.style.grasshopper.as_ref();
        for (name, value) in &self.values {
            let input = style.and_then(|s| s.input(name));
            let Some(input) = input.filter(|i| i.editable == EditableBy::Object) else {
                return Err(Error(format!(
                    "“{name}” is not a value that an object of this style can have."
                )));
            };
            input.check_value(*value)?;
        }
        Ok(())
    }

    /// Drop the values that the style does not let an object have.
    pub(crate) fn keep_values(&mut self) {
        let style = self.style.grasshopper.as_ref();
        self.values.retain(|name, value| {
            let input = style.and_then(|s| s.input(name));
            input.is_some_and(|i| i.editable == EditableBy::Object && i.check_value(*value).is_ok())
        });
    }
}

/// Give columns values of their own. A `null` takes the value back to the style's.
pub(crate) fn set_values(member: &mut Member, values: &Map<String, Json>) -> Result<()> {
    let mut own = member.values.clone();
    for (name, value) in values {
        if value.is_null() {
            own.remove(name);
            continue;
        }
        let value: Value = serde_json::from_value(value.clone())
            .map_err(|e| Error(format!("“{name}” has an unusable value: {e}.")))?;
        own.insert(name.clone(), value);
    }
    let old = std::mem::replace(&mut member.values, own);
    if let Err(error) = member.check_values() {
        member.values = old;
        return Err(error);
    }
    Ok(())
}
