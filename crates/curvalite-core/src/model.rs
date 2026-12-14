//! What is saved for each wall and door, with the starting values of every setting.

use std::collections::{BTreeMap, BTreeSet};

use serde::{Deserialize, Deserializer, Serialize, Serializer};
use serde_json::Value as Json;

use crate::member::Member;
use crate::opo::Mirrored;
use crate::plan::{Point, distance, flat, unit};
use crate::profile::{MemberKind, ProfileStyle};
use crate::section::Section;
use crate::slab::Slab;
use crate::stair::{Stair, StairStyle, starting_stair_styles};
use crate::styles::{
    DOOR_STYLE, SlabStyle, Style, Styled, WALL_STYLE, WallStyle, generic, starting_slab_styles,
    starting_styles,
};
use crate::window::{WINDOW_STYLE, WindowStyle, starting_window_styles};
use crate::{Error, Result, rules};

/// An object's id. It never changes, and Rhino uses the same kind (a GUID).
pub type Id = uuid::Uuid;

/// The newest version of the saved data that can be read. An older Curva Lite refuses a newer
/// one, so raise it when an older one would get something wrong.
pub const VERSION: u32 = 5;
/// The version of a model without openings: every Curva Lite can read it.
const FIRST_VERSION: u32 = 1;
/// The version of a model with openings. Version 1 does not know them, so it would close the hole
/// as soon as it made that wall again.
const WITH_OPENINGS: u32 = 2;
/// The version of a model with walls of another style than the first one. Version 2 has only that
/// one, so it would give them another thickness.
pub(crate) const WITH_STYLES: u32 = 3;

/// The version of a model with a door that is a mirror image. Until version 3 the shape of such a
/// door ignored its side or its hinges.
const WITH_MIRRORED: u32 = 4;
/// The version of a model with windows. Version 4 does not know them, so it would close their holes.
const WITH_WINDOWS: u32 = 5;

/// The shortest wall that can be drawn.
pub const SHORTEST_WALL: f64 = 0.01;

/// The furthest a point may be from the origin: beyond this, points are no longer exact enough.
const FURTHEST: f64 = 1e7;

/// Which side of the wall lies on the drawn line.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Alignment {
    /// The line runs along the wall's left face.
    Left,
    /// The line runs through the middle.
    #[default]
    Centre,
    /// The line runs along the wall's right face.
    Right,
}

/// A side of a line, looking along its direction.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Side {
    /// The left.
    #[default]
    Left,
    /// The right.
    Right,
}

/// An end of a line.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum End {
    /// Where it starts.
    #[default]
    Start,
    /// Where it ends.
    End,
}

/// Where a door sits in the thickness of its wall.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Depth {
    /// Against the exterior face.
    Exterior,
    /// In the middle.
    #[default]
    Centre,
    /// Against the interior face.
    Interior,
}

/// Which part of a door's width is at its insertion point. Left is towards the wall's start.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Horizontal {
    /// Its left edge.
    Left,
    /// Its middle.
    #[default]
    Centre,
    /// Its right edge.
    Right,
}

/// Which part of a door's height is at its elevation.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Vertical {
    /// Its bottom.
    #[default]
    Bottom,
    /// Its top.
    Top,
}

/// The settings of a wall.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct WallSettings {
    /// Name.
    pub name: String,
    /// Description.
    pub description: String,
    /// Tag.
    pub tag: String,
    /// Style name.
    pub style: String,
    /// Whether it carries load.
    pub load_bearing: bool,
    /// Height, or `None` for the style's height.
    pub height: Option<f64>,
    /// Height of the wall's line and bottom.
    pub elevation: f64,
    /// Which side of the wall lies on the line.
    pub alignment: Alignment,
    /// Distance from the line to the aligned part, positive to the left.
    pub alignment_offset: f64,
    /// Cleanup radius, or `None` for half the thickness. An end joins another wall when it is
    /// no further from its line than both walls' radii together.
    pub cleanup_radius: Option<f64>,
    /// The most a join may lengthen or shorten the wall at one end.
    pub maximum_extension: f64,
    /// Whether it moves along with its level.
    pub link_to_level: bool,
}

impl Default for WallSettings {
    fn default() -> Self {
        WallSettings {
            name: String::new(),
            description: String::new(),
            tag: String::new(),
            style: WALL_STYLE.into(),
            load_bearing: true,
            height: None,
            elevation: 0.0,
            alignment: Alignment::Centre,
            alignment_offset: 0.0,
            cleanup_radius: None,
            maximum_extension: 1.0,
            link_to_level: true,
        }
    }
}

/// What is put in a wall.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum DoorKind {
    /// A door.
    #[default]
    Door,
    /// A plain hole, with nothing in it.
    Opening,
    /// A window.
    Window,
}

/// The settings that an opening does not have. Its record leaves them out.
const NOT_OPENING: [&str; 5] = ["style", "opens_to", "hinge", "maximum_aperture", "aperture"];
/// The same for a window: nothing in OPO's window shows them.
const NOT_WINDOW: [&str; 3] = ["cut_depth", "maximum_aperture", "aperture"];

impl DoorKind {
    /// What the user calls it.
    pub fn name(self) -> &'static str {
        match self {
            DoorKind::Door => "door",
            DoorKind::Opening => "opening",
            DoorKind::Window => "window",
        }
    }

    /// One of them, for the user.
    pub fn one(self) -> &'static str {
        match self {
            DoorKind::Door => "a door",
            DoorKind::Opening => "an opening",
            DoorKind::Window => "a window",
        }
    }

    /// The starting settings.
    pub fn starting_settings(self) -> DoorSettings {
        match self {
            DoorKind::Door => DoorSettings::default(),
            DoorKind::Opening => DoorSettings {
                width: Some(0.9),
                height: Some(2.1),
                ..DoorSettings::default()
            },
            DoorKind::Window => DoorSettings {
                style: WINDOW_STYLE.into(),
                width: None,
                height: None,
                ..DoorSettings::default()
            },
        }
    }

    /// Whether this kind has the setting with this name.
    pub fn has(self, setting: &str) -> bool {
        match self {
            DoorKind::Door => true,
            DoorKind::Opening => !NOT_OPENING.contains(&setting),
            DoorKind::Window => !NOT_WINDOW.contains(&setting),
        }
    }

    /// Take the settings that this kind does not have out of saved ones.
    pub fn strip(self, settings: &mut Json) {
        if let Some(all) = settings.as_object_mut() {
            all.retain(|name, _| self.has(name));
        }
    }

    fn is_door(&self) -> bool {
        *self == DoorKind::Door
    }
}

/// The settings of a door, an opening or a window.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct DoorSettings {
    /// Name.
    pub name: String,
    /// Description.
    pub description: String,
    /// Tag.
    pub tag: String,
    /// Style name.
    pub style: String,
    /// Width of the opening in the wall, or `None` for the width of a window's style.
    pub width: Option<f64>,
    /// The same for its height.
    pub height: Option<f64>,
    /// Depth of the opening, or `None` for right through the wall.
    pub cut_depth: Option<f64>,
    /// Where it sits in the wall's thickness.
    pub alignment: Depth,
    /// Distance from that place, positive to the left of the wall's direction.
    pub alignment_offset: f64,
    /// Which part of its width is at the insertion point.
    pub horizontal_alignment: Horizontal,
    /// Which part of its height is at its elevation.
    pub vertical_alignment: Vertical,
    /// Height above the bottom of the wall.
    pub elevation: f64,
    /// The side it opens to, looking along the wall.
    pub opens_to: Side,
    /// The end of the wall its hinges are nearest to.
    pub hinge: End,
    /// How far it can open, in percent of a half turn.
    pub maximum_aperture: f64,
    /// How far it is open, in percent of its maximum: 0 is closed.
    pub aperture: f64,
    /// Whether it moves along with its level. One in a wall always moves with that wall.
    pub link_to_level: bool,
}

impl Default for DoorSettings {
    fn default() -> Self {
        DoorSettings {
            name: String::new(),
            description: String::new(),
            tag: String::new(),
            style: DOOR_STYLE.into(),
            width: Some(0.7),
            height: Some(2.0),
            cut_depth: None,
            alignment: Depth::Centre,
            alignment_offset: 0.0,
            horizontal_alignment: Horizontal::Centre,
            vertical_alignment: Vertical::Bottom,
            elevation: 0.0,
            opens_to: Side::Left,
            hinge: End::Start,
            maximum_aperture: 50.0,
            aperture: 50.0,
            link_to_level: true,
        }
    }
}

fn version() -> u32 {
    FIRST_VERSION
}

fn one() -> f64 {
    1.0
}

fn is_one(v: &f64) -> bool {
    *v == 1.0
}

fn is_zero(v: &u64) -> bool {
    *v == 0
}

/// A straight wall as it is saved.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Wall {
    /// Version of the saved data.
    #[serde(default = "version")]
    pub version: u32,
    /// Id.
    pub id: Id,
    /// Start of the line as drawn.
    pub start: Point,
    /// End of the line as drawn.
    pub end: Point,
    /// Its place in the drawing order: a wall with a higher number was drawn later. It is 0 in
    /// files from before this was saved. Those walls count as drawn before all others, and
    /// among themselves in the order of their ids.
    #[serde(default, skip_serializing_if = "is_zero")]
    pub order: u64,
    /// How many times larger it is than its style says. It is not 1 after the file got another
    /// unit and kept its numbers.
    #[serde(default = "one", skip_serializing_if = "is_one")]
    pub scale: f64,
    /// Settings.
    #[serde(default)]
    pub settings: WallSettings,
    /// Its style, so that it comes along to another file. `None` for the first style as every
    /// file starts with it: records from before there were styles say nothing about it.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub style: Option<WallStyle>,
}

/// The wall a door is in.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Host {
    /// The wall.
    pub wall: Id,
    /// Distance of the insertion point from the start of the wall's line.
    pub at: f64,
}

/// A door as it is saved, or an opening: that is a door without a frame and a leaf. A window is
/// one too, with a style of its own.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
// Serde makes `Door::serialize` and `Door::deserialize`, for the two traits below to use.
#[serde(remote = "Self")]
pub struct Door {
    /// Version of the saved data.
    #[serde(default = "version")]
    pub version: u32,
    /// Id.
    pub id: Id,
    /// What it is. Records of doors do not say it.
    #[serde(default, skip_serializing_if = "DoorKind::is_door")]
    pub kind: DoorKind,
    /// The insertion point, in the middle of the door's depth. For a door in a wall it follows
    /// the wall, so the door still has a place when the wall is missing from the file.
    pub point: [f64; 3],
    /// The direction the door runs in. For a door in a wall it follows the wall.
    pub direction: Point,
    /// The wall it is in, or `None` when it stands free.
    #[serde(default)]
    pub host: Option<Host>,
    /// How many times larger it is than OPO makes a door of its size divided by this. It is not
    /// 1 after the file got another unit and kept its numbers.
    #[serde(default = "one", skip_serializing_if = "is_one")]
    pub scale: f64,
    /// Settings.
    #[serde(default)]
    pub settings: DoorSettings,
    /// The style of a window, so that it comes along to another file.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub style: Option<WindowStyle>,
}

impl Serialize for Door {
    fn serialize<S: Serializer>(&self, to: S) -> std::result::Result<S::Ok, S::Error> {
        use serde::ser::Error;
        if self.kind == DoorKind::Door {
            return Door::serialize(self, to);
        }
        let mut record =
            Door::serialize(self, serde_json::value::Serializer).map_err(S::Error::custom)?;
        if let Some(settings) = record.get_mut("settings") {
            self.kind.strip(settings);
        }
        record.serialize(to)
    }
}

impl<'de> Deserialize<'de> for Door {
    fn deserialize<D: Deserializer<'de>>(from: D) -> std::result::Result<Door, D::Error> {
        Door::deserialize(from)
    }
}

/// Every object and section line, by id, and the styles.
#[derive(Debug, Clone, PartialEq)]
pub struct Model {
    /// The wall styles, in the order the user sees.
    pub styles: Vec<WallStyle>,
    /// The slab styles, in the order the user sees.
    pub slab_styles: Vec<SlabStyle>,
    /// The column styles, in the order the user sees.
    pub column_styles: Vec<ProfileStyle>,
    /// The beam styles, in the order the user sees.
    pub beam_styles: Vec<ProfileStyle>,
    /// The window styles, in the order the user sees.
    pub window_styles: Vec<WindowStyle>,
    /// The stair styles, in the order the user sees.
    pub stair_styles: Vec<StairStyle>,
    /// The walls.
    pub walls: BTreeMap<Id, Wall>,
    /// The doors, openings and windows.
    pub doors: BTreeMap<Id, Door>,
    /// The slabs.
    pub slabs: BTreeMap<Id, Slab>,
    /// The columns and beams.
    pub members: BTreeMap<Id, Member>,
    /// The stairs.
    pub stairs: BTreeMap<Id, Stair>,
    /// The section lines.
    pub sections: BTreeMap<Id, Section>,
}

impl Default for Model {
    fn default() -> Self {
        Model {
            styles: starting_styles().to_vec(),
            slab_styles: starting_slab_styles().to_vec(),
            column_styles: MemberKind::Column.starting_styles().to_vec(),
            beam_styles: MemberKind::Beam.starting_styles().to_vec(),
            window_styles: starting_window_styles().to_vec(),
            stair_styles: starting_stair_styles().to_vec(),
            walls: BTreeMap::new(),
            doors: BTreeMap::new(),
            slabs: BTreeMap::new(),
            members: BTreeMap::new(),
            stairs: BTreeMap::new(),
            sections: BTreeMap::new(),
        }
    }
}

impl Model {
    /// Whether it has an object with this id.
    pub fn has(&self, id: &Id) -> bool {
        self.ids().any(|known| known == id)
    }

    /// The ids of all objects.
    pub(crate) fn ids(&self) -> impl Iterator<Item = &Id> {
        let walls = self.walls.keys().chain(self.doors.keys());
        let others = self.slabs.keys().chain(self.members.keys());
        let all = walls.chain(others).chain(self.stairs.keys());
        all.chain(self.sections.keys())
    }

    /// The walls as they were drawn, the first one first. Where walls cross, the earlier one
    /// runs through.
    pub fn in_drawing_order(&self) -> Vec<&Wall> {
        let mut walls: Vec<&Wall> = self.walls.values().collect();
        walls.sort_by_key(|w| (w.order, w.id));
        walls
    }

    /// Add a wall that was drawn after all others.
    pub fn draw(&mut self, mut wall: Wall) {
        wall.order = self.last_order(&BTreeSet::new()).saturating_add(1);
        self.walls.insert(wall.id, wall);
    }

    /// Make copies later than all other walls. They keep the order of their originals, so the
    /// same wall runs through among the copies. `copies` are pairs of the id of an original,
    /// which can be in another file, and the id of its copy, which still has the original's
    /// order. Copies of one original are in the order they have here.
    pub(crate) fn draw_last(&mut self, copies: &[(Id, Id)]) {
        let last = self.last_order(&copies.iter().map(|c| c.1).collect());
        let mut walls: Vec<(u64, Id, Id)> = copies
            .iter()
            .filter_map(|(old, new)| Some((self.walls.get(new)?.order, *old, *new)))
            .collect();
        walls.sort_by_key(|w| (w.0, w.1));
        for (order, (_, _, new)) in (last.saturating_add(1)..).zip(walls) {
            if let Some(wall) = self.walls.get_mut(&new) {
                wall.order = order;
            }
        }
    }

    /// Let the records say which version of Curva Lite can read them. One opening, one other style,
    /// one mirrored door or one window counts for the whole model: a version that refuses only some of the
    /// walls would still change the walls that join them.
    pub(crate) fn set_versions(&mut self) {
        let has_opening = self.doors.values().any(|d| d.kind == DoorKind::Opening);
        let version = if self.doors.values().any(Door::is_window) {
            WITH_WINDOWS
        } else if self.doors.values().any(Door::is_mirrored) {
            WITH_MIRRORED
        } else if self.walls.values().any(|w| w.style.is_some()) {
            WITH_STYLES
        } else if has_opening {
            WITH_OPENINGS
        } else {
            FIRST_VERSION
        };
        let walls = self.walls.values_mut().map(|w| &mut w.version);
        let doors = self.doors.values_mut().map(|d| &mut d.version);
        // What comes from a newer version stays as it is, so that it is refused.
        for old in walls.chain(doors).filter(|v| **v <= VERSION) {
            *old = version;
        }
    }

    /// The highest order of the walls that are not in `except`.
    fn last_order(&self, except: &BTreeSet<Id>) -> u64 {
        let others = self.walls.values().filter(|w| !except.contains(&w.id));
        others.map(|w| w.order).max().unwrap_or(0)
    }
}

impl Wall {
    /// A wall with the starting settings.
    pub fn new(id: Id, start: Point, end: Point) -> Wall {
        Wall {
            version: FIRST_VERSION,
            id,
            start,
            end,
            order: 0,
            scale: 1.0,
            settings: WallSettings::default(),
            style: None,
        }
    }

    /// Its style.
    pub fn style(&self) -> Result<&WallStyle> {
        match &self.style {
            Some(style) => Ok(style),
            None if self.settings.style == WALL_STYLE => Ok(generic()),
            None => Err(Error(format!(
                "There is no wall style named “{}”.",
                self.settings.style
            ))),
        }
    }

    /// Its height: its own, or that of its style.
    pub fn height(&self) -> Result<f64> {
        let of_style = self.style()?.height * self.scale;
        Ok(self.settings.height.unwrap_or(of_style))
    }

    /// Its thickness.
    pub fn thickness(&self) -> Result<f64> {
        Ok(self.style()?.thickness() * self.scale)
    }

    /// The shortest it can be.
    pub fn shortest(&self) -> f64 {
        SHORTEST_WALL * self.scale
    }

    /// The length of its line.
    pub fn length(&self) -> f64 {
        distance(self.start, self.end)
    }

    /// The direction of its line.
    pub fn direction(&self) -> Point {
        unit([self.end[0] - self.start[0], self.end[1] - self.start[1]]).unwrap_or([1.0, 0.0])
    }

    /// Whether its saved values can be used.
    pub fn check(&self) -> Result<()> {
        check_version(self.version)?;
        self.style()?.check()?;
        let s = &self.settings;
        check_scale(self.scale)?;
        let places = [self.start, self.end, [s.elevation, s.alignment_offset]];
        check_place_at(self.scale, places.as_flattened())?;
        if self.length() < self.shortest() {
            return Err(Error(format!(
                "The wall is too short. It needs to be at least {} mm long.",
                self.shortest() * 1e3
            )));
        }
        check_size("The wall's height", s.height)?;
        check_not_negative("The cleanup radius", s.cleanup_radius)?;
        check_not_negative("The maximum extension", Some(s.maximum_extension))
    }
}

impl Styled for Wall {
    type Style = WallStyle;

    fn style_name(&self) -> &str {
        &self.settings.style
    }

    fn own_style(&self) -> Result<&WallStyle> {
        self.style()
    }

    fn set_style(&mut self, style: &WallStyle) {
        self.settings.style.clone_from(&style.name);
        self.style = (style != generic()).then(|| style.clone());
    }
}

impl Door {
    /// A free one at a point.
    pub fn new(id: Id, kind: DoorKind, point: [f64; 3], direction: Point) -> Door {
        Door {
            version: FIRST_VERSION,
            id,
            kind,
            point,
            direction,
            host: None,
            scale: 1.0,
            settings: kind.starting_settings(),
            style: (kind == DoorKind::Window).then(|| starting_window_styles()[0].clone()),
        }
    }

    fn is_mirrored(&self) -> bool {
        rules::mirrored(self) != Mirrored::No
    }

    /// Whether its saved values can be used.
    pub fn check(&self) -> Result<()> {
        check_version(self.version)?;
        let (s, name) = (&self.settings, self.kind.name());
        if self.kind == DoorKind::Door && s.style != DOOR_STYLE {
            return Err(Error(format!(
                "There is no door style named “{}”.",
                s.style
            )));
        }
        if self.is_window() {
            self.own_style()?.check()?;
        }
        check_scale(self.scale)?;
        check_place_at(self.scale, &self.point)?;
        check_place_at(self.scale, &[s.elevation, s.alignment_offset])?;
        if let Some(h) = &self.host {
            check_place_at(self.scale, &[h.at])?;
        }
        if unit(self.direction).is_none() {
            return Err(Error(format!("The {name} has no direction.")));
        }
        let (width, height) = self.size();
        check_size(&format!("The {name}'s width"), Some(width))?;
        check_size(&format!("The {name}'s height"), Some(height))?;
        check_size("The cut depth", s.cut_depth)?;
        check_percent("The aperture", s.aperture)?;
        check_percent("The maximum aperture", s.maximum_aperture)
    }

    /// Its insertion point in plan.
    pub fn place(&self) -> Point {
        flat(self.point)
    }
}

/// What the user reads about data of a later version.
pub(crate) const NEWER: &str =
    "This object was made by a newer version of Curva Lite. Update Curva Lite to edit it.";

fn check_version(v: u32) -> Result<()> {
    if v > VERSION {
        return Err(Error::new(NEWER));
    }
    Ok(())
}

pub(crate) fn check_scale(scale: f64) -> Result<()> {
    if scale.is_finite() && scale > 0.0 {
        Ok(())
    } else {
        Err(Error::new("An object has an unusable scale."))
    }
}

/// Every value is a usable distance from the origin.
pub(crate) fn check_place(values: &[f64]) -> Result<()> {
    check_place_at(1.0, values)
}

/// The same for an object that is `scale` times larger: its points need to be less exact.
pub(crate) fn check_place_at(scale: f64, values: &[f64]) -> Result<()> {
    let furthest = FURTHEST * scale.max(1.0);
    if values.iter().all(|v| v.is_finite() && v.abs() <= furthest) {
        Ok(())
    } else {
        Err(Error::new(
            "A point or distance is too far from the origin of the file.",
        ))
    }
}

pub(crate) fn check_size(what: &str, v: Option<f64>) -> Result<()> {
    match v {
        Some(v) if !(v.is_finite() && v > 0.0) => {
            Err(Error(format!("{what} must be more than zero.")))
        }
        _ => Ok(()),
    }
}

fn check_not_negative(what: &str, v: Option<f64>) -> Result<()> {
    match v {
        Some(v) if !(v.is_finite() && v >= 0.0) => {
            Err(Error(format!("{what} cannot be less than zero.")))
        }
        _ => Ok(()),
    }
}

fn check_percent(what: &str, v: f64) -> Result<()> {
    if (0.0..=100.0).contains(&v) {
        Ok(())
    } else {
        Err(Error(format!("{what} must be between 0% and 100%.")))
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn starting_values_match_the_description() {
        let w = Wall::new(Id::nil(), [0.0, 0.0], [1.0, 0.0]);
        assert_eq!(w.settings.style, "Generic 300 mm");
        assert_eq!(w.style().unwrap().thickness(), 0.3);
        assert_eq!(w.style().unwrap().height, 2.7);
        assert!(w.settings.load_bearing);
        assert_eq!(w.settings.maximum_extension, 1.0);
        let d = DoorSettings::default();
        assert_eq!((d.width, d.height), (Some(0.7), Some(2.0)));
        assert_eq!((d.maximum_aperture, d.aperture), (50.0, 50.0));
    }

    #[test]
    fn a_saved_wall_needs_only_its_line() {
        let json = r#"{"id":"00000000-0000-0000-0000-000000000001","start":[0,0],"end":[4,0]}"#;
        let w: Wall = serde_json::from_str(json).unwrap();
        assert_eq!(w.version, FIRST_VERSION);
        assert_eq!(w.settings, WallSettings::default());
    }

    #[test]
    fn data_from_a_newer_version_is_refused() {
        let mut w = Wall::new(Id::nil(), [0.0, 0.0], [1.0, 0.0]);
        w.version = VERSION + 1;
        assert!(w.check().unwrap_err().0.contains("newer version"));
    }

    #[test]
    fn unusable_values_are_refused() {
        let mut w = Wall::new(Id::nil(), [0.0, 0.0], [f64::NAN, 0.0]);
        assert!(w.check().is_err());
        w.end = [0.0, 0.0];
        assert!(w.check().unwrap_err().0.contains("too short"));
    }
}
