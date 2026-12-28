//! The OPO object behind stairs.

use opo_engine::{Body, Context, Evaluated, Loop, Profile};
use opo_model::Lod;
use serde_json::{Value as Json, json};

use crate::opo::{Engine, check, check_between, map};
use crate::plan::{Point, add, scale, sub};
use crate::preview::{Line, curve_line, loop_line, volume};
use crate::stair::{Boards, StairStyle};
use crate::stair_layout::{Layout, first_flight};
use crate::stair_spiral::{Course, Spiral};
use crate::{Error, Result};

/// How far beside the arrow the number of a step stands, as a part of the width.
const ASIDE: f64 = 0.25;

/// What decides the shape of a stair, in its own frame: its foot is the origin and the first flight
/// goes along x.
#[derive(Debug, Clone, PartialEq)]
pub(crate) struct StairPlan {
    /// The number of steps.
    pub(crate) steps: u32,
    /// From foot to top.
    pub(crate) height: f64,
    /// Thickness of the slab under the steps.
    pub(crate) slab: f64,
    /// The boards that it is made of instead.
    pub(crate) boards: Option<Boards>,
    /// Whether its winders are balanced, as VisualARQ's Balanced type.
    pub(crate) balanced: bool,
    /// The depth of the slab at the floor above, or 0 for that of the style.
    pub(crate) top: f64,
    /// The same at the floor below.
    pub(crate) bottom: f64,
    /// Its flights, or its turn.
    pub(crate) course: Course,
    /// The material of each part by name, from its style. A part without one keeps the engine's.
    pub(crate) part_materials: std::collections::BTreeMap<String, String>,
    /// Curved landing edges, from its style. They need the newer OPO stair object.
    pub(crate) curved_landings: bool,
}

/// The shape of a stair, with its foot at height 0.
#[derive(Debug, Clone, PartialEq)]
pub struct StairShape {
    /// The solid.
    pub solid: Body,
    /// Its volume.
    pub volume: f64,
    /// The parts that the solid is joined from, each with its name and material, as OPO gives them
    /// (treads, risers, flights, corner steps and the landings). The solid is the same whether or
    /// not they are kept apart.
    pub parts: Vec<StairPart>,
}

/// A part of a stair, as OPO names it.
#[derive(Debug, Clone, PartialEq, serde::Serialize)]
pub struct StairPart {
    /// The name OPO gives the part, such as `Treads`, or `Landings` for a flat part.
    pub name: String,
    /// The material key OPO gives the part, when it has one.
    pub material: Option<String>,
    /// The part's own solid.
    pub solid: Body,
}

/// One stretch of a stair as OPO made it, from its own foot.
pub(crate) struct Stretch<'a> {
    /// What OPO made of the stretch.
    pub(crate) made: Evaluated<'a>,
    /// The height of its foot in the stair.
    pub(crate) lift: f64,
    /// Whether the plan cut lies below the stretch, so that only its top shows in plan.
    pub(crate) above: bool,
    /// The number of treads before it, so that its own treads are numbered after them.
    pub(crate) numbered: u32,
}

/// The same body, every point raised by `dz`. `None` for a kind of body this does not know.
fn raised(body: &Body, dz: f64) -> Option<Body> {
    let up = |p: &[f64; 3]| [p[0], p[1], p[2] + dz];
    let lift_loop = |l: &Loop| -> Loop {
        Loop(
            l.0.iter()
                .map(|c| {
                    let mut c = c.clone();
                    c.points = c.points.iter().map(up).collect();
                    c
                })
                .collect(),
        )
    };
    Some(match body {
        Body::Extrusion {
            outer,
            holes,
            direction,
        } => Body::Extrusion {
            outer: lift_loop(outer),
            holes: holes.iter().map(lift_loop).collect(),
            direction: *direction,
        },
        Body::Revolution {
            outer,
            holes,
            center,
            axis,
            angle,
            rise,
        } => Body::Revolution {
            outer: lift_loop(outer),
            holes: holes.iter().map(lift_loop).collect(),
            center: up(center),
            axis: *axis,
            angle: *angle,
            rise: *rise,
        },
        Body::Loft { sections } => Body::Loft {
            sections: sections
                .iter()
                .map(|s| s.iter().map(up).collect())
                .collect(),
        },
        Body::Face { outer, holes } => Body::Face {
            outer: lift_loop(outer),
            holes: holes.iter().map(lift_loop).collect(),
        },
        Body::Polyhedron { faces } => Body::Polyhedron {
            faces: faces.iter().map(|f| f.iter().map(up).collect()).collect(),
        },
        Body::Union { of } => Body::Union {
            of: of.iter().map(|b| raised(b, dz)).collect::<Option<_>>()?,
        },
        Body::Difference { from, minus } => Body::Difference {
            from: Box::new(raised(from, dz)?),
            minus: minus.iter().map(|b| raised(b, dz)).collect::<Option<_>>()?,
        },
        _ => return None,
    })
}

/// What a plan shows of a stair besides its solid, at height 0.
#[derive(Debug, Clone, Default, PartialEq)]
pub(crate) struct StairSymbols {
    /// The line where it is cut.
    pub(crate) cut: Vec<Line>,
    /// The line that goes up, with its arrow.
    pub(crate) arrow: Vec<Line>,
    /// The outline of each step above the cut.
    pub(crate) above: Vec<Line>,
    /// The number of each step below the cut, and its place.
    pub(crate) numbers: Vec<(u32, Point)>,
}

impl Engine {
    /// The shape of a stair.
    pub(crate) fn stair_shape(&self, plan: &StairPlan) -> Result<StairShape> {
        let mut named: Vec<StairPart> = Vec::new();
        for stretch in self.evaluate_stair(plan, &Context::default())? {
            for p in stretch.made.model(Lod::High)? {
                let name = p.part.unwrap_or_else(|| "Stair".into());
                // The style's material for the part wins over the engine's.
                let material = plan.part_materials.get(&name).cloned().or(p.material);
                // A stretch was made from zero, so it is raised to the level of its foot.
                let solid = if stretch.lift == 0.0 {
                    p.body
                } else {
                    raised(&p.body, stretch.lift)
                        .ok_or_else(|| Error::new("A part of the stair could not be raised."))?
                };
                named.push(StairPart {
                    name,
                    material,
                    solid,
                });
            }
        }
        let mut parts: Vec<Body> = named.iter().map(|p| p.solid.clone()).collect();
        if let Course::Flights(layout) = &plan.course {
            // TEMPORARY: each flat part is a level box under its landing, its top at the level of the landing
            // before it, until opo-format/library#596 gives OPO a depth per landing. Its underside is one
            // slab below the top.
            let riser = plan.height / f64::from(plan.steps.max(1));
            for (outline, top, depth) in layout.flat_parts(riser, plan.slab) {
                let bottom = top - depth;
                let corners: Vec<[f64; 3]> = outline.iter().map(|p| [p[0], p[1], bottom]).collect();
                let solid = Body::Extrusion {
                    outer: Loop::polygon(&corners),
                    holes: Vec::new(),
                    direction: [0.0, 0.0, depth],
                };
                parts.push(solid.clone());
                named.push(StairPart {
                    name: "Landings".into(),
                    material: plan.part_materials.get("Landings").cloned(),
                    solid,
                });
            }
        }
        let solid = Body::Union { of: parts };
        Ok(StairShape {
            volume: volume(&solid),
            solid,
            parts: named,
        })
    }

    /// What a plan shows of a stair that is cut at a height above its foot.
    pub(crate) fn stair_symbols(&self, plan: &StairPlan, cut: f64) -> Result<StairSymbols> {
        if let Course::Spiral(spiral) = &plan.course {
            return Ok(spiral_symbols(spiral, plan.height, cut));
        }
        let context = Context::default().with_cut_height(cut);
        let mut symbols = StairSymbols::default();
        for stretch in self.evaluate_stair(plan, &context)? {
            for item in stretch.made.plan_symbols(Lod::High)? {
                let lines = item.curves.iter().map(curve_line);
                match (item.class.as_deref(), item.role.as_deref()) {
                    (Some("overhead"), _) => {
                        if let Some(Profile::Area { outer, .. }) = &item.area {
                            symbols.above.push(loop_line(outer));
                        }
                    }
                    // A stretch wholly above the cut has no cut line and no arrow in this plan.
                    (_, Some("break_line")) if !stretch.above => symbols.cut.extend(lines),
                    (_, Some("walking_line")) if !stretch.above => symbols.arrow.extend(lines),
                    _ => {}
                }
            }
            if stretch.above {
                continue;
            }
            let below = stretch
                .made
                .value("for t in treads_xy return if t.n <= j_cut then t else null")?;
            let below = below.as_array().into_iter().flatten();
            symbols.numbers.extend(
                below
                    .filter_map(number)
                    .map(|(n, p)| (n + stretch.numbered, p)),
            );
        }
        Ok(symbols)
    }

    /// The stair as OPO made it: one stretch for each run of stepped flights, each with its level.
    pub(crate) fn evaluate_stair(
        &self,
        plan: &StairPlan,
        context: &Context,
    ) -> Result<Vec<Stretch<'_>>> {
        let riser = plan.height / f64::from(plan.steps.max(1));
        self.check_stair("rise_value", "The stair's height", plan.height, 1.0)?;
        self.check_stair("max_riser", "The riser", riser, 1.0)?;
        match &plan.course {
            Course::Flights(layout) => self.evaluate_flights(plan, layout, riser, context),
            Course::Spiral(spiral) => Ok(vec![Stretch {
                made: self.evaluate_spiral(plan, spiral, riser, context)?,
                lift: 0.0,
                above: false,
                numbered: 0,
            }]),
        }
    }

    fn evaluate_flights(
        &self,
        plan: &StairPlan,
        layout: &Layout,
        riser: f64,
        context: &Context,
    ) -> Result<Vec<Stretch<'_>>> {
        // OPO has one width for each side of the middle.
        self.check_stair("left_width", "The stair's width", layout.width, 2.0)?;
        let half = layout.width / 2.0;
        let mut values = map([
            ("rise_mode", json!("value")),
            ("rise_value", json!(plan.height)),
            // OPO takes as many steps as this needs, so rounding must not add one.
            ("max_riser", json!(riser * (1.0 + 1e-9))),
            ("left_width", json!(half)),
            ("right_width", json!(half)),
            ("corners", json!("landings")),
            ("railing_right", json!(false)),
            ("railing_left", json!(false)),
        ]);
        if let Some(boards) = plan.boards {
            self.check_boards(boards)?;
            values.insert("structure".into(), json!("boards"));
            values.insert("tread_thickness".into(), json!(boards.tread_thickness));
            values.insert("nosing".into(), json!(boards.nosing));
            if boards.riser_thickness > 0.0 {
                values.insert("riser_thickness".into(), json!(boards.riser_thickness));
            } else {
                values.insert("riser_type".into(), json!("open"));
            }
        } else {
            self.check_slab(plan.slab)?;
            let fewest = first_flight(riser, layout.tread, plan.slab);
            if layout.treads.first().is_some_and(|t| *t < fewest) {
                return Err(Error(format!(
                    "The first flight is lower than the slab under it. It needs at least \
                     {fewest} treads, or a thinner slab."
                )));
            }
            values.insert("waist_thickness".into(), json!(plan.slab));
            for (name, what, size) in [
                ("top_thickness", "The thickness at the top", plan.top),
                (
                    "bottom_thickness",
                    "The thickness at the bottom",
                    plan.bottom,
                ),
            ] {
                if size != 0.0 {
                    self.check_stair(name, what, size, 1.0)?;
                    values.insert(name.into(), json!(size));
                }
            }
        }
        // Balanced stairs, and a turn of 120° or more at a landing, are made by the newer walkline.
        // Other stairs keep the one they had, so that they look the same.
        // Curved landing edges are an option of the newer walkline only, so a stair without them keeps the present one.
        let object = if plan.balanced || layout.is_sharp() || plan.curved_landings {
            &self.stair_sharp
        } else {
            &self.stair
        };
        if plan.curved_landings {
            values.insert("landing_edges".into(), json!("arc"));
        }
        if plan.balanced {
            // Winders at every turn, each step as deep on the middle line.
            values.insert("corners".into(), json!("winders"));
            values.insert("balancing".into(), json!("linear"));
        }
        // Each stretch of stepped flights is made on its own from zero, so its steps never run through a flat
        // flight; it is raised to the level of its foot afterwards.
        let mut stretches = Vec::new();
        for run in layout.runs(plan.height, riser) {
            let mut values = values.clone();
            values.insert("rise_value".into(), json!(run.rise));
            let line = map([("walkline", json!(run.walkline))]);
            // The cut is measured from the storey, so a stretch that starts higher has its cut lower down.
            let mut run_context = *context;
            // A stretch wholly above the cut is cut at its foot, and shows no cut line (see `above`).
            run_context.cut_height = (context.cut_height - run.lift).max(0.0);
            let made = object.evaluate_in(&self.library, &values, &line, None, &run_context)?;
            check(object, &made)?;
            stretches.push(Stretch {
                made,
                lift: run.lift,
                above: context.cut_height < run.lift,
                numbered: run.numbered,
            });
        }
        Ok(stretches)
    }

    /// A spiral stair is OPO's curved stair along an arc: a block under each tread, or the tread
    /// boards alone.
    fn evaluate_spiral(
        &self,
        plan: &StairPlan,
        spiral: &Spiral,
        riser: f64,
        context: &Context,
    ) -> Result<Evaluated<'_>> {
        spiral.check()?;
        let half = spiral.width / 2.0;
        let mut values = map([
            ("rise_mode", json!("value")),
            ("rise_value", json!(plan.height)),
            ("max_riser", json!(riser * (1.0 + 1e-9))),
            ("left_width", json!(half)),
            ("right_width", json!(half)),
            ("min_inner_going", json!(0.0)),
        ]);
        check_between(
            &self.spiral,
            "left_width",
            "The stair's width",
            spiral.width,
            2.0,
        )?;
        let (structure, name, what, size) = match plan.boards {
            Some(boards) => (
                "treads",
                "tread_thickness",
                "The thickness of a tread board",
                boards.tread_thickness,
            ),
            None => (
                "blocks",
                "waist_thickness",
                "The thickness of the slab",
                plan.slab,
            ),
        };
        check_between(&self.spiral, name, what, size, 1.0)?;
        values.insert("structure".into(), json!(structure));
        values.insert(name.into(), json!(size));
        let line = map([("walkline", spiral.walkline())]);
        let made = self
            .spiral
            .evaluate_in(&self.library, &values, &line, None, context)?;
        check(&self.spiral, &made)?;
        Ok(made)
    }

    /// Whether OPO can make a stair of this style.
    pub(crate) fn check_stair_style(&self, style: &StairStyle) -> Result<()> {
        match style.boards {
            Some(boards) => self.check_boards(boards),
            None => self.check_slab(style.slab_thickness),
        }
    }

    fn check_boards(&self, boards: Boards) -> Result<()> {
        let what = "The thickness of a tread board";
        self.check_stair("tread_thickness", what, boards.tread_thickness, 1.0)?;
        if boards.nosing != 0.0 {
            self.check_stair("nosing", "The nosing", boards.nosing, 1.0)?;
        }
        if boards.riser_thickness != 0.0 {
            let what = "The thickness of a riser board";
            self.check_stair("riser_thickness", what, boards.riser_thickness, 1.0)?;
        }
        Ok(())
    }

    fn check_slab(&self, thickness: f64) -> Result<()> {
        let what = "The thickness of the slab";
        self.check_stair("waist_thickness", what, thickness, 1.0)
    }

    fn check_stair(&self, value: &str, what: &str, size: f64, parts: f64) -> Result<()> {
        check_between(&self.stair, value, what, size, parts)
    }
}

/// What a plan shows of a spiral stair cut this far above its foot.
fn spiral_symbols(spiral: &Spiral, height: f64, cut: f64) -> StairSymbols {
    let riser = height / f64::from(spiral.steps.max(1));
    let below = ((cut / riser + 1e-9).floor().max(0.0) as u32).min(spiral.steps);
    let closed = |mut ring: Vec<Point>| {
        ring.extend(ring.first().copied());
        ring.into_iter().map(|[x, y]| [x, y, 0.0]).collect()
    };
    let line = |l: Vec<Point>| l.into_iter().map(|[x, y]| [x, y, 0.0]).collect();
    StairSymbols {
        cut: (below < spiral.steps)
            .then(|| line(spiral.slash(below)))
            .into_iter()
            .collect(),
        arrow: spiral.arrow().into_iter().map(line).collect(),
        above: (below + 1..=spiral.steps)
            .map(|s| closed(spiral.outline(s)))
            .collect(),
        numbers: (1..=below).map(|s| spiral.number(s)).collect(),
    }
}

/// The number of a step and the place for it: in the middle of the step, but beside the arrow. OPO
/// names the left front corner first and then the right one.
fn number(tread: &Json) -> Option<(u32, Point)> {
    let corner = |p: &Json| Some([p.get(0)?.as_f64()?, p.get(1)?.as_f64()?]);
    let corners = tread.get("poly")?.as_array()?.iter().map(corner);
    let corners: Vec<Point> = corners.collect::<Option<_>>()?;
    let across = sub(*corners.first()?, *corners.get(1)?);
    let sum = corners.iter().copied().fold([0.0, 0.0], add);
    let middle = scale(sum, 1.0 / corners.len() as f64);
    let number = tread.get("n")?.as_f64()?;
    Some((number as u32, add(middle, scale(across, ASIDE))))
}
