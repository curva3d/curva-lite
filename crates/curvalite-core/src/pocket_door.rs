//! The pocket door, from OPO's draft object `door-pocket`.
//!
//! A door whose style is pocket is made from that object instead of the swing door. Its leaf slides into a
//! pocket in the wall, to one side, and so takes no space in the room when open.

use serde_json::{Map, Value as Json, json};

use crate::Result;
use crate::opo::{DoorShape, DoorValues, Engine, check, check_limits};
use opo_model::Lod;

/// The object, below the folder that ships with the plug-in.
pub(crate) const POCKET_DOOR: &str = "library/objects/door-pocket";

/// The values the object takes for a pocket door of this size: its opening, one leaf, and the side it slides into.
pub(crate) fn values(width: f64, height: f64, slides_left: bool) -> Map<String, Json> {
    let mut values = Map::new();
    values.insert("nominal_reference".into(), json!("opening"));
    values.insert("nominal_width".into(), json!(width));
    values.insert("nominal_height".into(), json!(height));
    values.insert("leaves".into(), json!("one"));
    values.insert(
        "slide_side".into(),
        json!(if slides_left { "left" } else { "right" }),
    );
    values
}

impl Engine {
    /// Make a pocket door of this size from the pocket object: its parts, and the hole it cuts.
    pub(crate) fn make_pocket_door(&self, door: &DoorValues) -> Result<DoorShape> {
        let vals = values(door.width, door.height, door.slides_left);
        check_limits(&self.pocket_door, &vals)?;
        let made =
            self.pocket_door
                .evaluate(&self.library, &vals, &Map::new(), door.host().as_ref())?;
        check(&self.pocket_door, &made)?;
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

    use super::{POCKET_DOOR, values};
    use crate::opo::{DoorValues, Engine, Mirrored, check, check_limits};

    fn folder() -> std::path::PathBuf {
        Path::new(env!("CARGO_MANIFEST_DIR")).join("../../opo")
    }

    fn door(slides_left: bool) -> DoorValues {
        DoorValues {
            kind: crate::model::DoorKind::Door,
            width: 0.9,
            height: 2.1,
            wall: None,
            angle: 0.0,
            open: 0.0,
            recess: None,
            mirrored: Mirrored::No,
            window: None,
            plan: None,
            outline: None,
            slides_left,
        }
    }

    #[test]
    fn a_pocket_door_builds_with_an_opening_at_its_size() {
        let folder = folder();
        let library = Library::new(&folder);
        let object = library.load(&folder.join(POCKET_DOOR)).unwrap();
        let vals = values(0.9, 2.1, true);
        check_limits(&object, &vals).unwrap();
        let made = object.evaluate(&library, &vals, &Map::new(), None).unwrap();
        check(&object, &made).unwrap();
        assert!(
            made.void().unwrap().is_some(),
            "a pocket door has an opening in its wall"
        );
    }

    #[test]
    fn the_engine_makes_a_pocket_door_with_parts_a_plan_symbol_and_an_opening() {
        let engine = Engine::open(&folder()).unwrap();
        let shape = engine.make_pocket_door(&door(true)).unwrap();
        assert!(!shape.parts.is_empty(), "a pocket door has parts");
        assert!(shape.opening.is_some(), "a pocket door cuts an opening");
        assert!(!shape.swing.is_empty(), "a pocket door has a plan symbol");
    }

    /// A section through the door cuts its leaf, which is the part OPO names for it.
    #[test]
    fn a_section_through_a_pocket_door_cuts_its_leaf() {
        let engine = Engine::open(&folder()).unwrap();
        let shape = engine.make_pocket_door(&door(false)).unwrap();
        assert!(
            shape
                .parts
                .iter()
                .any(|p| p.part.as_deref() == Some("Leaf")),
            "the leaf is a part of the section"
        );
    }
}
