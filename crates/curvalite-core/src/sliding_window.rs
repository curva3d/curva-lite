//! The sliding window, from OPO's draft object `window-sliding`.
//!
//! It is made from that object for a window whose style is sliding. Its two sashes slide past each other
//! on two tracks, one to each side; the rest of the window's style (frame, glass, sills) is OPO's own for now.

use serde_json::{Map, Value as Json, json};

use crate::Result;
use crate::opo::{DoorShape, Engine, check, check_limits};
use opo_engine::Object;
use opo_model::Lod;

/// The object, below the folder that ships with the plug-in.
pub(crate) const SLIDING_WINDOW: &str = "library/objects/window-sliding";

/// The values the object takes for a sliding window of this size: its opening, and two sashes on two tracks.
pub(crate) fn values(width: f64, height: f64) -> Map<String, Json> {
    let mut values = Map::new();
    values.insert("nominal_reference".into(), json!("opening"));
    values.insert("width".into(), json!(width));
    values.insert("height".into(), json!(height));
    values.insert("sashes".into(), json!(2));
    values.insert("tracks".into(), json!(2));
    values.insert("sash_1_operation".into(), json!("slide_right"));
    values.insert("sash_1_track".into(), json!(1));
    values.insert("sash_2_operation".into(), json!("slide_left"));
    values.insert("sash_2_track".into(), json!(2));
    values
}

impl Engine {
    /// Make a sliding window of this size from the sliding object: its parts, the hole it cuts and its plan symbol.
    pub(crate) fn make_sliding_window(&self, width: f64, height: f64) -> Result<DoorShape> {
        self.make_window_object(&self.sliding_window, &values(width, height))
    }

    /// Make a window from one of the window objects with these values: its parts, its hole and its plan symbol.
    pub(crate) fn make_window_object(
        &self,
        object: &Object,
        vals: &Map<String, Json>,
    ) -> Result<DoorShape> {
        check_limits(object, vals)?;
        let made = object.evaluate(&self.library, vals, &Map::new(), None)?;
        check(object, &made)?;
        let swing = made.plan_symbols(Lod::Low)?;
        Ok(DoorShape {
            parts: made.model(Lod::High)?,
            opening: made.void()?,
            swing: swing.into_iter().flat_map(|s| s.curves).collect(),
            ..DoorShape::default()
        })
    }
}

#[cfg(test)]
mod tests {
    use std::path::Path;

    use opo_engine::Library;

    use super::{SLIDING_WINDOW, values};
    use crate::opo::{Engine, check, check_limits};
    use serde_json::Map;

    fn folder() -> std::path::PathBuf {
        Path::new(env!("CARGO_MANIFEST_DIR")).join("../../opo")
    }

    #[test]
    fn a_sliding_window_builds_with_an_opening_at_its_size() {
        let folder = folder();
        let library = Library::new(&folder);
        let object = library.load(&folder.join(SLIDING_WINDOW)).unwrap();
        let vals = values(1.2, 1.2);
        check_limits(&object, &vals).unwrap();
        let made = object.evaluate(&library, &vals, &Map::new(), None).unwrap();
        check(&object, &made).unwrap();
        assert!(
            made.void().unwrap().is_some(),
            "a sliding window has an opening in its wall"
        );
    }

    #[test]
    fn the_engine_makes_a_sliding_window_with_parts_a_plan_symbol_and_an_opening() {
        let engine = Engine::open(&folder()).unwrap();
        let shape = engine.make_sliding_window(1.2, 1.2).unwrap();
        assert!(!shape.parts.is_empty(), "a sliding window has parts");
        assert!(shape.opening.is_some(), "a sliding window cuts an opening");
        assert!(
            !shape.swing.is_empty(),
            "a sliding window has a plan symbol"
        );
    }

    /// A section through the window cuts its sashes and its frame, which are the parts OPO names for them.
    #[test]
    fn a_section_through_a_sliding_window_cuts_its_sashes_and_frame() {
        let engine = Engine::open(&folder()).unwrap();
        let shape = engine.make_sliding_window(1.2, 1.2).unwrap();
        let named = |name: &str| shape.parts.iter().any(|p| p.part.as_deref() == Some(name));
        assert!(named("Sash"), "the sash is a part of the section");
        assert!(named("Frame"), "the frame is a part of the section");
    }
}
