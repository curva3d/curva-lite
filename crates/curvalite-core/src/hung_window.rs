//! The hung window, from OPO's draft object `window-hung`.
//!
//! It is made from that object for a window whose style is hung: both of its sashes slide up and down in a
//! frame, the lower one on the sill side, so the window is double hung. The rest of the window's style (frame,
//! glass, sills) is OPO's own for now.

use serde_json::{Map, Value as Json, json};

use crate::Result;
use crate::opo::{DoorShape, Engine};
use crate::opo_window::WindowPlan;

/// The object, below the folder that ships with the plug-in.
pub(crate) const HUNG_WINDOW: &str = "library/objects/window-hung";

/// The object for a top and bottom hung window, below the same folder.
pub(crate) const TOP_BOTTOM_HUNG_WINDOW: &str = "library/objects/window-top-bottom-hung";

/// The values the object takes for a hung window of this size, with one sash or with two.
pub(crate) fn values_of(width: f64, height: f64, hung: &str) -> Map<String, Json> {
    let mut values = Map::new();
    values.insert("nominal_reference".into(), json!("opening"));
    values.insert("width".into(), json!(width));
    values.insert("height".into(), json!(height));
    // The window stands at its elevation, so OPO's own height above the floor must not come on top.
    values.insert("sill_height".into(), json!(0.0));
    values.insert("hung".into(), json!(hung));
    values
}

/// The values the object takes for a double hung window of this size.
pub(crate) fn values(width: f64, height: f64) -> Map<String, Json> {
    values_of(width, height, "double")
}

impl Engine {
    /// Make a hung window of this size from the hung object, with its one sash slid up by the plan's aperture.
    /// VisualARQ's starting hung window has one sash that slides up (trial 3, 22 December).
    pub(crate) fn make_hung_window(
        &self,
        width: f64,
        height: f64,
        plan: &WindowPlan,
    ) -> Result<DoorShape> {
        let mut shape =
            self.make_window_object(&self.hung_window, &values_of(width, height, "single"), plan)?;
        shape.parts =
            crate::window_open::hung_lift(shape.parts, crate::window_open::share(plan.aperture));
        Ok(shape)
    }

    /// Make a top and bottom hung window of this size from its object.
    pub(crate) fn make_top_bottom_hung_window(
        &self,
        width: f64,
        height: f64,
        plan: &WindowPlan,
    ) -> Result<DoorShape> {
        self.make_window_object(&self.top_bottom_hung_window, &values(width, height), plan)
    }
}

#[cfg(test)]
mod tests {
    use std::path::Path;

    use opo_engine::Library;

    use super::{HUNG_WINDOW, values};
    use crate::opo::{Engine, check, check_limits};
    use crate::opo_window::WindowPlan;
    use crate::window::starting_window_styles;
    use serde_json::Map;

    fn folder() -> std::path::PathBuf {
        Path::new(env!("CARGO_MANIFEST_DIR")).join("../../opo")
    }

    #[test]
    fn a_hung_window_builds_with_an_opening_at_its_size() {
        let folder = folder();
        let library = Library::new(&folder);
        let object = library.load(&folder.join(HUNG_WINDOW)).unwrap();
        let vals = values(1.2, 1.2);
        check_limits(&object, &vals).unwrap();
        let made = object.evaluate(&library, &vals, &Map::new(), None).unwrap();
        check(&object, &made).unwrap();
        assert!(
            made.void().unwrap().is_some(),
            "a hung window has an opening in its wall"
        );
    }

    #[test]
    fn the_engine_makes_a_double_hung_window_with_parts_a_plan_symbol_and_an_opening() {
        let engine = Engine::open(&folder()).unwrap();
        let shape = engine
            .make_hung_window(1.2, 1.2, &WindowPlan::free(&starting_window_styles()[0]))
            .unwrap();
        assert!(!shape.parts.is_empty(), "a hung window has parts");
        assert!(shape.opening.is_some(), "a hung window cuts an opening");
        assert!(!shape.swing.is_empty(), "a hung window has a plan symbol");
    }

    /// A section through the window cuts its sashes and its frame, which are the parts OPO names for them.
    #[test]
    fn the_engine_makes_a_top_and_bottom_hung_window_with_parts_and_an_opening() {
        let engine = Engine::open(&folder()).unwrap();
        let shape = engine
            .make_top_bottom_hung_window(1.2, 1.2, &WindowPlan::free(&starting_window_styles()[0]))
            .unwrap();
        assert!(
            !shape.parts.is_empty(),
            "a top and bottom hung window has parts"
        );
        assert!(
            shape.opening.is_some(),
            "a top and bottom hung window cuts an opening"
        );
        assert!(
            !shape.swing.is_empty(),
            "a top and bottom hung window has a plan symbol"
        );
    }

    /// A section through the window cuts its sashes and its frame, which are the parts OPO names for them.
    #[test]
    fn a_section_through_a_hung_window_cuts_its_sashes_and_frame() {
        let engine = Engine::open(&folder()).unwrap();
        let shape = engine
            .make_hung_window(1.2, 1.2, &WindowPlan::free(&starting_window_styles()[0]))
            .unwrap();
        let named = |name: &str| shape.parts.iter().any(|p| p.part.as_deref() == Some(name));
        assert!(named("Sash"), "the sash is a part of the section");
        assert!(named("Frame"), "the frame is a part of the section");
    }
}
