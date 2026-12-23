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

use crate::model::{Door, DoorKind, Model, Wall};
use crate::styles::{Style, record_version};

/// Walls, doors, windows and openings, which share one version.
pub const WALL: u32 = 9;
/// Walls whose top steps or slopes under slabs.
pub const WALL_STEPPED: u32 = 10;
/// Doors and windows with a kind of opening other than swing (sliding, hung, folding, double swing, pocket). 0.1.4 refuses
/// it, so it is not opened as a hinged door without a word.
pub const DOOR_NEWEST: u32 = 11;
/// Doors, windows and openings in a curtain wall. Older builds up to 0.1.4 would open them and drop the curtain wall without a word.
pub const DOOR_CURTAIN: u32 = 12;
/// Slabs.
pub const SLAB: u32 = 5;
/// Slabs with a slope.
pub const SLAB_SLOPED: u32 = 6;
/// Roofs.
pub const ROOF: u32 = 2;
/// Roofs over an L, which 0.1.3 refuses.
pub const ROOF_OUTLINE: u32 = 3;
/// Roofs made from surfaces, one sloped slab for each face, which 0.1.3 would open and drop.
pub const ROOF_SURFACES: u32 = 4;
/// Roofs with a slope for each edge, and roofs with a courtyard. 0.1.4 would read them as hip roofs or without the courtyard, so it refuses this version.
pub const ROOF_EDGES: u32 = 5;
/// Columns and beams.
pub const MEMBER: u32 = 3;
/// Stairs.
pub const STAIR: u32 = 4;
/// Spiral stairs, stairs of boards, and slabs of another thickness at the floors.
pub const STAIR_SHAPED: u32 = 7;
/// Railings.
pub const RAILING: u32 = 4;
/// Railings whose style is a list of parts (rails, posts and balusters of any number). 0.1.4 would drop the list
/// without a word, so it is a version of its own.
pub const RAILING_PARTS: u32 = 5;
/// Curtain walls.
pub const CURTAIN_WALL: u32 = 4;
/// Curtain walls that lean.
pub const CURTAIN_WALL_LEANING: u32 = 5;
/// Curtain walls with supports behind the panels, open cells or a grid inside a cell.
pub const CURTAIN_WALL_CELLS: u32 = 6;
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
/// The list of levels.
pub const LEVELS: u32 = 3;
/// The lists of section styles and of drawing styles.
pub const DRAWING_STYLES: u32 = 2;

/// The highest number of each kind that this build reads. A new number is raised here and nowhere else.
pub mod reads {
    /// Walls.
    pub const WALL: u32 = super::WALL_STEPPED;
    /// Doors, windows and openings.
    pub const DOOR: u32 = super::DOOR_CURTAIN;
    /// Slabs.
    pub const SLAB: u32 = super::SLAB_SLOPED;
    /// Roofs.
    pub const ROOF: u32 = super::ROOF_EDGES;
    /// Columns and beams.
    pub const MEMBER: u32 = super::MEMBER;
    /// Stairs.
    pub const STAIR: u32 = super::STAIR_SHAPED;
    /// Railings.
    pub const RAILING: u32 = super::RAILING_PARTS;
    /// Curtain walls.
    pub const CURTAIN_WALL: u32 = super::CURTAIN_WALL_CELLS;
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
        reset!(walls, WALL_STEPPED);
        reset!(slabs, SLAB);
        reset!(slabs, SLAB_SLOPED);
        reset!(roofs, ROOF);
        reset!(roofs, ROOF_OUTLINE);
        reset!(roofs, ROOF_SURFACES);
        reset!(roofs, ROOF_EDGES);
        reset!(members, MEMBER);
        reset!(stairs, STAIR);
        reset!(stairs, STAIR_SHAPED);
        reset!(railings, RAILING);
        reset!(railings, RAILING_PARTS);
        reset!(curtain_walls, CURTAIN_WALL);
        reset!(curtain_walls, CURTAIN_WALL_LEANING);
        reset!(curtain_walls, CURTAIN_WALL_CELLS);
        reset!(sections, SECTION);
        reset!(doors, DOOR_CURTAIN);
        reset!(doors, DOOR_NEWEST);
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
        for table in self.tables.iter_mut().filter(|t| t.version == TABLE) {
            table.version = table.settings.version();
        }
    }

    /// Give records with something that 0.1.3 does not know their new version.
    pub(crate) fn raise_to_next(&mut self) {
        let wall_needs = |w: &Wall| w.style().is_ok_and(Style::needs_next);
        let door_needs = |d: &Door| {
            !d.values.is_empty()
                || d.hole_box.is_some()
                || d.has_next_settings()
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
        raise!(slabs, SLAB);
        raise!(roofs, ROOF);
        raise!(members, MEMBER);
        raise!(stairs, STAIR);
        raise!(railings, RAILING);
        for railing in self.railings.values_mut() {
            if railing.style.has_part_list() && railing.version <= RAILING_PARTS {
                railing.version = RAILING_PARTS;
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
        let walls = self.curtain_walls.values_mut();
        for wall in walls.filter(|w| !w.cell_shapes.is_empty() || w.style.needs_015()) {
            wall.version = wall.version.max(CURTAIN_WALL_CELLS);
        }
        let leaning = self
            .curtain_walls
            .values_mut()
            .filter(|w| w.settings.lean != 0.0);
        for wall in leaning {
            wall.version = wall.version.max(CURTAIN_WALL_LEANING);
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
        }
    }
}
