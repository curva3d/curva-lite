//! The OPO objects behind walls, doors, openings and slabs: loading them, giving them their values,
//! and getting back solids. All building shapes come from here, and those of columns and beams from
//! [`crate::opo_profile`], windows from [`crate::opo_window`], stairs from [`crate::opo_stair`]
//! railings from [`crate::opo_railing`] and curtain
//! walls from [`crate::opo_curtain_wall`].

use std::collections::HashMap;
use std::path::Path;
use std::sync::{Arc, Mutex, MutexGuard, PoisonError};

use opo_engine::{Body, Context, Evaluated, Library, NurbsCurve, Object, Part};

use crate::curve_path::split_arcs;
use opo_model::{Limits, Lod, ParameterType, Severity};
use serde::Serialize;
use serde_json::{Map, Value as Json, json};

use crate::area::Area;
use crate::attributes::layer_part;
use crate::curtain_wall::CurtainWallStyle;
use crate::door_style::{DoorStyle, OpeningKind};
use crate::join::gave_up;
use crate::layer_solids::together;
use crate::layers::layer_lines;
use crate::meetings::arrange;
use crate::model::{Door, DoorKind, Side};
use crate::opo_window::WindowPlan;
use crate::plan::Point;
use crate::preview::{Line, base_lines, solid_lines};
use crate::slab::SlabAlignment;
use crate::styles::{LayerKind, Wrap};
use crate::tidy::tidy;
use crate::{Error, Result};

/// The OPO objects, below the folder that ships with the plug-in.
const WALL: &str = "library/templates/IfcWall";
/// The curved wall: the same class, with an arc in its path (opo-format/library b0312fa, see its SOURCE.md).
const WALL_CURVED: &str = "library/templates/IfcWallCurved";
const DOOR: &str = "examples/door/single-swing-door";
const OPENING: &str = "library/templates/IfcOpeningElement";
const SLAB: &str = "library/templates/IfcSlab";
const SLAB_SLOPED: &str = "library/templates/IfcSlabSloped";
const COLUMN: &str = "library/templates/IfcColumn";
const BEAM: &str = "library/templates/IfcBeam";
const WINDOW: &str = "library/objects/window-casement";
const STAIR: &str = "library/objects/stair-walkline";
/// The newer stair walkline, which makes a corner of 120° or more a landing.
const STAIR_SHARP: &str = "library/objects/stair-walkline-next";
const SPIRAL: &str = "library/objects/stair-curved";
const RAILING: &str = "library/objects/railing-guard";
const CURTAIN_WALL: &str = "library/objects/curtain-wall-stick";
// The same object, built from library b0312fa, which takes the openings of doors and windows (holes). Used only for a curtain
// wall that has one, so every other curtain wall comes out as it did.
const CURTAIN_WALL_OPENINGS: &str = "library/objects/curtain-wall-stick-openings";
const ROOF: &str = "library/objects/roof-pitched";
// The newer pitched roof of library 8cd5c66 (0.13.1). It takes a square cut at the eaves and a flat cut-off, which the older one
// does not. Used only for a roof that has one of them, so every other roof comes out as it did.
const ROOF_NEWER: &str = "library/objects/roof-pitched-013";

/// Parts of doors and windows that are not drawn yet: handles come in a later step.
pub(crate) const HIDDEN_PART: &str = "Hardware";

/// The thickness an opening outside a wall is drawn with: the one OPO itself starts with.
const FREE_THICKNESS: f64 = 0.2;

/// Heights closer together than this are the same.
const SAME_HEIGHT: f64 = 1e-6;

/// Door shapes kept for reuse. Dragging a size makes many that are never used again.
const KEPT_SHAPES: usize = 256;

/// The OPO engine with the objects Curva Lite uses.
pub struct Engine {
    pub(crate) library: Arc<Library>,
    pub(crate) wall: Arc<Object>,
    pub(crate) wall_curved: Arc<Object>,
    pub(crate) door: Object,
    /// The draft sliding door, for doors whose style is sliding.
    pub(crate) sliding_door: Object,
    /// The draft folding door, for doors whose style is folding.
    pub(crate) folding_door: Object,
    /// The draft double swing door, for doors whose style is double swing.
    pub(crate) double_swing_door: Object,
    /// The draft pocket door, for doors whose style is pocket.
    pub(crate) pocket_door: Object,
    /// The draft sliding window, for windows whose style is sliding.
    pub(crate) sliding_window: Object,
    /// The newer casement, for windows whose style has a sash angle.
    pub(crate) casement_sash: Object,
    /// The entrance door, for doors whose style is an entrance.
    pub(crate) entrance_door: Object,
    /// The hung window object, for windows whose style is hung.
    pub(crate) hung_window: Object,
    /// The top and bottom hung window object, for windows whose style is top and bottom hung.
    pub(crate) top_bottom_hung_window: Object,
    pub(crate) opening: Object,
    pub(crate) slab: Object,
    pub(crate) slab_sloped: Object,
    pub(crate) column: Object,
    pub(crate) beam: Object,
    pub(crate) window: Object,
    /// The casement with glazing bars on the leaf, for a window whose style has them so.
    pub(crate) casement_bars: Object,
    pub(crate) stair: Object,
    /// The newer stair walkline, for a stair with a turn of 120° or more at a landing.
    pub(crate) stair_sharp: Object,
    /// The curved stair, for spiral stairs.
    pub(crate) spiral: Object,
    pub(crate) railing: Object,
    pub(crate) curtain_wall: Object,
    /// The curtain wall object that takes openings: see [`CURTAIN_WALL_OPENINGS`].
    pub(crate) curtain_wall_openings: Object,
    pub(crate) roof: Object,
    /// The newer roof, for roofs with a square cut at the eaves or a flat cut-off: see [`ROOF_NEWER`].
    pub(crate) roof_newer: Object,
    pub(crate) curtain_wall_sides: Mutex<Vec<(CurtainWallStyle, [f64; 2])>>,
    doors: Mutex<HashMap<DoorKey, Arc<DoorShape>>>,
}

/// Values by name, as OPO takes them.
type Values = Map<String, Json>;

/// A wall to join with others: the middle line after cleanup.
#[derive(Debug, Clone, PartialEq)]
pub struct WallPlan {
    /// The middle line.
    pub line: [Point; 2],
    /// A point on the arc from `line[0]` through it to `line[1]`, for a curved wall. `None` for a straight one.
    pub through: Option<Point>,
    /// The layers of its style, from left to right. Their names do not change its shape.
    pub layers: Vec<(f64, LayerKind)>,
    /// How each of its layers wraps, in the same order. Empty: none of them.
    pub wraps: Vec<Wrap>,
    /// How much higher its bottom is than that of the wall whose shape is asked for.
    pub bottom: f64,
    /// The height.
    pub height: f64,
    /// How many times thicker it is than its style.
    pub scale: f64,
    /// Which wall it is, for the choices that name walls. `None` for a wall that is only a shape.
    pub id: Option<crate::model::Id>,
    /// The choices of how it meets other walls.
    pub meets: Vec<Meet>,
}

/// The choice of how some walls meet (docs/behaviour/26), as a wall holds it.
#[derive(Debug, Clone, PartialEq)]
pub struct Meet {
    /// The walls that meet, itself included.
    pub with: Vec<crate::model::Id>,
    /// The kind.
    pub kind: crate::joint_choice::JoinSetting,
    /// The sort order, from 1.
    pub order: u32,
}

/// The shape of a wall, with its bottom at height 0.
#[derive(Debug, Clone, PartialEq)]
pub struct WallShape {
    /// The solid.
    pub solid: Body,
    /// The lines between its layers, on top of it. Openings that go through the top interrupt them.
    pub layer_lines: Vec<Line>,
    /// The arcs among them, for a curved wall: each as its start, a point on it and its end.
    pub layer_arcs: Vec<[[f64; 3]; 3]>,
    /// The same lines at every height, without any opening.
    pub layers: Vec<LayersBetween>,
    /// A solid for each layer, when they look different. Otherwise it is empty.
    pub parts: Vec<Part>,
    /// The openings and columns that interrupt its lines in a plan. What slabs took is not among them: the box
    /// round such a piece can be far larger than the piece.
    pub holes: Vec<Body>,
    /// Why it is shown without what slabs take from it, for the user.
    pub uncut: Option<String>,
    /// Whether other objects took some of its space, which only the shape in the model shows.
    pub is_cut: bool,
}

/// The lines between the layers of a wall over a range of heights where the same walls join it.
#[derive(Debug, Clone, PartialEq)]
pub struct LayersBetween {
    /// Where the range starts.
    pub bottom: f64,
    /// Where it ends.
    pub top: f64,
    /// The lines, at that height.
    pub lines: Vec<Line>,
    /// The lines that are arcs of a curved wall, each as its start, a point on it and its end. Empty for a straight wall.
    pub arcs: Vec<[[f64; 3]; 3]>,
}

impl WallShape {
    /// The lines between its layers at a height, without any opening.
    pub fn layer_lines_at(&self, height: f64) -> Vec<Line> {
        let range = self.layers.iter().find(|r| height <= r.top);
        let mut lines = range
            .or(self.layers.last())
            .map_or(Vec::new(), |r| r.lines.clone());
        lines.iter_mut().flatten().for_each(|p| p[2] = height);
        lines
    }

    /// The arcs between its layers at a height, without any opening.
    pub fn layer_arcs_at(&self, height: f64) -> Vec<[[f64; 3]; 3]> {
        let range = self.layers.iter().find(|r| height <= r.top);
        let mut arcs = range
            .or(self.layers.last())
            .map_or(Vec::new(), |r| r.arcs.clone());
        arcs.iter_mut().flatten().for_each(|p| p[2] = height);
        arcs
    }
}

impl WallPlan {
    /// The thickness of its style.
    pub fn thickness(&self) -> f64 {
        self.layers.iter().map(|l| l.0).sum()
    }

    fn top(&self) -> f64 {
        self.bottom + self.height
    }
}

/// The heights where another wall that joins this one starts or ends, with its own bottom and top.
pub(crate) fn heights(walls: &[WallPlan], own: &WallPlan) -> Vec<f64> {
    let between = |z: &f64| *z > SAME_HEIGHT && *z < own.height - SAME_HEIGHT;
    let ends = walls.iter().flat_map(|w| [w.bottom, w.top()]);
    let mut all: Vec<f64> = ends.filter(between).collect();
    all.extend([0.0, own.height]);
    all.sort_by(f64::total_cmp);
    all.dedup_by(|a, b| (*a - *b).abs() < SAME_HEIGHT);
    all
}

/// The walls that stand from one height to another, as high as the one that is asked for, and which
/// of them that is.
pub(crate) fn standing(
    walls: &[WallPlan],
    which: usize,
    bottom: f64,
    top: f64,
) -> (Vec<WallPlan>, usize) {
    let (mut there, mut own) = (Vec::new(), 0);
    for (i, wall) in walls.iter().enumerate() {
        let is_there = wall.bottom <= bottom + SAME_HEIGHT && top <= wall.top() + SAME_HEIGHT;
        if i == which {
            own = there.len();
        }
        if is_there || i == which {
            there.push(WallPlan {
                bottom: 0.0,
                height: walls[which].height,
                ..wall.clone()
            });
        }
    }
    (there, own)
}

/// What decides the shape of a slab.
#[derive(Debug, Clone, PartialEq)]
pub struct SlabPlan {
    /// The boundary and holes of each piece.
    pub pieces: Vec<Area>,
    /// Its layers, from top to bottom.
    pub layers: Vec<(f64, LayerKind)>,
    /// Which part of it is at height 0.
    pub alignment: SlabAlignment,
    /// Whether its layers look different, so that each is a solid of its own.
    pub is_split: bool,
    /// Its slope, with the direction in the frame of the slab.
    pub slope: Option<crate::slab_slope::SlabSlope>,
    /// What touches it, which cuts it and is cut by it.
    pub near: crate::cuts::Near,
    /// The roofs that reach it.
    pub(crate) roofs: Vec<crate::roof_cuts::RoofNear>,
}

/// The shape of a slab, with its boundary at height 0.
#[derive(Debug, Clone, PartialEq)]
pub struct SlabShape {
    /// The solid.
    pub solid: Body,
    /// The lines between its layers, around its sides and those of its holes.
    pub layer_lines: Vec<Line>,
    /// Its area, without its holes.
    pub area: f64,
    /// Its thickness.
    pub thickness: f64,
    /// The solids of each layer, when they look different: one for each piece. Otherwise it is empty.
    pub parts: Vec<Part>,
    /// Why it is shown without what walls and slabs take from it, for the user.
    pub uncut: Option<String>,
    /// The same as for a wall.
    pub is_cut: bool,
}

/// The material that OPO has for a kind of layer of a wall.
pub fn wall_material(kind: LayerKind) -> &'static str {
    match kind {
        LayerKind::Core => "concrete_block",
        LayerKind::Finish => "plaster",
    }
}

/// The same for a slab.
pub fn slab_material(kind: LayerKind) -> &'static str {
    match kind {
        LayerKind::Core => "reinforced_concrete",
        LayerKind::Finish => "cement_screed",
    }
}

/// Layers as OPO reads them.
pub(crate) fn layer_values(
    layers: &[(f64, LayerKind)],
    wraps: &[Wrap],
    scale: f64,
    material: fn(LayerKind) -> &'static str,
) -> Json {
    let layer = |(i, &(thickness, kind)): (usize, &(f64, LayerKind))| {
        let is_core = kind == LayerKind::Core;
        let mut value = json!({
            "material": material(kind),
            "thickness": thickness * scale,
            "function": if is_core { "structure" } else { "finish" },
            "core": is_core
        });
        // Only what is set is said, so a wall without wrapping gives OPO the same layers as before.
        if let Some(wrap) = wraps.get(i).filter(|w| !w.is_none()) {
            value["wrap"] = json!(wrap.key());
        }
        value
    };
    layers.iter().enumerate().map(layer).collect()
}

/// What decides the shape of a door, an opening or a window.
#[derive(Debug, Clone, PartialEq)]
pub struct DoorValues {
    /// What it is.
    pub kind: DoorKind,
    /// Width of the opening.
    pub width: f64,
    /// Height of the opening.
    pub height: f64,
    /// Thickness of its wall, or `None` when it stands free.
    pub wall: Option<f64>,
    /// How far the leaf is open in plan, in degrees.
    pub angle: f64,
    /// How far the leaf stands open in the model, in degrees.
    pub open: f64,
    /// The depth of an opening that does not go right through, and the face it is cut from.
    pub recess: Option<(f64, Side)>,
    /// Which image it is of OPO's door, whose hinges are at the start and which opens to the left.
    pub mirrored: Mirrored,
    /// The rest of what a window is.
    pub window: Option<WindowPlan>,
    /// The parts of a door that its style decides.
    pub plan: Option<DoorStyle>,
    /// The corners of the hole of an opening that is not a rectangle, for its size.
    pub outline: Option<Vec<Point>>,
    /// For a sliding door: whether its leaf slides to the left, seen from the front.
    pub slides_left: bool,
}

impl DoorValues {
    /// What OPO is told of the wall. The kinds that OPO made later ask for its two faces, seen from its middle. Without it a door is made for a wall of OPO's own thickness.
    pub(crate) fn host(&self) -> Option<Map<String, Json>> {
        self.wall.map(|t| {
            map([
                ("thickness", json!(t)),
                ("face_front", json!(t / 2.0)),
                ("face_back", json!(t / 2.0)),
            ])
        })
    }
}

/// A mirror image of a door. The fourth way to hang it, with both the other way round, is the
/// same door turned half a turn.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq, Hash)]
pub enum Mirrored {
    /// As OPO draws it.
    #[default]
    No,
    /// The hinges are at the other end.
    Along,
    /// It opens to the other side.
    Across,
}

/// The same values in a form that can be looked up.
type DoorKey = (DoorKind, [u64; 6], bool, Mirrored, String);

impl DoorValues {
    fn key(&self) -> DoorKey {
        let (depth, side) = self.recess.unwrap_or((-1.0, Side::Left));
        let wall = self.wall.unwrap_or(-1.0);
        let numbers = [self.width, self.height, wall, self.angle, depth, self.open];
        let is_left = side == Side::Left;
        // A window has too many values to name here.
        let window = json!((&self.window, &self.plan, &self.outline)).to_string();
        (
            self.kind,
            numbers.map(f64::to_bits),
            is_left,
            self.mirrored,
            window,
        )
    }
}

/// The shape of a door: x along the wall, y to its left, z up, with the middle of the opening
/// at the bottom as origin.
#[derive(Debug, Clone, Default, PartialEq)]
pub struct DoorShape {
    /// The solids.
    pub parts: Vec<Part>,
    /// What it cuts from its wall.
    pub opening: Option<Body>,
    /// The edges of an opening's hole on both its sides. A door has none: its solids are seen.
    pub outline: Vec<Line>,
    /// Depth of the frame.
    pub depth: f64,
    /// The open leaf and its swing, in plan.
    pub swing: Vec<NurbsCurve>,
}

/// A material named by the solids.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct Material {
    /// The key solids use.
    pub key: String,
    /// The name to show.
    pub label: String,
    /// The colour, `#rrggbb`.
    pub colour: Option<String>,
}

impl Engine {
    /// Load the objects from the folder that ships with the plug-in.
    pub fn open(folder: &Path) -> Result<Engine> {
        // A file that is opened again gets another try at what did not end before.
        crate::join::JOINS.forget();
        crate::cuts::WATCH.forget();
        let library = Library::new(folder);
        let load = |name: &str| {
            library.load(&folder.join(name)).map_err(|e| {
                Error(format!(
                    "Curva Lite's object files could not be read. Install Curva Lite again. ({e})"
                ))
            })
        };
        let (wall, door) = (load(WALL)?, load(DOOR)?);
        let wall_curved = load(WALL_CURVED)?;
        let sliding_door = load(crate::sliding_door::SLIDING_DOOR)?;
        let folding_door = load(crate::folding_door::FOLDING_DOOR)?;
        let double_swing_door = load(crate::double_swing_door::DOUBLE_SWING_DOOR)?;
        let pocket_door = load(crate::pocket_door::POCKET_DOOR)?;
        let sliding_window = load(crate::sliding_window::SLIDING_WINDOW)?;
        let casement_sash = load(crate::casement_sash::CASEMENT_SASH)?;
        let entrance_door = load(crate::entrance_door::ENTRANCE_DOOR)?;
        let hung_window = load(crate::hung_window::HUNG_WINDOW)?;
        let top_bottom_hung_window = load(crate::hung_window::TOP_BOTTOM_HUNG_WINDOW)?;
        let (opening, slab) = (load(OPENING)?, load(SLAB)?);
        let slab_sloped = load(SLAB_SLOPED)?;
        let (column, beam) = (load(COLUMN)?, load(BEAM)?);
        let (window, stair) = (load(WINDOW)?, load(STAIR)?);
        let stair_sharp = load(STAIR_SHARP)?;
        let casement_bars = load(crate::casement_bars::CASEMENT_BARS)?;
        let spiral = load(SPIRAL)?;
        let (railing, curtain_wall) = (load(RAILING)?, load(CURTAIN_WALL)?);
        let curtain_wall_openings = load(CURTAIN_WALL_OPENINGS)?;
        let roof = load(ROOF)?;
        let roof_newer = load(ROOF_NEWER)?;
        Ok(Engine {
            library: Arc::new(library),
            wall: Arc::new(wall),
            wall_curved: Arc::new(wall_curved),
            door,
            sliding_door,
            folding_door,
            double_swing_door,
            pocket_door,
            sliding_window,
            casement_sash,
            entrance_door,
            hung_window,
            top_bottom_hung_window,
            opening,
            slab,
            slab_sloped,
            column,
            beam,
            window,
            casement_bars,
            stair,
            stair_sharp,
            spiral,
            railing,
            curtain_wall,
            curtain_wall_openings,
            roof,
            roof_newer,
            curtain_wall_sides: Mutex::new(Vec::new()),
            doors: Mutex::new(HashMap::new()),
        })
    }

    /// The shape of one of these walls after joining them all.
    /// Where how they meet cannot be worked out, the wall is shown alone, and its shape says so.
    pub fn wall_shape(&self, walls: &[WallPlan], which: usize) -> Result<WallShape> {
        match self.joined_shape(walls, which) {
            Err(e) if gave_up(&e) && which < walls.len() => {
                let mut shape = self.joined_shape(&walls[which..=which], 0)?;
                shape.uncut = Some(plain_ends(&e));
                Ok(shape)
            }
            made => made,
        }
    }

    fn joined_shape(&self, walls: &[WallPlan], which: usize) -> Result<WallShape> {
        let meet = arrange(walls, which);
        let (walls, which) = (meet.walls.as_slice(), meet.which);
        if let Some(w) = walls.get(which) {
            check(self.object_for(w), &self.evaluate_wall(w)?)?;
        }
        let scene = self.join(walls, &meet.overrides, &Context::default())?;
        let (Some(made), Some(plan)) = (scene.walls.into_iter().nth(which), walls.get(which))
        else {
            return Err(Error::new("The wall is not among the walls to join."));
        };
        let solid = tidy(made.body);
        let heights = heights(walls, plan);
        let mut layers = if heights.len() > 2 && plan.layers.len() > 1 {
            self.layers_by_height(walls, which, &heights)?
        } else {
            vec![LayersBetween {
                bottom: 0.0,
                top: plan.height,
                lines: layer_lines(&made.layers, &solid, plan.height),
                arcs: Vec::new(),
            }]
        };
        // A curved wall: its layer lines that lie on its arc are arcs, not lines.
        if let Some(arc) = plan
            .through
            .and_then(|t| crate::curve_path::Arc::through(plan.line[0], t, plan.line[1]))
        {
            for range in &mut layers {
                let (lines, arcs) = split_arcs(&arc, std::mem::take(&mut range.lines));
                (range.lines, range.arcs) = (lines, arcs);
            }
        }
        Ok(WallShape {
            layer_lines: layers.last().map_or(Vec::new(), |l| l.lines.clone()),
            layer_arcs: layers.last().map_or(Vec::new(), |l| l.arcs.clone()),
            layers,
            solid,
            parts: Vec::new(),
            holes: Vec::new(),
            uncut: None,
            is_cut: false,
        })
    }

    /// OPO gives the layers of a wall once, joined with every wall that it joins at any height. So
    /// each range of heights is asked for with only the walls that are there.
    fn layers_by_height(
        &self,
        walls: &[WallPlan],
        which: usize,
        heights: &[f64],
    ) -> Result<Vec<LayersBetween>> {
        let mut ranges: Vec<LayersBetween> = Vec::new();
        for (bottom, top) in heights.iter().zip(&heights[1..]) {
            let (there, own) = standing(walls, which, *bottom, *top);
            let mut lines = self.wall_shape(&there, own)?.layer_lines;
            lines.iter_mut().flatten().for_each(|p| p[2] = *top);
            let flat = |l: &Line| l.iter().map(|p| [p[0], p[1]]).collect::<Vec<_>>();
            match ranges.last_mut() {
                Some(last) if last.lines.iter().map(flat).eq(lines.iter().map(flat)) => {
                    (last.top, last.lines) = (*top, lines);
                }
                _ => ranges.push(LayersBetween {
                    bottom: *bottom,
                    top: *top,
                    lines,
                    arcs: Vec::new(),
                }),
            }
        }
        Ok(ranges)
    }

    pub(crate) fn evaluate_wall(&self, wall: &WallPlan) -> Result<Evaluated<'_>> {
        self.evaluate_wall_in(wall, &Context::default())
    }

    /// The same on a storey, for a file that holds one.
    pub(crate) fn evaluate_wall_in(
        &self,
        wall: &WallPlan,
        context: &Context,
    ) -> Result<Evaluated<'_>> {
        let (values, line) = self.wall_values(wall)?;
        Ok(self
            .object_for(wall)
            .evaluate_in(&self.library, &values, &line, None, context)?)
    }

    /// The OPO object of a wall: the curved one for an arc.
    fn object_for(&self, wall: &WallPlan) -> &Object {
        if wall.through.is_some() {
            &self.wall_curved
        } else {
            &self.wall
        }
    }

    /// What OPO's wall gets from a wall: its values and its line.
    pub(crate) fn wall_values(&self, wall: &WallPlan) -> Result<(Values, Values)> {
        let mut values = map([
            (
                "layers",
                layer_values(&wall.layers, &wall.wraps, wall.scale, wall_material),
            ),
            ("location_line", json!("wall_centre")),
            ("top_mode", json!("unconnected")),
            ("unconnected_height", json!(wall.height)),
        ]);
        check_limits(self.object_for(wall), &values)?;
        // Where another wall starts is no setting of it, so a limit does not apply.
        values.insert("base_offset".into(), json!(wall.bottom));
        let path = match wall.through {
            Some(through) => {
                json!({"start": wall.line[0], "segments": [{"arc": {"through": through, "to": wall.line[1]}}], "closed": false})
            }
            None => json!(wall.line),
        };
        Ok((values, map([("path", path)])))
    }

    /// The shape of a slab.
    pub fn slab_shape(&self, slab: &SlabPlan) -> Result<SlabShape> {
        self.slab_shape_at(slab, 0.0)
    }

    /// The shape of a slab standing `elevation` above its frame; for a sloped one, the lowest point of its reference face.
    pub(crate) fn slab_shape_at(&self, slab: &SlabPlan, elevation: f64) -> Result<SlabShape> {
        let (object, values) = self.slab_object(slab, elevation)?;
        let number = |made: &Evaluated, name: &str| {
            Ok::<_, Error>(made.value(name)?.as_f64().unwrap_or(0.0))
        };
        let (mut solids, mut layer_lines, mut parts) = (Vec::new(), Vec::new(), Vec::new());
        let (mut area, mut thickness) = (0.0, 0.0);
        // OPO has one boundary for a slab, so it makes each piece apart.
        for piece in &slab.pieces {
            let slots = map([
                ("boundary", json!(piece.boundary)),
                ("holes", json!(piece.holes)),
            ]);
            let made = object.evaluate(&self.library, &values, &slots, None)?;
            check(object, &made)?;
            // The low level of detail is one solid, and the high one has a solid for each layer.
            solids.extend(made.model(Lod::Low)?.into_iter().next().map(|s| s.body));
            let layers = made.model(Lod::High)?;
            let between = layers.iter().take(layers.len().saturating_sub(1));
            layer_lines.extend(between.flat_map(|l| base_lines(&l.body)));
            if slab.is_split {
                let named = layers
                    .into_iter()
                    .enumerate()
                    .map(|(i, layer)| layer.with_part(layer_part(i)));
                parts.extend(named);
            }
            // Along the slope, where it has one.
            let stretch = slab.slope.map_or(1.0, |s| s.stretch());
            area += number(&made, "net_area")? * stretch;
            thickness = number(&made, "total_thickness")?;
        }
        if solids.is_empty() || solids.len() != slab.pieces.len() {
            return Err(Error::new("OPO made no solid for the slab."));
        }
        Ok(SlabShape {
            solid: together(solids),
            parts,
            layer_lines,
            area,
            thickness,
            uncut: None,
            is_cut: false,
        })
    }

    /// One piece of a slab as OPO evaluates it, standing `elevation` above the frame it is in.
    pub(crate) fn evaluate_slab_piece(
        &self,
        alignment: SlabAlignment,
        layers: &[(f64, LayerKind)],
        elevation: f64,
        piece: &Area,
    ) -> Result<Evaluated<'_>> {
        let reference = match alignment {
            SlabAlignment::Top => "top",
            SlabAlignment::Centre => "centre",
            SlabAlignment::Bottom => "bottom",
        };
        let values = map([
            ("layers", layer_values(layers, &[], 1.0, slab_material)),
            ("reference", json!(reference)),
            ("elevation_offset", json!(elevation)),
        ]);
        check_limits(&self.slab, &values)?;
        let slots = map([
            ("boundary", json!(piece.boundary)),
            ("holes", json!(piece.holes)),
        ]);
        Ok(self.slab.evaluate(&self.library, &values, &slots, None)?)
    }

    /// The shape of a door.
    pub fn door_shape(&self, door: &DoorValues) -> Result<Arc<DoorShape>> {
        let key = door.key();
        if let Some(shape) = self.kept_doors().get(&key) {
            return Ok(shape.clone());
        }
        let shape = Arc::new(match door.kind {
            DoorKind::Door => self.make_door(door)?,
            DoorKind::Opening => self.make_opening(door)?,
            DoorKind::Window => {
                let plan = door.window.as_ref();
                let plan = plan.ok_or_else(|| Error::new("The window has no style."))?;
                self.make_window(door.width, door.height, plan)?
            }
        });
        let mut kept = self.kept_doors();
        if kept.len() >= KEPT_SHAPES {
            kept.clear();
        }
        kept.insert(key, shape.clone());
        Ok(shape)
    }

    fn kept_doors(&self) -> MutexGuard<'_, HashMap<DoorKey, Arc<DoorShape>>> {
        self.doors.lock().unwrap_or_else(PoisonError::into_inner)
    }

    /// Whether OPO can make a door of this real size.
    pub fn check_door_size(&self, door: &Door) -> Result<()> {
        let entrance = door
            .door_style
            .as_ref()
            .is_some_and(|s| s.opening == OpeningKind::Entrance);
        let (object, names) = match door.kind {
            // An entrance is made from its own object, with that object's limits.
            DoorKind::Door if entrance => {
                (&self.entrance_door, ["nominal_width", "nominal_height"])
            }
            DoorKind::Door => (&self.door, ["nominal_width", "nominal_height"]),
            DoorKind::Opening => (&self.opening, ["width", "height"]),
            // It stays as many times larger than its style as the new unit made it.
            DoorKind::Window => return Ok(()),
        };
        let (width, height) = door.size();
        let sizes = [width, height].map(|v| json!(v));
        let values = names.map(str::to_owned).into_iter().zip(sizes).collect();
        check_limits(object, &values)
    }

    fn make_door(&self, door: &DoorValues) -> Result<DoorShape> {
        match door.plan.as_ref().map(|p| p.opening) {
            Some(OpeningKind::Sliding) => return self.make_sliding_door(door),
            Some(OpeningKind::Folding) => return self.make_folding_door(door),
            Some(OpeningKind::DoubleSwing) => return self.make_double_swing_door(door),
            Some(OpeningKind::Pocket) => return self.make_pocket_door(door),
            Some(OpeningKind::Entrance) => return self.make_entrance_door(door),
            _ => {}
        }
        let mut values = map([
            ("nominal_reference", json!("opening")),
            ("nominal_width", json!(door.width)),
            ("nominal_height", json!(door.height)),
        ]);
        let plan = door
            .plan
            .clone()
            .unwrap_or_else(|| crate::door_style::starting_door_styles()[0].plan());
        values.extend(door_plan_values(&plan));
        check_limits(&self.door, &values)?;
        // OPO declares 30 to 180 degrees for this angle, so it is added after the limits are
        // checked: a door may be nearly closed.
        values.insert("opening_angle".into(), json!(door.angle));
        match door.mirrored {
            Mirrored::No => None,
            Mirrored::Along => values.insert("flip".into(), json!({ "x": "right" })),
            Mirrored::Across => values.insert("flip".into(), json!({ "y": "back" })),
        };
        let host = door.host();
        let made = self
            .door
            .evaluate(&self.library, &values, &Map::new(), host.as_ref())?;
        check(&self.door, &made)?;
        let hole = self.door_hole(door, &made)?;
        let mut parts = made.model(Lod::High)?;
        let hinge_low = crate::door_handle::hinge_at_low(&parts);
        if !plan.handle {
            parts.retain(|p| p.part.as_deref() != Some(HIDDEN_PART));
        }
        let swing = made.plan_symbols(Lod::Low)?;
        let parts = if plan.handle {
            crate::door_handle::made(parts, &plan)
        } else {
            parts
        };
        let across = crate::leaf_place::offset(&parts, &["Leaf"], plan.leaf_place);
        let parts = if door.open > 0.0 {
            crate::door_handle::opened(parts, door.open, hinge_low)
        } else {
            parts
        };
        let parts = crate::leaf_place::moved(parts, &["Leaf", HIDDEN_PART], across);
        let parts = crate::door_parts::finished(parts, &plan, across);
        // The swing and the leaf in plan go with the leaf, until a trial in VisualARQ says otherwise.
        let swing = swing.into_iter().flat_map(|s| s.curves);
        Ok(DoorShape {
            parts,
            opening: hole,
            depth: made.value("lining_depth")?.as_f64().unwrap_or(0.0),
            swing: swing
                .map(|c| c.mapped(&|[x, y, z]| [x, y + across, z]))
                .collect(),
            ..DoorShape::default()
        })
    }

    /// The hole of a door. One that is cut only part of the way into its wall has the hole of an opening of that depth.
    pub(crate) fn door_hole(
        &self,
        door: &DoorValues,
        made: &Evaluated<'_>,
    ) -> Result<Option<Body>> {
        match door.recess {
            Some(_) => Ok(self.make_opening(door)?.opening),
            None => Ok(made.void()?),
        }
    }

    fn make_opening(&self, opening: &DoorValues) -> Result<DoorShape> {
        let mut slots = Map::new();
        let mut values = map([
            ("width", json!(opening.width)),
            ("height", json!(opening.height)),
            ("sill_height", json!(0.0)),
        ]);
        if let Some((depth, side)) = opening.recess {
            let from = if side == Side::Left { "front" } else { "back" };
            values.extend(map([
                ("predefined_type", json!("RECESS")),
                ("recess_depth", json!(depth)),
                ("recess_side", json!(from)),
            ]));
        }
        if let Some(corners) = &opening.outline {
            values.extend(map([("outline_mode", json!("custom"))]));
            slots.insert("outline".into(), json!(corners));
        }
        check_limits(&self.opening, &values)?;
        let thickness = opening.wall.unwrap_or(FREE_THICKNESS);
        let half = thickness / 2.0;
        let host = map([
            ("thickness", json!(thickness)),
            ("y_min", json!(-half)),
            ("y_max", json!(half)),
        ]);
        let made = self
            .opening
            .evaluate(&self.library, &values, &slots, Some(&host))?;
        check(&self.opening, &made)?;
        let hole = made.void()?;
        Ok(DoorShape {
            outline: hole.as_ref().map_or(Vec::new(), |h| outline(h, half)),
            opening: hole,
            ..DoorShape::default()
        })
    }

    /// The materials that solids can name.
    pub fn materials(&self) -> Vec<Material> {
        let mut all: Vec<Material> = Vec::new();
        for object in [
            &self.wall,
            &self.door,
            &self.slab,
            &self.column,
            &self.beam,
            &self.window,
            &self.stair,
            &self.railing,
            &self.curtain_wall,
            &self.curtain_wall_openings,
        ] {
            for (key, m) in object.definition().materials.iter().flatten() {
                if all.iter().all(|x| x.key != *key) {
                    all.push(Material {
                        key: key.clone(),
                        label: m.label.clone(),
                        colour: m.colour.clone(),
                    });
                }
            }
        }
        all
    }
}

/// The closed edges at both sides of a hole. OPO makes the hole a little deeper than the wall;
/// the edges are on the faces of the wall, `half` its thickness from the middle.
fn outline(hole: &Body, half: f64) -> Vec<Line> {
    let mut edges = Vec::new();
    solid_lines(hole, &mut edges, &mut Vec::new());
    edges.retain(|line| line.len() > 2);
    for point in edges.iter_mut().flatten() {
        point[1] = point[1].clamp(-half, half);
    }
    edges
}

/// What a wall says when how it meets other walls could not be worked out.
pub(crate) fn plain_ends(why: &Error) -> String {
    format!(
        "This wall is shown with plain ends, as how it meets others could not be worked out. {why} {}",
        crate::rebuild::TRY_AGAIN
    )
}

pub(crate) fn map<const N: usize>(entries: [(&str, Json); N]) -> Map<String, Json> {
    entries
        .into_iter()
        .map(|(k, v)| (k.to_owned(), v))
        .collect()
}

/// The name of a value as Curva Lite's boxes have it: the nominal width of a door is its width.
fn plain_label(label: &str) -> String {
    let Some(rest) = label.strip_prefix("Nominal ") else {
        return label.into();
    };
    let mut letters = rest.chars();
    letters.next().map_or_else(String::new, |first| {
        first.to_uppercase().chain(letters).collect()
    })
}

/// Refuse a value outside the limits its object declares.
pub(crate) fn check_limits(object: &Object, values: &Map<String, Json>) -> Result<()> {
    for p in &object.definition().parameters {
        let (Some(Limits { min, max, .. }), Some(v)) =
            (&p.limits, values.get(&p.name).and_then(Json::as_f64))
        else {
            continue;
        };
        if min.is_some_and(|m| v < m - 1e-9) || max.is_some_and(|m| v > m + 1e-9) {
            let shown = |m: &Option<f64>| match (m, &p.kind) {
                (None, _) => "any size".into(),
                (Some(m), ParameterType::Length) => format!("{} mm", m * 1e3),
                (Some(m), _) => m.to_string(),
            };
            return Err(Error(format!(
                "{} must be between {} and {}.",
                plain_label(&p.label),
                shown(min),
                shown(max)
            )));
        }
    }
    Ok(())
}

/// Refuse a size outside the limits of one of OPO's values. The size is `parts` of those.
pub(crate) fn check_between(
    object: &Object,
    value: &str,
    what: &str,
    size: f64,
    parts: f64,
) -> Result<()> {
    let all = &object.definition().parameters;
    let limits = all.iter().find(|p| p.name == value);
    let Some(limits) = limits.and_then(|p| p.limits.as_ref()) else {
        return Ok(());
    };
    let least = limits.min.unwrap_or(0.0) * parts;
    let most = limits.max.unwrap_or(f64::INFINITY) * parts;
    if (least - 1e-9..=most + 1e-9).contains(&size) {
        return Ok(());
    }
    let mm = |v: f64| (v * 1e4).round() / 10.0;
    Err(Error(format!(
        "{what} must be between {} and {} mm. It is {} mm.",
        mm(least),
        mm(most),
        mm(size)
    )))
}

/// Refuse an object whose own checks fail.
pub(crate) fn check(object: &Object, made: &Evaluated<'_>) -> Result<()> {
    let rules = object.definition().rules.iter();
    for c in rules.flat_map(|r| r.checks.iter().flatten()) {
        if c.severity == Severity::Error && made.value(&c.expr)? != Json::Bool(true) {
            return Err(Error(c.message.clone()));
        }
    }
    Ok(())
}

/// What OPO's door gets from the style of a door.
pub(crate) fn door_plan_values(plan: &DoorStyle) -> Map<String, Json> {
    let mut values = map([
        ("lining_thickness", json!(plan.frame_width)),
        ("stop_width", json!(plan.stop_width)),
        ("leaf_thickness", json!(plan.leaf_thickness)),
        ("handle_height", json!(crate::door_handle::opo_height(plan))),
    ]);
    if let Some(depth) = plan.stop_depth {
        values.insert("stop_depth".into(), json!(depth));
    }
    if let Some(set) = crate::door_handle::backset(plan) {
        values.insert("backset".into(), json!(set));
    }
    if let Some(depth) = plan.frame_depth {
        values.extend(map([
            ("frame_type", json!("block")),
            ("block_depth", json!(depth)),
        ]));
    }
    values
}

impl Engine {
    /// Whether OPO can make a door of this style in each of its sizes.
    pub fn check_door_style(&self, style: &DoorStyle) -> Result<()> {
        for size in &style.sizes {
            let values = DoorValues {
                kind: DoorKind::Door,
                width: size.width,
                height: size.height,
                wall: None,
                angle: 0.0,
                open: 0.0,
                recess: None,
                mirrored: Mirrored::No,
                window: None,
                plan: Some(style.plan()),
                outline: None,
                slides_left: false,
            };
            self.make_door(&values)?;
        }
        Ok(())
    }

    /// Whether OPO can make an opening of this style in each of its sizes.
    pub fn check_opening_style(&self, style: &crate::opening_style::OpeningStyle) -> Result<()> {
        for size in &style.sizes {
            let values = DoorValues {
                kind: DoorKind::Opening,
                width: size.width,
                height: size.height,
                wall: None,
                angle: 0.0,
                open: 0.0,
                recess: None,
                mirrored: Mirrored::No,
                window: None,
                plan: None,
                outline: style.shape.as_ref().map(|s| {
                    crate::hole::scaled(s, crate::hole::size_of(s), (size.width, size.height))
                }),
                slides_left: false,
            };
            self.make_opening(&values)?;
        }
        Ok(())
    }
}
