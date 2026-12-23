//! The slopes of a roof with a slope for each edge, as the engine lays them out. Each slope is a plane over its own
//! outline in plan, so an opening on it can be placed where its plane is.

use serde::Serialize;

use crate::plan::{Point, left_of};
use crate::roof::Roof;

/// One slope of a roof.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct Face {
    /// The edge it slopes from, counted from 1 as the settings count them.
    pub edge: usize,
    /// Its outline in the model, counter-clockwise.
    pub outline: Vec<Point>,
    /// The unit normal of its plane, pointing up.
    pub normal: [f64; 3],
}

/// The slopes of a roof. An edge that no setting names has the slope of the roof.
pub(crate) fn of(roof: &Roof) -> Result<Vec<Face>, String> {
    let n = roof.area.boundary.len();
    let origin = roof.area.boundary.first().copied().unwrap_or_default();
    let x = roof.direction();
    let y = left_of(x);
    let mut slopes = vec![roof.settings.slope; n];
    for e in &roof.settings.edge_slopes {
        if (1..=n).contains(&e.edge) {
            slopes[e.edge - 1] = e.angle;
        }
    }
    // The engine works in the roof's own scale, as the solid does.
    let boundary: Vec<Point> = roof
        .local_ring()
        .iter()
        .map(|p| [p[0] / roof.scale, p[1] / roof.scale])
        .collect();
    let engine = opo_feel::roof::roof_planes(&boundary, &slopes, None)?;
    let model = |p: &Point| {
        let (a, b) = (p[0] * roof.scale, p[1] * roof.scale);
        [
            origin[0] + a * x[0] + b * y[0],
            origin[1] + a * x[1] + b * y[1],
        ]
    };
    Ok(engine
        .slopes
        .iter()
        .map(|f| Face {
            edge: f.edge + 1,
            outline: f.pts.iter().map(model).collect(),
            normal: f.normal,
        })
        .collect())
}
