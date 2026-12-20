//! The values that styles hold for a field of the file, which go when the field does.

use crate::model::Model;
use crate::styles::{Style, Styled};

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
}

/// Take the value of the field out of every style, also from the copy that each object keeps.
/// Returns how many styles of the file had one.
pub(crate) fn strip_style_values(model: &mut Model, name: &str) -> usize {
    let styles = strip_styles(&mut model.styles, name)
        + strip_styles(&mut model.slab_styles, name)
        + strip_styles(&mut model.column_styles, name)
        + strip_styles(&mut model.beam_styles, name)
        + strip_styles(&mut model.window_styles, name)
        + strip_styles(&mut model.stair_styles, name)
        + strip_styles(&mut model.railing_styles, name)
        + strip_styles(&mut model.curtain_wall_styles, name)
        + strip_styles(&mut model.space_styles, name)
        + strip_styles(&mut model.tag_styles, name)
        + strip_styles(&mut model.guide_styles, name);
    strip_objects(model.walls.values_mut(), name);
    strip_objects(model.slabs.values_mut(), name);
    strip_objects(model.members.values_mut(), name);
    strip_objects(model.doors.values_mut(), name);
    strip_objects(model.stairs.values_mut(), name);
    strip_objects(model.railings.values_mut(), name);
    strip_objects(model.curtain_walls.values_mut(), name);
    strip_objects(model.spaces.values_mut(), name);
    strip_objects(model.tags.values_mut(), name);
    strip_objects(model.guides.values_mut(), name);
    styles
}
