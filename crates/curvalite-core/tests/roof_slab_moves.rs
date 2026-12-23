//! A slab moved about under a roof some hundred times: every move comes to an end, and what is left of the slab is
//! never more than the whole of it.

mod common;

use common::{id, session};
use curvalite_core::Edit;
use serde_json::{Value as Json, json};

const SLAB: u128 = 2;

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// The next of a row of numbers from -1 to 1 that looks random and is the same in every run.
fn next(seed: &mut u64) -> f64 {
    *seed = seed
        .wrapping_mul(6_364_136_223_846_793_005)
        .wrapping_add(1_442_695_040_888_963_407);
    (*seed >> 11) as f64 / (1u64 << 52) as f64 - 1.0
}

#[test]
fn a_slab_moved_about_under_a_roof_is_always_cut_to_something_sensible() {
    for form in ["hip", "gable"] {
        let mut s = session();
        s.apply(&[edit(
            json!({ "do": "add_roof", "id": id(1), "settings": { "form": form, "slope": 30.0 },
            "outline": { "kind": "rectangle", "from": [0, 0], "to": [10, 6], "along": [1, 0] } }),
        )])
        .unwrap();
        let area = json!({ "boundary": [[1, 1], [5, 1], [5, 4], [1, 4]], "holes": [] });
        s.apply(&[edit(
            json!({ "do": "add_slab", "id": id(SLAB), "settings": { "elevation": 0.8 },
            "outline": { "kind": "area", "area": area } }),
        )])
        .unwrap();
        let slab = &s.shapes(&[id(SLAB)]).unwrap().slabs[0];
        let whole = slab.area * slab.thickness;
        let mut seed = 7;
        let mut cut = 0;
        for step in 0..200 {
            // Kept near the roof, with a turn now and then.
            let at = s.model().slabs[&id(SLAB)].area.boundary[0];
            let z = s.model().slabs[&id(SLAB)].settings.elevation;
            let by = if step % 7 == 0 {
                json!({ "kind": "rotate", "centre": at, "angle": next(&mut seed) * 180.0 })
            } else {
                json!({ "kind": "move", "by": [next(&mut seed) * 5.0 + 3.0 - at[0],
                    next(&mut seed) * 4.0 + 2.0 - at[1], next(&mut seed) + 1.0 - z] })
            };
            let changes = s
                .apply(&[edit(
                    json!({ "do": "transform", "ids": [id(SLAB)], "by": by }),
                )])
                .unwrap();
            assert!(
                changes.problems.is_empty(),
                "{step}: {:?}",
                changes.problems
            );
            let slab = &s.shapes(&[id(SLAB)]).unwrap().slabs[0];
            assert!(
                slab.volume > -1e-6 && slab.volume < whole + 1e-6,
                "{form} {step}: {} of {whole}",
                slab.volume
            );
            cut += usize::from(slab.volume < whole - 0.01);
        }
        assert!(cut > 20, "{form}: only {cut} moves were cut");
    }
}
