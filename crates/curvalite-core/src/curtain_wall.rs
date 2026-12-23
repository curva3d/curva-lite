//! Curtain walls: grids of panels along a straight line, and their styles. Which of them share a
//! corner is in [`crate::curtain_wall_corner`].

use crate::attached::Attachments;
use std::sync::LazyLock;

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json};

use crate::attributes::{self, StyleAttributes};
use crate::curtain_wall_cells::{CellMaterial, CellShape, set_shapes};
use crate::edit::{Edit, changed};
use crate::grasshopper::{self, Curves, GrasshopperStyle, Programmed, Value};
use crate::model::{
    Alignment, End, Id, Model, check_place, check_place_at, check_scale, check_size,
};
use crate::plan::{Point, distance, offset, sub, unit};
use crate::plan_visibility::PlanVisibility;
use crate::rebuild::round;
use crate::rules;
use crate::styles::{self, Style, Styled, check_name};
use crate::{Error, Result};
use std::collections::BTreeMap;

/// The newest version of a saved curtain wall that can be read.
pub(crate) const VERSION: u32 = 2;
/// The version of a curtain wall whose style has no attributes of its own. An older Curva Lite can read it.
pub(crate) const PLAIN: u32 = 1;
/// The version of a curtain wall whose style is split into parts: 0.1.2 would lose the split without a word.
pub(crate) const LATEST: u32 = VERSION + 1;

/// The starting curtain wall style.
pub const CURTAIN_WALL_STYLE: &str = "Glass";

/// The least that is seen of a panel, in both directions. OPO makes no smaller one.
pub(crate) const LEAST_PANEL: f64 = 0.0101;

const NO_CURTAIN_WALL: &str = "The curtain wall is not in the model.";

/// The members that run on where a mullion and a transom meet. The others stop against them.
#[derive(Debug, Clone, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Through {
    /// The upright ones.
    Mullions,
    /// The level ones.
    Transoms,
    /// A choice of a later version. Its name is kept, so that saving does not lose it.
    #[serde(untagged)]
    Other(String),
}

/// A curtain wall style.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct CurtainWallStyle {
    /// Name. No other curtain wall style in the file has it.
    pub name: String,
    /// Height of a curtain wall that has none of its own.
    pub height: f64,
    /// The width that its cells are nearest to. They are all equally wide.
    pub cell_width: f64,
    /// From one floor to the next. What is left over at the top is a lower storey.
    pub storey_height: f64,
    /// Height of the closed part at the bottom of each storey, or 0 without one.
    pub spandrel_height: f64,
    /// Width of an upright member.
    pub mullion_width: f64,
    /// Depth of an upright member.
    pub mullion_depth: f64,
    /// Height of a level member, as it is seen from the front.
    pub transom_width: f64,
    /// Depth of a level member.
    pub transom_depth: f64,
    /// Whether the upright members have a cap in front of the glass.
    pub mullion_caps: bool,
    /// Whether the level members have one.
    pub transom_caps: bool,
    /// How far the caps come forward.
    pub cap_depth: f64,
    /// Thickness of the glass.
    pub glass_thickness: f64,
    /// The space between the glass and the frame.
    pub glass_gap: f64,
    /// Which members run on where they meet.
    pub through: Through,
    /// Parts of its own, one above the other or side by side, each with cells of its own. `None` for one
    /// grid over all of it.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub split: Option<Split>,
    /// Upright members behind the panels at their own spacing. `None` for none.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub supports: Option<Supports>,
    /// How its objects look, where that is not as the object itself says.
    #[serde(default, skip_serializing_if = "StyleAttributes::is_plain")]
    pub attributes: StyleAttributes,
    /// The Grasshopper definition that makes the curtain wall along its line, in place of members and glass.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub grasshopper: Option<GrasshopperStyle>,
}

/// The supports behind the panels of a curtain wall.
#[derive(Debug, Clone, Copy, PartialEq, Serialize, Deserialize)]
pub struct Supports {
    /// The most that they are apart.
    pub spacing: f64,
    /// Whether there is one at each end too.
    pub ends: bool,
    /// How far behind the drawn line their front is.
    pub offset: f64,
    /// Width of their face.
    pub width: f64,
    /// Their depth.
    pub depth: f64,
    /// How far each is turned around its axis, in degrees.
    pub turn: f64,
}

static STARTING: LazyLock<[CurtainWallStyle; 2]> = LazyLock::new(|| {
    let first = CurtainWallStyle {
        name: CURTAIN_WALL_STYLE.into(),
        height: 3.0,
        cell_width: 1.5,
        storey_height: 3.0,
        spandrel_height: 0.0,
        mullion_width: 0.05,
        mullion_depth: 0.15,
        transom_width: 0.05,
        transom_depth: 0.12,
        mullion_caps: true,
        transom_caps: true,
        cap_depth: 0.02,
        glass_thickness: 0.032,
        glass_gap: 0.0,
        through: Through::Mullions,
        split: None,
        supports: None,
        attributes: StyleAttributes::default(),
        grasshopper: None,
    };
    let spandrels = CurtainWallStyle {
        name: "Glass with spandrels".into(),
        spandrel_height: 0.9,
        ..first.clone()
    };
    [first, spandrels]
});

/// The curtain wall styles that a new file has.
pub fn starting_curtain_wall_styles() -> &'static [CurtainWallStyle] {
    &*STARTING
}

impl CurtainWallStyle {
    /// The shortest that a curtain wall of this style can be: one panel between two mullions.
    pub(crate) fn shortest(&self) -> f64 {
        2.0 * self.mullion_width + LEAST_PANEL
    }

    /// The same for all styles that give the same solids.
    pub(crate) fn without_names(&self) -> CurtainWallStyle {
        let mut style = self.clone();
        style.name.clear();
        style.height = 1.0;
        style.attributes = StyleAttributes::default();
        style
    }
}

impl Style for CurtainWallStyle {
    const VERSION: u32 = VERSION;
    const PLAIN: u32 = PLAIN;
    const PART: &'static str = "values";
    const LATEST: u32 = LATEST;

    fn needs_latest(&self) -> bool {
        self.split.is_some()
    }

    fn needs_next(&self) -> bool {
        self.grasshopper.is_some()
    }

    fn needs_015(&self) -> bool {
        // 0.1.4 would drop the supports without a word.
        self.supports.is_some()
    }

    fn of(&self) -> &'static str {
        "curtain wall"
    }

    fn starting_like(&self) -> &'static [CurtainWallStyle] {
        starting_curtain_wall_styles()
    }

    fn name(&self) -> &str {
        &self.name
    }

    fn set_name(&mut self, name: String) {
        self.name = name;
    }

    fn attributes(&self) -> &StyleAttributes {
        &self.attributes
    }

    fn attributes_mut(&mut self) -> &mut StyleAttributes {
        &mut self.attributes
    }

    /// OPO says how large each part can be. That needs its objects, so it is asked later.
    fn check(&self) -> Result<()> {
        check_name(&self.name)?;
        if let Some(split) = &self.split {
            split.check()?;
        }
        if let Some(definition) = &self.grasshopper {
            definition.check()?;
            if definition.path.is_none() {
                return Err(Error::new(
                    "A curtain wall needs a curve input of the definition that gets its path.",
                ));
            }
        }
        attributes::check(self)?;
        if let Through::Other(name) = &self.through {
            return Err(Error(format!(
                "This version of Curva Lite cannot let “{name}” run through. Update Curva Lite, or \
                 choose mullions or transoms."
            )));
        }
        for (what, size) in [
            ("The curtain wall's height", self.height),
            ("The width of the cells", self.cell_width),
            ("The storey height", self.storey_height),
            ("The width of a mullion", self.mullion_width),
            ("The depth of a mullion", self.mullion_depth),
            ("The width of a transom", self.transom_width),
            ("The depth of a transom", self.transom_depth),
            ("The depth of the caps", self.cap_depth),
            ("The thickness of the glass", self.glass_thickness),
        ] {
            check_size(what, Some(size))?;
        }
        for (what, size) in [
            ("The height of the spandrels", self.spandrel_height),
            ("The gap behind the glass", self.glass_gap),
        ] {
            if !(size.is_finite() && size >= 0.0) {
                return Err(Error(format!("{what} cannot be less than zero.")));
            }
        }
        Ok(())
    }
}

/// How a style divides a curtain wall into parts. The last part is what is left, so its own size is only
/// a hint.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Split {
    /// Parts one above the other when true, side by side when false.
    pub stacked: bool,
    /// The parts, from the bottom up or from the start of the line.
    pub parts: Vec<SplitPart>,
}

/// One part of a split curtain wall.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct SplitPart {
    /// How high or how long it is.
    pub size: PartSize,
    /// The width that its cells are nearest to.
    pub cell_width: f64,
}

/// The size of a part: a percentage of the whole, or a length.
#[derive(Debug, Clone, Copy, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum PartSize {
    /// Percent of the height or of the length of the curtain wall.
    Percent(f64),
    /// A length.
    Length(f64),
}

/// The settings of a curtain wall.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct CurtainWallSettings {
    /// Name.
    pub name: String,
    /// Description.
    pub description: String,
    /// Tag.
    pub tag: String,
    /// Style name.
    pub style: String,
    /// Its height. `None` is that of the style.
    pub height: Option<f64>,
    /// Which side of the curtain wall lies on the line, looking along it.
    pub alignment: Alignment,
    /// Distance from the line to the aligned side, positive to the left.
    pub alignment_offset: f64,
    /// Height of its bottom.
    pub elevation: f64,
    /// Whether it moves along with its level.
    pub link_to_level: bool,
    /// How it shows in a floor plan with its cut on.
    pub plan_visibility: PlanVisibility,
    /// How far it leans from upright, in degrees, positive towards its front, which is to the right of its line. Its
    /// height is measured along its face. Not saved when it stands upright, so that the record stays as before.
    #[serde(default, skip_serializing_if = "is_upright")]
    pub lean: f64,
}

fn is_upright(lean: &f64) -> bool {
    *lean == 0.0
}

/// The furthest that a curtain wall leans, in degrees.
const MOST_LEAN: f64 = 60.0;

impl Default for CurtainWallSettings {
    fn default() -> Self {
        CurtainWallSettings {
            name: String::new(),
            description: String::new(),
            tag: String::new(),
            style: CURTAIN_WALL_STYLE.into(),
            height: None,
            alignment: Alignment::Centre,
            alignment_offset: 0.0,
            elevation: 0.0,
            link_to_level: true,
            plan_visibility: PlanVisibility::Projection,
            lean: 0.0,
        }
    }
}

fn one() -> f64 {
    1.0
}

/// A curtain wall as it is saved. Its front is to the right of its line.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct CurtainWall {
    /// Own fields and their values. Empty unless the user gave some.
    #[serde(default, skip_serializing_if = "crate::fields::ObjectValues::is_empty")]
    pub fields: crate::fields::ObjectValues,
    /// Version of the saved data.
    pub version: u32,
    /// Id.
    pub id: Id,
    /// Start of its line.
    pub start: Point,
    /// End of its line.
    pub end: Point,
    /// How many times larger it is than its style says. It is not 1 after the file got another
    /// unit and kept its numbers.
    #[serde(default = "one")]
    pub scale: f64,
    /// Settings.
    pub settings: CurtainWallSettings,
    /// Its style, so that it comes along to another file.
    pub style: CurtainWallStyle,
    /// What it was extended to, when it was: see [`crate::extend`].
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub extended: Option<crate::extend::Extension>,
    /// Solids that belong to it besides its own shape.
    #[serde(default, skip_serializing_if = "Attachments::is_empty")]
    pub solids: Attachments,
    /// Panels with a material of their own. Not saved when there are none, so that older files stay as they were.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub cell_materials: Vec<CellMaterial>,
    /// Cells that are open or have a grid of their own.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub cell_shapes: Vec<CellShape>,
    /// The values of its own for a style from Grasshopper.
    #[serde(default, skip_serializing_if = "BTreeMap::is_empty")]
    pub values: BTreeMap<String, Value>,
}

impl CurtainWall {
    /// The length of its line.
    pub fn length(&self) -> f64 {
        distance(self.start, self.end)
    }

    /// The direction of its line.
    pub(crate) fn direction(&self) -> Point {
        unit(sub(self.end, self.start)).unwrap_or([1.0, 0.0])
    }

    /// Its height: its own, or that of its style.
    pub fn height(&self) -> f64 {
        let own = self.settings.height;
        own.unwrap_or(self.style.height * self.scale)
    }

    /// Where it stands when its style has a definition: its drawn line, moved by the alignment offset only, since such a
    /// style has no thickness of its own.
    pub(crate) fn drawn(&self) -> [Point; 2] {
        let (along, left) = (self.direction(), self.settings.alignment_offset);
        [self.start, self.end].map(|p| offset(p, along, 0.0, left))
    }

    /// How to run the definition of its style, or `None` for a curtain wall that Curva Lite makes itself.
    pub fn run(&self) -> Option<grasshopper::Run> {
        grasshopper::run(self)
    }

    /// Whether its saved values can be used.
    pub fn check(&self) -> Result<()> {
        grasshopper::check_values(self)?;
        if crate::attached::too_new(self.version, crate::versions::reads::CURTAIN_WALL) {
            return Err(Error::new(crate::model::NEWER));
        }
        let s = &self.settings;
        if self.style.name != s.style {
            return Err(Error(format!(
                "There is no curtain wall style named “{}”.",
                s.style
            )));
        }
        self.style.check()?;
        if !(-MOST_LEAN..=MOST_LEAN).contains(&s.lean) {
            return Err(Error::new("A curtain wall leans at most 60° from upright."));
        }
        check_scale(self.scale)?;
        let places = [self.start, self.end, [s.elevation, s.alignment_offset]];
        check_place_at(self.scale, places.as_flattened())?;
        check_size("The curtain wall's height", s.height)
    }

    /// Make everything about it this many times larger, as after another unit.
    pub(crate) fn enlarge(&mut self, factor: f64, scale: f64) {
        self.scale = scale;
        self.extended.iter_mut().for_each(|x| x.enlarge(factor));
        let s = &mut self.settings;
        let sizes = [&mut s.elevation, &mut s.alignment_offset];
        let all = sizes.into_iter().chain(&mut s.height);
        all.chain(&mut self.start)
            .chain(&mut self.end)
            .for_each(|v| *v *= factor);
    }
}

impl Styled for CurtainWall {
    type Style = CurtainWallStyle;

    fn style_name(&self) -> &str {
        &self.settings.style
    }

    fn own_style(&self) -> Result<&CurtainWallStyle> {
        Ok(&self.style)
    }

    fn set_style(&mut self, style: &CurtainWallStyle) {
        self.settings.style.clone_from(&style.name);
        self.style = style.clone();
        grasshopper::keep_values(self);
    }
}

impl Programmed for CurtainWall {
    fn definition(&self) -> Option<&GrasshopperStyle> {
        self.style.grasshopper.as_ref()
    }

    fn own_values(&self) -> &BTreeMap<String, Value> {
        &self.values
    }

    fn own_values_mut(&mut self) -> &mut BTreeMap<String, Value> {
        &mut self.values
    }

    fn told(&self, style: &GrasshopperStyle, values: &mut BTreeMap<String, Value>) {
        if let Some(name) = &style.height {
            values.insert(name.clone(), Value::Number(round(self.height())));
        }
    }

    fn lengths(&self, style: &GrasshopperStyle) -> Vec<String> {
        style.height.iter().cloned().collect()
    }

    fn curves(&self, style: &GrasshopperStyle, curves: &mut Curves) {
        if let Some(name) = &style.path {
            let end = [round(self.length()), 0.0, 0.0];
            curves.insert(name.clone(), vec![[0.0; 3], end]);
        }
    }
}

/// Apply an edit that is about curtain walls or their styles.
pub(crate) fn apply(model: &mut Model, edit: &Edit) -> Result<()> {
    let Model {
        curtain_walls: walls,
        curtain_wall_styles: known,
        ..
    } = model;
    match edit {
        Edit::AddCurtainWallStyle { style } => styles::add(known, style)?,
        Edit::ChangeCurtainWallStyle { name, style } => {
            styles::change(known, walls.values_mut(), name, style)?;
        }
        Edit::DeleteCurtainWallStyle { name } => styles::delete(known, walls.values(), name)?,
        Edit::AddCurtainWall {
            id,
            start,
            end,
            settings,
        } => {
            check_place([*start, *end].as_flattened())?;
            let settings = changed(&CurtainWallSettings::default(), settings)?;
            let wall = CurtainWall {
                fields: Default::default(),
                version: PLAIN,
                id: *id,
                start: *start,
                end: *end,
                scale: 1.0,
                style: styles::find(known, &settings.style)?.clone(),
                extended: None,
                solids: Attachments::default(),
                settings,
                cell_materials: Vec::new(),
                cell_shapes: Vec::new(),
                values: BTreeMap::new(),
            };
            walls.insert(*id, wall);
        }
        Edit::SetCurtainWallValues { ids, values } => {
            for id in ids {
                grasshopper::set_values(wall_mut(model, *id)?, values)?;
            }
        }
        Edit::ChangeCurtainWalls { ids, settings } => {
            for id in ids {
                change(model, *id, settings)?;
            }
        }
        Edit::MoveCurtainWallEnd { id, end, to } => {
            check_place(to)?;
            *end_of(wall_mut(model, *id)?, *end) = *to;
        }
        Edit::StretchCurtainWall { id, end, to } => {
            check_place(to)?;
            let wall = wall_mut(model, *id)?;
            let shortest = wall.style.shortest() * wall.scale;
            let to = rules::stretched([wall.start, wall.end], *end, *to, shortest);
            *end_of(wall, *end) = to.ok_or_else(|| {
                Error::new("The curtain wall cannot be shortened past its other end.")
            })?;
        }
        Edit::MoveCurtainWallTop { id, z } => {
            let settings = &mut wall_mut(model, *id)?.settings;
            settings.height = Some(z - settings.elevation);
        }
        Edit::MoveCurtainWallBottom { id, z } => wall_mut(model, *id)?.settings.elevation = *z,
        Edit::SetCurtainWallCells {
            id,
            cells,
            material,
        } => {
            let own = &mut wall_mut(model, *id)?.cell_materials;
            set_cells(own, cells, material.as_deref())?;
        }
        Edit::SetCurtainWallCellShapes {
            id,
            cells,
            empty,
            grid,
        } => set_shapes(&mut wall_mut(model, *id)?.cell_shapes, cells, *empty, *grid)?,
        _ => {}
    }
    Ok(())
}

fn end_of(wall: &mut CurtainWall, end: End) -> &mut Point {
    match end {
        End::Start => &mut wall.start,
        End::End => &mut wall.end,
    }
}

fn wall_mut(model: &mut Model, id: Id) -> Result<&mut CurtainWall> {
    let wall = model.curtain_walls.get_mut(&id);
    wall.ok_or_else(|| Error::new(NO_CURTAIN_WALL))
}

fn change(model: &mut Model, id: Id, settings: &Map<String, Json>) -> Result<()> {
    let wall = wall_mut(model, id)?;
    wall.settings = changed(&wall.settings, settings)?;
    let name = wall.settings.style.clone();
    if settings.contains_key("style") {
        let style = styles::find(&model.curtain_wall_styles, &name)?.clone();
        wall_mut(model, id)?.set_style(&style);
    }
    Ok(())
}

/// Give cells a material, or take theirs away. No cells named is every cell that has one.
fn set_cells(
    own: &mut Vec<CellMaterial>,
    cells: &[[u32; 2]],
    material: Option<&str>,
) -> Result<()> {
    if material.is_some_and(|m| m.trim().is_empty()) {
        return Err(Error::new("Choose a material for the cells."));
    }
    let named = |c: &CellMaterial| cells.is_empty() || cells.contains(&[c.column, c.row]);
    own.retain(|c| !named(c));
    if let Some(material) = material {
        for [column, row] in cells {
            let material = material.to_owned();
            own.push(CellMaterial {
                column: *column,
                row: *row,
                material,
            });
        }
        own.sort_by_key(|c| (c.column, c.row));
    }
    Ok(())
}

impl Split {
    /// Whether the parts can be made at all.
    fn check(&self) -> Result<()> {
        if self.parts.len() < 2 {
            return Err(Error::new("A split curtain wall needs at least two parts."));
        }
        for part in &self.parts {
            match part.size {
                PartSize::Percent(p) if !(p.is_finite() && p > 0.0 && p < 100.0) => {
                    return Err(Error::new(
                        "The size of a part is a percentage between 0 and 100.",
                    ));
                }
                PartSize::Length(l) => check_size("The size of a part", Some(l))?,
                PartSize::Percent(_) => {}
            }
            check_size("The width of the cells of a part", Some(part.cell_width))?;
        }
        Ok(())
    }

    /// Where each part starts and ends along a whole of this size, in order. The last part is what is
    /// left.
    pub(crate) fn spans(&self, whole: f64) -> Result<Vec<[f64; 2]>> {
        let mut at = 0.0;
        let mut spans = Vec::new();
        let last = self.parts.len() - 1;
        for (i, part) in self.parts.iter().enumerate() {
            let size = match part.size {
                PartSize::Percent(p) => whole * p / 100.0,
                PartSize::Length(l) => l,
            };
            let end = if i == last { whole } else { at + size };
            if end - at < LEAST_PANEL || end > whole - LEAST_PANEL * f64::from(u8::from(i < last)) {
                return Err(Error::new(
                    "The parts of the curtain wall do not fit in it. Make the first ones smaller.",
                ));
            }
            spans.push([at, end]);
            at = end;
        }
        Ok(spans)
    }
}

impl Split {
    /// A height at which every part of a style that is split one above the other is a storey at least,
    /// to find out whether OPO can make it. The wall that it is used on is checked by itself.
    pub(crate) fn room_for_checking(&self, height: f64) -> f64 {
        if !self.stacked {
            return height;
        }
        let mut lengths = 0.0;
        let mut need = 6.0_f64.max(height);
        for part in &self.parts {
            match part.size {
                PartSize::Percent(p) if p > 0.0 => need = need.max(6.0 * 100.0 / p),
                PartSize::Length(l) => lengths += l,
                PartSize::Percent(_) => {}
            }
        }
        need.min(1000.0) + lengths + 6.0
    }
}
