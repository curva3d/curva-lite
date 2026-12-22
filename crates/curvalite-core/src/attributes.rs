//! How the objects of a style look: their layer, material, lines and section style. A style has these
//! attributes, and so has each of its parts, such as a layer of a wall or the frame of a window.
//! Only Rhino knows its layers and materials, so they are names here.

use std::collections::BTreeMap;

use serde::{Deserialize, Serialize};
use serde_json::Value;

use crate::fields::FieldList;
use crate::styles::Style;
use crate::{Error, Result};

/// The largest scale and width that can be given.
const MOST: f64 = 1e6;

/// The most isocurves that a face can have.
const MOST_ISOCURVES: u64 = 1000;

/// Something about how an object looks.
#[derive(Debug, Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Attribute {
    /// The Rhino layer it is on, by its full name.
    Layer,
    /// Whether it shows.
    Visible,
    /// The render material, by its name.
    Material,
    /// The colour in views, as `#rrggbb`.
    Colour,
    /// The line type, by its name.
    LineType,
    /// How many times larger the pattern of the line type is.
    LineTypeScale,
    /// The colour on paper, as `#rrggbb`.
    PrintColour,
    /// The width of the lines on paper, in millimetres.
    PrintWidth,
    /// The hatch and the outline where it is cut.
    SectionStyle,
    /// Rhino's thin lines on curved faces: off as it starts, or on with a density from 0 up.
    Isocurves,
}

/// Where the value of an attribute comes from.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Choice {
    /// What the user gave the object.
    ByObject,
    /// What the style says, for a part.
    ByParent,
    /// That of the layer it is on.
    ByLayer,
    /// That of the layer of the object, for a part that is on another one. Only an answer has it.
    ByObjectLayer,
    /// The colour of its material.
    ByMaterial,
    /// The colour in views, for that on paper.
    ByDisplay,
    /// That of the plane that cuts it.
    ByClippingPlane,
    /// It does not show.
    Hidden,
    /// The width that Rhino prints lines with when nothing says another one.
    Default,
    /// As thin as the printer can.
    Hairline,
    /// It does not print.
    NoPrint,
    /// A value of its own.
    Own(Value),
}

/// The hatch and the outline of what is cut. A colour that is missing is that of the object.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(default, deny_unknown_fields)]
pub struct SectionStyle {
    /// The name of a hatch pattern in Rhino, or empty for none.
    pub pattern: String,
    /// How many times larger the pattern is than it is by itself.
    pub scale: f64,
    /// How far it is turned, in degrees.
    pub rotation: f64,
    /// Its colour.
    pub colour: Option<String>,
    /// The colour behind it, or `None` for no fill.
    pub background: Option<String>,
    /// Whether the outline shows.
    pub outline: bool,
    /// The colour of the outline.
    pub outline_colour: Option<String>,
    /// The line type of the outline, by its name, or `None` for that of the object.
    pub outline_line_type: Option<String>,
    /// How many times wider the outline is than the lines of the object.
    pub outline_width: f64,
}

impl Default for SectionStyle {
    fn default() -> Self {
        SectionStyle {
            pattern: String::new(),
            scale: 1.0,
            rotation: 0.0,
            colour: None,
            background: None,
            outline: true,
            outline_colour: None,
            outline_line_type: None,
            outline_width: 1.0,
        }
    }
}

/// The attributes that a style or a part gives another source than it starts with.
pub type Attributes = BTreeMap<Attribute, Choice>;

/// The attributes of a style, and those of its parts by name. The layers of a wall or a slab have
/// theirs themselves.
#[derive(Debug, Clone, Default, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct StyleAttributes {
    /// Those of the whole object.
    #[serde(skip_serializing_if = "BTreeMap::is_empty")]
    pub own: Attributes,
    /// Those of its parts.
    #[serde(skip_serializing_if = "BTreeMap::is_empty")]
    pub parts: BTreeMap<String, Attributes>,
    /// The own fields of the style, and the values that its objects have of them and of the fields of the
    /// file. They are saved with the attributes, so that an older Curva Lite cannot drop them without a word.
    #[serde(skip_serializing_if = "FieldList::is_empty")]
    pub fields: FieldList,
}

impl StyleAttributes {
    /// Whether everything is as it starts.
    pub(crate) fn is_plain(&self) -> bool {
        self.own.is_empty() && self.parts.is_empty() && self.fields.is_empty()
    }
}

/// The attributes of an object or a part where nothing is left to look up in the style. What is
/// missing is that of the object.
pub type Look = BTreeMap<Attribute, Choice>;

/// How an object looks: by the name of each part that looks different, and without a name for the rest.
pub type Looks = BTreeMap<String, Look>;

/// The name of a layer of a wall or a slab as a part. Two layers can have one name of the user.
pub fn layer_part(index: usize) -> String {
    format!("Layer {}", index + 1)
}

impl Attribute {
    const ALL: [Attribute; 10] = [
        Attribute::Layer,
        Attribute::Visible,
        Attribute::Material,
        Attribute::Colour,
        Attribute::LineType,
        Attribute::LineTypeScale,
        Attribute::PrintColour,
        Attribute::PrintWidth,
        Attribute::SectionStyle,
        Attribute::Isocurves,
    ];

    /// Its name for the user.
    fn name(self) -> &'static str {
        match self {
            Attribute::Layer => "layer",
            Attribute::Visible => "visibility",
            Attribute::Material => "material",
            Attribute::Colour => "colour",
            Attribute::LineType => "line type",
            Attribute::LineTypeScale => "scale of the line type",
            Attribute::PrintColour => "print colour",
            Attribute::PrintWidth => "print width",
            Attribute::SectionStyle => "section style",
            Attribute::Isocurves => "isocurves",
        }
    }

    /// What a style or a part starts with.
    fn start(self, is_part: bool) -> Choice {
        if is_part && self != Attribute::Material {
            Choice::ByParent
        } else {
            Choice::ByObject
        }
    }

    /// Whether this can be chosen for it.
    fn allows(self, choice: &Choice, is_part: bool) -> bool {
        use Attribute::{Colour, Layer, Material, PrintColour, PrintWidth, SectionStyle, Visible};
        match choice {
            Choice::ByObject => true,
            Choice::ByParent => is_part,
            Choice::ByLayer => !matches!(
                self,
                Layer | Attribute::LineTypeScale | Attribute::Isocurves
            ),
            Choice::ByObjectLayer => false,
            Choice::ByMaterial => matches!(self, Colour | PrintColour),
            Choice::ByDisplay => self == PrintColour,
            Choice::ByClippingPlane => self == SectionStyle,
            Choice::Hidden => self == Visible,
            Choice::Default | Choice::Hairline | Choice::NoPrint => self == PrintWidth,
            Choice::Own(_) => self != Visible && (self != Material || choice.is_text()),
        }
    }

    fn check(self, choice: &Choice, is_part: bool) -> Result<()> {
        let is_usable = match (self, choice) {
            (Attribute::Colour | Attribute::PrintColour, Choice::Own(v)) => {
                v.as_str().is_some_and(is_colour)
            }
            (Attribute::LineTypeScale | Attribute::PrintWidth, Choice::Own(v)) => {
                v.as_f64().is_some_and(is_size)
            }
            (Attribute::Isocurves, Choice::Own(v)) => {
                v.as_u64().is_some_and(|n| n <= MOST_ISOCURVES)
            }
            (Attribute::SectionStyle, Choice::Own(v)) => {
                SectionStyle::deserialize(v).is_ok_and(|s| s.is_usable())
            }
            (_, Choice::Own(_)) => choice.is_text(),
            _ => true,
        };
        if is_usable && self.allows(choice, is_part) {
            return Ok(());
        }
        Err(Error(format!(
            "This value cannot be used for the {}.",
            self.name()
        )))
    }
}

impl Choice {
    fn is_text(&self) -> bool {
        matches!(self, Choice::Own(Value::String(text)) if !text.trim().is_empty())
    }
}

impl SectionStyle {
    fn is_usable(&self) -> bool {
        let colours = [&self.colour, &self.background, &self.outline_colour];
        is_size(self.scale)
            && is_size(self.outline_width)
            && self.rotation.abs() <= MOST
            && colours.into_iter().flatten().all(|c| is_colour(c))
    }
}

fn is_size(v: f64) -> bool {
    v > 0.0 && v <= MOST
}

/// Whether a text is a colour as `#rrggbb`.
pub(crate) fn is_colour(text: &str) -> bool {
    let digits = text.strip_prefix('#');
    digits.is_some_and(|d| d.len() == 6 && d.bytes().all(|b| b.is_ascii_hexdigit()))
}

/// Refuse attributes of a style that cannot be used. Spaces, tags, tables and guides are not cut and
/// have no material.
pub(crate) fn check<S: Style>(style: &S) -> Result<()> {
    style.attributes().fields.check()?;
    for (is_part, attributes) in style.all_attributes() {
        for (attribute, choice) in attributes {
            attribute.check(choice, is_part)?;
            let needs_body = matches!(attribute, Attribute::Material | Attribute::SectionStyle);
            if needs_body && !S::HAS_BODY {
                return Err(Error(format!(
                    "A {} has no {}.",
                    style.of(),
                    attribute.name()
                )));
            }
        }
    }
    Ok(())
}

/// Leave out what is as it starts, so that a style that is put back is the same as before.
pub(crate) fn tidy<S: Style>(style: &mut S) {
    for (is_part, attributes) in style.all_attributes_mut() {
        attributes.retain(|attribute, choice| *choice != attribute.start(is_part));
    }
    style
        .attributes_mut()
        .parts
        .retain(|_, attributes| !attributes.is_empty());
}

/// Whether a style gives nothing another look than its object has.
pub(crate) fn is_plain<S: Style>(style: &S) -> bool {
    !style.has_blocks()
        && style.attributes().fields.is_empty()
        && style.all_attributes().iter().all(|(_, a)| a.is_empty())
}

/// What a style says by itself.
fn look_of_style(own: &Attributes) -> Look {
    let mut look = own.clone();
    look.retain(|_, choice| *choice != Choice::ByObject);
    look
}

/// The look of a part of a style.
pub(crate) fn look_of_part(own: &Attributes, part: &Attributes) -> Look {
    let has_layer = matches!(part.get(&Attribute::Layer), Some(Choice::Own(_)));
    let resolve = |attribute: Attribute| {
        let start = attribute.start(true);
        let choice = part.get(&attribute).unwrap_or(&start);
        let choice = match choice {
            Choice::ByParent => match own.get(&attribute) {
                // The layer of the part is another one, and the style does not mean that.
                Some(Choice::ByLayer) if has_layer && attribute != Attribute::Visible => {
                    &Choice::ByObjectLayer
                }
                Some(of_style) => of_style,
                None => &Choice::ByObject,
            },
            own => own,
        };
        (*choice != Choice::ByObject).then(|| (attribute, choice.clone()))
    };
    Attribute::ALL.into_iter().filter_map(resolve).collect()
}

/// How the objects of a style look.
pub(crate) fn looks<S: Style>(style: &S) -> Looks {
    let StyleAttributes { own, parts, .. } = style.attributes();
    let whole = look_of_style(own);
    let named = parts
        .iter()
        .map(|(name, part)| (name.clone(), look_of_part(own, part)));
    let follower = style
        .follows_part()
        .filter(|(part, _)| !parts.contains_key(*part))
        .and_then(|(part, of)| Some((part.to_owned(), look_of_part(own, parts.get(of)?))));
    with_parts(whole, named.chain(follower))
}

/// The same for a style of layers. Layers that all look alike are one solid, so they have no names then.
pub(crate) fn looks_of_layers(own: &Attributes, layers: &[&Attributes]) -> Looks {
    let all = layers.iter().map(|part| look_of_part(own, part));
    if !is_split(own, layers) {
        let alike = all.into_iter().next().unwrap_or_default();
        return with_parts(alike, std::iter::empty());
    }
    let named = all.enumerate().map(|(i, look)| (layer_part(i), look));
    with_parts(look_of_style(own), named)
}

/// Whether layers look different, so that each needs a solid of its own.
pub(crate) fn is_split(own: &Attributes, layers: &[&Attributes]) -> bool {
    let mut all = layers.iter().map(|part| look_of_part(own, part));
    let first = all.next();
    all.any(|look| Some(look) != first)
}

/// The looks without the parts that look like the rest.
fn with_parts(whole: Look, parts: impl Iterator<Item = (String, Look)>) -> Looks {
    let mut looks: Looks = parts.filter(|(_, look)| *look != whole).collect();
    if !whole.is_empty() {
        looks.insert(String::new(), whole);
    }
    looks
}

/// Whether two objects look the same apart from their shape.
pub(crate) fn same_looks<S: Style>(old: Option<&S>, new: &S) -> bool {
    old.is_some_and(|old| old.looks() == new.looks())
}

/// The version of an object of a style: the newest for one whose attributes an older Curva Lite would
/// drop without a word.
pub(crate) fn version<S: Style>(style: &S, newest: u32, plain: u32) -> u32 {
    if is_plain(style) && !style.needs_newest() {
        plain
    } else {
        newest
    }
}

#[cfg(test)]
mod tests {
    use serde_json::json;

    use super::*;

    fn read(value: Value) -> Attributes {
        serde_json::from_value(value).unwrap()
    }

    #[test]
    fn a_part_looks_in_its_style_and_then_at_the_object() {
        let own = read(json!({ "colour": { "own": "#ff0000" }, "print_width": "by_layer" }));
        assert_eq!(
            look_of_part(&own, &Attributes::new()),
            read(json!({ "colour": { "own": "#ff0000" }, "print_width": "by_layer" }))
        );
        let part = read(json!({ "colour": "by_object", "layer": { "own": "Render" } }));
        assert_eq!(
            look_of_part(&own, &part),
            read(json!({ "layer": { "own": "Render" }, "print_width": "by_object_layer" }))
        );
    }

    /// The material of a style does not reach its parts, because they start "by object".
    #[test]
    fn the_material_of_a_part_starts_by_object() {
        let own = read(json!({ "material": { "own": "Brick" } }));
        assert!(look_of_part(&own, &Attributes::new()).is_empty());
        let part = read(json!({ "material": "by_parent" }));
        assert_eq!(look_of_part(&own, &part), own);
    }

    #[test]
    fn only_layers_that_look_different_are_solids_of_their_own() {
        let (plain, red) = (
            Attributes::new(),
            read(json!({ "colour": { "own": "#ff0000" } })),
        );
        assert!(!is_split(&plain, &[&plain, &plain]));
        assert!(!is_split(&plain, &[&red, &red]));
        assert!(!is_split(&red, &[&plain, &red]));
        assert!(is_split(&plain, &[&plain, &red]));
        let looks = looks_of_layers(&plain, &[&plain, &red]);
        assert_eq!(looks.keys().collect::<Vec<_>>(), ["Layer 2"]);
        assert_eq!(looks_of_layers(&plain, &[&red, &red])[""], red);
    }

    #[test]
    fn a_value_that_means_nothing_is_refused() {
        use Attribute::{Colour, Layer, LineTypeScale, Material, PrintColour, PrintWidth, Visible};
        let own = |v: Value| Choice::Own(v);
        for (attribute, choice, is_part) in [
            (Layer, Choice::ByLayer, false),
            (Layer, own(json!(" ")), false),
            (Colour, Choice::ByParent, false),
            (Colour, Choice::ByObjectLayer, true),
            (Colour, Choice::ByDisplay, false),
            (Colour, own(json!("red")), false),
            (PrintColour, Choice::Hairline, false),
            (Visible, own(json!("x")), false),
            (LineTypeScale, own(json!(0.0)), false),
            (LineTypeScale, Choice::ByLayer, false),
            (PrintWidth, own(json!(-1.0)), false),
            (Material, own(json!(3)), false),
            (
                Attribute::SectionStyle,
                own(json!({ "scale": -1.0 })),
                false,
            ),
        ] {
            assert!(
                attribute.check(&choice, is_part).is_err(),
                "{attribute:?} {choice:?}"
            );
        }
        for (attribute, choice, is_part) in [
            (Colour, Choice::ByParent, true),
            (PrintColour, Choice::ByDisplay, false),
            (PrintWidth, Choice::NoPrint, false),
            (Visible, Choice::Hidden, true),
            (
                Attribute::SectionStyle,
                own(json!({ "pattern": "Hatch1", "rotation": 45.0 })),
                false,
            ),
        ] {
            attribute.check(&choice, is_part).unwrap();
        }
    }
}
