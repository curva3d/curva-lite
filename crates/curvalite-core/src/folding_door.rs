//! The folding door, from OPO's draft object `door-folding`.
//!
//! A door whose style is folding is made from that object instead of the swing door. Its leaf is in
//! panels that fold back along a track, to one side. The number of panels is the object's own for now.

use serde_json::{Map, Value as Json, json};

use crate::Result;
use crate::opo::{DoorShape, DoorValues, Engine, check, check_limits};
use opo_engine::NurbsCurve;
use opo_model::Lod;

/// The object, below the folder that ships with the plug-in.
pub(crate) const FOLDING_DOOR: &str = "library/objects/door-folding";

/// The number of panels a folding door has when its style does not say.
pub(crate) const PANELS: i64 = 4;

/// The values the object takes for a folding door of this size: its opening, its panels, the side they fold
/// to, and how far they are turned (0 closes them).
pub(crate) fn values(
    width: f64,
    height: f64,
    folds_left: bool,
    fold_angle: f64,
) -> Map<String, Json> {
    let mut values = Map::new();
    values.insert("nominal_reference".into(), json!("opening"));
    values.insert("nominal_width".into(), json!(width));
    values.insert("nominal_height".into(), json!(height));
    values.insert("panels".into(), json!(PANELS));
    values.insert(
        "stack_side".into(),
        json!(if folds_left { "left" } else { "right" }),
    );
    values.insert("fold_angle".into(), json!(fold_angle));
    values
}

impl Engine {
    /// Make a folding door of this size, with its panels closed, from the folding object: its parts, the hole it cuts
    /// and its plan symbol. OPO's plan symbol is empty for now (opo-format/library#603), so when it is empty the
    /// zigzag below stands in for it. Remove the stand-in once OPO's plan draws the panels.
    pub(crate) fn make_folding_door(&self, door: &DoorValues) -> Result<DoorShape> {
        let vals = values(door.width, door.height, door.slides_left, 0.0);
        check_limits(&self.folding_door, &vals)?;
        let made =
            self.folding_door
                .evaluate(&self.library, &vals, &Map::new(), door.host().as_ref())?;
        check(&self.folding_door, &made)?;
        let opo: Vec<NurbsCurve> = made
            .plan_symbols(Lod::Low)?
            .into_iter()
            .flat_map(|s| s.curves)
            .collect();
        let swing = if opo.is_empty() {
            zigzag(door.width)
        } else {
            opo
        };
        Ok(DoorShape {
            parts: made.model(Lod::High)?,
            opening: self.door_hole(door, &made)?,
            swing,
            ..DoorShape::default()
        })
    }
}

/// The stand-in plan symbol of a folding door: its panels as a zigzag across the opening, the joints turning to
/// either side of the wall line. It is drawn in the door's own frame, with the opening centred on the origin.
pub(crate) fn zigzag(width: f64) -> Vec<NurbsCurve> {
    let panels = PANELS as usize;
    let step = width / panels as f64;
    let depth = 0.02;
    let joints: Vec<[f64; 3]> = (0..=panels)
        .map(|i| {
            let y = if i % 2 == 0 { 0.0 } else { depth };
            [-width / 2.0 + i as f64 * step, y, 0.0]
        })
        .collect();
    joints
        .windows(2)
        .map(|pair| NurbsCurve::line(pair[0], pair[1]))
        .collect()
}

#[cfg(test)]
mod tests {
    use std::path::Path;

    use opo_engine::Library;
    use serde_json::Map;

    use super::{FOLDING_DOOR, values};
    use crate::opo::{DoorValues, Engine, check, check_limits};

    fn folder() -> std::path::PathBuf {
        Path::new(env!("CARGO_MANIFEST_DIR")).join("../../opo")
    }

    fn door(slides_left: bool) -> DoorValues {
        DoorValues {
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
            slides_left,
        }
    }

    #[test]
    fn a_folding_door_builds_with_an_opening_at_its_size() {
        let folder = folder();
        let library = Library::new(&folder);
        let object = library.load(&folder.join(FOLDING_DOOR)).unwrap();
        let vals = values(1.6, 2.1, true, 0.0);
        check_limits(&object, &vals).unwrap();
        let made = object.evaluate(&library, &vals, &Map::new(), None).unwrap();
        check(&object, &made).unwrap();
        assert!(
            made.void().unwrap().is_some(),
            "a folding door has an opening in its wall"
        );
    }

    #[test]
    fn the_engine_makes_a_folding_door_with_parts_and_an_opening() {
        let engine = Engine::open(&folder()).unwrap();
        let shape = engine.make_folding_door(&door(true)).unwrap();
        assert!(!shape.parts.is_empty(), "a folding door has parts");
        assert!(shape.opening.is_some(), "a folding door cuts an opening");
    }

    /// OPO's plan.low draws no curves for the panels (opo-format/library#603), so the plan symbol is the stand-in
    /// zigzag until it does.
    #[test]
    fn a_folding_door_has_a_plan_symbol() {
        let engine = Engine::open(&folder()).unwrap();
        let shape = engine.make_folding_door(&door(true)).unwrap();
        assert!(!shape.swing.is_empty(), "a folding door has a plan symbol");
    }

    /// A section through the door cuts its panels and its track, which are the parts OPO names for them.
    #[test]
    fn a_section_through_a_folding_door_cuts_its_panels_and_track() {
        let engine = Engine::open(&folder()).unwrap();
        let shape = engine.make_folding_door(&door(false)).unwrap();
        let named = |name: &str| shape.parts.iter().any(|p| p.part.as_deref() == Some(name));
        assert!(named("Panel"), "the panel is a part of the section");
        assert!(named("Track"), "the track is a part of the section");
    }
}
