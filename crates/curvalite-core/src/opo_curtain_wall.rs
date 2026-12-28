//! The OPO object behind curtain walls.

use std::sync::{MutexGuard, PoisonError};

use opo_engine::{Body, Evaluated, Part};

use crate::part_body::PartBody;
use opo_model::Lod;
use serde_json::{Value as Json, json};

use crate::curtain_wall::{CurtainWallStyle, LEAST_PANEL, Through};
use crate::curtain_wall_cells::{self, CellBox, CellShape, Named};
use crate::curtain_wall_corner::Neighbours;
use crate::opo::{Engine, check, check_between, map};
use crate::plan::{Point, add, dot, flat, scale, sub};
use crate::preview::{bounds, solid_lines, volume};
use crate::{Error, Result};

/// The most panels that one curtain wall can have. This many take seconds.
const MOST_PANELS: f64 = 5000.0;

/// With more panels than this, a curtain wall is made too slowly to follow the cursor.
const PANELS_WHILE_DRAGGING: f64 = 40.0;

/// How much of a neighbour is made along with a curtain wall, for the corner between them.
const NEIGHBOUR: f64 = 2.0;

/// The storey heights that OPO makes a curtain wall with. A part one above the other is one storey.
const LEAST_STOREY: f64 = 2.4;
const MOST_STOREY: f64 = 6.0;

/// The styles whose sides are kept. Dragging a size makes many that are never used again.
const KEPT: usize = 64;

/// What decides the shape of a curtain wall, in its own frame: OPO's line goes along x from 0.
#[derive(Debug, Clone, PartialEq)]
pub(crate) struct CurtainWallPlan {
    pub(crate) length: f64,
    pub(crate) height: f64,
    /// The directions of the neighbours that it shares a corner with.
    pub(crate) neighbours: Neighbours,
    /// Its style, without what does not change the shape.
    pub(crate) style: CurtainWallStyle,
    /// Its cells that are not one panel.
    pub(crate) cells: Vec<CellShape>,
    /// The openings of doors and windows in it: closed outlines of `[u, v]`, u along its line from its start and v up
    /// from the bottom OPO makes, in its own units. OPO cuts the panels and members at them.
    pub(crate) holes: Vec<Vec<[f64; 2]>>,
}

/// One strip of a curtain wall with a grid of its own: where its line runs and how far up it starts.
struct Region {
    plan: CurtainWallPlan,
    line: Vec<Point>,
    base: f64,
}

/// The shape of a curtain wall, with its bottom at height 0.
#[derive(Debug, Clone, Default, PartialEq)]
pub struct CurtainWallShape {
    /// The solids: each member of the frame, each cap, each pane and each panel behind one. Empty
    /// when there are too many to follow the cursor.
    pub parts: Vec<Part>,
    /// Where each cell is.
    pub cells: Vec<CellBox>,
    /// The volume of all of them together.
    pub volume: f64,
}

fn mm(v: f64) -> f64 {
    (v * 1e4).round() / 10.0
}

impl CurtainWallPlan {
    /// The height between the middles of the lowest and the highest transom.
    fn between(&self) -> f64 {
        self.height - self.style.transom_width
    }

    fn storeys(&self) -> f64 {
        // OPO adds less than a thousandth of a storey to the one below it.
        let all = self.between() / self.style.storey_height - 0.001;
        all.ceil().max(1.0)
    }

    fn panels(&self) -> f64 {
        let has_spandrels = self.style.spandrel_height > 0.0;
        let rows = self.storeys() * if has_spandrels { 2.0 } else { 1.0 };
        (self.length / self.style.cell_width).round().max(1.0) * rows
    }

    pub(crate) fn is_slow(&self) -> bool {
        let all = self
            .regions()
            .map(|rs| rs.iter().map(|r| r.plan.panels()).sum::<f64>());
        all.is_ok_and(|all| all > PANELS_WHILE_DRAGGING)
    }

    /// The strips with cells of their own that it is made of: one, or those of the split of its style.
    fn regions(&self) -> Result<Vec<Region>> {
        let Some(split) = &self.style.split else {
            return Ok(vec![Region {
                plan: self.clone(),
                line: self.line(),
                base: 0.0,
            }]);
        };
        let whole = if split.stacked {
            self.height
        } else {
            self.length
        };
        let spans = split.spans(whole)?;
        let last = spans.len() - 1;
        let mut regions = Vec::new();
        for (i, ([from, to], part)) in spans.into_iter().zip(&split.parts).enumerate() {
            let mut style = self.style.clone();
            style.split = None;
            style.cell_width = part.cell_width;
            let size = to - from;
            let plan = if split.stacked {
                if size < LEAST_STOREY - 1e-9 {
                    return Err(Error(format!(
                        "A part one above the other must be at least {} mm high. Make the others smaller.",
                        mm(LEAST_STOREY)
                    )));
                }
                style.storey_height = size.min(MOST_STOREY);
                CurtainWallPlan {
                    length: self.length,
                    height: size,
                    neighbours: self.neighbours,
                    style,
                    cells: Vec::new(),
                    holes: Vec::new(),
                }
            } else {
                let [before, after] = self.neighbours;
                let neighbours = [before.filter(|_| i == 0), after.filter(|_| i == last)];
                CurtainWallPlan {
                    length: size,
                    height: self.height,
                    neighbours,
                    style,
                    cells: Vec::new(),
                    holes: Vec::new(),
                }
            };
            let along = if split.stacked { 0.0 } else { from };
            let line = plan
                .line()
                .into_iter()
                .map(|p| [p[0] + along, p[1]])
                .collect();
            let base = if split.stacked { from } else { 0.0 };
            regions.push(Region { plan, line, base });
        }
        Ok(regions)
    }

    /// Refuse sizes for which OPO gives no curtain wall, or one whose frames go through each other
    /// because there is no room for a panel between them.
    pub(crate) fn check(&self) -> Result<()> {
        let regions = self.regions()?;
        for region in &regions {
            region.plan.check_strip()?;
        }
        let all: f64 = regions.iter().map(|r| r.plan.panels()).sum();
        if all > MOST_PANELS {
            return Err(Error(format!(
                "The curtain wall would have {all} panels. It can have {MOST_PANELS}. Draw more than \
                 one, or make the cells larger."
            )));
        }
        Ok(())
    }

    /// The same for one strip with a grid of its own.
    fn check_strip(&self) -> Result<()> {
        let s = &self.style;
        if self.length < s.shortest() - 1e-9 {
            return Err(Error(format!(
                "The curtain wall is too short for a panel between its mullions. It needs to be at \
                 least {} mm long.",
                mm(s.shortest())
            )));
        }
        let (spandrel, least) = (s.spandrel_height, LEAST_PANEL + s.transom_width);
        if spandrel > 0.0 && spandrel < least - 1e-9 {
            return Err(Error(format!(
                "Spandrels of {} mm are too low for their transoms. Make them at least {} mm high, \
                 or 0 for none.",
                mm(spandrel),
                mm(least)
            )));
        }
        let below = (self.storeys() - 1.0) * s.storey_height;
        let full = below + s.transom_width;
        if self.height < full + spandrel + least - 1e-9 {
            let enough = mm(full + spandrel + least);
            return Err(Error(if below > 0.0 {
                format!(
                    "At this height the top storey is too low for its panels. Make the curtain \
                     wall {} mm high, or at least {enough} mm, or give its style another storey \
                     height.",
                    mm(full)
                )
            } else {
                format!(
                    "The curtain wall is too low for its panels. It needs to be at least {enough} \
                     mm high."
                )
            }));
        }
        if self.panels() > MOST_PANELS {
            return Err(Error(format!(
                "The curtain wall would have {} panels. It can have {MOST_PANELS}. Draw more than \
                 one, or make the cells larger.",
                self.panels()
            )));
        }
        Ok(())
    }

    /// OPO's line, with a piece of each neighbour. The frame reaches half a mullion past the line,
    /// except at a corner.
    fn line(&self) -> Vec<Point> {
        let half = self.style.mullion_width / 2.0;
        let [before, after] = self.neighbours;
        let end = [self.length, 0.0];
        let first = match before {
            Some(way) => vec![scale(way, -NEIGHBOUR), [0.0, 0.0]],
            None => vec![[half, 0.0]],
        };
        let last = match after {
            Some(way) => vec![end, add(end, scale(way, NEIGHBOUR))],
            None => vec![sub(end, [half, 0.0])],
        };
        first.into_iter().chain(last).collect()
    }

    /// Whether something here is of this curtain wall and not of a neighbour. The post in a corner
    /// is of the curtain wall that ends there.
    fn has(&self, place: Point) -> bool {
        let beyond = |corner: Point, way: Point| {
            let middle = add(way, [1.0, 0.0]);
            dot(sub(place, corner), middle) > 1e-6
        };
        let [before, after] = self.neighbours;
        before.is_none_or(|way| beyond([0.0, 0.0], way))
            && !after.is_some_and(|way| beyond([self.length, 0.0], way))
    }
}

impl Engine {
    /// The shape of a curtain wall.
    pub(crate) fn curtain_wall_shape(&self, plan: &CurtainWallPlan) -> Result<CurtainWallShape> {
        plan.check()?;
        let regions = plan.regions()?;
        if regions.len() > 1 && !plan.holes.is_empty() {
            return Err(Error::new(
                "Doors and windows in a curtain wall with several grids are not built yet.",
            ));
        }
        let made = regions.iter().map(|r| {
            let style = &r.plan.style;
            self.made_curtain_wall(style, &r.line, r.plan.height, r.base, &[], &plan.holes)?
                .model(Lod::High)
                .map_err(Error::from)
        });
        let made = made.collect::<Result<Vec<_>>>()?;
        let mut named: Vec<Named> = Vec::new();
        for (i, (region, parts)) in regions.iter().zip(&made).enumerate() {
            let cells = curtain_wall_cells::named(i, parts, &region.line);
            named.extend(cells.into_iter().filter(|c| plan.has(c.place)));
        }
        let boxes = curtain_wall_cells::boxes(&named);
        let mut all = Vec::new();
        for (i, (region, parts)) in regions.iter().zip(made).enumerate() {
            let own = curtain_wall_cells::overrides(&named, &boxes, i, &plan.cells);
            if own.is_empty() {
                all.extend(parts);
            } else {
                let style = &region.plan.style;
                let made = self.made_curtain_wall(
                    style,
                    &region.line,
                    region.plan.height,
                    region.base,
                    &own,
                    &plan.holes,
                )?;
                all.extend(made.model(Lod::High)?);
            }
        }
        let back_of_glass = plan.style.glass_thickness / 2.0;
        let mut shape = CurtainWallShape {
            cells: boxes,
            ..CurtainWallShape::default()
        };
        for mut part in all {
            let place = middle(&part.body);
            if !plan.has(place) {
                continue;
            }
            // OPO names no materials here. These are the ones that its panel and frame start with.
            let material = match part.part.as_deref() {
                Some("Panels") if place[1] > back_of_glass => "mineral_wool",
                Some("Panels") => "glass",
                _ => "aluminium",
            };
            part.material.get_or_insert_with(|| material.into());
            // Until OPO cuts a panel that a hole lies inside (library#589), the glass is cut here.
            if part.material.as_deref() == Some("glass") && !plan.holes.is_empty() {
                for body in crate::glass_cut::cut_panel(&part.body, &plan.holes) {
                    let piece = part.clone().with_body(body);
                    shape.volume += volume(&piece.body);
                    shape.parts.push(piece);
                }
                continue;
            }
            shape.volume += volume(&part.body);
            shape.parts.push(part);
        }
        Ok(shape)
    }

    /// Where the front and the back of a style are, measured to the left of OPO's line.
    pub(crate) fn curtain_wall_sides(&self, style: &CurtainWallStyle) -> Result<[f64; 2]> {
        let mut style = style.without_names();
        style.split = None;
        // Supports stand behind the wall, and it is aligned without them.
        style.supports = None;
        let known = self.kept_sides().iter().find(|k| k.0 == style).map(|k| k.1);
        if let Some(sides) = known {
            return Ok(sides);
        }
        let line = [[0.0, 0.0], [style.cell_width, 0.0]];
        let height = style.storey_height + style.transom_width;
        let made = self.made_curtain_wall(&style, &line, height, 0.0, &[], &[])?;
        let parts = made.model(Lod::High)?;
        let sides = parts.iter().filter_map(|p| bounds(&p.body));
        let sides = sides.map(|[low, high]| [low[1], high[1]]);
        let all = sides.reduce(|a, b| [a[0].min(b[0]), a[1].max(b[1])]);
        let sides = all.ok_or_else(|| Error::new("The curtain wall has no parts."))?;
        let mut kept = self.kept_sides();
        if kept.len() >= KEPT {
            kept.clear();
        }
        kept.push((style, sides));
        Ok(sides)
    }

    fn kept_sides(&self) -> MutexGuard<'_, Vec<(CurtainWallStyle, [f64; 2])>> {
        let kept = self.curtain_wall_sides.lock();
        kept.unwrap_or_else(PoisonError::into_inner)
    }

    /// Whether OPO can make a curtain wall of this style.
    pub(crate) fn check_curtain_wall_style(&self, style: &CurtainWallStyle) -> Result<()> {
        let wide = style.split.as_ref().map_or(1.0, |s| {
            4.0 * s.parts.len() as f64 * s.parts.iter().map(|p| p.cell_width).fold(1.0, f64::max)
        });
        let plan = CurtainWallPlan {
            length: style.cell_width.max(style.shortest()) * wide,
            height: style
                .split
                .as_ref()
                .map_or(style.height, |split| split.room_for_checking(style.height)),
            neighbours: [None, None],
            style: style.clone(),
            cells: Vec::new(),
            holes: Vec::new(),
        };
        self.curtain_wall_shape(&plan).map(|_| ())
    }

    fn made_curtain_wall(
        &self,
        s: &CurtainWallStyle,
        line: &[Point],
        height: f64,
        base: f64,
        overrides: &[Json],
        holes: &[Vec<[f64; 2]>],
    ) -> Result<Evaluated<'_>> {
        // Only a curtain wall with an opening takes the object that has the openings input.
        let object = if holes.is_empty() {
            &self.curtain_wall
        } else {
            &self.curtain_wall_openings
        };
        let joint = |has_cap: bool| json!(if has_cap { "captured" } else { "butt_joint" });
        let join = match &s.through {
            Through::Mullions => "u_continuous",
            Through::Transoms => "v_continuous",
            Through::Other(_) => {
                return Err(Error::new(
                    "This version of Curva Lite cannot make this frame.",
                ));
            }
        };
        let mut values = map([
            ("fire_stops", json!(false)),
            ("join", json!(join)),
            ("joint_vertical", joint(s.mullion_caps)),
            ("joint_horizontal", joint(s.transom_caps)),
        ]);
        for (name, what, size) in [
            ("module", "The width of the cells", s.cell_width),
            ("storey_height", "The storey height", s.storey_height),
            (
                "spandrel_height",
                "The height of the spandrels",
                s.spandrel_height,
            ),
            ("mullion_width", "The width of a mullion", s.mullion_width),
            ("mullion_depth", "The depth of a mullion", s.mullion_depth),
            ("transom_width", "The width of a transom", s.transom_width),
            ("transom_depth", "The depth of a transom", s.transom_depth),
            ("cap_depth", "The depth of the caps", s.cap_depth),
            (
                "glass_thickness",
                "The thickness of the glass",
                s.glass_thickness,
            ),
            ("glass_offset", "The gap behind the glass", s.glass_gap),
        ] {
            check_between(object, name, what, size, 1.0)?;
            values.insert(name.into(), json!(size));
        }
        if let Some(grid) = &s.grid {
            grid.opo_values(&mut values);
        }
        if let Some(frame) = &s.frame {
            frame.opo_values(&mut values);
        }
        if let Some(turns) = &s.turns {
            turns.opo_values(&mut values);
        }
        values.insert("has_supports".into(), json!(s.supports.is_some()));
        if let Some(supports) = s.supports {
            for (name, what, size) in [
                (
                    "support_spacing",
                    "The spacing of the supports",
                    supports.spacing,
                ),
                (
                    "support_offset",
                    "The distance of the supports",
                    supports.offset,
                ),
                ("support_width", "The width of a support", supports.width),
                ("support_depth", "The depth of a support", supports.depth),
                ("support_turn", "The turn of a support", supports.turn),
            ] {
                check_between(object, name, what, size, 1.0)?;
                values.insert(name.into(), json!(size));
            }
            values.insert("support_ends".into(), json!(supports.ends));
        }
        // The frame reaches half a transom past the heights that OPO gets, so this puts the bottom
        // of the lowest one on the floor.
        let half = s.transom_width / 2.0;
        let surface = json!({ "baseline": line, "base": base + half, "top": base + height - half });
        let mut slots = map([("surface", surface)]);
        if !overrides.is_empty() {
            slots.insert("overrides".into(), json!(overrides));
        }
        if !holes.is_empty() {
            let holes: Vec<Json> = holes
                .iter()
                .enumerate()
                .map(|(i, outline)| json!({ "id": format!("hole{i}"), "outline": outline }))
                .collect();
            slots.insert("holes".into(), json!(holes));
        }
        let made = object.evaluate(&self.library, &values, &slots, None)?;
        check(object, &made)?;
        Ok(made)
    }

    /// A curtain wall of one grid, away from any corner, as OPO evaluates it.
    pub(crate) fn evaluate_curtain_wall(&self, plan: &CurtainWallPlan) -> Result<Evaluated<'_>> {
        plan.check()?;
        self.made_curtain_wall(
            &plan.style,
            &plan.line(),
            plan.height,
            0.0,
            &[],
            &plan.holes,
        )
    }
}

/// The middle of the corners of a solid, in plan. That of a mitred post is on the mitre.
fn middle(body: &Body) -> Point {
    let mut lines = Vec::new();
    solid_lines(body, &mut lines, &mut Vec::new());
    let points: Vec<Point> = lines.iter().flatten().map(|p| flat(*p)).collect();
    let sum = points.iter().fold([0.0, 0.0], |sum, p| add(sum, *p));
    scale(sum, 1.0 / points.len().max(1) as f64)
}
