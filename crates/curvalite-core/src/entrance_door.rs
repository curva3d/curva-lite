//! The entrance door, from OPO's object `door-entrance-assembly`: a door with its frame, made at the size the user types.
//! A door whose style has the entrance opening is made from that object instead of the swing door.

use serde_json::{Map, Value as Json, json};

use crate::Result;
use crate::opo::{DoorShape, DoorValues, Engine, check, check_limits};
use opo_model::Lod;

/// The object, below the folder that ships with the plug-in.
pub(crate) const ENTRANCE_DOOR: &str = "library/objects/door-entrance-assembly";

/// The values the object takes for an entrance of this size, measured to its opening.
pub(crate) fn values(width: f64, height: f64) -> Map<String, Json> {
    let mut values = Map::new();
    values.insert("nominal_reference".into(), json!("opening"));
    values.insert("nominal_width".into(), json!(width));
    values.insert("nominal_height".into(), json!(height));
    values
}

impl Engine {
    /// Make an entrance door of this size from the entrance object: its parts, and the hole it cuts.
    pub(crate) fn make_entrance_door(&self, door: &DoorValues) -> Result<DoorShape> {
        let vals = values(door.width, door.height);
        check_limits(&self.entrance_door, &vals)?;
        let made =
            self.entrance_door
                .evaluate(&self.library, &vals, &Map::new(), door.host().as_ref())?;
        check(&self.entrance_door, &made)?;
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
    use opo_model::Lod;
    use serde_json::Map;

    use super::{ENTRANCE_DOOR, values};
    use crate::opo::{check, check_limits};
    use crate::preview::bounds;

    /// The box of the parts of the entrance made at a width and a height.
    fn entrance_box(width: f64, height: f64) -> [[f64; 3]; 2] {
        let folder = Path::new(env!("CARGO_MANIFEST_DIR")).join("../../opo");
        let library = Library::new(&folder);
        let object = library.load(&folder.join(ENTRANCE_DOOR)).unwrap();
        let vals = values(width, height);
        check_limits(&object, &vals).unwrap();
        let made = object.evaluate(&library, &vals, &Map::new(), None).unwrap();
        check(&object, &made).unwrap();
        let parts = made.model(Lod::High).unwrap();
        let mut lo = [f64::MAX; 3];
        let mut hi = [f64::MIN; 3];
        for part in &parts {
            if let Some(b) = bounds(&part.body) {
                for k in 0..3 {
                    lo[k] = lo[k].min(b[0][k]);
                    hi[k] = hi[k].max(b[1][k]);
                }
            }
        }
        [lo, hi]
    }

    #[test]
    fn an_entrance_door_stands_as_wide_and_as_high_as_its_nominal_size_with_the_frame() {
        let b = entrance_box(1.6, 2.2);
        let width = b[1][0] - b[0][0];
        let height = b[1][2] - b[0][2];
        // The frame stands outside the opening on each side, so the parts are wider and higher than the typed size.
        assert!((1.6..2.0).contains(&width), "width {width}");
        assert!((2.2..2.5).contains(&height), "height {height}");
    }
}
