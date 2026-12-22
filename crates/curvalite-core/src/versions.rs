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

use crate::model::{Door, DoorKind, Model, Wall};
use crate::styles::{Style, record_version};

/// Walls, doors, windows and openings, which share one version.
pub const WALL: u32 = 9;
/// Slabs.
pub const SLAB: u32 = 5;
/// Slabs with a slope. Not read yet: that comes with the OPO that makes them.
pub const SLAB_SLOPED: u32 = 6;
/// Roofs.
pub const ROOF: u32 = 2;
/// Roofs over an L, which 0.1.3 refuses.
pub const ROOF_OUTLINE: u32 = 3;
/// Columns and beams.
pub const MEMBER: u32 = 3;
/// Stairs.
pub const STAIR: u32 = 4;
/// Railings.
pub const RAILING: u32 = 4;
/// Curtain walls.
pub const CURTAIN_WALL: u32 = 4;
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
        reset!(slabs, SLAB);
        reset!(roofs, ROOF);
        reset!(roofs, ROOF_OUTLINE);
        reset!(members, MEMBER);
        reset!(stairs, STAIR);
        reset!(railings, RAILING);
        reset!(curtain_walls, CURTAIN_WALL);
        reset!(sections, SECTION);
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
        // What lies in a roof, and a door or window that lies in a slab, counts only for itself: walls and roofs stay.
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
        raise!(curtain_walls, CURTAIN_WALL);
        raise!(spaces, SPACE);
        raise!(tags, TAG);
        raise!(guides, GUIDE);
        raise!(furniture, FURNITURE);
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
