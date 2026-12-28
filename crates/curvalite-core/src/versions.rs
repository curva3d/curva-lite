//! The versions above what the published 0.1.3 reads.
//!
//! A record or list with something that 0.1.3 does not know must have one of these, or 0.1.3 opens it
//! and drops the new part without a word. This build reads them. Nothing else changes: what 0.1.3
//! wrote keeps its version, byte for byte.
//!
//! To use one for a style, say so in `Style::needs_next`: the list of styles and the records that copy
//! the style get it. For a value of a record itself, raise the record in `Model::raise_to_next`, which
//! runs after all other rules. `reset_next` runs before them, so a record goes back to its old version
//! when the new thing is taken away.
//!
//! What the published 0.1.4 does not know needs a number above those that 0.1.4 reads: wall 9, slab 6, roof 3, member 3,
//! stair 4, railing 4, curtain wall 4. For a style, say so in `Style::needs_015`, and raise the record here too.
//!
//! What the published 0.1.5 does not know needs a number above those that 0.1.5 reads: wall 10, door and window 12, slab 6,
//! roof 5, member 3, stair 7, railing 5, curtain wall 6, table 4. For a style, say so in `Style::needs_016`, and raise the
//! record here too.

use crate::model::{Door, DoorKind, Model, Wall};
use crate::styles::{Style, record_version};

/// Walls, doors, windows and openings, which share one version.
pub const WALL: u32 = 9;
/// Walls whose top steps or slopes under slabs.
pub const WALL_STEPPED: u32 = 10;
/// Walls whose top is cut by a sloped plane, where they reach a stair: see [`crate::top_cut`].
pub const WALL_TOP: u32 = 13;
/// Doors and windows with a kind of opening other than swing (sliding, hung, folding, double swing, pocket). 0.1.4 refuses
/// it, so it is not opened as a hinged door without a word.
pub const DOOR_NEWEST: u32 = 11;
/// Doors, windows and openings in a curtain wall. Older builds up to 0.1.4 would open them and drop the curtain wall without a word.
pub const DOOR_CURTAIN: u32 = 12;
/// Windows whose style has a sash angle, made from the newer casement. 0.1.4 would open them as shipped casements and drop the angle.
pub const DOOR_SASH: u32 = 13;
/// Windows with glazing bars on the leaf, as the casement of 0.1.5 has them. 0.1.4 refuses it.
pub const CASEMENT_BARS: u32 = 14;
/// Entrance doors. 0.1.5 reads doors up to 12 and does not know the entrance kind, so it refuses this number cleanly.
pub const DOOR_ENTRANCE: u32 = 15;
/// Walls that are curved (an arc in the path, from the template IfcWallCurved). A wall that is straight keeps its number.
/// 0.1.5 has none of this, so it is refused there.
pub const WALL_CURVED: u32 = 15;
/// Slabs.
pub const SLAB: u32 = 5;
/// Slabs with a slope.
pub const SLAB_SLOPED: u32 = 6;
/// Slabs whose edges are cut by a choice of their own, or by their style. 0.1.3 refuses them.
pub const SLAB_EDGE: u32 = 8;
/// Taken: 0.1.5 wrote it for slabs with a style made with Grasshopper, which this version refuses.
pub const SLAB_GRASSHOPPER: u32 = 7;
/// Taken: 0.1.5 wrote it for slabs with a curve for a style made with Grasshopper.
pub const SLAB_CURVE: u32 = 9;
/// Roofs.
pub const ROOF: u32 = 2;
/// Roofs over an L, which 0.1.3 refuses.
pub const ROOF_OUTLINE: u32 = 3;
/// Roofs made from surfaces, one sloped slab for each face, which 0.1.3 would open and drop.
pub const ROOF_SURFACES: u32 = 4;
/// Roofs with a slope for each edge, and roofs with a courtyard. 0.1.4 would read them as hip roofs or without the courtyard, so it refuses this version.
pub const ROOF_EDGES: u32 = 5;
/// Roofs with a square cut at the eaves or a flat cut-off, made by the newer roof object. 0.1.5 would read them as plumb roofs
/// without the cut, so it refuses this version.
pub const ROOF_CUTS: u32 = 6;
/// Columns and beams.
pub const MEMBER: u32 = 3;
/// Columns and beams whose top is cut by a sloped plane, where they reach a stair: see [`crate::top_cut`].
pub const MEMBER_TOP: u32 = 5;
/// Stairs.
pub const STAIR: u32 = 4;
/// Stairs with clicks in line, or a flat flight. 0.1.5 reads up to 7, so this is above it.
pub const STAIR_FLAT: u32 = 11;
/// Taken: 0.1.5 wrote it for stairs with a style made with Grasshopper, which this version refuses.
pub const STAIR_GRASSHOPPER: u32 = 12;
/// Spiral stairs, stairs of boards, and slabs of another thickness at the floors.
pub const STAIR_SHAPED: u32 = 7;
/// Stairs whose style gives a part (treads, risers, flights, landings) a material of its own, or has balanced turns.
pub const STAIR_PART_LOOKS: u32 = 9;
/// Stairs whose style has curved landing edges, the newer OPO stair object.
pub const STAIR_CURVED_LANDINGS: u32 = 10;
/// Railings.
pub const RAILING: u32 = 4;
/// Railings whose style is a list of parts (rails, posts and balusters of any number). 0.1.4 would drop the list
/// without a word, so it is a version of its own.
pub const RAILING_PARTS: u32 = 5;
/// Railing lists whose parts carry the gap under the infill and the rest of their own values. 0.1.5 would drop them
/// without a word, so a list is saved as this version.
pub const RAILING_PART_GAP: u32 = 6;
/// Curtain walls.
pub const CURTAIN_WALL: u32 = 4;
/// Curtain walls that lean.
pub const CURTAIN_WALL_LEANING: u32 = 5;
/// Curtain walls with supports behind the panels, open cells or a grid inside a cell.
pub const CURTAIN_WALL_CELLS: u32 = 6;
/// Curtain walls whose cells are counted by a number or a size, not by the module.
pub const CURTAIN_WALL_GRID: u32 = 7;
/// Curtain walls with a frame round the edge of their own, with its profiles.
pub const CURTAIN_WALL_FRAME: u32 = 8;
/// Curtain walls whose mullions or transoms are turned about their own axis.
pub const CURTAIN_WALL_TURNS: u32 = 9;
/// Spaces.
pub const SPACE: u32 = 4;
/// Tags.
pub const TAG: u32 = 4;
/// Guides.
pub const GUIDE: u32 = 4;
/// Furniture.
pub const FURNITURE: u32 = 2;
/// Section lines.
pub const SECTION: u32 = 3;
/// Drawings.
pub const DRAWING: u32 = 4;
/// Tables and the list of them.
pub const TABLE: u32 = 4;
/// A table whose style hides its total row. 0.1.4 would take the setting away without a word, so it refuses the table.
pub const TABLE_HIDDEN_TOTAL: u32 = 5;
/// The list of levels.
pub const LEVELS: u32 = 3;
/// The lists of section styles and of drawing styles.
pub const DRAWING_STYLES: u32 = 2;

/// The highest number of each kind that this build reads. A new number is raised here and nowhere else.
pub mod reads {
    /// Walls.
    pub const WALL: u32 = super::WALL_CURVED;
    /// Doors, windows and openings.
    pub const DOOR: u32 = super::DOOR_ENTRANCE;
    /// Slabs.
    pub const SLAB: u32 = super::SLAB_CURVE;
    /// Roofs.
    pub const ROOF: u32 = super::ROOF_CUTS;
    /// Columns and beams.
    pub const MEMBER: u32 = super::MEMBER_TOP;
    /// Stairs.
    pub const STAIR: u32 = super::STAIR_GRASSHOPPER;
    /// Railings.
    pub const RAILING: u32 = super::RAILING_PART_GAP;
    /// Curtain walls.
    pub const CURTAIN_WALL: u32 = super::CURTAIN_WALL_TURNS;
    /// Tables.
    pub const TABLE: u32 = super::TABLE_HIDDEN_TOTAL;
}

impl Model {
    /// Take records back from the new versions, so that the other rules work them out again.
    pub(crate) fn reset_next(&mut self) {
        macro_rules! reset {
            ($objects:ident, $next:ident) => {
                for object in self.$objects.values_mut().filter(|o| o.version == $next) {
                    object.version = 1;
                }
            };
        }
        // A wall goes back to its old version when its sloped top is taken away.
        for wall in self.walls.values_mut().filter(|w| {
            w.version == WALL_TOP && w.extended.as_ref().is_none_or(|x| x.cuts.is_empty())
        }) {
            wall.version = WALL;
        }
        reset!(walls, WALL_STEPPED);
        reset!(walls, WALL_CURVED);
        reset!(slabs, SLAB);
        reset!(slabs, SLAB_GRASSHOPPER);
        reset!(slabs, SLAB_SLOPED);
        reset!(slabs, SLAB_EDGE);
        reset!(slabs, SLAB_CURVE);
        reset!(roofs, ROOF);
        reset!(roofs, ROOF_OUTLINE);
        for member in self.members.values_mut().filter(|m| {
            m.version == MEMBER_TOP && m.extended.as_ref().is_none_or(|x| x.cuts.is_empty())
        }) {
            member.version = MEMBER;
        }
        reset!(roofs, ROOF_SURFACES);
        reset!(roofs, ROOF_EDGES);
        reset!(roofs, ROOF_CUTS);
        reset!(members, MEMBER);
        reset!(stairs, STAIR);
        reset!(stairs, STAIR_FLAT);
        reset!(stairs, STAIR_GRASSHOPPER);
        reset!(stairs, STAIR_SHAPED);
        reset!(stairs, STAIR_PART_LOOKS);
        reset!(stairs, STAIR_CURVED_LANDINGS);
        reset!(railings, RAILING);
        reset!(railings, RAILING_PART_GAP);
        reset!(railings, RAILING_PARTS);
        reset!(curtain_walls, CURTAIN_WALL);
        reset!(curtain_walls, CURTAIN_WALL_LEANING);
        reset!(curtain_walls, CURTAIN_WALL_CELLS);
        reset!(curtain_walls, CURTAIN_WALL_GRID);
        reset!(curtain_walls, CURTAIN_WALL_FRAME);
        reset!(curtain_walls, CURTAIN_WALL_TURNS);
        reset!(sections, SECTION);
        reset!(doors, DOOR_CURTAIN);
        reset!(doors, DOOR_NEWEST);
        reset!(doors, DOOR_SASH);
        reset!(doors, DOOR_ENTRANCE);
        reset!(doors, CASEMENT_BARS);
        reset!(furniture, FURNITURE);
        // These get the version of their style when they are made, and keep it.
        macro_rules! reset_to_style {
            ($objects:ident, $next:ident) => {
                for object in self.$objects.values_mut().filter(|o| o.version == $next) {
                    object.version = record_version(&object.style);
                }
            };
        }
        reset_to_style!(spaces, SPACE);
        reset_to_style!(tags, TAG);
        reset_to_style!(guides, GUIDE);
        for table in self
            .tables
            .iter_mut()
            .filter(|t| t.version == TABLE || t.version == TABLE_HIDDEN_TOTAL)
        {
            table.version = table.settings.version();
        }
    }

    /// Give records with something that 0.1.3 does not know their new version.
    pub(crate) fn raise_to_next(&mut self) {
        let wall_needs = |w: &Wall| w.style().is_ok_and(Style::needs_next);
        let door_needs = |d: &Door| {
            d.has_next_settings()
                || d.style.as_ref().is_some_and(Style::needs_next)
                || d.door_style.as_ref().is_some_and(Style::needs_next)
                || d.opening_style.as_ref().is_some_and(Style::needs_next)
        };
        // 0.1.3 cuts the hole of a door all the way through. Only a door that is in fact cut part way differs.
        let cut_part_way = |d: &Door| {
            let wall = d.host.as_ref().and_then(|h| self.walls.get(&h.wall));
            let thickness = wall.and_then(|w| w.thickness().ok());
            d.kind == DoorKind::Door
                && thickness.is_some_and(|t| crate::rules::recess(&d.settings, t).is_some())
        };
        // One counts for the whole model, as for the older versions.
        if self.walls.values().any(wall_needs)
            || self
                .doors
                .values()
                .any(|d| door_needs(d) || cut_part_way(d))
        {
            let walls = self.walls.values_mut().map(|w| &mut w.version);
            let doors = self.doors.values_mut().map(|d| &mut d.version);
            for version in walls.chain(doors).filter(|v| **v <= WALL) {
                *version = WALL;
            }
        }
        // A door or window whose style has another kind of opening than a swing is refused by 0.1.4, not opened as a
        // hinged one, so it takes DOOR_NEWEST.
        for door in self.doors.values_mut() {
            let needs = door.style.as_ref().is_some_and(Style::needs_015)
                || door.door_style.as_ref().is_some_and(Style::needs_015);
            if needs {
                door.version = door.version.max(DOOR_NEWEST);
            }
        }
        // A door or window in a curtain wall has its own version. One that lies in a roof or a slab counts only for itself:
        // walls and roofs stay.
        for door in self.doors.values_mut().filter(|d| d.curtain.is_some()) {
            door.version = door.version.max(DOOR_CURTAIN);
        }
        // An entrance door is made from the entrance object, which 0.1.5 does not know: it takes its own number.
        for door in self.doors.values_mut().filter(|d| {
            d.door_style
                .as_ref()
                .is_some_and(|s| s.opening == crate::door_style::OpeningKind::Entrance)
        }) {
            door.version = door.version.max(DOOR_ENTRANCE);
        }
        // A window whose style has a sash angle is made from the newer casement, which 0.1.4 would open as a shipped one.
        for door in self.doors.values_mut().filter(|d| {
            d.style
                .as_ref()
                .is_some_and(crate::window::WindowStyle::uses_casement_sash)
        }) {
            door.version = door.version.max(DOOR_SASH);
        }
        // A window whose style has its glazing bars on the leaf is saved with the casement that has them, which 0.1.4 refuses.
        for door in self
            .doors
            .values_mut()
            .filter(|d| d.style.as_ref().is_some_and(|s| s.bars_on_leaf))
        {
            door.version = door.version.max(CASEMENT_BARS);
        }
        let lies =
            |d: &&mut Door| d.roof.is_some() || (d.slab.is_some() && d.kind != DoorKind::Opening);
        for door in self.doors.values_mut().filter(lies) {
            door.version = door.version.max(WALL);
        }
        macro_rules! raise {
            ($objects:ident, $next:ident) => {
                for object in self.$objects.values_mut() {
                    if object.style.needs_next() && object.version <= $next {
                        object.version = $next;
                    }
                }
            };
        }
        for wall in self.walls.values_mut() {
            if wall.extended.as_ref().is_some_and(|x| !x.cuts.is_empty())
                && wall.version <= WALL_TOP
            {
                wall.version = WALL_TOP;
            }
        }
        raise!(slabs, SLAB);
        raise!(roofs, ROOF);
        for member in self.members.values_mut() {
            if member.extended.as_ref().is_some_and(|x| !x.cuts.is_empty())
                && member.version <= MEMBER_TOP
            {
                member.version = MEMBER_TOP;
            }
        }
        raise!(members, MEMBER);
        raise!(stairs, STAIR);
        raise!(railings, RAILING);
        for railing in self.railings.values_mut() {
            // A list is saved as 0.1.5 saves it, unless one of its parts has a gap that 0.1.5 does not read.
            if railing.style.has_part_list() {
                let wanted = if railing.style.needs_016() {
                    RAILING_PART_GAP
                } else {
                    RAILING_PARTS
                };
                if railing.version <= wanted {
                    railing.version = wanted;
                }
            }
        }
        raise!(curtain_walls, CURTAIN_WALL);
        raise!(spaces, SPACE);
        raise!(tags, TAG);
        raise!(guides, GUIDE);
        raise!(furniture, FURNITURE);
        for stair in self
            .stairs
            .values_mut()
            .filter(|s| s.needs_015() || s.style.needs_015())
        {
            stair.version = stair.version.max(STAIR_SHAPED);
        }
        for stair in self.stairs.values_mut().filter(|s| s.has_flats()) {
            stair.version = stair.version.max(STAIR_FLAT);
        }
        // A style with a material for a part, or with balanced turns, is one that 0.1.5 cannot read.
        for stair in self.stairs.values_mut().filter(|s| s.style.needs_016()) {
            stair.version = stair.version.max(STAIR_PART_LOOKS);
        }
        for stair in self.stairs.values_mut().filter(|s| s.style.curved_landings) {
            stair.version = stair.version.max(STAIR_CURVED_LANDINGS);
        }
        let walls = self.curtain_walls.values_mut();
        for wall in walls.filter(|w| !w.cell_shapes.is_empty() || w.style.needs_015()) {
            wall.version = wall.version.max(CURTAIN_WALL_CELLS);
        }
        for wall in self
            .curtain_walls
            .values_mut()
            .filter(|w| w.style.grid.is_some())
        {
            wall.version = wall.version.max(CURTAIN_WALL_GRID);
        }
        for wall in self
            .curtain_walls
            .values_mut()
            .filter(|w| w.style.frame.is_some())
        {
            wall.version = wall.version.max(CURTAIN_WALL_FRAME);
        }
        for wall in self.curtain_walls.values_mut().filter(|w| {
            w.style
                .turns
                .is_some_and(|t| t.mullion != 0.0 || t.transom != 0.0)
        }) {
            wall.version = wall.version.max(CURTAIN_WALL_TURNS);
        }
        let leaning = self
            .curtain_walls
            .values_mut()
            .filter(|w| w.settings.lean != 0.0);
        for wall in leaning {
            wall.version = wall.version.max(CURTAIN_WALL_LEANING);
        }
        for wall in self.walls.values_mut() {
            if wall.through.is_some() {
                wall.version = wall.version.max(WALL_CURVED);
            }
        }
        for wall in self.walls.values_mut() {
            if crate::wall_tops::is_stepped(wall, &self.slabs) {
                wall.version = wall.version.max(WALL_STEPPED);
            }
        }
        let sloped = self
            .slabs
            .values_mut()
            .filter(|s| s.settings.slope.is_some());
        for slab in sloped {
            slab.version = slab.version.max(SLAB_SLOPED);
        }
        let edged = self.slabs.values_mut().filter(|s| {
            s.settings.edge_by_style || s.style.edge != crate::slab_slope::EdgeCut::Plumb
        });
        for slab in edged {
            slab.version = slab.version.max(SLAB_EDGE);
        }
        for roof in self.roofs.values_mut() {
            if roof.area.boundary.len() != 4 {
                roof.version = roof.version.max(ROOF_OUTLINE);
            }
            if roof.is_composite() {
                roof.version = roof.version.max(ROOF_SURFACES);
            }
            // A courtyard is new too: 0.1.4 would read the roof without it, so it takes the number that 0.1.4 refuses.
            if roof.settings.form == crate::roof::RoofForm::ByEdge || !roof.area.holes.is_empty() {
                roof.version = roof.version.max(ROOF_EDGES);
            }
            if roof.uses_newer_object() {
                roof.version = roof.version.max(ROOF_CUTS);
            }
        }
        for section in self.sections.values_mut() {
            if section.style.needs_next() {
                section.version = SECTION;
            }
        }
        for table in &mut self.tables {
            let styles = &self.table_styles;
            let style = styles.iter().find(|s| s.name() == table.settings.style);
            if style.is_some_and(Style::needs_next) {
                table.version = TABLE;
            }
            if style.is_some_and(|s| !s.show_total) {
                table.version = TABLE_HIDDEN_TOTAL;
            }
        }
    }
}
