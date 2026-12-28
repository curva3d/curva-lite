//! What a tag can show of each kind of object.

use crate::leaf_place::LeafPlace;
use crate::model::{Door, DoorKind, Id, Model, Wall};
use crate::placeholder::Value;
use crate::plan::distance;
use crate::rebuild::Built;

/// The values of an object. `None` for what it does not have.
#[derive(Debug, Clone, Default, PartialEq)]
pub(crate) struct Values {
    name: String,
    description: String,
    tag: String,
    style: String,
    elevation: Option<f64>,
    height: Option<f64>,
    width: Option<f64>,
    length: Option<f64>,
    area: Option<f64>,
    perimeter: Option<f64>,
    volume: Option<f64>,
    profile: Option<[f64; 2]>,
    /// The side of a door or window that it opens to.
    opens_to: Option<String>,
    /// What a door or window shows of its frame, its leaves and its aperture.
    hole: Option<Hole>,
    /// The layer of the object, when the caller knows it.
    layer: String,
    /// The name of the definition of a block.
    block: String,
    /// The thickness of each layer of a wall.
    layers: Vec<f64>,
    /// The own fields of the object.
    parameters: Vec<crate::fields::Parameter>,
}

/// The values of a door or window that an opening does not have.
#[derive(Debug, Clone, PartialEq)]
struct Hole {
    leaf_place: &'static str,
    frame: bool,
    aperture: f64,
    maximum_aperture: f64,
}

/// The values that almost every kind has in its settings.
macro_rules! common {
    ($settings:expr) => {
        Values {
            name: $settings.name.clone(),
            description: $settings.description.clone(),
            tag: $settings.tag.clone(),
            style: $settings.style.clone(),
            elevation: Some($settings.elevation),
            ..Values::default()
        }
    };
}

impl Values {
    /// The values of a plain Rhino object: all that the caller says of it.
    pub(crate) fn of_plain(
        plain: &crate::table_rows::PlainRow,
        document: &crate::fields::FieldList,
    ) -> Values {
        Values {
            name: plain.name.clone(),
            length: plain.length,
            area: plain.area,
            volume: plain.volume,
            layer: plain.layer.clone(),
            block: plain.block.clone(),
            parameters: crate::fields::parameters(
                crate::field_view::PLAIN_KIND,
                &plain.layer,
                &plain.own,
                None,
                document,
            ),
            ..Values::default()
        }
    }

    /// Say on which layer the object is.
    pub(crate) fn set_layer(&mut self, layer: &str) {
        self.layer = layer.to_owned();
    }

    /// Those of an object. They are all empty when it is not in the model.
    pub(crate) fn of(model: &Model, built: &Built, id: &Id) -> Values {
        let mut values = Values::of_object(model, built, id);
        values.parameters = crate::field_view::parameters_of(model, id);
        values
    }

    fn of_object(model: &Model, built: &Built, id: &Id) -> Values {
        if let Some(door) = model.doors.get(id) {
            return of_door(door);
        }
        if let Some(wall) = model.walls.get(id) {
            let shape = built
                .walls
                .get(id)
                .and_then(|w| w.shape.as_ref().as_ref().ok());
            let own = shape.map(|s| crate::preview::volume(&s.solid) * wall.scale.powi(3));
            return Values {
                volume: measured(&wall.solids, own),
                ..of_wall(wall)
            };
        }
        if let Some(slab) = model.slabs.get(id) {
            // Along the slope, where it has one.
            let area = slab.size() * slab.settings.slope.map_or(1.0, |s| s.stretch());
            // What is left after others have cut it, when its shape is at hand.
            let shape = built
                .slabs
                .get(id)
                .and_then(|s| s.shape.as_ref().as_ref().ok());
            let own = shape.map_or(area * slab.thickness(), |s| {
                crate::slab_view::volume_of(s, slab.scale, crate::slab_view::cuts_edges(slab))
            });
            return Values {
                area: Some(area),
                volume: measured(&slab.solids, Some(own)),
                ..common!(slab.settings)
            };
        }
        if let Some(roof) = model.roofs.get(id) {
            // Seen from above, like a slab: the area of the slopes is a value of its own in a table.
            let shape = built
                .roofs
                .get(id)
                .and_then(|r| r.shape.as_ref().as_ref().ok());
            let k = roof.scale;
            return Values {
                area: shape.map(|s| s.plan_area * k * k),
                volume: shape.map(|s| crate::preview::volume(&s.solid) * k * k * k),
                ..common!(roof.settings)
            };
        }
        if let Some(member) = model.members.get(id) {
            let shape = built.members.get(id).map(|m| m.shape.as_ref());
            let area = shape.and_then(|s| Some(s.as_ref().ok()?.area * member.scale.powi(2)));
            let profile = member.profile_size();
            return Values {
                height: member.end.is_none().then(|| member.height()),
                width: Some(profile[0]),
                length: Some(member.length()),
                volume: measured(&member.solids, area.map(|a| a * member.length())),
                profile: Some(profile),
                ..common!(member.settings)
            };
        }
        if let Some(stair) = model.stairs.get(id) {
            let shape = built.stairs.get(id).map(|s| s.shape.as_ref());
            return Values {
                height: Some(stair.settings.height),
                width: Some(stair.settings.width),
                volume: measured(
                    &stair.solids,
                    shape.and_then(|s| Some(s.as_ref().ok()?.volume * stair.scale.powi(3))),
                ),
                ..common!(stair.settings)
            };
        }
        if let Some(railing) = model.railings.get(id) {
            let shape = built.railings.get(id).map(|r| r.shape.as_ref());
            return Values {
                height: Some(railing.height()),
                length: Some(railing.length()),
                volume: measured(
                    &railing.solids,
                    shape.and_then(|s| Some(s.as_ref().ok()?.volume * railing.scale.powi(3))),
                ),
                ..common!(railing.settings)
            };
        }
        if let Some(wall) = model.curtain_walls.get(id) {
            let shape = built.curtain_walls.get(id).map(|w| w.shape.as_ref());
            return Values {
                height: Some(wall.height()),
                length: Some(wall.length()),
                area: Some(wall.length() * wall.height()),
                volume: measured(
                    &wall.solids,
                    shape.and_then(|s| Some(s.as_ref().ok()?.volume * wall.scale.powi(3))),
                ),
                ..common!(wall.settings)
            };
        }
        if let Some(space) = model.spaces.get(id) {
            return Values {
                height: Some(space.settings.height),
                area: Some(space.size()),
                perimeter: Some(space.perimeter()),
                volume: Some(space.volume()),
                ..common!(space.settings)
            };
        }
        if let Some(item) = model.furniture.get(id) {
            let [width, depth, height] = item.scaled_size();
            let s = &item.settings;
            return Values {
                name: s.name.clone(),
                description: s.description.clone(),
                tag: s.tag.clone(),
                style: s.style.clone(),
                elevation: Some(item.point[2]),
                height: item.kind.has_height().then_some(height),
                width: Some(width),
                length: Some(depth),
                volume: item.kind.has_height().then(|| item.volume()),
                ..Values::default()
            };
        }
        let Some(line) = model.sections.get(id) else {
            return Values::default();
        };
        Values {
            name: line.settings.name.clone(),
            description: line.settings.description.clone(),
            elevation: Some(line.settings.elevation),
            length: Some(distance(line.start, line.end)),
            ..Values::default()
        }
    }

    /// The value with this name, for a text. `None` when no object has one with that name.
    pub(crate) fn get(&self, name: &str) -> Option<Value> {
        if let Some(value) = crate::placeholder::parameter_value(name, &self.parameters) {
            return Some(value);
        }
        let length = |v: Option<f64>| v.map_or(Value::Nothing, Value::Length);
        let metres = |v: Option<f64>| v.map_or(Value::Nothing, Value::Metres);
        Some(match name {
            "name" => Value::text(&self.name),
            "description" => Value::text(&self.description),
            "tag" => Value::text(&self.tag),
            "style.name" => Value::text(&self.style),
            "elevation" => length(self.elevation),
            "height" => length(self.height),
            "width" => length(self.width),
            "length" => length(self.length),
            "area" => metres(self.area),
            "perimeter" => length(self.perimeter),
            "volume" => metres(self.volume),
            "profile.width" => length(self.profile.map(|p| p[0])),
            "profile.height" => length(self.profile.map(|p| p[1])),
            "opens_to" => self.opens_to.as_deref().map_or(Value::Nothing, Value::text),
            "leaf_place" | "frame" | "aperture" | "maximum_aperture" => self.of_hole(name),
            "layer" => Value::text(&self.layer),
            "block.name" => Value::text(&self.block),
            _ => return self.of_layer(name),
        })
    }

    fn of_hole(&self, name: &str) -> Value {
        let Some(hole) = &self.hole else {
            return Value::Nothing;
        };
        match name {
            "leaf_place" => Value::text(hole.leaf_place),
            "frame" => Value::text(if hole.frame { "Yes" } else { "No" }),
            "aperture" => Value::Plain(hole.aperture),
            _ => Value::Plain(hole.maximum_aperture),
        }
    }

    /// A value of one layer, such as `layerThicknesses[0]`.
    fn of_layer(&self, name: &str) -> Option<Value> {
        let (what, number) = name.strip_suffix(']')?.split_once('[')?;
        let layer = self.layers.get(number.trim().parse::<usize>().ok()?);
        let value = match what {
            "layerThicknesses" => layer.copied(),
            // Every layer is as high as its wall.
            "layerTopOffsets" | "layerBottomOffsets" => layer.map(|_| 0.0),
            _ => return None,
        };
        Some(value.map_or(Value::Nothing, Value::Length))
    }
}

fn of_door(door: &Door) -> Values {
    let (width, height) = door.size();
    let mut values = Values {
        width: Some(width),
        height: Some(height),
        opens_to: (door.kind != DoorKind::Opening).then(|| match door.settings.opens_to {
            crate::model::Side::Left => "Left".to_owned(),
            crate::model::Side::Right => "Right".to_owned(),
        }),
        hole: hole_of(door),
        ..common!(door.settings)
    };
    if door.kind == DoorKind::Opening {
        values.style.clear();
    }
    values
}

fn hole_of(door: &Door) -> Option<Hole> {
    let (place, frame) = match door.kind {
        DoorKind::Door => door.door_style.as_ref().map(|s| (s.leaf_place, s.frame))?,
        DoorKind::Window => door.style.as_ref().map(|s| (s.leaf_place, s.frame))?,
        DoorKind::Opening => return None,
    };
    Some(Hole {
        leaf_place: match place {
            LeafPlace::Interior => "Interior",
            LeafPlace::Centre => "Center",
            LeafPlace::Exterior => "Exterior",
        },
        frame,
        aperture: door.settings.aperture,
        maximum_aperture: door.settings.maximum_aperture,
    })
}

fn of_wall(wall: &Wall) -> Values {
    let layers = wall.style().into_iter().flat_map(|s| &s.layers);
    Values {
        height: wall.height().ok(),
        length: Some(wall.path_length()),
        layers: layers.map(|l| l.thickness * wall.scale).collect(),
        ..common!(wall.settings)
    }
}

/// The volume of an object with solids attached is the one that was measured with them.
fn measured(solids: &crate::attached::Attachments, own: Option<f64>) -> Option<f64> {
    solids.measured.or(own)
}

/// The names that a text of a tag or a table column can show. Layer names are also written with a number,
/// as in `layerThicknesses[0]`.
const VALUE_NAMES: [&str; 21] = [
    "name",
    "description",
    "tag",
    "style.name",
    "elevation",
    "height",
    "width",
    "length",
    "area",
    "perimeter",
    "volume",
    "profile.width",
    "profile.height",
    "quantity",
    "opens_to",
    "leaf_place",
    "frame",
    "aperture",
    "maximum_aperture",
    "layer",
    "block.name",
];

/// The values that 0.1.3 does not have.
pub(crate) const NEW_VALUE_NAMES: [&str; 4] =
    ["leaf_place", "frame", "aperture", "maximum_aperture"];

/// The layer values, which take the number of the layer.
const LAYER_NAMES: [&str; 3] = ["layerThicknesses", "layerTopOffsets", "layerBottomOffsets"];

/// Whether a name is one that a text can show. Names that no object can have are still allowed, as
/// they only show nothing.
pub(crate) fn is_value_name(name: &str) -> bool {
    if VALUE_NAMES.contains(&name) || crate::placeholder::parameter_name(name).is_some() {
        return true;
    }
    name.strip_suffix(']')
        .and_then(|rest| rest.split_once('['))
        .is_some_and(|(what, number)| {
            LAYER_NAMES.contains(&what) && number.trim().parse::<usize>().is_ok()
        })
}

/// A message for the names that are not values, or nothing when all of them are.
pub(crate) fn check_names<'a>(
    names: impl IntoIterator<Item = &'a str>,
    what: &str,
) -> crate::Result<()> {
    let unknown: Vec<&str> = names.into_iter().filter(|n| !is_value_name(n)).collect();
    let Some(first) = unknown.first() else {
        return Ok(());
    };
    let known = VALUE_NAMES.join(", ");
    Err(crate::Error::new(format!(
        "{what} uses %<{first}>%, which is not a value. The values are: {known}, and layerThicknesses[0] and the like for walls."
    )))
}

/// Whether a text uses only values that exist.
pub(crate) fn check_text(text: &str) -> crate::Result<()> {
    check_names(
        crate::placeholder::names(text).iter().map(String::as_str),
        "This text",
    )
}
