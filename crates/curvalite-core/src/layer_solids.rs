//! A solid for each layer of a wall, for a wall whose layers look different. Where they look alike,
//! the wall is one solid.

use opo_engine::{Body, Part, Profile, build_scene_with_joins};

use crate::meetings::arrange;
use opo_model::Lod;

use crate::Result;
use crate::attributes::layer_part;
use crate::opo::{Engine, WallPlan, heights, standing, wall_material};
use crate::styles::LayerKind;
use crate::tidy::tidy;

/// The areas of the layers from one height to another.
struct Range {
    bottom: f64,
    top: f64,
    areas: Vec<Profile>,
}

impl Engine {
    /// The solids of the layers of one of these walls after joining them all, in the order of its
    /// style and without its openings. A layer of which nothing is left has none.
    pub(crate) fn wall_layers(&self, walls: &[WallPlan], which: usize) -> Result<Vec<Part>> {
        let Some(plan) = walls.get(which) else {
            return Ok(Vec::new());
        };
        let mut ranges: Vec<Range> = Vec::new();
        let heights = heights(walls, plan);
        for (bottom, top) in heights.iter().zip(&heights[1..]) {
            let (there, own) = standing(walls, which, *bottom, *top);
            let areas = self.layer_areas(&there, own)?;
            match ranges.last_mut() {
                Some(last) if last.areas == areas => last.top = *top,
                _ => ranges.push(Range {
                    bottom: *bottom,
                    top: *top,
                    areas,
                }),
            }
        }
        // The first layer of a style is on the right of the wall, and OPO's on the left.
        let kinds = plan.layers.iter().map(|l| l.1).enumerate().rev();
        let solids = kinds.enumerate().filter_map(|(index, (i, kind))| {
            let of: Vec<Body> = ranges.iter().filter_map(|r| r.solid(i)).collect();
            (!of.is_empty()).then(|| part(index, kind, together(of)))
        });
        Ok(solids.collect())
    }

    /// OPO's areas of the layers of one of these walls, from its left to its right.
    fn layer_areas(&self, walls: &[WallPlan], which: usize) -> Result<Vec<Profile>> {
        let meet = arrange(walls, which);
        let walls = meet.walls.iter().map(|w| self.evaluate_wall(w));
        let walls = walls.collect::<Result<Vec<_>>>()?;
        let refs = walls.iter().collect::<Vec<_>>();
        let scene = build_scene_with_joins(&refs, &[], Lod::High, &meet.overrides)?;
        let made = scene.walls.into_iter().nth(meet.which);
        Ok(made.map_or(Vec::new(), |w| w.layers.into_iter().map(|l| l.0).collect()))
    }
}

impl Range {
    fn solid(&self, layer: usize) -> Option<Body> {
        let area = self.areas.get(layer).filter(|a| !is_empty(a))?;
        let place = |p: [f64; 3]| [p[0], p[1], self.bottom];
        Some(tidy(
            area.pulled(&place, [0.0, 0.0, self.top - self.bottom]),
        ))
    }
}

fn is_empty(area: &Profile) -> bool {
    match area {
        Profile::Area { .. } => false,
        Profile::Union { of } => of.iter().all(is_empty),
        Profile::Difference { from, .. } => is_empty(from),
    }
}

/// One solid of several.
pub(crate) fn together(mut of: Vec<Body>) -> Body {
    if of.len() == 1 {
        of.remove(0)
    } else {
        Body::Union { of }
    }
}

fn part(index: usize, kind: LayerKind, body: Body) -> Part {
    Part {
        body,
        material: Some(wall_material(kind).into()),
        part: Some(layer_part(index)),
        category: None,
    }
}
