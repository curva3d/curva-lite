//! When two answers of the core are the same space in another form.

use serde_json::Value;

/// All corners of the faces of a solid, in tenths of a millimetre.
pub(crate) fn corners(faces: &Value) -> Vec<Vec<i64>> {
    let mut all = Vec::new();
    for face in faces.as_array().into_iter().flatten() {
        for point in face["points"].as_array().into_iter().flatten() {
            let xyz = point
                .as_array()
                .into_iter()
                .flatten()
                .filter_map(Value::as_f64);
            all.push(xyz.map(|v| (v * 1e4).round() as i64).collect());
        }
    }
    all.sort();
    all.dedup();
    all
}

/// Whether a round bar is now the same bar, cut off with a mitre: the same profile, the same direction up to the
/// mitre, and ends that are at most a diameter from where they were.
pub(crate) fn is_mitred(old: &Value, new: &Value) -> bool {
    let from = &new["from"];
    let (Some(a), Some(b)) = (old["outer"].as_array(), from["outer"].as_array()) else {
        return false;
    };
    old["kind"] == "extrusion"
        && new["kind"] == "difference"
        && from["kind"] == "extrusion"
        && a.len() == 1
        && b.len() == 1
        && a[0]["weights"].is_array()
        && ["degree", "weights", "knots"]
            .iter()
            .all(|k| a[0][*k] == b[0][*k])
        && is_same_bar(old, from).unwrap_or(false)
}

fn numbers(list: &Value) -> Option<[f64; 3]> {
    let all: Vec<f64> = list.as_array()?.iter().filter_map(Value::as_f64).collect();
    all.try_into().ok()
}

fn is_same_bar(old: &Value, new: &Value) -> Option<bool> {
    let dot = |a: [f64; 3], b: [f64; 3]| (0..3).map(|i| a[i] * b[i]).sum::<f64>();
    let (old_way, new_way) = (numbers(&old["direction"])?, numbers(&new["direction"])?);
    let (old_length, new_length) = (dot(old_way, old_way).sqrt(), dot(new_way, new_way).sqrt());
    let unit = old_way.map(|v| v / old_length);
    if dot(unit, new_way) < new_length * (1.0 - 1e-9) {
        return Some(false);
    }
    let old_points = old["outer"][0]["points"].as_array()?;
    let new_points = new["outer"][0]["points"].as_array()?;
    if old_points.len() != new_points.len() || old_points.is_empty() {
        return Some(false);
    }
    // Where the new profile starts along the bar: the same for every point, and nothing across it.
    let mut shift = None;
    let mut radius: f64 = 0.0;
    let count = old_points.len() as f64;
    let mut middle = [0.0; 3];
    for p in old_points {
        let p = numbers(p)?;
        middle = [0, 1, 2].map(|i| middle[i] + p[i] / count);
    }
    for (p, q) in old_points.iter().zip(new_points) {
        let (p, q) = (numbers(p)?, numbers(q)?);
        let moved = [0, 1, 2].map(|i| q[i] - p[i]);
        let along = dot(moved, unit);
        let across = [0, 1, 2].map(|i| moved[i] - along * unit[i]);
        if dot(across, across).sqrt() > 1e-6 || (along - *shift.get_or_insert(along)).abs() > 1e-6 {
            return Some(false);
        }
        let out = [0, 1, 2].map(|i| p[i] - middle[i]);
        radius = radius.max(dot(out, out).sqrt());
    }
    let shift = shift?;
    let most = 2.0 * radius + 1e-6;
    Some(shift.abs() <= most && (shift + new_length - old_length).abs() <= most)
}

/// Whether two extrusions with straight edges have the same corners.
pub(crate) fn is_same_prism(old: &Value, new: &Value) -> bool {
    let corners = |solid: &Value| {
        let faces =
            std::iter::once(&solid["outer"]).chain(solid["holes"].as_array().into_iter().flatten());
        let curves: Vec<&Value> = faces
            .flat_map(|f| f.as_array().into_iter().flatten())
            .collect();
        if solid["kind"] != "extrusion" || curves.iter().any(|c| c["degree"] != 1) {
            return None;
        }
        let along: Vec<f64> = solid["direction"]
            .as_array()?
            .iter()
            .filter_map(Value::as_f64)
            .collect();
        let points = curves
            .iter()
            .flat_map(|c| c["points"].as_array().into_iter().flatten());
        let mut all: Vec<Vec<i64>> = points
            .flat_map(|p| {
                [0.0, 1.0].map(|end| {
                    (0..3)
                        .map(|i| {
                            ((p[i].as_f64().unwrap_or(0.0) + end * along[i]) * 1e4).round() as i64
                        })
                        .collect()
                })
            })
            .collect();
        all.sort();
        all.dedup();
        Some(all)
    };
    corners(old).is_some_and(|c| Some(c) == corners(new))
}

/// The lowest and highest corner of a solid, in tenths of a millimetre.
pub(crate) fn reach(solid: &Value) -> [Vec<i64>; 2] {
    let all = corners_of(solid);
    let along =
        |i: usize, f: fn(i64, i64) -> i64, start: i64| all.iter().fold(start, |m, p| f(m, p[i]));
    [
        (0..3).map(|i| along(i, i64::min, i64::MAX)).collect(),
        (0..3).map(|i| along(i, i64::max, i64::MIN)).collect(),
    ]
}

/// Every point of every curve in a shape, in tenths of a millimetre.
fn corners_of(shape: &Value) -> Vec<Vec<i64>> {
    match shape {
        Value::Object(o) if o.contains_key("points") => {
            let p = o["points"].as_array().into_iter().flatten();
            p.map(|p| {
                p.as_array()
                    .into_iter()
                    .flatten()
                    .filter_map(Value::as_f64)
                    .map(|v| (v * 1e4).round() as i64)
                    .collect()
            })
            .collect()
        }
        Value::Object(o) => o.values().flat_map(corners_of).collect(),
        Value::Array(a) => a.iter().flat_map(corners_of).collect(),
        _ => Vec::new(),
    }
}
