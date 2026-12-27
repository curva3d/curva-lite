//! The double swing door, from OPO's draft object `door-double-swing`.
//!
//! A door whose style is double swing is made from that object instead of the single swing door. Its two leaves
//! are hung on hinges at the sides of the opening and turn to open, each in its own half.

use serde_json::{Map, Value as Json, json};

use crate::Result;
use crate::opo::{DoorShape, DoorValues, Engine, check, check_limits};
use opo_model::Lod;

/// The object, below the folder that ships with the plug-in.
pub(crate) const DOUBLE_SWING_DOOR: &str = "library/objects/door-double-swing";

/// The values the object takes for a double swing door of this size: its opening, and two leaves of equal width.
pub(crate) fn values(width: f64, height: f64) -> Map<String, Json> {
    let mut values = Map::new();
    values.insert("nominal_reference".into(), json!("opening"));
    values.insert("nominal_width".into(), json!(width));
    values.insert("nominal_height".into(), json!(height));
    values.insert("leaf_split".into(), json!("equal"));
    values
}

impl Engine {
    /// Make a double swing door of this size from the double swing object: its parts, and the hole it cuts.
    pub(crate) fn make_double_swing_door(&self, door: &DoorValues) -> Result<DoorShape> {
        let vals = values(door.width, door.height);
        check_limits(&self.double_swing_door, &vals)?;
        let made = self.double_swing_door.evaluate(
            &self.library,
            &vals,
            &Map::new(),
            door.host().as_ref(),
        )?;
        check(&self.double_swing_door, &made)?;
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

    use super::{DOUBLE_SWING_DOOR, values};
    use crate::opo::{DoorValues, Engine, Mirrored, check, check_limits};

    fn folder() -> std::path::PathBuf {
        Path::new(env!("CARGO_MANIFEST_DIR")).join("../../opo")
    }

    fn door() -> DoorValues {
        DoorValues {
            kind: crate::model::DoorKind::Door,
            width: 1.6,
            height: 2.1,
            wall: None,
            angle: 0.0,
            open: 0.0,
            recess: None,
            mirrored: Mirrored::No,
            window: None,
            plan: None,
            outline: None,
            slides_left: false,
        }
    }

    #[test]
    fn a_double_swing_door_builds_with_an_opening_at_its_size() {
        let folder = folder();
        let library = Library::new(&folder);
        let object = library.load(&folder.join(DOUBLE_SWING_DOOR)).unwrap();
        let vals = values(1.6, 2.1);
        check_limits(&object, &vals).unwrap();
        let made = object.evaluate(&library, &vals, &Map::new(), None).unwrap();
        check(&object, &made).unwrap();
        assert!(
            made.void().unwrap().is_some(),
            "a double swing door has an opening in its wall"
        );
    }

    #[test]
    fn the_engine_makes_a_double_swing_door_with_parts_a_plan_symbol_and_an_opening() {
        let engine = Engine::open(&folder()).unwrap();
        let shape = engine.make_double_swing_door(&door()).unwrap();
        assert!(!shape.parts.is_empty(), "a double swing door has parts");
        assert!(
            shape.opening.is_some(),
            "a double swing door cuts an opening"
        );
        assert!(
            !shape.swing.is_empty(),
            "a double swing door has a plan symbol"
        );
    }

    /// A section through the door cuts its leaves and its frame, which are the parts OPO names for them.
    #[test]
    fn a_section_through_a_double_swing_door_cuts_its_leaves_and_frame() {
        let engine = Engine::open(&folder()).unwrap();
        let shape = engine.make_double_swing_door(&door()).unwrap();
        let named = |name: &str| shape.parts.iter().any(|p| p.part.as_deref() == Some(name));
        assert!(named("Leaf"), "the leaf is a part of the section");
        assert!(named("Frame"), "the frame is a part of the section");
    }
}
