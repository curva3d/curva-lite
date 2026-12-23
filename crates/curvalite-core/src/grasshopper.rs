//! Styles that are made from a Grasshopper definition. The core keeps the data: the file itself, what the
//! wizard read from it, the values of the style and the values of each object. Rhino runs the definition
//! and makes the shape; the core only says which values to run it with.

use std::collections::BTreeMap;

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json};

use crate::member::Member;
use crate::model::Wall;
use crate::profile::MemberKind;
use crate::rebuild::round;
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
    /// The group of the file that it is in, to filter the parameters by.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub group: Option<String>,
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
    /// The group of the file that it is in.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub group: Option<String>,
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

/// What makes the hole that a door or window of a Grasshopper style cuts in its wall (description 46). Only doors and windows have one.
#[derive(Debug, Clone, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Hole {
    /// The box around all parts, with the middle of its bottom edge on the origin.
    #[default]
    Auto,
    /// An output of the definition, by its name, which is then no part of the object. The box around it is the hole. VisualARQ offers
    /// every output here, solids, curves and numbers alike; a number has no box, so the box is then that of [`Hole::Auto`].
    Output(String),
}

impl Hole {
    /// Whether it is the start value, which a file does not write.
    pub fn is_auto(&self) -> bool {
        *self == Hole::Auto
    }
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
    /// The curve input that gets the path of an object that runs along one, or its outline.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub path: Option<String>,
    /// The number input that gets the height of such an object.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub height: Option<String>,
    /// The number input that gets the thickness of a wall.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub thickness: Option<String>,
    /// The geometry.
    pub pieces: Vec<Piece>,
    /// The inputs.
    pub inputs: Vec<Input>,
    /// The number outputs.
    #[serde(default)]
    pub outputs: Vec<Output>,
    /// What cuts the hole in the wall, for a door or a window.
    #[serde(default, skip_serializing_if = "Hole::is_auto")]
    pub hole: Hole,
}

impl GrasshopperStyle {
    /// Whether it has what the published 0.1.3 does not know: an insert point of the file, or groups.
    pub(crate) fn is_newer(&self) -> bool {
        self.insert_point.is_some()
            || self.inputs.iter().any(|i| i.group.is_some())
            || self.outputs.iter().any(|o| o.group.is_some())
    }

    /// The pieces that are parts of the object: all but the one that was chosen as the hole.
    pub fn parts(&self) -> impl Iterator<Item = &Piece> {
        let hole = match &self.hole {
            Hole::Output(name) => Some(name),
            Hole::Auto => None,
        };
        self.pieces.iter().filter(move |p| Some(&p.name) != hole)
    }

    /// Whether its values can be used.
    pub fn check(&self) -> Result<()> {
        if self.file.is_empty() {
            return Err(Error::new("The style has no Grasshopper file."));
        }
        let takes_nothing = self.inputs.is_empty() && self.path.is_none();
        if takes_nothing || self.pieces.is_empty() && self.outputs.is_empty() {
            return Err(Error::new(
                "The definition needs at least one input and one output.",
            ));
        }
        if self.parts().next().is_some() && !self.parts().any(|p| p.preview) {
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
        for (name, what) in [(&self.height, "height"), (&self.thickness, "thickness")] {
            if let Some(name) = name
                && !self.input(name).is_some_and(|i| !i.kind.is_flag())
            {
                return Err(Error(format!(
                    "The input chosen for the {what} is not a number of the definition."
                )));
            }
        }
        if let Hole::Output(name) = &self.hole
            && !self.pieces.iter().any(|p| &p.name == name)
            && !self.outputs.iter().any(|o| &o.name == name)
        {
            return Err(Error::new(
                "The output chosen for the hole is not in the definition.",
            ));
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

/// The curves of a run, by the name of the input.
pub type Curves = BTreeMap<String, Vec<[f64; 3]>>;

/// What Rhino needs to run the definition for one object.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct Run {
    /// The same for the same file and values, so that equal objects share one run.
    pub key: String,
    /// The value of each input.
    pub values: BTreeMap<String, Value>,
    /// The points of the polyline that each curve input gets, in metres from the origin of the object. A closed one ends
    /// on its first point.
    #[serde(skip_serializing_if = "BTreeMap::is_empty")]
    pub curves: Curves,
    /// The values that are lengths, in metres. Rhino gives them to the definition in the unit of the document.
    #[serde(skip_serializing_if = "Vec::is_empty")]
    pub lengths: Vec<String>,
}

/// A hash that is the same on every computer.
fn fnv(bytes: &[u8], mut hash: u64) -> u64 {
    for byte in bytes {
        hash = (hash ^ u64::from(*byte)).wrapping_mul(0x0100_0000_01b3);
    }
    hash
}

/// An object of any kind whose style can be a Grasshopper style. The kind says where the definition and the values of its own are, and
/// what else it tells the definition; the rest of the work is the same for all kinds.
pub trait Programmed {
    /// The definition of its style, or `None` for a style that is not a Grasshopper style.
    fn definition(&self) -> Option<&GrasshopperStyle>;
    /// The values that the object has of its own.
    fn own_values(&self) -> &BTreeMap<String, Value>;
    /// The same, to change.
    fn own_values_mut(&mut self) -> &mut BTreeMap<String, Value>;
    /// What it tells the definition besides the inputs that anybody can set, such as the length of a beam.
    fn told(&self, _style: &GrasshopperStyle, _values: &mut BTreeMap<String, Value>) {}
    /// The curves that it gives the definition, such as its path.
    fn curves(&self, _style: &GrasshopperStyle, _curves: &mut Curves) {}
    /// The names of the values from [`Programmed::told`] that are lengths.
    fn lengths(&self, _style: &GrasshopperStyle) -> Vec<String> {
        Vec::new()
    }
}

impl Programmed for Member {
    fn definition(&self) -> Option<&GrasshopperStyle> {
        self.style.grasshopper.as_ref()
    }

    fn own_values(&self) -> &BTreeMap<String, Value> {
        &self.values
    }

    fn own_values_mut(&mut self) -> &mut BTreeMap<String, Value> {
        &mut self.values
    }

    fn told(&self, style: &GrasshopperStyle, values: &mut BTreeMap<String, Value>) {
        if self.kind == MemberKind::Beam && style.input(BEAM_LENGTH).is_some() {
            // The definition is told how long the beam is, in the unit of the document.
            values.insert(
                BEAM_LENGTH.to_owned(),
                Value::Number(self.length() / self.scale),
            );
        }
    }

    fn lengths(&self, style: &GrasshopperStyle) -> Vec<String> {
        let is_told = self.kind == MemberKind::Beam && style.input(BEAM_LENGTH).is_some();
        is_told
            .then(|| BEAM_LENGTH.to_owned())
            .into_iter()
            .collect()
    }
}

impl Member {
    /// How to run the definition of its style, or `None` for an object that Rhino does not make.
    pub fn run(&self) -> Option<Run> {
        run(self)
    }

    /// Whether its own values can be used.
    pub(crate) fn check_values(&self) -> Result<()> {
        check_values(self)
    }

    /// Drop the values that the style does not let an object have.
    pub(crate) fn keep_values(&mut self) {
        keep_values(self);
    }
}

/// How to run the definition of the style of an object, or `None` for an object that Rhino does not make.
pub fn run<T: Programmed>(object: &T) -> Option<Run> {
    let style = object.definition()?;
    Some(keyed(style, object, HostValues::default()))
}

/// Whether the own values of an object can be used.
pub fn check_values<T: Programmed>(object: &T) -> Result<()> {
    let style = object.definition();
    for (name, value) in object.own_values() {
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
pub(crate) fn keep_values<T: Programmed>(object: &mut T) {
    let style = object.definition().cloned();
    object.own_values_mut().retain(|name, value| {
        let input = style.as_ref().and_then(|s| s.input(name));
        input.is_some_and(|i| i.editable == EditableBy::Object && i.check_value(*value).is_ok())
    });
}

/// Give an object values of its own. A `null` takes the value back to the style's.
pub fn set_values<T: Programmed>(object: &mut T, values: &Map<String, Json>) -> Result<()> {
    let mut own = object.own_values().clone();
    for (name, value) in values {
        if value.is_null() {
            own.remove(name);
            continue;
        }
        let value: Value = serde_json::from_value(value.clone())
            .map_err(|e| Error(format!("“{name}” has an unusable value: {e}.")))?;
        own.insert(name.clone(), value);
    }
    let old = std::mem::replace(object.own_values_mut(), own);
    if let Err(error) = check_values(object) {
        *object.own_values_mut() = old;
        return Err(error);
    }
    Ok(())
}

/// The names that an input can have to read what the object stands in (description 46: by name, as VisualARQ does).
pub const HOST_THICKNESS: &str = "%<this.host.thickness>%";
/// The height of what the object stands in.
pub const HOST_HEIGHT: &str = "%<this.host.height>%";
/// The side that a door or window opens to: 0 for left, 1 for right. Which number VisualARQ gives which side is still to try.
pub const OPENING_SIDE: &str = "%<this.openingSide>%";

/// What an object stands in, in metres, and what of its own settings goes by name too. A value is only given to an input that has
/// its name, so a definition that does not ask for it runs the same everywhere. Nobody else sets an input of such a name, so the
/// lists of inputs leave it out.
#[derive(Debug, Clone, Copy, PartialEq, Default)]
pub struct HostValues {
    /// The thickness of the wall.
    pub thickness: Option<f64>,
    /// Its height.
    pub height: Option<f64>,
    /// The number of the side that the object opens to.
    pub opening_side: Option<f64>,
}

/// Like [`run`], with the values that go by name for the inputs that have the name. Without a host, the value of the file counts.
pub fn run_in<T: Programmed>(object: &T, host: HostValues) -> Option<Run> {
    let style = object.definition()?;
    Some(keyed(style, object, host))
}

fn keyed<T: Programmed>(style: &GrasshopperStyle, object: &T, host: HostValues) -> Run {
    let mut values = style.resolved(object.own_values());
    object.told(style, &mut values);
    let mut lengths = object.lengths(style);
    for (name, value, is_length) in [
        (HOST_THICKNESS, host.thickness, true),
        (HOST_HEIGHT, host.height, true),
        (OPENING_SIDE, host.opening_side, false),
    ] {
        if let (Some(value), Some(input)) = (value, style.input(name)) {
            let value = if input.kind.is_flag() {
                Value::Flag(value != 0.0)
            } else {
                if is_length {
                    lengths.push(name.to_owned());
                }
                Value::Number(value)
            };
            values.insert(name.to_owned(), value);
        }
    }
    let mut curves = Curves::new();
    object.curves(style, &mut curves);
    let text = serde_json::to_string(&values).unwrap_or_default();
    let mut hash = fnv(
        text.as_bytes(),
        fnv(style.file.as_bytes(), 0xcbf2_9ce4_8422_2325),
    );
    // What the definition makes is moved by the insert point, so another one is another shape.
    if let Some(point) = &style.insert_point {
        hash = fnv(point.as_bytes(), hash);
    }
    if !curves.is_empty() {
        let drawn = serde_json::to_string(&curves).unwrap_or_default();
        hash = fnv(drawn.as_bytes(), hash);
    }
    Run {
        key: format!("{hash:016x}"),
        values,
        curves,
        lengths,
    }
}

impl Programmed for Wall {
    fn definition(&self) -> Option<&GrasshopperStyle> {
        self.style.as_ref().and_then(|s| s.grasshopper.as_ref())
    }

    fn own_values(&self) -> &BTreeMap<String, Value> {
        &self.values
    }

    fn own_values_mut(&mut self) -> &mut BTreeMap<String, Value> {
        &mut self.values
    }

    fn told(&self, style: &GrasshopperStyle, values: &mut BTreeMap<String, Value>) {
        for (name, size) in [
            (&style.height, self.height()),
            (&style.thickness, self.thickness()),
        ] {
            if let (Some(name), Ok(size)) = (name, size) {
                values.insert(name.clone(), Value::Number(round(size)));
            }
        }
    }

    fn lengths(&self, style: &GrasshopperStyle) -> Vec<String> {
        [&style.height, &style.thickness]
            .into_iter()
            .flatten()
            .cloned()
            .collect()
    }

    /// The line in the middle of the wall, from its origin: its alignment puts it beside the drawn line.
    fn curves(&self, style: &GrasshopperStyle, curves: &mut Curves) {
        if let (Some(name), Ok(thickness)) = (&style.path, self.thickness()) {
            let middle = round(crate::rules::middle_of_wall(&self.settings, thickness));
            let ends = vec![[0.0, middle, 0.0], [round(self.length()), middle, 0.0]];
            curves.insert(name.clone(), ends);
        }
    }
}
