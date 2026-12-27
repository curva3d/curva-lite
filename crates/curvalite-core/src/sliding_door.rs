//! The sliding door, from OPO's draft object `door-sliding`.
//!
//! A door whose style is sliding is made from that object instead of the swing door. Its
//! leaves are one for now; the number of leaves belongs to the style and comes with it.

use serde_json::{Map, Value as Json, json};

use crate::Result;
use crate::opo::{DoorShape, DoorValues, Engine, check, check_limits};
use opo_model::Lod;

/// The object, below the folder that ships with the plug-in.
pub(crate) const SLIDING_DOOR: &str = "library/objects/door-sliding";

/// The values the object takes for a door of this size: its opening, its leaves, and the side they slide to.
pub(crate) fn values(
    width: f64,
    height: f64,
    two_leaves: bool,
    slides_left: bool,
) -> Map<String, Json> {
    let mut values = Map::new();
    values.insert("nominal_reference".into(), json!("opening"));
    values.insert("nominal_width".into(), json!(width));
    values.insert("nominal_height".into(), json!(height));
    values.insert(
        "leaves".into(),
        json!(if two_leaves { "two" } else { "one" }),
    );
    values.insert(
        "slide_side".into(),
        json!(if slides_left { "left" } else { "right" }),
    );
    values
}

impl Engine {
    /// Make a sliding door of this size from the sliding object: its parts, and the hole it cuts.
    pub(crate) fn make_sliding_door(&self, door: &DoorValues) -> Result<DoorShape> {
        let vals = values(door.width, door.height, false, door.slides_left);
        check_limits(&self.sliding_door, &vals)?;
        let made =
            self.sliding_door
                .evaluate(&self.library, &vals, &Map::new(), door.host().as_ref())?;
        check(&self.sliding_door, &made)?;
        // The plan symbol of the object is its leaf and its slide arrow, as OPO draws them.
        let swing = made.plan_symbols(Lod::Low)?;
        Ok(DoorShape {
            parts: made.model(Lod::High)?,
            opening: self.door_hole(door, &made)?,
            swing: swing.into_iter().flat_map(|s| s.curves).collect(),
            ..DoorShape::default()
        })
    }
}

#[cfg(test)]
mod tests {
    use std::path::Path;

    use opo_engine::Library;
    use serde_json::Map;

    use super::{SLIDING_DOOR, values};
    use crate::opo::{Engine, check, check_limits};

    fn folder() -> std::path::PathBuf {
        Path::new(env!("CARGO_MANIFEST_DIR")).join("../../opo")
    }

    #[test]
    fn a_sliding_door_builds_with_an_opening_at_its_nominal_size() {
        let folder = folder();
        let library = Library::new(&folder);
        let object = library.load(&folder.join(SLIDING_DOOR)).unwrap();
        for two in [false, true] {
            for left in [false, true] {
                let vals = values(1.6, 2.1, two, left);
                check_limits(&object, &vals).unwrap();
                let made = object.evaluate(&library, &vals, &Map::new(), None).unwrap();
                check(&object, &made).unwrap();
                assert!(
                    made.void().unwrap().is_some(),
                    "a sliding door has an opening in its wall"
                );
            }
        }
    }

    #[test]
    fn the_engine_makes_a_sliding_door_with_parts_and_an_opening() {
        let engine = Engine::open(&folder()).unwrap();
        let door = crate::opo::DoorValues {
            kind: crate::model::DoorKind::Door,
            width: 1.6,
            height: 2.1,
            wall: None,
            angle: 0.0,
            open: 0.0,
            recess: None,
            mirrored: crate::opo::Mirrored::No,
            window: None,
            plan: None,
            outline: None,
            slides_left: true,
        };
        let shape = engine.make_sliding_door(&door).unwrap();
        assert!(!shape.parts.is_empty(), "a sliding door has parts");
        assert!(shape.opening.is_some(), "a sliding door cuts an opening");
        assert!(!shape.swing.is_empty(), "a sliding door has a plan symbol");
    }

    /// A section through the door cuts its leaf and its track, which are the parts OPO names for them.
    #[test]
    fn a_section_through_a_sliding_door_cuts_its_leaf_and_track() {
        let engine = Engine::open(&folder()).unwrap();
        let door = crate::opo::DoorValues {
            kind: crate::model::DoorKind::Door,
            width: 1.6,
            height: 2.1,
            wall: None,
            angle: 0.0,
            open: 0.0,
            recess: None,
            mirrored: crate::opo::Mirrored::No,
            window: None,
            plan: None,
            outline: None,
            slides_left: false,
        };
        let shape = engine.make_sliding_door(&door).unwrap();
        let named = |name: &str| shape.parts.iter().any(|p| p.part.as_deref() == Some(name));
        assert!(named("Leaf"), "the leaf is a part of the section");
        assert!(named("Track"), "the track is a part of the section");
    }
}
