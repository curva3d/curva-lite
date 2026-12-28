//! What a file has of Curva Lite, and putting it in a model: when a file opens, and for undo and redo.

use serde::{Deserialize, Serialize};

use crate::Result;
use crate::curtain_wall::{CurtainWall, CurtainWallStyle};
use crate::door_style::DoorStyle;
use crate::elevation_style::ElevationStyle;
use crate::furniture::{Furniture, FurnitureStyle};
use crate::guide::{Guide, GuideStyle};
use crate::member::Member;
use crate::model::{Door, Id, Model, Wall};
use crate::opening_style::OpeningStyle;
use crate::plan::unit;
use crate::profile::ProfileStyle;
use crate::railing::{Railing, RailingStyle};
use crate::roof::Roof;
use crate::roof_style::RoofStyle;
use crate::section::Section;
use crate::slab::Slab;
use crate::space::{Space, SpaceStyle};
use crate::stair::{Stair, StairStyle};
use crate::styles::{self, SlabStyle, Style, StyleList};
use crate::table::{TableList, TableStyle};
use crate::tag::{Tag, TagStyle};
use crate::window::WindowStyle;

/// Saved objects and styles.
#[derive(Debug, Clone, Default, PartialEq, Serialize, Deserialize)]
#[serde(default, deny_unknown_fields)]
pub struct Saved {
    /// Walls to add or replace.
    pub walls: Vec<Wall>,
    /// Doors to add or replace.
    pub doors: Vec<Door>,
    /// Section lines to add or replace.
    pub sections: Vec<Section>,
    /// Slabs to add or replace.
    pub slabs: Vec<Slab>,
    /// Roofs to add or replace.
    pub roofs: Vec<Roof>,
    /// Columns and beams to add or replace.
    pub members: Vec<Member>,
    /// Stairs to add or replace.
    pub stairs: Vec<Stair>,
    /// Railings to add or replace.
    pub railings: Vec<Railing>,
    /// Curtain walls to add or replace.
    pub curtain_walls: Vec<CurtainWall>,
    /// Spaces to add or replace.
    pub spaces: Vec<Space>,
    /// Tags to add or replace.
    pub tags: Vec<Tag>,
    /// Guides to add or replace.
    pub guides: Vec<Guide>,
    /// Objects to take away.
    pub removed: Vec<Id>,
    /// The wall styles of the file, or nothing to keep those of the model.
    pub styles: Option<StyleList>,
    /// The same for the slab styles.
    pub slab_styles: Option<StyleList<SlabStyle>>,
    /// The same for the roof styles.
    pub roof_styles: Option<StyleList<RoofStyle>>,
    /// The same for the column styles.
    pub column_styles: Option<StyleList<ProfileStyle>>,
    /// The same for the beam styles.
    pub beam_styles: Option<StyleList<ProfileStyle>>,
    /// The same for the window styles.
    pub window_styles: Option<StyleList<WindowStyle>>,
    /// The same for the door styles.
    pub door_styles: Option<StyleList<DoorStyle>>,
    /// The same for the opening styles.
    pub opening_styles: Option<StyleList<OpeningStyle>>,
    /// The same for the stair styles.
    pub stair_styles: Option<StyleList<StairStyle>>,
    /// The same for the railing styles.
    pub railing_styles: Option<StyleList<RailingStyle>>,
    /// The same for the curtain wall styles.
    pub curtain_wall_styles: Option<StyleList<CurtainWallStyle>>,
    /// The same for the space styles.
    pub space_styles: Option<StyleList<SpaceStyle>>,
    /// The same for the tag styles.
    pub tag_styles: Option<StyleList<TagStyle>>,
    /// The same for the table styles.
    pub table_styles: Option<StyleList<TableStyle>>,
    /// The same for the guide styles.
    pub guide_styles: Option<StyleList<GuideStyle>>,
    /// The furniture, elements and annotations of the file.
    pub furniture: Vec<Furniture>,
    /// The same for the furniture styles.
    pub furniture_styles: Option<StyleList<FurnitureStyle>>,
    /// The same for the element styles.
    pub element_styles: Option<StyleList<FurnitureStyle>>,
    /// The same for the annotation styles.
    pub annotation_styles: Option<StyleList<FurnitureStyle>>,
    /// The same for the styles of opening elevations.
    pub opening_elevation_styles: Option<StyleList<ElevationStyle>>,
    /// The same for the own profiles.
    pub own_profile_styles: Option<StyleList<crate::own_profile::OwnProfile>>,
    /// The tables of the file, or nothing to keep those of the model.
    pub tables: Option<TableList>,
    /// The fields of the file, or nothing to keep those of the model.
    pub document_fields: Option<crate::fields::FieldList>,
    /// The fields of the file the objects came from, when they are pasted into another file. Their
    /// values are brought over, and a field the file lacks is made there.
    pub source_fields: Option<crate::fields::FieldList>,
}

impl Saved {
    /// The own values of every object in this list.
    fn value_maps_mut(&mut self) -> Vec<&mut crate::fields::ObjectValues> {
        let mut all: Vec<&mut crate::fields::ObjectValues> = Vec::new();
        all.extend(self.walls.iter_mut().map(|o| &mut o.fields));
        all.extend(self.doors.iter_mut().map(|o| &mut o.fields));
        all.extend(self.slabs.iter_mut().map(|o| &mut o.fields));
        all.extend(self.roofs.iter_mut().map(|o| &mut o.fields));
        all.extend(self.members.iter_mut().map(|o| &mut o.fields));
        all.extend(self.stairs.iter_mut().map(|o| &mut o.fields));
        all.extend(self.railings.iter_mut().map(|o| &mut o.fields));
        all.extend(self.curtain_walls.iter_mut().map(|o| &mut o.fields));
        all.extend(self.spaces.iter_mut().map(|o| &mut o.fields));
        all.extend(self.tags.iter_mut().map(|o| &mut o.fields));
        all.extend(self.sections.iter_mut().map(|o| &mut o.fields));
        all.extend(self.guides.iter_mut().map(|o| &mut o.fields));
        all.extend(self.furniture.iter_mut().map(|o| &mut o.fields));
        all
    }
}

impl Saved {
    /// Put everything in a model, and take away what is removed. Values of pasted objects come along.
    pub(crate) fn restore(&self, model: &mut Model) -> Result<()> {
        let mut brought = self.clone();
        if let Some(source) = &self.source_fields {
            crate::field_edit::adopt_into(model, source, &mut brought.value_maps_mut());
        }
        brought.restore_as_is(model)
    }

    /// Put everything in a model, exactly as it is saved.
    fn restore_as_is(&self, model: &mut Model) -> Result<()> {
        for id in &self.removed {
            model.remove(id);
        }
        let Model {
            walls,
            doors,
            slabs,
            roofs,
            members,
            stairs,
            railings,
            curtain_walls,
            spaces,
            tags,
            sections,
            guides,
            furniture,
            ..
        } = model;
        walls.extend(self.walls.iter().map(|w| (w.id, w.clone().updated())));
        doors.extend(self.doors.iter().map(|d| {
            let mut door = d.clone();
            door.direction = unit(door.direction).unwrap_or(door.direction);
            if door.is_window() && door.style.is_none() {
                door.style = crate::window::legacy_window_style(&door.settings.style);
            }
            (door.id, door)
        }));
        slabs.extend(self.slabs.iter().map(|s| (s.id, s.clone())));
        roofs.extend(self.roofs.iter().map(|r| (r.id, r.clone())));
        members.extend(self.members.iter().map(|m| (m.id, m.clone())));
        stairs.extend(self.stairs.iter().map(|s| (s.id, s.clone().updated())));
        railings.extend(self.railings.iter().map(|r| (r.id, r.clone())));
        curtain_walls.extend(self.curtain_walls.iter().map(|w| (w.id, w.clone())));
        spaces.extend(self.spaces.iter().map(|s| (s.id, s.clone())));
        tags.extend(self.tags.iter().map(|t| (t.id, t.clone())));
        sections.extend(self.sections.iter().map(|s| (s.id, s.clone())));
        guides.extend(self.guides.iter().map(|g| (g.id, g.clone())));
        furniture.extend(self.furniture.iter().map(|f| (f.id, f.clone())));
        let mut notes = Vec::new();
        put_back(&mut notes, &mut model.styles, self.styles.as_ref())?;
        put_back(
            &mut notes,
            &mut model.slab_styles,
            self.slab_styles.as_ref(),
        )?;
        put_back(
            &mut notes,
            &mut model.roof_styles,
            self.roof_styles.as_ref(),
        )?;
        put_back(
            &mut notes,
            &mut model.column_styles,
            self.column_styles.as_ref(),
        )?;
        put_back(
            &mut notes,
            &mut model.beam_styles,
            self.beam_styles.as_ref(),
        )?;
        put_back(
            &mut notes,
            &mut model.window_styles,
            self.window_styles.as_ref(),
        )?;
        put_back(
            &mut notes,
            &mut model.door_styles,
            self.door_styles.as_ref(),
        )?;
        put_back(
            &mut notes,
            &mut model.opening_styles,
            self.opening_styles.as_ref(),
        )?;
        put_back(
            &mut notes,
            &mut model.stair_styles,
            self.stair_styles.as_ref(),
        )?;
        put_back(
            &mut notes,
            &mut model.railing_styles,
            self.railing_styles.as_ref(),
        )?;
        let curtain_wall_styles = self.curtain_wall_styles.as_ref();
        put_back(
            &mut notes,
            &mut model.curtain_wall_styles,
            curtain_wall_styles,
        )?;
        put_back(
            &mut notes,
            &mut model.space_styles,
            self.space_styles.as_ref(),
        )?;
        put_back(&mut notes, &mut model.tag_styles, self.tag_styles.as_ref())?;
        put_back(
            &mut notes,
            &mut model.table_styles,
            self.table_styles.as_ref(),
        )?;
        put_back(
            &mut notes,
            &mut model.guide_styles,
            self.guide_styles.as_ref(),
        )?;
        put_back(
            &mut notes,
            &mut model.furniture_styles,
            self.furniture_styles.as_ref(),
        )?;
        put_back(
            &mut notes,
            &mut model.element_styles,
            self.element_styles.as_ref(),
        )?;
        put_back(
            &mut notes,
            &mut model.annotation_styles,
            self.annotation_styles.as_ref(),
        )?;
        let elevations = self.opening_elevation_styles.as_ref();
        put_back(&mut notes, &mut model.opening_elevation_styles, elevations)?;
        put_back(
            &mut notes,
            &mut model.own_profile_styles,
            self.own_profile_styles.as_ref(),
        )?;
        if let Some(tables) = &self.tables {
            tables.restore(model)?;
        }
        if let Some(fields) = &self.document_fields {
            model.document_fields = fields.clone();
        }
        model.field_notes.extend(notes);
        model.adopt_styles();
        Ok(())
    }
}

/// Put the styles of a file back, and note for the user which of them were left out.
fn put_back<S: Style>(
    notes: &mut Vec<String>,
    known: &mut Vec<S>,
    list: Option<&StyleList<S>>,
) -> Result<()> {
    if let Some(list) = list {
        notes.extend(styles::restore(known, list)?);
    }
    Ok(())
}
