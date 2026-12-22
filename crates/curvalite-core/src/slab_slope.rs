//! The slope of a slab, as the newer OPO slab takes it: an angle, the direction it rises in and how its edges are cut.
//! Until that OPO is here, a slab with a slope is refused.

use serde::{Deserialize, Serialize};

use crate::{Error, Result};

/// How the outer edges of a sloped slab are cut.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum EdgeCut {
    /// Upright.
    #[default]
    Plumb,
    /// Square to the slope.
    Square,
    /// At the low edge the slab ends in a level face.
    Level,
}

/// The slope of a slab. A level slab has none.
#[derive(Debug, Clone, Copy, PartialEq, Serialize, Deserialize)]
pub struct SlabSlope {
    /// Degrees from level.
    pub angle: f64,
    /// The direction in plan in which the slab rises, in degrees counter-clockwise from x.
    pub direction: f64,
    /// How the edges are cut.
    #[serde(default)]
    pub edge: EdgeCut,
}

impl SlabSlope {
    /// Whether its values can be used.
    pub(crate) fn check(&self) -> Result<()> {
        if !(self.angle > 0.0 && self.angle <= 80.0 && self.direction.is_finite()) {
            return Err(Error::new(
                "The slope of a slab must be more than 0° and at most 80°.",
            ));
        }
        Ok(())
    }
}

/// The slope of a flat ring of corners in space, or none when it is level, and the height of its lowest corner.
/// Corners may be `tolerance` out of the plane.
pub fn of_ring(ring: &[[f64; 3]], tolerance: f64) -> Result<(Option<SlabSlope>, f64)> {
    let count = ring.len();
    let not_flat =
        || Error::new("A sloped slab needs a flat boundary that does not stand upright.");
    if count < 3 {
        return Err(not_flat());
    }
    // The normal of the whole ring, which one odd corner does not turn much.
    let mut normal = [0.0; 3];
    let mut middle = [0.0; 3];
    for i in 0..count {
        let (a, b) = (ring[i], ring[(i + 1) % count]);
        for axis in 0..3 {
            let (u, v) = ((axis + 1) % 3, (axis + 2) % 3);
            normal[axis] += (a[u] - b[u]) * (a[v] + b[v]);
            middle[axis] += a[axis] / count as f64;
        }
    }
    let length = normal.iter().map(|n| n * n).sum::<f64>().sqrt();
    if length <= 0.0 {
        return Err(not_flat());
    }
    let turned = if normal[2] < 0.0 { -length } else { length };
    let n = normal.map(|v| v / turned);
    let off = |p: &[f64; 3]| (0..3).map(|i| (p[i] - middle[i]) * n[i]).sum::<f64>();
    if n[2] < 1e-3 || ring.iter().any(|p| off(p).abs() > tolerance) {
        return Err(not_flat());
    }
    let low = ring.iter().map(|p| p[2]).fold(f64::INFINITY, f64::min);
    let high = ring.iter().map(|p| p[2]).fold(f64::NEG_INFINITY, f64::max);
    let slope = (high - low > tolerance).then(|| SlabSlope {
        angle: n[2].min(1.0).acos().to_degrees(),
        direction: (-n[1]).atan2(-n[0]).to_degrees().rem_euclid(360.0),
        edge: EdgeCut::default(),
    });
    Ok((slope, low))
}

#[cfg(test)]
mod tests {
    use super::*;

    fn near(a: f64, b: f64) -> bool {
        (a - b).abs() < 1e-9
    }

    #[test]
    fn a_ring_gives_its_angle_and_the_way_it_rises() {
        // 1 m up over 1 m along y, drawn either way round.
        let mut ring = [
            [0.0, 0.0, 2.0],
            [4.0, 0.0, 2.0],
            [4.0, 1.0, 3.0],
            [0.0, 1.0, 3.0],
        ];
        for _ in 0..2 {
            let (slope, low) = of_ring(&ring, 1e-6).unwrap();
            let slope = slope.unwrap();
            assert!(
                near(slope.angle, 45.0) && near(slope.direction, 90.0),
                "{slope:?}"
            );
            assert!(near(low, 2.0));
            ring.reverse();
        }
    }

    #[test]
    fn a_level_ring_has_no_slope_and_a_bent_or_upright_one_is_refused() {
        let level = [[0.0, 0.0, 1.0], [4.0, 0.0, 1.0], [4.0, 3.0, 1.0]];
        assert_eq!(of_ring(&level, 1e-6).unwrap(), (None, 1.0));
        let bent = [
            [0.0, 0.0, 0.0],
            [4.0, 0.0, 0.0],
            [4.0, 3.0, 1.0],
            [0.0, 3.0, 0.0],
        ];
        assert!(of_ring(&bent, 1e-6).is_err());
        let upright = [[0.0, 0.0, 0.0], [4.0, 0.0, 0.0], [4.0, 0.0, 3.0]];
        assert!(of_ring(&upright, 1e-6).is_err());
    }

    #[test]
    fn a_sloped_slab_is_above_what_0_1_3_reads_and_waits_for_opo() {
        let dir = std::path::Path::new(env!("CARGO_MANIFEST_DIR")).join("../../opo");
        let mut s = crate::Session::open(&dir).unwrap();
        let id = crate::model::Id::from_u128(1);
        let add = serde_json::from_value(serde_json::json!({ "do": "add_slab", "id": id,
            "outline": { "kind": "rectangle", "from": [0, 0], "to": [4, 3], "along": [1, 0] } }))
        .unwrap();
        s.apply(&[add]).unwrap();
        let mut model = s.model().clone();
        let slab = model.slabs.get_mut(&id).unwrap();
        let level = serde_json::to_string(slab).unwrap();
        assert!(!level.contains("slope"));
        slab.settings.slope = Some(SlabSlope {
            angle: 10.0,
            direction: 0.0,
            edge: EdgeCut::Plumb,
        });
        model.reset_next();
        model.raise_to_next();
        let slab = &model.slabs[&id];
        assert_eq!(slab.version, crate::versions::SLAB_SLOPED);
        // Refused as too new for now, and with its own reason at a version that is read.
        assert!(slab.check().is_err());
        let mut slab = slab.clone();
        slab.version = crate::versions::SLAB;
        assert!(slab.check().unwrap_err().0.contains("newer OPO"));
    }
}
