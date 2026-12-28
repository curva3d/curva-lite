//! The model: all saved objects and styles, and the settings of a wall with their starting values.

use crate::attached::Attachments;
use std::collections::BTreeMap;

use serde::{Deserialize, Serialize};

use crate::curtain_wall::{CurtainWall, CurtainWallStyle, starting_curtain_wall_styles};
pub use crate::door::{
    Depth, Door, DoorKind, DoorSettings, Horizontal, Host, RoofHost, SlabHost, Vertical,
};
use crate::door_style::{DoorStyle, starting_door_styles};
use crate::elevation_style::{ElevationStyle, starting_elevation_styles};
use crate::furniture::{Furniture, FurnitureStyle};
use crate::guide::{Guide, GuideStyle, starting_guide_styles};
use crate::member::Member;
use crate::opening_style::{OpeningStyle, starting_opening_styles};
use crate::plan::{Point, distance, unit};
use crate::plan_visibility::PlanVisibility;
use crate::profile::{MemberKind, ProfileStyle};
use crate::railing::{Railing, RailingStyle, starting_railing_styles};
use crate::roof::Roof;
use crate::roof_style::{RoofStyle, starting_roof_styles};
use crate::section::Section;
use crate::slab::Slab;
use crate::space::{Space, SpaceStyle, starting_space_styles};
use crate::stair::{Stair, StairStyle, starting_stair_styles};
use crate::styles::{
    SlabStyle, Style, Styled, WALL_STYLE, WallStyle, generic, starting_slab_styles, starting_styles,
};
use crate::table::{Table, TableStyle, starting_table_styles};
use crate::tag::{Tag, TagStyle, starting_tag_styles};
use crate::window::{WindowStyle, starting_window_styles};
use crate::{Error, Result, attributes, curtain_wall, guide, member, railing, space, stair, tag};

/// An object's id. It never changes, and Rhino uses the same kind (a GUID).
pub type Id = uuid::Uuid;

/// The newest version that today's features write. An older Curva Lite refuses a newer
/// one, so raise it when an older one would get something wrong. Records that have nothing newer than
/// `VERSION_OF_LOOKS` still say that, so a file stays as it was until the user makes something new in it.
pub const VERSION: u32 = 8;
/// The version of a model without openings: every Curva Lite can read it.
pub(crate) const FIRST_VERSION: u32 = 1;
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
/// The version of a model with walls whose sides differ. Until version 5 the first layer was on the
/// left of a wall; now it is on the right. An older one would turn such walls round.
pub(crate) const FIRST_LAYER_RIGHT: u32 = 6;
/// The version of a model with walls, windows, doors or openings whose style has attributes of its own, or with
/// doors or openings of another style than the first. Version 6 does not know them, so it would drop them with the
/// next change. A window or an opening with a shape of its own, a handle, a cut depth, or a leaf that slides or hangs
/// at the top needs it too. So does a wall that reaches a slab, or that has a thickness of its own.
/// All that is new since 0.1.0 shares this one version.
pub const VERSION_OF_LOOKS: u32 = 7;
const WITH_LOOKS: u32 = VERSION_OF_LOOKS;
/// The version of a model with an opening that lies in a slab, written after 0.1.2. Version 7 would drop the link to the slab
/// with the next change, and the slab would be whole again.
const WITH_SLAB_OPENINGS: u32 = 8;

/// The version of a model with a round plate, a handle counted from the middle or the top, or a leaf turned round by
/// its style. 0.1.2 writes the version before it. It shares the version 8 that was raised after 0.1.2 for an opening in a slab.
const WITH_NEWER_HANDLES: u32 = WITH_SLAB_OPENINGS;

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
    /// How it shows in a floor plan with its cut on.
    pub plan_visibility: PlanVisibility,
    /// How it meets other walls where the user chose that, one choice for each corner.
    #[serde(skip_serializing_if = "Vec::is_empty")]
    pub joints: Vec<crate::joint_choice::JoinChoice>,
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
            plan_visibility: PlanVisibility::Projection,
            joints: Vec::new(),
        }
    }
}

pub(crate) fn version() -> u32 {
    FIRST_VERSION
}

pub(crate) fn one() -> f64 {
    1.0
}

pub(crate) fn is_one(v: &f64) -> bool {
    *v == 1.0
}

fn is_zero(v: &u64) -> bool {
    *v == 0
}

/// A straight wall as it is saved.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Wall {
    /// Own fields and their values. Empty unless the user gave some.
    #[serde(default, skip_serializing_if = "crate::fields::ObjectValues::is_empty")]
    pub fields: crate::fields::ObjectValues,
    /// Version of the saved data.
    #[serde(default = "version")]
    pub version: u32,
    /// Id.
    pub id: Id,
    /// Start of the line as drawn.
    pub start: Point,
    /// End of the line as drawn.
    pub end: Point,
    /// A point on the arc from `start` through it to `end`, for a curved wall. `None` for a straight one.
    /// Saved from version 15 (`versions::WALL_CURVED`), so older builds refuse it.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub through: Option<Point>,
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
    /// The thickness that the user typed for a layer of this wall, in the units of its style, or `None` for the one of the
    /// style. Empty when no layer has one. The style above already has them in it.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub own_thickness: Vec<Option<f64>>,
    /// What it was extended to, when it was: see [`crate::extend`].
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub extended: Option<crate::extend::Extension>,
    /// Solids that belong to it besides its own shape.
    #[serde(default, skip_serializing_if = "Attachments::is_empty")]
    pub solids: Attachments,
}

/// Every object and section line, by id, and the styles.
#[derive(Debug, Clone, PartialEq)]
pub struct Model {
    /// The wall styles, in the order the user sees.
    pub styles: Vec<WallStyle>,
    /// The slab styles, in the order the user sees.
    pub slab_styles: Vec<SlabStyle>,
    /// The roof styles, in the order the user sees.
    pub roof_styles: Vec<RoofStyle>,
    /// The column styles, in the order the user sees.
    pub column_styles: Vec<ProfileStyle>,
    /// The beam styles, in the order the user sees.
    pub beam_styles: Vec<ProfileStyle>,
    /// The window styles, in the order the user sees.
    pub window_styles: Vec<WindowStyle>,
    /// The door styles, in the order the user sees.
    pub door_styles: Vec<DoorStyle>,
    /// The opening styles, in the order the user sees.
    pub opening_styles: Vec<OpeningStyle>,
    /// The stair styles, in the order the user sees.
    pub stair_styles: Vec<StairStyle>,
    /// The railing styles, in the order the user sees.
    pub railing_styles: Vec<RailingStyle>,
    /// The curtain wall styles, in the order the user sees.
    pub curtain_wall_styles: Vec<CurtainWallStyle>,
    /// The space styles, in the order the user sees.
    pub space_styles: Vec<SpaceStyle>,
    /// The tag styles, in the order the user sees.
    pub tag_styles: Vec<TagStyle>,
    /// The table styles, in the order the user sees.
    pub table_styles: Vec<TableStyle>,
    /// The tables, in the order the user sees. They have no shape.
    pub tables: Vec<Table>,
    /// The guide styles.
    pub guide_styles: Vec<GuideStyle>,
    /// The styles of opening elevations.
    pub opening_elevation_styles: Vec<ElevationStyle>,
    /// The own profiles: outlines of the user that columns and beams can take as their profile.
    pub own_profile_styles: Vec<crate::own_profile::OwnProfile>,
    /// The walls.
    pub walls: BTreeMap<Id, Wall>,
    /// The doors, openings and windows.
    pub doors: BTreeMap<Id, Door>,
    /// The slabs.
    pub slabs: BTreeMap<Id, Slab>,
    /// The roofs.
    pub roofs: BTreeMap<Id, Roof>,
    /// The columns and beams.
    pub members: BTreeMap<Id, Member>,
    /// The stairs.
    pub stairs: BTreeMap<Id, Stair>,
    /// The railings.
    pub railings: BTreeMap<Id, Railing>,
    /// The curtain walls.
    pub curtain_walls: BTreeMap<Id, CurtainWall>,
    /// The spaces.
    pub spaces: BTreeMap<Id, Space>,
    /// The tags.
    pub tags: BTreeMap<Id, Tag>,
    /// The section lines.
    pub sections: BTreeMap<Id, Section>,
    /// The guides.
    pub guides: BTreeMap<Id, Guide>,
    /// The furniture styles.
    pub furniture_styles: Vec<FurnitureStyle>,
    /// The element styles.
    pub element_styles: Vec<FurnitureStyle>,
    /// The annotation styles.
    pub annotation_styles: Vec<FurnitureStyle>,
    /// The furniture, elements and annotations.
    pub furniture: BTreeMap<Id, Furniture>,
    /// The fields of the file: they are on every object, if the object is meant for them.
    pub document_fields: crate::fields::FieldList,
    /// What the user must hear about own fields after pasting; taken by the session that did it.
    pub(crate) field_notes: Vec<String>,
    /// The Rhino layer of objects, as far as the caller told. Not saved: it only decides where fields limited to
    /// layers show.
    pub(crate) object_layers: BTreeMap<Id, String>,
}

impl Model {
    /// The styles without any objects.
    pub(crate) fn only_styles(&self) -> Model {
        Model {
            styles: self.styles.clone(),
            slab_styles: self.slab_styles.clone(),
            roof_styles: self.roof_styles.clone(),
            column_styles: self.column_styles.clone(),
            beam_styles: self.beam_styles.clone(),
            window_styles: self.window_styles.clone(),
            door_styles: self.door_styles.clone(),
            opening_styles: self.opening_styles.clone(),
            stair_styles: self.stair_styles.clone(),
            railing_styles: self.railing_styles.clone(),
            curtain_wall_styles: self.curtain_wall_styles.clone(),
            space_styles: self.space_styles.clone(),
            tag_styles: self.tag_styles.clone(),
            table_styles: self.table_styles.clone(),
            guide_styles: self.guide_styles.clone(),
            furniture_styles: self.furniture_styles.clone(),
            element_styles: self.element_styles.clone(),
            annotation_styles: self.annotation_styles.clone(),
            opening_elevation_styles: self.opening_elevation_styles.clone(),
            own_profile_styles: self.own_profile_styles.clone(),
            ..Model::default()
        }
    }
}

impl Default for Model {
    fn default() -> Self {
        Model {
            styles: starting_styles().to_vec(),
            slab_styles: starting_slab_styles().to_vec(),
            roof_styles: starting_roof_styles().to_vec(),
            column_styles: MemberKind::Column.starting_styles().to_vec(),
            beam_styles: MemberKind::Beam.starting_styles().to_vec(),
            window_styles: starting_window_styles().to_vec(),
            door_styles: starting_door_styles().to_vec(),
            opening_styles: starting_opening_styles().to_vec(),
            stair_styles: starting_stair_styles().to_vec(),
            railing_styles: starting_railing_styles().to_vec(),
            curtain_wall_styles: starting_curtain_wall_styles().to_vec(),
            space_styles: starting_space_styles().to_vec(),
            tag_styles: starting_tag_styles().to_vec(),
            table_styles: starting_table_styles().to_vec(),
            tables: Vec::new(),
            guide_styles: starting_guide_styles().to_vec(),
            opening_elevation_styles: starting_elevation_styles().to_vec(),
            own_profile_styles: Vec::new(),
            walls: BTreeMap::new(),
            doors: BTreeMap::new(),
            slabs: BTreeMap::new(),
            roofs: BTreeMap::new(),
            members: BTreeMap::new(),
            stairs: BTreeMap::new(),
            railings: BTreeMap::new(),
            curtain_walls: BTreeMap::new(),
            spaces: BTreeMap::new(),
            tags: BTreeMap::new(),
            sections: BTreeMap::new(),
            guides: BTreeMap::new(),
            furniture_styles: Vec::new(),
            element_styles: Vec::new(),
            annotation_styles: Vec::new(),
            furniture: BTreeMap::new(),
            document_fields: Default::default(),
            field_notes: Vec::new(),
            object_layers: BTreeMap::new(),
        }
    }
}

impl Model {
    /// Whether it has an object with this id.
    pub fn has(&self, id: &Id) -> bool {
        self.walls.contains_key(id)
            || self.doors.contains_key(id)
            || self.slabs.contains_key(id)
            || self.members.contains_key(id)
            || self.roofs.contains_key(id)
            || self.stairs.contains_key(id)
            || self.railings.contains_key(id)
            || self.curtain_walls.contains_key(id)
            || self.spaces.contains_key(id)
            || self.tags.contains_key(id)
            || self.sections.contains_key(id)
            || self.guides.contains_key(id)
            || self.furniture.contains_key(id)
    }

    /// The ids of all objects.
    pub(crate) fn ids(&self) -> impl Iterator<Item = &Id> {
        let walls = self.walls.keys().chain(self.doors.keys());
        let others = self.slabs.keys().chain(self.members.keys());
        let others = others.chain(self.roofs.keys());
        let all = walls.chain(others).chain(self.stairs.keys());
        let all = all.chain(self.railings.keys());
        let all = all.chain(self.curtain_walls.keys());
        let all = all.chain(self.spaces.keys()).chain(self.tags.keys());
        let all = all.chain(self.sections.keys()).chain(self.guides.keys());
        all.chain(self.furniture.keys())
    }

    /// Take one object away.
    pub(crate) fn remove(&mut self, id: &Id) {
        self.walls.remove(id);
        self.doors.remove(id);
        self.slabs.remove(id);
        self.roofs.remove(id);
        self.members.remove(id);
        self.stairs.remove(id);
        self.railings.remove(id);
        self.curtain_walls.remove(id);
        self.spaces.remove(id);
        self.tags.remove(id);
        self.sections.remove(id);
        self.guides.remove(id);
        self.furniture.remove(id);
    }

    /// Let the records say which version of Curva Lite can read them. One opening, one other style,
    /// one mirrored door or one window counts for the whole model: a version that refuses only some of the
    /// walls would still change the walls that join them.
    pub(crate) fn set_versions(&mut self) {
        self.reset_next();
        let has_opening = self.doors.values().any(|d| d.kind == DoorKind::Opening);
        let differs = |w: &Wall| w.style().is_ok_and(|s| !s.is_symmetrical());
        let hole_styles =
            |d: &Door| d.door_style.is_some() || d.opening_style.is_some() || d.shape.is_some();
        let reaches = |w: &Wall| w.extended.is_some() || !w.own_thickness.is_empty();
        let has_looks =
            |w: &Wall| !w.fields.is_empty() || w.style().is_ok_and(|s| !attributes::is_plain(s));
        let window_has = |d: &Door| {
            !d.fields.is_empty() || d.style.as_ref().is_some_and(|s| !attributes::is_plain(s))
        };
        let has_solids = self.walls.values().any(|w| !w.solids.is_empty())
            || self.doors.values().any(|d| !d.solids.is_empty());
        let version = if self.doors.values().any(|d| d.slab.is_some()) {
            WITH_SLAB_OPENINGS
        } else if has_solids
            || self.walls.values().any(has_looks)
            || self.doors.values().any(|d| window_has(d) || hole_styles(d))
            || self.doors.values().any(Door::has_new_window_features)
            || self.walls.values().any(reaches)
        {
            WITH_LOOKS
        } else if self.walls.values().any(differs) {
            FIRST_LAYER_RIGHT
        } else if self.doors.values().any(Door::is_window) {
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
        // What 0.1.2 does not know needs the version that came after it.
        let version = if self.doors.values().any(Door::has_newer_features) {
            WITH_NEWER_HANDLES
        } else {
            version
        };
        let walls = self.walls.values_mut().map(|w| &mut w.version);
        let doors = self.doors.values_mut().map(|d| &mut d.version);
        // What comes from a newer version stays as it is, so that it is refused.
        for old in walls.chain(doors).filter(|v| **v <= crate::versions::WALL) {
            *old = version;
        }
        self.slabs.values_mut().for_each(Slab::set_version);
        self.roofs.values_mut().for_each(Roof::set_version);
        self.records_of_roofs_need_the_latest_version();
        self.sections
            .values_mut()
            .for_each(crate::section::Section::set_version);
        // A record at the version of the panels and splits is worked out again; it goes back when the style loses them.
        for railing in self
            .railings
            .values_mut()
            .filter(|r| r.version == railing::LATEST)
        {
            railing.version = FIRST_VERSION;
        }
        for wall in self
            .curtain_walls
            .values_mut()
            .filter(|w| w.version == curtain_wall::LATEST)
        {
            wall.version = FIRST_VERSION;
        }
        // The others stand alone, so each says for itself whether an older one can read it.
        macro_rules! set {
            ($objects:ident, $module:ident) => {
                for object in self.$objects.values_mut() {
                    if object.version <= $module::VERSION {
                        object.version = if !object.fields.is_empty() {
                            $module::VERSION
                        } else {
                            attributes::version(&object.style, $module::VERSION, $module::PLAIN)
                        };
                    }
                }
            };
        }
        set!(members, member);
        for member in self.members.values_mut().filter(|m| m.needs_newest()) {
            member.version = member.version.max(member::VERSION);
        }
        set!(stairs, stair);
        set!(railings, railing);
        set!(curtain_walls, curtain_wall);
        // Solids come with the newest version of the kind.
        macro_rules! with_solids {
            ($objects:ident, $module:ident) => {
                for object in self.$objects.values_mut().filter(|o| !o.solids.is_empty()) {
                    if object.version <= $module::VERSION {
                        object.version = $module::VERSION;
                    }
                }
            };
        }
        with_solids!(members, member);
        with_solids!(stairs, stair);
        with_solids!(railings, railing);
        with_solids!(curtain_walls, curtain_wall);
        // A panel of a railing and a split curtain wall style need the version that an older Curva Lite refuses.
        for railing in self
            .railings
            .values_mut()
            .filter(|r| r.style.needs_latest())
        {
            railing.version = railing::LATEST;
        }
        for wall in self
            .curtain_walls
            .values_mut()
            .filter(|w| w.style.needs_latest())
        {
            wall.version = curtain_wall::LATEST;
        }
        set!(spaces, space);
        set!(tags, tag);
        set!(guides, guide);
        // What Curva Lite 0.1.0 does not know needs a version after the one that it reads, so that it refuses the record
        // and does not show it wrong or drop it at its next edit.
        for guide in self.guides.values_mut().filter(|g| !g.path.is_empty()) {
            guide.version = guide.version.max(guide::VERSION);
        }
        for wall in self
            .curtain_walls
            .values_mut()
            .filter(|w| !w.cell_materials.is_empty())
        {
            wall.version = wall.version.max(curtain_wall::VERSION);
        }
        for stair in self.stairs.values_mut().filter(|s| s.needs_newest()) {
            stair.version = stair.version.max(stair::VERSION);
        }
        // One that reaches a slab needs the newest version, as an older one would build it at its old height.
        for member in self
            .members
            .values_mut()
            .filter(|m| m.version <= member::VERSION && m.extended.is_some())
        {
            member.version = member::VERSION;
        }
        for wall in self
            .curtain_walls
            .values_mut()
            .filter(|w| w.version <= curtain_wall::VERSION && w.extended.is_some())
        {
            wall.version = curtain_wall::VERSION;
        }
        self.raise_to_next();
    }
}

impl Wall {
    /// A wall with the starting settings.
    pub fn new(id: Id, start: Point, end: Point) -> Wall {
        Wall {
            fields: Default::default(),
            version: FIRST_VERSION,
            id,
            start,
            end,
            through: None,
            order: 0,
            scale: 1.0,
            settings: WallSettings::default(),
            style: None,
            extended: None,
            own_thickness: Vec::new(),
            solids: Attachments::default(),
        }
    }

    /// This wall as it was saved, in the newest version. It looks the same.
    pub(crate) fn updated(mut self) -> Wall {
        let version = self.version;
        if version < FIRST_LAYER_RIGHT {
            self.style = self.style.map(|s| s.updated(version));
            // So that its layers are not turned round again.
            self.version = FIRST_LAYER_RIGHT;
        }
        self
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
        if let Some(old) = self.style().ok().cloned() {
            self.own_thickness = crate::wall_layer::kept(&self.own_thickness, &old, style);
        }
        self.settings.style.clone_from(&style.name);
        self.style = (style != generic()).then(|| style.clone());
        if !self.own_thickness.is_empty() && self.restyle(style).is_err() {
            // Its own thicknesses do not fit this style.
            self.own_thickness.clear();
        }
    }
}

/// What the user reads about data of a later version.
pub(crate) const NEWER: &str =
    "This object was made by a newer version of Curva Lite. Update Curva Lite to edit it.";

pub(crate) fn check_version(v: u32) -> Result<()> {
    if crate::attached::too_new(v, crate::versions::reads::WALL) {
        return Err(Error::new(NEWER));
    }
    Ok(())
}

/// The newest door record this build reads: doors in a curtain wall have their own version.
pub(crate) fn check_door_version(v: u32) -> Result<()> {
    if crate::attached::too_new(v, crate::versions::reads::DOOR) {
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

pub(crate) fn check_not_negative(what: &str, v: Option<f64>) -> Result<()> {
    match v {
        Some(v) if !(v.is_finite() && v >= 0.0) => {
            Err(Error(format!("{what} cannot be less than zero.")))
        }
        _ => Ok(()),
    }
}

pub(crate) fn check_percent(what: &str, v: f64) -> Result<()> {
    if (0.0..=100.0).contains(&v) {
        Ok(())
    } else {
        Err(Error(format!("{what} must be between 0% and 100%.")))
    }
}

impl Model {
    /// A tag of a roof and a table of roofs hold what 0.1.2 does not know, so they have the next version of their kind and
    /// 0.1.2 refuses them. Nothing else is touched.
    fn records_of_roofs_need_the_latest_version(&mut self) {
        let roofs = &self.roofs;
        for tag in self
            .tags
            .values_mut()
            .filter(|t| roofs.contains_key(&t.element))
        {
            tag.version = tag.version.max(crate::tag::LATEST);
        }
        let of_roofs: Vec<&str> = self
            .table_styles
            .iter()
            .filter(|s| s.kinds.iter().any(|k| k == "roof"))
            .map(|s| s.name.as_str())
            .collect();
        for table in &mut self.tables {
            let picked = table.settings.objects.iter().any(|o| roofs.contains_key(o));
            if picked || of_roofs.contains(&table.settings.style.as_str()) {
                table.version = table.version.max(crate::table::LATEST);
            }
        }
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
        let size = |d: &DoorSettings| (d.width, d.height, d.elevation);
        let d = DoorKind::Door.starting_settings();
        assert_eq!(size(&d), (Some(0.9), Some(2.0), 0.0));
        assert_eq!((d.maximum_aperture, d.aperture), (50.0, 0.0));
        let d = DoorKind::Opening.starting_settings();
        assert_eq!(size(&d), (Some(0.9), Some(1.0), 0.0));
        let d = DoorKind::Window.starting_settings();
        assert_eq!(size(&d), (Some(0.9), Some(1.0), 1.0));
    }

    #[test]
    fn a_saved_wall_needs_only_its_line() {
        let json = r#"{"id":"00000000-0000-0000-0000-000000000001","start":[0,0],"end":[4,0]}"#;
        let w: Wall = serde_json::from_str(json).unwrap();
        assert_eq!(w.version, FIRST_VERSION);
        assert_eq!(w.settings, WallSettings::default());
    }

    #[test]
    fn a_door_reads_up_to_the_newest_door_and_a_wall_does_not() {
        // A door with a kind of opening 0.1.4 does not know is saved at DOOR_NEWEST, which is read; walls read up to WALL, so a wall one above that is refused.
        assert!(check_door_version(crate::versions::DOOR_NEWEST).is_ok());
        assert!(check_door_version(crate::versions::reads::DOOR + 1).is_err());
        assert!(check_version(crate::versions::reads::WALL + 1).is_err());
    }

    #[test]
    fn data_from_a_newer_version_is_refused() {
        let mut w = Wall::new(Id::nil(), [0.0, 0.0], [1.0, 0.0]);
        w.version = crate::versions::reads::WALL + 1;
        assert!(w.check().unwrap_err().0.contains("newer version"));
    }

    #[test]
    fn unusable_values_are_refused() {
        let mut w = Wall::new(Id::nil(), [0.0, 0.0], [f64::NAN, 0.0]);
        assert!(w.check().is_err());
        w.end = [0.0, 0.0];
        assert!(w.check().unwrap_err().0.contains("too short"));
    }

    #[test]
    fn a_curved_wall_is_saved_at_15_and_a_straight_one_gets_its_old_number_back() {
        let mut model = Model::default();
        let id = Id::from_u128(7);
        model
            .walls
            .insert(id, Wall::new(id, [0.0, 0.0], [4.0, 0.0]));
        model.set_versions();
        let straight = model.walls[&id].version;
        model.walls.get_mut(&id).unwrap().through = Some([2.0, 1.0]);
        model.set_versions();
        assert_eq!(model.walls[&id].version, crate::versions::WALL_CURVED);
        let json = serde_json::to_string(&model.walls[&id]).unwrap();
        let back: Wall = serde_json::from_str(&json).unwrap();
        assert_eq!(back.through, Some([2.0, 1.0]));
        model.walls.get_mut(&id).unwrap().through = None;
        model.set_versions();
        assert_eq!(model.walls[&id].version, straight);
    }
}
