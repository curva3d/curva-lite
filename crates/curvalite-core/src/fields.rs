//! Own fields: values of one's own, such as a fire rating or a price. A field is defined in one of three
//! places, the document, a style or an object. Its value is kept in the same place, and the nearest value
//! counts: object, then style, then document. Docs: `docs/behaviour/32-own-fields.md`.

use std::collections::BTreeMap;

use serde::{Deserialize, Serialize};

use crate::{Error, Result};

/// The category a field starts in when the user gives none.
pub const DEFAULT_CATEGORY: &str = "General";
/// The names that every object has from the start. A field cannot take them.
pub const RESERVED_NAMES: [&str; 2] = ["Name", "Description"];

/// The kinds of value a field can hold. The twelve of VisualARQ 3.2, as tried.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum FieldKind {
    /// Any text.
    Text,
    /// A whole number.
    Integer,
    /// A number.
    Number,
    /// A length, in metres.
    Length,
    /// An area, in square metres.
    Area,
    /// A volume, in cubic metres.
    Volume,
    /// An angle, in degrees.
    Angle,
    /// A scale, such as 50 for 1:50. Above zero.
    Scale,
    /// A ratio. Above zero.
    Ratio,
    /// A percentage.
    Percentage,
    /// Yes or no.
    Boolean,
    /// An amount of money.
    Currency,
}

impl FieldKind {
    /// Every kind, in the order the user sees them.
    pub const ALL: [FieldKind; 12] = [
        FieldKind::Text,
        FieldKind::Integer,
        FieldKind::Number,
        FieldKind::Length,
        FieldKind::Area,
        FieldKind::Volume,
        FieldKind::Angle,
        FieldKind::Scale,
        FieldKind::Ratio,
        FieldKind::Percentage,
        FieldKind::Boolean,
        FieldKind::Currency,
    ];

    /// The name the user sees.
    pub fn label(self) -> &'static str {
        match self {
            FieldKind::Text => "Text",
            FieldKind::Integer => "Integer",
            FieldKind::Number => "Number",
            FieldKind::Length => "Length",
            FieldKind::Area => "Area",
            FieldKind::Volume => "Volume",
            FieldKind::Angle => "Angle",
            FieldKind::Scale => "Scale",
            FieldKind::Ratio => "Ratio",
            FieldKind::Percentage => "Percentage",
            FieldKind::Boolean => "Yes or no",
            FieldKind::Currency => "Currency",
        }
    }

    /// Whether the values of this kind follow the units of the file.
    pub fn has_unit(self) -> bool {
        matches!(
            self,
            FieldKind::Length | FieldKind::Area | FieldKind::Volume
        )
    }
}

/// A value of a field. Lengths, areas and volumes are stored in metres, square metres and cubic metres,
/// whatever the units of the file.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(untagged)]
pub enum FieldValue {
    /// Text.
    Text(String),
    /// A whole number.
    Integer(i64),
    /// A number of any other kind.
    Number(f64),
    /// Yes or no.
    Boolean(bool),
}

impl FieldValue {
    /// Reads what the user typed as a value of this kind. Empty text gives `None`: the value is gone.
    pub fn parse(kind: FieldKind, input: &str) -> Result<Option<FieldValue>> {
        let text = input.trim();
        if text.is_empty() {
            return Ok(None);
        }
        let value = match kind {
            FieldKind::Text => FieldValue::Text(input.to_string()),
            FieldKind::Integer => FieldValue::Integer(
                text.parse::<i64>()
                    .map_err(|_| Error::new(format!("\"{text}\" is not a whole number")))?,
            ),
            FieldKind::Boolean => FieldValue::Boolean(parse_yes_no(text)?),
            _ => {
                let number = text
                    .parse::<f64>()
                    .ok()
                    .filter(|n| n.is_finite())
                    .ok_or_else(|| Error::new(format!("\"{text}\" is not a number")))?;
                check_number(kind, number)?;
                FieldValue::Number(number)
            }
        };
        Ok(Some(value))
    }
}

/// Yes or no, in the words a person types.
fn parse_yes_no(text: &str) -> Result<bool> {
    match text.to_ascii_lowercase().as_str() {
        "yes" | "y" | "true" | "1" => Ok(true),
        "no" | "n" | "false" | "0" => Ok(false),
        _ => Err(Error::new(format!("\"{text}\" is not yes or no"))),
    }
}

/// The ranges that a number of each kind can have.
fn check_number(kind: FieldKind, number: f64) -> Result<()> {
    let ok = match kind {
        FieldKind::Length | FieldKind::Area | FieldKind::Volume | FieldKind::Currency => {
            number >= 0.0
        }
        FieldKind::Scale | FieldKind::Ratio => number > 0.0,
        _ => true,
    };
    if ok {
        Ok(())
    } else {
        Err(Error::new(format!(
            "{number} is not a possible {}",
            kind.label().to_lowercase()
        )))
    }
}

/// A field: its name, where it shows, and what kind of value it holds.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct FieldDef {
    /// Name. Unique in its place, ignoring capitals.
    pub name: String,
    /// The heading below which it shows.
    #[serde(default = "default_category")]
    pub category: String,
    /// What kind of value it holds.
    pub kind: FieldKind,
    /// A note, shown as a tooltip.
    #[serde(default)]
    pub description: String,
    /// The kinds of object that have it, such as `wall`. Empty means all.
    #[serde(default)]
    pub objects: Vec<String>,
    /// The layers on which objects have it. Empty means all.
    #[serde(default)]
    pub layers: Vec<String>,
}

fn default_category() -> String {
    DEFAULT_CATEGORY.to_string()
}

impl FieldDef {
    /// A field with this name and kind, in the General heading, on every object and layer.
    pub fn new(name: &str, kind: FieldKind) -> FieldDef {
        FieldDef {
            name: name.trim().to_string(),
            category: default_category(),
            kind,
            description: String::new(),
            objects: Vec::new(),
            layers: Vec::new(),
        }
    }

    /// Whether an object of this kind, on this layer, has the field.
    pub fn fits(&self, object: &str, layer: &str) -> bool {
        let objects_ok = self.objects.is_empty() || self.objects.iter().any(|o| o == object);
        let layers_ok =
            layer.is_empty() || self.layers.is_empty() || self.layers.iter().any(|l| l == layer);
        objects_ok && layers_ok
    }
}

/// The values of one object, by field name. A value that is empty is not kept.
pub type ObjectValues = BTreeMap<String, FieldValue>;

/// The fields of one place (the document or a style) and their starting values.
#[derive(Debug, Clone, Default, PartialEq, Serialize, Deserialize)]
pub struct FieldList {
    /// The fields, in the order the user sees them.
    #[serde(default)]
    pub defs: Vec<FieldDef>,
    /// The values of the place, by field name.
    #[serde(default)]
    pub values: ObjectValues,
}

/// Whether `name` is allowed as a field name, and why not when it is not.
pub fn check_name(name: &str) -> Result<String> {
    let name = name.trim();
    if name.is_empty() {
        return Err(Error::new("A field needs a name"));
    }
    if RESERVED_NAMES.iter().any(|r| r.eq_ignore_ascii_case(name)) {
        return Err(Error::new(format!(
            "\"{name}\" is already a property of every object"
        )));
    }
    Ok(name.to_string())
}

fn same_name(a: &str, b: &str) -> bool {
    a.eq_ignore_ascii_case(b)
}

impl FieldList {
    /// Whether it has no fields and no values.
    pub fn is_empty(&self) -> bool {
        self.defs.is_empty() && self.values.is_empty()
    }

    /// Whether the fields can be used: names that are allowed and not taken twice, and values of the right kind
    /// where the field is here. A value of a field that is somewhere else is checked when it is shown.
    pub fn check(&self) -> Result<()> {
        for (i, def) in self.defs.iter().enumerate() {
            check_name(&def.name)?;
            if self.defs[..i].iter().any(|d| same_name(&d.name, &def.name)) {
                return Err(Error::new(format!(
                    "A field named \"{}\" already exists here",
                    def.name
                )));
            }
        }
        for (name, value) in &self.values {
            if let Some(def) = self.find(name)
                && !value_fits(def.kind, value)
            {
                return Err(Error::new(format!(
                    "The value of \"{name}\" is not a {}",
                    def.kind.label().to_lowercase()
                )));
            }
        }
        Ok(())
    }

    /// The field with this name, if this place has it.
    pub fn find(&self, name: &str) -> Option<&FieldDef> {
        self.defs.iter().find(|d| same_name(&d.name, name))
    }

    /// Adds a field. Its name must be new in this place.
    pub fn add(&mut self, mut def: FieldDef) -> Result<()> {
        def.name = check_name(&def.name)?;
        if self.find(&def.name).is_some() {
            return Err(Error::new(format!(
                "A field named \"{}\" already exists here",
                def.name
            )));
        }
        self.defs.push(def);
        Ok(())
    }

    /// Replaces the field called `old` with `def`. A new name must not be taken; the starting value moves with the name.
    pub fn edit(&mut self, old: &str, mut def: FieldDef) -> Result<()> {
        def.name = check_name(&def.name)?;
        let index = self
            .defs
            .iter()
            .position(|d| same_name(&d.name, old))
            .ok_or_else(|| Error::new(format!("There is no field named \"{old}\" here")))?;
        if self
            .defs
            .iter()
            .enumerate()
            .any(|(i, d)| i != index && same_name(&d.name, &def.name))
        {
            return Err(Error::new(format!(
                "A field named \"{}\" already exists here",
                def.name
            )));
        }
        if !same_name(old, &def.name)
            && let Some(value) = self.values.remove(&self.defs[index].name)
        {
            self.values.insert(def.name.clone(), value);
        }
        if let Some(value) = self.values.get(&def.name)
            && !value_fits(def.kind, value)
        {
            return Err(Error::new(format!(
                "The starting value of \"{}\" is not a {}",
                def.name,
                def.kind.label().to_lowercase()
            )));
        }
        self.defs[index] = def;
        Ok(())
    }

    /// Sets the starting value of this place. Empty removes it.
    pub fn set_value(&mut self, name: &str, value: Option<FieldValue>) -> Result<()> {
        let def = self
            .find(name)
            .ok_or_else(|| Error::new(format!("There is no field named \"{name}\" here")))?;
        let key = def.name.clone();
        match value {
            Some(v) if value_fits(def.kind, &v) => {
                self.values.insert(key, v);
            }
            Some(_) => {
                return Err(Error::new(format!(
                    "The value is not a {}",
                    def.kind.label().to_lowercase()
                )));
            }
            None => {
                self.values.remove(&key);
            }
        }
        Ok(())
    }

    /// Removes a field and its starting value. Returns how many objects in `objects` had a value of it,
    /// so the user can be asked first; those values are removed too.
    pub fn remove(&mut self, name: &str, objects: &mut [&mut ObjectValues]) -> Result<usize> {
        let index = self
            .defs
            .iter()
            .position(|d| same_name(&d.name, name))
            .ok_or_else(|| Error::new(format!("There is no field named \"{name}\" here")))?;
        let key = self.defs.remove(index).name;
        self.values.remove(&key);
        Ok(remove_from_objects(&key, objects))
    }
}

/// Whether a value suits a kind of field.
pub(crate) fn value_fits(kind: FieldKind, value: &FieldValue) -> bool {
    match (kind, value) {
        (FieldKind::Text, FieldValue::Text(_)) | (FieldKind::Boolean, FieldValue::Boolean(_)) => {
            true
        }
        (FieldKind::Integer, FieldValue::Integer(_)) => true,
        (FieldKind::Text | FieldKind::Boolean | FieldKind::Integer, _) => false,
        (_, FieldValue::Number(n)) => check_number(kind, *n).is_ok(),
        _ => false,
    }
}

/// Removes the value of `name` from each object. Returns how many had one.
pub fn remove_from_objects(name: &str, objects: &mut [&mut ObjectValues]) -> usize {
    objects.iter_mut().filter_map(|o| o.remove(name)).count()
}

/// How many of the objects have a value of `name`. Asked before a field is removed.
pub fn count_uses<'a>(name: &str, objects: impl IntoIterator<Item = &'a ObjectValues>) -> usize {
    objects.into_iter().filter(|o| o.contains_key(name)).count()
}

/// The definition of a field for an object: its style's, else the file's. The kind of its values comes from it.
pub fn definition<'a>(
    name: &str,
    style: Option<&'a FieldList>,
    document: &'a FieldList,
) -> Option<&'a FieldDef> {
    style
        .and_then(|s| s.find(name))
        .or_else(|| document.find(name))
}

fn value_of<'a>(values: &'a ObjectValues, name: &str) -> Option<&'a FieldValue> {
    values
        .iter()
        .find(|(k, _)| same_name(k, name))
        .map(|(_, v)| v)
}

/// The value that an object shows for a field: its own, then its style's, then the document's. Only a
/// field that fits the object and its layer counts. An empty own value gives back the style's. A style also
/// holds values of the fields of the file that are meant for its kind, and they count for all its objects.
pub fn resolve(
    name: &str,
    object: &str,
    layer: &str,
    own: &ObjectValues,
    style: Option<&FieldList>,
    document: &FieldList,
) -> Option<FieldValue> {
    let fits = |list: &FieldList| list.find(name).is_some_and(|d| d.fits(object, layer));
    let in_document = fits(document);
    let in_style = style.is_some_and(fits);
    if !in_document && !in_style {
        return None;
    }
    value_of(own, name)
        .or_else(|| style.and_then(|s| value_of(&s.values, name)))
        .or_else(|| {
            in_document
                .then(|| value_of(&document.values, name))
                .flatten()
        })
        .cloned()
}

/// A field as an object has it, for the texts that name it.
#[derive(Debug, Clone, PartialEq)]
pub struct Parameter {
    /// The field.
    pub def: FieldDef,
    /// What the object shows of it: its own value, else its style's, else the file's.
    pub shown: Option<FieldValue>,
    /// What its style has of it.
    pub of_style: Option<FieldValue>,
}

/// The fields that an object has, with their values. The layer is empty when it is not known: then fields
/// that are limited to layers still show.
pub fn parameters(
    kind: &str,
    layer: &str,
    own: &ObjectValues,
    style: Option<&FieldList>,
    document: &FieldList,
) -> Vec<Parameter> {
    let defs = style
        .into_iter()
        .flat_map(|s| &s.defs)
        .chain(&document.defs);
    let mut found: Vec<Parameter> = Vec::new();
    for def in defs.filter(|d| d.fits(kind, layer)) {
        if found.iter().any(|p| same_name(&p.def.name, &def.name)) {
            continue;
        }
        found.push(Parameter {
            def: def.clone(),
            shown: resolve(&def.name, kind, layer, own, style, document),
            of_style: style.and_then(|s| value_of(&s.values, &def.name).cloned()),
        });
    }
    found
}

/// What happened when an object was copied into another file.
#[derive(Debug, Clone, Default, PartialEq)]
pub struct Adoption {
    /// Fields of the document that were made in the other file.
    pub created: Vec<String>,
    /// Fields that the other file already has with another kind. Their values were left out.
    pub conflicts: Vec<String>,
}

/// Brings the values of a copied object into the other file. A field of the source document that is
/// missing there is made, unless one with that name and kind exists. Values of a field with another kind
/// there are dropped and named in the result. A value whose field the source does not list, such as one of
/// the object's style, stays unless the file has a field of that name that it does not fit.
pub fn adopt(
    source: &FieldList,
    target: &mut FieldList,
    values: &ObjectValues,
) -> (ObjectValues, Adoption) {
    let mut kept = ObjectValues::new();
    let mut report = Adoption::default();
    for (name, value) in values {
        let Some(def) = source.find(name) else {
            let fits = target.find(name).is_none_or(|d| value_fits(d.kind, value));
            if fits {
                kept.insert(name.clone(), value.clone());
            } else {
                report.conflicts.push(name.clone());
            }
            continue;
        };
        match target.find(name).map(|d| d.kind) {
            Some(kind) if kind == def.kind => {}
            Some(_) => {
                report.conflicts.push(name.clone());
                continue;
            }
            None => {
                let mut made = FieldDef::new(&def.name, def.kind);
                made.category = def.category.clone();
                made.description = def.description.clone();
                if target.add(made).is_ok() {
                    report.created.push(name.clone());
                }
            }
        }
        kept.insert(name.clone(), value.clone());
    }
    (kept, report)
}

#[cfg(test)]
mod tests {
    use super::*;

    fn number(n: f64) -> Option<FieldValue> {
        Some(FieldValue::Number(n))
    }

    #[test]
    fn every_kind_reads_what_is_typed() {
        assert_eq!(
            FieldValue::parse(FieldKind::Text, "  Oak ").unwrap(),
            Some(FieldValue::Text("  Oak ".into()))
        );
        assert_eq!(
            FieldValue::parse(FieldKind::Integer, "12").unwrap(),
            Some(FieldValue::Integer(12))
        );
        assert_eq!(
            FieldValue::parse(FieldKind::Length, "2.5").unwrap(),
            number(2.5)
        );
        assert_eq!(
            FieldValue::parse(FieldKind::Boolean, "Yes").unwrap(),
            Some(FieldValue::Boolean(true))
        );
        assert_eq!(
            FieldValue::parse(FieldKind::Boolean, "no").unwrap(),
            Some(FieldValue::Boolean(false))
        );
        assert_eq!(
            FieldValue::parse(FieldKind::Angle, "-30").unwrap(),
            number(-30.0)
        );
        assert_eq!(
            FieldValue::parse(FieldKind::Currency, "19.90").unwrap(),
            number(19.9)
        );
        assert_eq!(FieldKind::ALL.len(), 12);
    }

    #[test]
    fn bad_input_is_refused_in_words() {
        assert!(
            FieldValue::parse(FieldKind::Integer, "2.5")
                .unwrap_err()
                .0
                .contains("whole number")
        );
        assert!(
            FieldValue::parse(FieldKind::Boolean, "maybe")
                .unwrap_err()
                .0
                .contains("yes or no")
        );
        assert!(
            FieldValue::parse(FieldKind::Number, "abc")
                .unwrap_err()
                .0
                .contains("not a number")
        );
        assert!(FieldValue::parse(FieldKind::Number, "inf").is_err());
        assert!(FieldValue::parse(FieldKind::Area, "-1").is_err());
        assert!(FieldValue::parse(FieldKind::Scale, "0").is_err());
        assert_eq!(
            FieldValue::parse(FieldKind::Number, "  ").unwrap(),
            None,
            "empty text removes the value"
        );
    }

    #[test]
    fn names_are_checked() {
        assert!(check_name("  ").is_err());
        assert!(
            check_name("name")
                .unwrap_err()
                .0
                .contains("already a property")
        );
        assert_eq!(check_name(" Fire rating ").unwrap(), "Fire rating");
        let mut list = FieldList::default();
        list.add(FieldDef::new("Fire rating", FieldKind::Text))
            .unwrap();
        assert!(
            list.add(FieldDef::new("fire RATING", FieldKind::Number))
                .is_err(),
            "taken ignoring capitals"
        );
    }

    #[test]
    fn editing_a_name_moves_its_value_and_refuses_a_taken_one() {
        let mut list = FieldList::default();
        list.add(FieldDef::new("Price", FieldKind::Currency))
            .unwrap();
        list.add(FieldDef::new("Cost", FieldKind::Currency))
            .unwrap();
        list.set_value("Price", number(10.0)).unwrap();
        assert!(
            list.edit("Price", FieldDef::new("cost", FieldKind::Currency))
                .is_err()
        );
        list.edit("Price", FieldDef::new("Unit price", FieldKind::Currency))
            .unwrap();
        assert_eq!(list.values.get("Unit price"), number(10.0).as_ref());
        assert!(!list.values.contains_key("Price"));
    }

    #[test]
    fn an_edit_that_breaks_the_starting_value_is_refused() {
        let mut list = FieldList::default();
        list.add(FieldDef::new("Area", FieldKind::Number)).unwrap();
        list.set_value("Area", number(-4.0)).unwrap();
        assert!(
            list.edit("Area", FieldDef::new("Area", FieldKind::Area))
                .is_err()
        );
    }

    #[test]
    fn removing_a_field_removes_its_values_everywhere_and_says_how_many() {
        let mut document = FieldList::default();
        document
            .add(FieldDef::new("Supplier", FieldKind::Text))
            .unwrap();
        let mut a = ObjectValues::new();
        a.insert("Supplier".into(), FieldValue::Text("Acme".into()));
        let mut b = ObjectValues::new();
        let mut c = ObjectValues::new();
        c.insert("Supplier".into(), FieldValue::Text("Beta".into()));
        assert_eq!(count_uses("Supplier", [&a, &b, &c]), 2);
        let removed = document
            .remove("Supplier", &mut [&mut a, &mut b, &mut c])
            .unwrap();
        assert_eq!(removed, 2);
        assert!(a.is_empty() && c.is_empty());
        assert!(document.defs.is_empty());
    }

    #[test]
    fn the_nearest_value_counts() {
        let mut document = FieldList::default();
        document
            .add(FieldDef::new("Rating", FieldKind::Text))
            .unwrap();
        document
            .set_value("Rating", Some(FieldValue::Text("doc".into())))
            .unwrap();
        let mut style = FieldList::default();
        style.add(FieldDef::new("Rating", FieldKind::Text)).unwrap();
        style
            .set_value("Rating", Some(FieldValue::Text("style".into())))
            .unwrap();
        let mut own = ObjectValues::new();
        let text = |s: &str| Some(FieldValue::Text(s.into()));

        assert_eq!(
            resolve("Rating", "door", "A", &own, Some(&style), &document),
            text("style")
        );
        own.insert("Rating".into(), FieldValue::Text("own".into()));
        assert_eq!(
            resolve("Rating", "door", "A", &own, Some(&style), &document),
            text("own")
        );
        own.remove("Rating");
        assert_eq!(
            resolve("Rating", "door", "A", &own, Some(&style), &document),
            text("style"),
            "emptying gives back the style's"
        );
        assert_eq!(
            resolve("Rating", "door", "A", &own, None, &document),
            text("doc")
        );
        assert_eq!(resolve("Missing", "door", "A", &own, None, &document), None);
    }

    #[test]
    fn a_field_only_shows_on_the_kinds_and_layers_it_is_limited_to() {
        let mut document = FieldList::default();
        let mut def = FieldDef::new("Finish", FieldKind::Text);
        def.objects = vec!["slab".into()];
        def.layers = vec!["Floors".into()];
        document.add(def).unwrap();
        document
            .set_value("Finish", Some(FieldValue::Text("Oak".into())))
            .unwrap();
        let own = ObjectValues::new();
        assert!(resolve("Finish", "slab", "Floors", &own, None, &document).is_some());
        assert!(resolve("Finish", "wall", "Floors", &own, None, &document).is_none());
        assert!(resolve("Finish", "slab", "Walls", &own, None, &document).is_none());
    }

    #[test]
    fn a_copied_object_brings_its_values_and_makes_missing_fields() {
        let mut source = FieldList::default();
        source
            .add(FieldDef::new("Fire rating", FieldKind::Text))
            .unwrap();
        source
            .add(FieldDef::new("Price", FieldKind::Currency))
            .unwrap();
        let mut target = FieldList::default();
        target.add(FieldDef::new("price", FieldKind::Text)).unwrap();
        let mut values = ObjectValues::new();
        values.insert("Fire rating".into(), FieldValue::Text("EI60".into()));
        values.insert("Price".into(), number(5.0).unwrap());
        let (kept, report) = adopt(&source, &mut target, &values);
        assert_eq!(report.created, vec!["Fire rating".to_string()]);
        assert_eq!(report.conflicts, vec!["Price".to_string()]);
        assert_eq!(kept.len(), 1);
        assert!(target.find("Fire rating").is_some());
    }
}
