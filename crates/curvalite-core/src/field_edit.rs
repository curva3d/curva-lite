//! Edits of own fields: the values of one object, and the fields of the file with their values. Undo
//! is the object records as they were, as for every other edit.

use serde::{Deserialize, Serialize};

use crate::field_view;
use crate::fields::{self, FieldDef, FieldKind, FieldList, FieldValue, ObjectValues};
use crate::model::{Id, Model};
use crate::{Error, Result};

/// An edit of own fields.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(tag = "do", rename_all = "snake_case", deny_unknown_fields)]
pub enum FieldEdit {
    /// Replace the own values of one object. An empty value takes it away.
    SetValues {
        /// The object.
        id: Id,
        /// Its values, by field name.
        values: ObjectValues,
    },
    /// Add a field to the file.
    AddDocumentField {
        /// The field.
        field: FieldDef,
    },
    /// Change a field of the file. Its values on objects move with the name; a kind that does not fit
    /// the values of the objects is refused.
    EditDocumentField {
        /// The name it has.
        name: String,
        /// What it becomes.
        field: FieldDef,
    },
    /// Remove a field of the file and its values on every object.
    RemoveDocumentField {
        /// Its name.
        name: String,
    },
    /// Type a value of one object, in the units of the file: `unit` is how many of them are in a metre.
    /// Empty text takes the value away.
    TypeValue {
        /// The object.
        id: Id,
        /// The field.
        name: String,
        /// What was typed.
        text: String,
        /// Units of the file in a metre.
        unit: f64,
    },
    /// Type the starting value of a field of the file, in the units of the file. Empty takes it away.
    TypeDocumentValue {
        /// The field.
        name: String,
        /// What was typed.
        text: String,
        /// Units of the file in a metre.
        unit: f64,
    },
    /// Give a field of the file its starting value. Empty takes it away.
    SetDocumentValue {
        /// The field.
        name: String,
        /// The value, or `None`.
        value: Option<FieldValue>,
    },
}

/// Every object's own values, whatever its kind.
fn all_values_mut(model: &mut Model) -> Vec<&mut ObjectValues> {
    let mut all: Vec<&mut ObjectValues> = Vec::new();
    all.extend(model.walls.values_mut().map(|o| &mut o.fields));
    all.extend(model.doors.values_mut().map(|o| &mut o.fields));
    all.extend(model.slabs.values_mut().map(|o| &mut o.fields));
    all.extend(model.roofs.values_mut().map(|o| &mut o.fields));
    all.extend(model.members.values_mut().map(|o| &mut o.fields));
    all.extend(model.stairs.values_mut().map(|o| &mut o.fields));
    all.extend(model.railings.values_mut().map(|o| &mut o.fields));
    all.extend(model.curtain_walls.values_mut().map(|o| &mut o.fields));
    all.extend(model.spaces.values_mut().map(|o| &mut o.fields));
    all.extend(model.tags.values_mut().map(|o| &mut o.fields));
    all.extend(model.sections.values_mut().map(|o| &mut o.fields));
    all.extend(model.guides.values_mut().map(|o| &mut o.fields));
    all.extend(model.furniture.values_mut().map(|o| &mut o.fields));
    all
}

/// The own values of one object, whatever its kind.
pub(crate) fn values_mut(model: &mut Model, id: Id) -> Option<&mut ObjectValues> {
    macro_rules! find {
        ($($map:ident),*) => {
            $(if let Some(o) = model.$map.get_mut(&id) { return Some(&mut o.fields); })*
        };
    }
    find!(
        walls,
        doors,
        slabs,
        roofs,
        members,
        stairs,
        railings,
        curtain_walls,
        spaces,
        tags,
        sections,
        guides,
        furniture
    );
    None
}

/// The field of the file called `name`, with its kind, for a value to be checked against it.
fn document_field<'a>(model: &'a Model, name: &str) -> Result<&'a FieldDef> {
    model
        .document_fields
        .find(name)
        .ok_or_else(|| Error::new(format!("There is no field named \"{name}\" in the file")))
}

/// Apply one edit of own fields.
pub fn apply(model: &mut Model, edit: &FieldEdit) -> Result<()> {
    match edit {
        FieldEdit::SetValues { id, values } => set_values(model, *id, values),
        FieldEdit::AddDocumentField { field } => model.document_fields.add(field.clone()),
        FieldEdit::EditDocumentField { name, field } => edit_document_field(model, name, field),
        FieldEdit::RemoveDocumentField { name } => {
            // The fields of the file are taken out while the objects are changed: both are in the model.
            let mut document = std::mem::take(&mut model.document_fields);
            let result = {
                let mut objects = all_values_mut(model);
                document.remove(name, &mut objects)
            };
            model.document_fields = document;
            crate::field_strip::strip_style_values(model, name);
            result.map(|_| ())
        }
        FieldEdit::TypeValue {
            id,
            name,
            text,
            unit,
        } => type_value(model, *id, name, text, *unit),
        FieldEdit::TypeDocumentValue { name, text, unit } => {
            let kind = document_field(model, name)?.kind;
            let value = typed(kind, text, *unit)?;
            model.document_fields.set_value(name, value)
        }
        FieldEdit::SetDocumentValue { name, value } => {
            model.document_fields.set_value(name, value.clone())
        }
    }
}

fn set_values(model: &mut Model, id: Id, values: &ObjectValues) -> Result<()> {
    for (name, value) in values {
        let def = object_field(model, &id, name)?;
        if !fields::value_fits(def.kind, value) {
            return Err(Error::new(format!(
                "The value of \"{name}\" is not a {}",
                def.kind.label().to_lowercase()
            )));
        }
    }
    let target =
        values_mut(model, id).ok_or_else(|| Error::new("The object is not in the model."))?;
    *target = values.clone();
    Ok(())
}

fn edit_document_field(model: &mut Model, old: &str, field: &FieldDef) -> Result<()> {
    let old_name = document_field(model, old)?.name.clone();
    let renamed = !old_name.eq_ignore_ascii_case(&field.name);
    let kind_changed = field.kind
        != model
            .document_fields
            .find(old)
            .map_or(field.kind, |d| d.kind);
    if renamed || kind_changed {
        for values in all_values_mut(model) {
            if let Some(value) = values.remove(&old_name) {
                if fields::value_fits(field.kind, &value) {
                    values.insert(field.name.clone(), value);
                } else {
                    return Err(Error::new(format!(
                        "Some objects have a value of \"{old_name}\" that is not a {}",
                        field.kind.label().to_lowercase()
                    )));
                }
            }
        }
    }
    if renamed || kind_changed {
        crate::field_strip::rename_style_values(model, &old_name, field)?;
    }
    model.document_fields.edit(old, field.clone())
}

/// Brings the own values of objects that come from another file. Where the file has no field of that
/// name, the field is made from the source's. Returns the names that could not be brought, for the
/// message to the user.
pub(crate) fn adopt_into(
    model: &mut Model,
    source: &FieldList,
    objects: &mut [&mut ObjectValues],
) -> Vec<String> {
    let mut conflicts = Vec::new();
    for values in objects.iter_mut() {
        let (kept, report) = fields::adopt(source, &mut model.document_fields, values);
        **values = kept;
        for name in &report.conflicts {
            let note = format!(
                "The value of \"{name}\" was left out: this file has a field of that name that holds another kind of value."
            );
            if !model.field_notes.contains(&note) {
                model.field_notes.push(note);
            }
        }
        for name in &report.created {
            let note = format!(
                "The field \"{name}\" was made in this file, because the pasted objects have a value of it."
            );
            if !model.field_notes.contains(&note) {
                model.field_notes.push(note);
            }
        }
        for name in report.conflicts {
            if !conflicts.contains(&name) {
                conflicts.push(name);
            }
        }
    }
    conflicts
}

/// What was typed, read as a value of the kind, and in metres.
fn typed(kind: FieldKind, text: &str, per_metre: f64) -> Result<Option<FieldValue>> {
    let value = FieldValue::parse(kind, text)?;
    Ok(value.map(|v| field_view::to_metres(kind, v, per_metre)))
}

fn type_value(model: &mut Model, id: Id, name: &str, text: &str, per_metre: f64) -> Result<()> {
    let kind = object_field(model, &id, name)?.kind;
    let mut own = values_mut(model, id)
        .ok_or_else(|| Error::new("The object is not in the model."))?
        .clone();
    match typed(kind, text, per_metre)? {
        Some(value) => own.insert(name.to_string(), value),
        None => own.remove(name),
    };
    set_values(model, id, &own)
}

/// The field called `name` for one object: its style's, else the file's.
fn object_field<'a>(model: &'a Model, id: &Id, name: &str) -> Result<&'a FieldDef> {
    fields::definition(
        name,
        field_view::style_fields(model, id),
        &model.document_fields,
    )
    .ok_or_else(|| {
        Error::new(format!(
            "There is no field named \"{name}\" for this object"
        ))
    })
}
