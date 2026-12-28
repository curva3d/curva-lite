//! The newer casement window, from OPO's `window-casement-sash` object. It is kept beside the shipped casement, which
//! it stands in for only where a window's style has a sash angle: then its sash opens by that angle in 3D, and the
//! window is saved at DOOR_SASH. Existing windows keep the shipped casement.

/// The object, below the folder that ships with the plug-in.
pub(crate) const CASEMENT_SASH: &str = "library/objects/window-casement-sash";

#[cfg(test)]
mod tests {
    use std::path::Path;

    use opo_engine::Library;
    use opo_model::Lod;
    use serde_json::{Map, Value as Json, json};

    use super::CASEMENT_SASH;
    use crate::preview::bounds;

    /// The box of the sash parts of the object made with a sash angle.
    fn sash_box(sash_angle: f64) -> [[f64; 3]; 2] {
        let folder = Path::new(env!("CARGO_MANIFEST_DIR"))
            .join("..")
            .join("..")
            .join("opo");
        let library = Library::new(&folder);
        let object = library.load(&folder.join(CASEMENT_SASH)).unwrap();
        let mut vals: Map<String, Json> = Map::new();
        vals.insert("nominal_reference".into(), json!("opening"));
        vals.insert("width".into(), json!(1.2));
        vals.insert("height".into(), json!(1.0));
        vals.insert("sill_height".into(), json!(0.0));
        vals.insert("sash_angle".into(), json!(sash_angle));
        let made = object.evaluate(&library, &vals, &Map::new(), None).unwrap();
        let parts = made.model(Lod::High).unwrap();
        let mut lo = [f64::MAX; 3];
        let mut hi = [f64::MIN; 3];
        for part in parts
            .iter()
            .filter(|p| p.part.as_deref().is_some_and(|n| n.contains("Sash")))
        {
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
    fn a_casement_sash_opened_by_an_angle_stands_out_from_its_closed_place() {
        let closed = sash_box(0.0);
        let open = sash_box(30.0);
        let moved = (0..3).any(|k| {
            (open[1][k] - closed[1][k]).abs() > 0.01 || (open[0][k] - closed[0][k]).abs() > 0.01
        });
        assert!(
            moved,
            "a 30 degree sash should be somewhere else than a closed one: {closed:?} / {open:?}"
        );
    }
}
