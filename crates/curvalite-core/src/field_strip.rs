//! The values that styles hold for a field of the file, which go when the field does.

use crate::fields::{self, FieldDef};
use crate::model::Model;
use crate::styles::{Style, Styled};
use crate::{Error, Result};

/// Whether the style holds a value for the field of the file called `name`. A field of the style's
/// own with that name is another field: its values stay.
fn holds<S: Style>(style: &S, name: &str) -> bool {
    let list = &style.attributes().fields;
    list.find(name).is_none() && list.values.keys().any(|k| k.eq_ignore_ascii_case(name))
}

/// Take the value out of a style. Returns whether it had one.
fn strip<S: Style>(style: &mut S, name: &str) -> bool {
    if !holds(style, name) {
        return false;
    }
    style
        .attributes_mut()
        .fields
        .values
        .retain(|k, _| !k.eq_ignore_ascii_case(name));
    true
}

fn strip_styles<S: Style>(styles: &mut [S], name: &str) -> usize {
    styles
        .iter_mut()
        .map(|s| strip(s, name))
        .filter(|had| *had)
        .count()
}

fn strip_objects<'a, O: Styled + 'a>(objects: impl Iterator<Item = &'a mut O>, name: &str) {
    for object in objects {
        let Ok(style) = object.own_style() else {
            continue;
        };
        if holds(style, name) {
            let mut style = style.clone();
            strip(&mut style, name);
            object.set_style(&style);
        }
    }
}

/// How many styles of the file hold a value of the field.
pub fn style_uses(model: &Model, name: &str) -> usize {
    model.styles.iter().filter(|s| holds(*s, name)).count()
        + model.slab_styles.iter().filter(|s| holds(*s, name)).count()
        + model.roof_styles.iter().filter(|s| holds(*s, name)).count()
        + model
            .column_styles
            .iter()
            .filter(|s| holds(*s, name))
            .count()
        + model.beam_styles.iter().filter(|s| holds(*s, name)).count()
        + model
            .window_styles
            .iter()
            .filter(|s| holds(*s, name))
            .count()
        + model
            .stair_styles
            .iter()
            .filter(|s| holds(*s, name))
            .count()
        + model
            .railing_styles
            .iter()
            .filter(|s| holds(*s, name))
            .count()
        + model
            .curtain_wall_styles
            .iter()
            .filter(|s| holds(*s, name))
            .count()
        + model
            .space_styles
            .iter()
            .filter(|s| holds(*s, name))
            .count()
        + model.tag_styles.iter().filter(|s| holds(*s, name)).count()
        + model
            .guide_styles
            .iter()
            .filter(|s| holds(*s, name))
            .count()
        + [
            model.door_styles.iter().filter(|s| holds(*s, name)).count(),
            model
                .opening_styles
                .iter()
                .filter(|s| holds(*s, name))
                .count(),
            model
                .furniture_styles
                .iter()
                .filter(|s| holds(*s, name))
                .count(),
            model
                .element_styles
                .iter()
                .filter(|s| holds(*s, name))
                .count(),
            model
                .annotation_styles
                .iter()
                .filter(|s| holds(*s, name))
                .count(),
            model
                .table_styles
                .iter()
                .filter(|s| holds(*s, name))
                .count(),
        ]
        .iter()
        .sum::<usize>()
}

/// Take the value of the field out of every style, also from the copy that each object keeps.
/// Returns how many styles of the file had one.
pub(crate) fn strip_style_values(model: &mut Model, name: &str) -> usize {
    let styles = strip_styles(&mut model.styles, name)
        + strip_styles(&mut model.slab_styles, name)
        + strip_styles(&mut model.roof_styles, name)
        + strip_styles(&mut model.column_styles, name)
        + strip_styles(&mut model.beam_styles, name)
        + strip_styles(&mut model.window_styles, name)
        + strip_styles(&mut model.stair_styles, name)
        + strip_styles(&mut model.railing_styles, name)
        + strip_styles(&mut model.curtain_wall_styles, name)
        + strip_styles(&mut model.space_styles, name)
        + strip_styles(&mut model.tag_styles, name)
        + strip_styles(&mut model.guide_styles, name)
        + strip_styles(&mut model.door_styles, name)
        + strip_styles(&mut model.opening_styles, name)
        + strip_styles(&mut model.furniture_styles, name)
        + strip_styles(&mut model.element_styles, name)
        + strip_styles(&mut model.annotation_styles, name)
        + strip_styles(&mut model.table_styles, name);
    strip_objects(model.walls.values_mut(), name);
    strip_objects(model.slabs.values_mut(), name);
    strip_objects(model.roofs.values_mut(), name);
    strip_objects(model.members.values_mut(), name);
    strip_objects(model.doors.values_mut(), name);
    strip_objects(model.stairs.values_mut(), name);
    strip_objects(model.railings.values_mut(), name);
    strip_objects(model.curtain_walls.values_mut(), name);
    strip_objects(model.spaces.values_mut(), name);
    strip_objects(model.tags.values_mut(), name);
    strip_objects(model.guides.values_mut(), name);
    strip_objects(model.furniture.values_mut(), name);
    styles
}

/// Give a value of a style the new name of its field, or refuse when it does not fit the new kind.
fn rename<S: Style>(style: &mut S, old: &str, field: &FieldDef) -> Result<()> {
    if !holds(style, old) {
        return Ok(());
    }
    let values = &mut style.attributes_mut().fields.values;
    let keys: Vec<String> = values
        .keys()
        .filter(|k| k.eq_ignore_ascii_case(old))
        .cloned()
        .collect();
    for key in keys {
        let Some(value) = values.remove(&key) else {
            continue;
        };
        if !fields::value_fits(field.kind, &value) {
            return Err(Error::new(format!(
                "Some styles have a value of \"{old}\" that is not a {}",
                field.kind.label().to_lowercase()
            )));
        }
        values.insert(field.name.clone(), value);
    }
    Ok(())
}

fn rename_in_styles<S: Style>(styles: &mut [S], old: &str, field: &FieldDef) -> Result<()> {
    styles.iter_mut().try_for_each(|s| rename(s, old, field))
}

fn rename_in_objects<'a, O: Styled + 'a>(
    objects: impl Iterator<Item = &'a mut O>,
    old: &str,
    field: &FieldDef,
) -> Result<()> {
    for object in objects {
        let Ok(style) = object.own_style() else {
            continue;
        };
        if holds(style, old) {
            let mut style = style.clone();
            rename(&mut style, old, field)?;
            object.set_style(&style);
        }
    }
    Ok(())
}

/// The values that styles hold for a field of the file follow it when it is renamed or gets another kind, in the
/// styles of the file and in the copy that each object keeps.
pub(crate) fn rename_style_values(model: &mut Model, old: &str, field: &FieldDef) -> Result<()> {
    rename_in_styles(&mut model.styles, old, field)?;
    rename_in_styles(&mut model.slab_styles, old, field)?;
    rename_in_styles(&mut model.roof_styles, old, field)?;
    rename_in_styles(&mut model.column_styles, old, field)?;
    rename_in_styles(&mut model.beam_styles, old, field)?;
    rename_in_styles(&mut model.window_styles, old, field)?;
    rename_in_styles(&mut model.stair_styles, old, field)?;
    rename_in_styles(&mut model.railing_styles, old, field)?;
    rename_in_styles(&mut model.curtain_wall_styles, old, field)?;
    rename_in_styles(&mut model.space_styles, old, field)?;
    rename_in_styles(&mut model.tag_styles, old, field)?;
    rename_in_styles(&mut model.guide_styles, old, field)?;
    rename_in_styles(&mut model.door_styles, old, field)?;
    rename_in_styles(&mut model.opening_styles, old, field)?;
    rename_in_styles(&mut model.furniture_styles, old, field)?;
    rename_in_styles(&mut model.element_styles, old, field)?;
    rename_in_styles(&mut model.annotation_styles, old, field)?;
    rename_in_styles(&mut model.table_styles, old, field)?;
    rename_in_objects(model.walls.values_mut(), old, field)?;
    rename_in_objects(model.slabs.values_mut(), old, field)?;
    rename_in_objects(model.roofs.values_mut(), old, field)?;
    rename_in_objects(model.members.values_mut(), old, field)?;
    rename_in_objects(model.doors.values_mut(), old, field)?;
    rename_in_objects(model.stairs.values_mut(), old, field)?;
    rename_in_objects(model.railings.values_mut(), old, field)?;
    rename_in_objects(model.curtain_walls.values_mut(), old, field)?;
    rename_in_objects(model.spaces.values_mut(), old, field)?;
    rename_in_objects(model.tags.values_mut(), old, field)?;
    rename_in_objects(model.guides.values_mut(), old, field)?;
    rename_in_objects(model.furniture.values_mut(), old, field)?;
    Ok(())
}
