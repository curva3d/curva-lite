//! What the Properties panel and the styles window show of own fields: each field that fits an object, with
//! its value. Lengths, areas and volumes are given in the units of the file, as the user sees them.

use serde::Serialize;

use crate::fields::{self, FieldDef, FieldKind, FieldList, FieldValue, ObjectValues};
use crate::model::{DoorKind, Id, Model};
use crate::{Error, Result};

/// One field, as a line of the panel.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct Line {
    /// The field.
    #[serde(flatten)]
    pub def: FieldDef,
    /// The value the object has of it itself, if any.
    pub own: Option<FieldValue>,
    /// The value the object shows: its own, else its style's, else the file's. In the units of the file.
    pub shown: Option<FieldValue>,
    /// How many objects have a value of their own. Only given for the fields of the file.
    pub uses: usize,
    /// How many styles hold a value of it. Only given for the fields of the file.
    pub style_uses: usize,
}

/// The kind of object as the fields name it: a door, an opening, a window, a wall and so on.
pub fn object_kind(model: &Model, id: &Id) -> Option<&'static str> {
    if let Some(door) = model.doors.get(id) {
        return Some(match door.kind {
            DoorKind::Door => "door",
            DoorKind::Opening => "opening",
            DoorKind::Window => "window",
        });
    }
    if let Some(member) = model.members.get(id) {
        return Some(if member.end.is_none() {
            "column"
        } else {
            "beam"
        });
    }
    if let Some(object) = model.furniture.get(id) {
        return Some(object.kind.name());
    }
    let kinds: [(&'static str, bool); 10] = [
        ("wall", model.walls.contains_key(id)),
        ("slab", model.slabs.contains_key(id)),
        ("roof", model.roofs.contains_key(id)),
        ("stair", model.stairs.contains_key(id)),
        ("railing", model.railings.contains_key(id)),
        ("curtain wall", model.curtain_walls.contains_key(id)),
        ("space", model.spaces.contains_key(id)),
        ("tag", model.tags.contains_key(id)),
        ("section line", model.sections.contains_key(id)),
        ("guide", model.guides.contains_key(id)),
    ];
    kinds
        .into_iter()
        .find(|(_, here)| *here)
        .map(|(kind, _)| kind)
}

/// How many file units there are in one unit of this kind, for a file whose unit has `per_metre` units
/// in a metre. A length has `per_metre`, an area its square and a volume its cube.
fn factor(kind: FieldKind, per_metre: f64) -> f64 {
    match kind {
        FieldKind::Length => per_metre,
        FieldKind::Area => per_metre * per_metre,
        FieldKind::Volume => per_metre * per_metre * per_metre,
        _ => 1.0,
    }
}

/// A value in the units of the file.
pub fn in_file_units(kind: FieldKind, value: &FieldValue, per_metre: f64) -> FieldValue {
    match value {
        FieldValue::Number(n) => FieldValue::Number(n * factor(kind, per_metre)),
        other => other.clone(),
    }
}

/// A value the user typed in the units of the file, as metres for the model.
pub fn to_metres(kind: FieldKind, value: FieldValue, per_metre: f64) -> FieldValue {
    match value {
        FieldValue::Number(n) => FieldValue::Number(n / factor(kind, per_metre)),
        other => other,
    }
}

/// The lines of the file's own fields, with its starting values.
pub fn document_lines(model: &Model, per_metre: f64) -> Vec<Line> {
    model
        .document_fields
        .defs
        .iter()
        .map(|def| {
            let value = model
                .document_fields
                .values
                .get(&def.name)
                .map(|v| in_file_units(def.kind, v, per_metre));
            Line {
                def: def.clone(),
                own: value.clone(),
                shown: value,
                uses: uses_of(model, &def.name),
                style_uses: crate::field_strip::style_uses(model, &def.name),
            }
        })
        .collect()
}

/// The lines of one object: every field that fits its kind and layer, with the value it shows. The layer
/// is the name of the Rhino layer the object is on, which only Rhino knows.
pub fn object_lines(model: &Model, id: &Id, layer: &str, per_metre: f64) -> Result<Vec<Line>> {
    let kind =
        object_kind(model, id).ok_or_else(|| Error::new("The object is not in the model."))?;
    let own: &ObjectValues =
        own_values(model, id).ok_or_else(|| Error::new("The object is not in the model."))?;
    Ok(lines_of(
        model,
        kind,
        layer,
        own,
        style_fields(model, id),
        per_metre,
    ))
}

/// The lines of a plain Rhino object, which Curva Lite does not hold: the fields of the file that fit "rhino object"
/// and the layer, with the values the object keeps itself (in metres and so on).
pub fn plain_lines(model: &Model, layer: &str, own: &ObjectValues, per_metre: f64) -> Vec<Line> {
    lines_of(model, PLAIN_KIND, layer, own, None, per_metre)
}

fn lines_of(
    model: &Model,
    kind: &str,
    layer: &str,
    own: &ObjectValues,
    style: Option<&FieldList>,
    per_metre: f64,
) -> Vec<Line> {
    let defs = style
        .into_iter()
        .flat_map(|s| &s.defs)
        .chain(&model.document_fields.defs);
    let mut lines: Vec<Line> = Vec::new();
    for def in defs.filter(|d| d.fits(kind, layer)) {
        // The field of the style hides one of the file with the same name.
        if lines
            .iter()
            .any(|l| l.def.name.eq_ignore_ascii_case(&def.name))
        {
            continue;
        }
        let shown = fields::resolve(&def.name, kind, layer, own, style, &model.document_fields);
        lines.push(Line {
            def: def.clone(),
            own: value_in(own, &def.name).map(|v| in_file_units(def.kind, v, per_metre)),
            shown: shown.map(|v| in_file_units(def.kind, &v, per_metre)),
            uses: 0,
            style_uses: 0,
        });
    }
    lines
}

pub(crate) fn own_values<'a>(model: &'a Model, id: &Id) -> Option<&'a ObjectValues> {
    macro_rules! find {
        ($($map:ident),*) => {
            $(if let Some(o) = model.$map.get(id) { return Some(&o.fields); })*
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

/// The own fields of the style that an object has, with their values. Objects without a style of their own, such as a
/// door or an opening, have none.
pub fn style_fields<'a>(model: &'a Model, id: &Id) -> Option<&'a FieldList> {
    use crate::styles::{Style, Styled};
    macro_rules! find {
        ($($map:ident),*) => {
            $(if let Some(o) = model.$map.get(id) {
                return o.own_style().ok().map(|s| &s.attributes().fields);
            })*
        };
    }
    if let Some(door) = model.doors.get(id) {
        return door.style.as_ref().map(|s| &s.attributes().fields);
    }
    if let Some(section) = model.sections.get(id) {
        return Some(&section.style.fields);
    }
    if let Some(o) = model.furniture.get(id) {
        return Some(&o.style.attributes().fields);
    }
    find!(
        walls,
        slabs,
        roofs,
        members,
        stairs,
        railings,
        curtain_walls,
        spaces,
        tags,
        guides
    );
    None
}

/// The value an object shows for a field, in metres and so on, as the model keeps it. The layer is that of
/// the Rhino object, or empty when it is not known: then a field limited to layers does not show.
pub fn shown_value(model: &Model, id: &Id, layer: &str, name: &str) -> Option<FieldValue> {
    let kind = object_kind(model, id)?;
    let own = own_values(model, id)?;
    fields::resolve(
        name,
        kind,
        layer,
        own,
        style_fields(model, id),
        &model.document_fields,
    )
}

fn value_in<'a>(values: &'a ObjectValues, name: &str) -> Option<&'a FieldValue> {
    values
        .iter()
        .find(|(k, _)| k.eq_ignore_ascii_case(name))
        .map(|(_, v)| v)
}

/// The own fields of an object with their values, for texts. The layer is the one the caller told; where it is not
/// known, a field limited to layers still shows.
pub fn parameters_of(model: &Model, id: &Id) -> Vec<fields::Parameter> {
    let (Some(kind), Some(own)) = (object_kind(model, id), own_values(model, id)) else {
        return Vec::new();
    };
    let layer = model.object_layers.get(id).map_or("", String::as_str);
    fields::parameters(
        kind,
        layer,
        own,
        style_fields(model, id),
        &model.document_fields,
    )
}

/// The kind that stands for the plain Rhino objects: points, curves, surfaces, solids, meshes and blocks.
pub const PLAIN_KIND: &str = "rhino object";

/// The kinds of object that fields can be limited to, as the user sees them.
pub const OBJECT_KINDS: [&str; 21] = [
    "wall",
    "door",
    "opening",
    "window",
    "slab",
    "roof",
    "column",
    "beam",
    "stair",
    "railing",
    "curtain wall",
    "space",
    "tag",
    "section line",
    "guide",
    "furniture",
    "element",
    "annotation",
    "plan drawing",
    "section drawing",
    PLAIN_KIND,
];

/// How many objects have an own value of the field `name`. Asked before the field is removed.
pub fn uses_of(model: &Model, name: &str) -> usize {
    macro_rules! count {
        ($($map:ident),*) => {
            0 $(+ model.$map.values().filter(|o| o.fields.keys().any(|k| k.eq_ignore_ascii_case(name))).count())*
        };
    }
    count!(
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
    )
}
