//! A model being edited, with its shapes: apply edits, preview them, and report what changed.

use std::collections::BTreeMap;
use std::path::Path;

use serde::Serialize;

use crate::apply::apply;
use crate::curtain_host;
use crate::curtain_wall::{CurtainWall, CurtainWallStyle};
use crate::curtain_wall_view::{ChangedCurtainWall, changed_curtain_walls, curtain_walls_preview};
use crate::door_style::DoorStyle;
use crate::edit::Edit;
use crate::elevation_style::ElevationStyle;
use crate::furniture::{Furniture, FurnitureStyle};
use crate::furniture_view::{ChangedFurniture, changed_furniture, furniture_preview};
use crate::guide::{Guide, GuideStyle};
use crate::guide_view::{ChangedGuide, GuideLabel, changed_guides, guides_preview};
use crate::hosting::{self, Snap};
use crate::level_view::Band;
use crate::member::Member;
use crate::member_view::{ChangedMember, changed_members, members_preview};
use crate::model::{Door, DoorSettings, Id, Model, Wall};
use crate::opening_style::OpeningStyle;
use crate::opo::{Engine, Material};
use crate::opo_profile::ProfileChoices;
use crate::opo_window::WindowChoices;
use crate::placeholder::Format;
use crate::plan::distance;
use crate::preview::Line;
use crate::profile::{MemberKind, ProfileStyle};
use crate::railing::{Railing, RailingStyle};
use crate::railing_view::{ChangedRailing, changed_railings, railings_preview};
use crate::rebuild::{Built, Frame, Joint, rebuild};
use crate::roof::Roof;
use crate::roof_style::RoofStyle;
use crate::roof_view::{ChangedRoof, changed_roofs, roofs_preview};
use crate::saved::Saved;
use crate::section::{ChangedSection, Section};
use crate::slab::{self, Slab};
use crate::slab_view::{ChangedSlab, changed_slabs, slabs_preview};
use crate::space::{Space, SpaceStyle};
use crate::space_view::{ChangedSpace, DrawnSpace, changed_spaces, spaces_preview};
use crate::stair::{Stair, StairStyle};
use crate::stair_view::{ChangedStair, changed_stairs, stairs_preview};
use crate::styles::{SlabStyle, Style, StyleList};
use crate::table::{TableList, TableStyle};
use crate::tag::{Tag, TagStyle};
use crate::tag_view::{ChangedTag, changed_tags, tags_preview};
pub use crate::wall_view::{ChangedDoor, ChangedWall, DoorHandles, SideHandles, WallHandles};
use crate::wall_view::{changed_doors, changed_walls, walls_preview};
use crate::window::WindowStyle;
use crate::{Error, Result, space_room};

/// Something the user must know about an object: usually why its shape could not be made.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct Problem {
    /// The object.
    pub id: Id,
    /// Why, for the user.
    pub message: String,
}

/// Everything an edit changed.
#[derive(Debug, Clone, Default, Serialize)]
pub struct Changes {
    /// Walls that are new or changed.
    pub walls: Vec<ChangedWall>,
    /// Doors that are new or changed.
    pub doors: Vec<ChangedDoor>,
    /// Slabs that are new or changed.
    pub slabs: Vec<ChangedSlab>,
    /// Roofs that are new or changed.
    pub roofs: Vec<ChangedRoof>,
    /// Columns and beams that are new or changed.
    pub members: Vec<ChangedMember>,
    /// Stairs that are new or changed.
    pub stairs: Vec<ChangedStair>,
    /// Railings that are new or changed.
    pub railings: Vec<ChangedRailing>,
    /// Curtain walls that are new or changed.
    pub curtain_walls: Vec<ChangedCurtainWall>,
    /// Spaces that are new or changed.
    pub spaces: Vec<ChangedSpace>,
    /// Tags that are new or changed, or whose objects now have other values.
    pub tags: Vec<ChangedTag>,
    /// Section lines that are new or changed.
    pub sections: Vec<ChangedSection>,
    /// Guides that are new or changed.
    pub guides: Vec<ChangedGuide>,
    /// Furniture, elements and annotations that are new or changed.
    pub furniture: Vec<ChangedFurniture>,
    /// Objects that are gone.
    pub removed: Vec<Id>,
    /// All wall styles, when one of them changed and after loading.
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
    /// The own fields of the file, when they changed and after loading.
    pub document_fields: Option<crate::fields::FieldList>,
    /// All tables, when one of them changed and after loading.
    pub tables: Option<TableList>,
    /// Objects without a shape, doors that another unit made too large or too small, and curves that could
    /// not be added to slabs or taken away: those have no id.
    pub problems: Vec<Problem>,
    /// How many of the areas to add to slabs, or to take away, touched none of them.
    pub untouched: usize,
}

/// The light shape of an object that an edit would change.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct PreviewObject {
    /// The object.
    pub id: Id,
    /// Where it stands.
    pub frame: Frame,
    /// Its edges, in the frame.
    pub lines: Vec<Line>,
    /// The edges of a wall's openings and the lines between its layers, or the swing of a door's
    /// leaf.
    pub details: Vec<Line>,
    /// Length of the drawn line of a wall or a beam, for the live dimension.
    pub length: Option<f64>,
    /// What is drawn of a space. Its lines are the outline, and its details about the edge of its
    /// label.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub space: Option<DrawnSpace>,
    /// The texts of a tag or a guide, in the frame. Its details are about their edges.
    #[serde(skip_serializing_if = "Vec::is_empty")]
    pub labels: Vec<GuideLabel>,
}

/// What an edit would change.
#[derive(Debug, Clone, Default, PartialEq, Serialize)]
pub struct Preview {
    /// Objects that would be new or changed.
    pub objects: Vec<PreviewObject>,
    /// All wall styles, when one of them would change.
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
    /// Objects that would be gone.
    pub removed: Vec<Id>,
}

/// The saved objects with their shapes.
#[derive(Debug, Clone, Default)]
pub(crate) struct State {
    pub(crate) model: Model,
    pub(crate) built: Built,
    /// How numbers in texts are written.
    pub(crate) format: Format,
}

/// A model and its shapes.
pub struct Session {
    engine: Engine,
    state: State,
}

impl Session {
    /// An empty model, with the OPO objects in a folder.
    pub fn open(objects: &Path) -> Result<Session> {
        Ok(Session {
            engine: Engine::open(objects)?,
            state: State::default(),
        })
    }

    pub(crate) fn engine(&self) -> &Engine {
        &self.engine
    }

    /// The saved objects.
    pub fn model(&self) -> &Model {
        &self.state.model
    }

    /// The shapes of the saved objects.
    pub(crate) fn built(&self) -> &Built {
        &self.state.built
    }

    pub(crate) fn state(&self) -> &State {
        &self.state
    }

    /// How numbers in texts are written.
    pub(crate) fn format(&self) -> Format {
        self.state.format
    }

    /// Where walls or beams of the same style join.
    pub fn joints(&self) -> &[Joint] {
        &self.state.built.joints
    }

    /// The materials that solids can name.
    pub fn materials(&self) -> Vec<Material> {
        self.engine.materials()
    }

    /// What a window style can be made of.
    pub fn window_choices(&self) -> WindowChoices {
        self.engine.window_choices()
    }

    /// The profiles and materials for the styles of columns or beams.
    pub fn profile_choices(&self, kind: MemberKind) -> Result<ProfileChoices> {
        self.engine.profile_choices(kind)
    }

    /// The wall a door would snap into at a cursor point, of those that the view shows.
    pub fn find_wall(
        &self,
        point: [f64; 3],
        door: &DoorSettings,
        snap: Option<f64>,
        seen: Option<&[Band]>,
        hidden: &[Id],
    ) -> Option<Snap> {
        hosting::find_wall(
            &self.state.model.walls,
            point,
            hosting::edges_for(&self.state.model, door),
            snap,
            None,
            seen,
            hidden,
        )
    }

    /// Whether a door or window at this point lies in a curtain wall. Placed there, it asks for its place as it does in a wall.
    pub fn in_curtain_wall(&self, point: [f64; 3], door: &DoorSettings) -> bool {
        curtain_host::lies_in(
            &self.state.model.curtain_walls,
            point,
            hosting::edges_for(&self.state.model, door),
        )
    }

    /// Replace the whole model, as when a file is opened.
    pub fn load(&mut self, walls: Vec<Wall>, doors: Vec<Door>) -> Result<Changes> {
        self.load_with(walls, doors, Vec::new(), None)
    }

    /// The same for a file that has section lines, or wall styles of its own.
    pub fn load_with(
        &mut self,
        walls: Vec<Wall>,
        doors: Vec<Door>,
        sections: Vec<Section>,
        styles: Option<StyleList>,
    ) -> Result<Changes> {
        self.load_all(&Edit::Restore(Box::new(Saved {
            walls,
            doors,
            sections,
            styles,
            ..Saved::default()
        })))
    }

    /// The same for everything that a file can have: what one edit restores.
    pub fn load_all(&mut self, file: &Edit) -> Result<Changes> {
        let empty = self.empty();
        let next = self.after(&empty, std::slice::from_ref(file), false)?;
        let mut changes = changes(&empty, &next)?;
        changes.removed = removed(&self.state, &next);
        changes.styles = Some(StyleList::new(&next.model.styles));
        changes.slab_styles = Some(StyleList::new(&next.model.slab_styles));
        changes.roof_styles = Some(StyleList::new(&next.model.roof_styles));
        changes.column_styles = Some(StyleList::new(&next.model.column_styles));
        changes.beam_styles = Some(StyleList::new(&next.model.beam_styles));
        changes.window_styles = Some(StyleList::new(&next.model.window_styles));
        changes.door_styles = Some(StyleList::new(&next.model.door_styles));
        changes.opening_styles = Some(StyleList::new(&next.model.opening_styles));
        changes.stair_styles = Some(StyleList::new(&next.model.stair_styles));
        changes.railing_styles = Some(StyleList::new(&next.model.railing_styles));
        changes.curtain_wall_styles = Some(StyleList::new(&next.model.curtain_wall_styles));
        changes.space_styles = Some(StyleList::new(&next.model.space_styles));
        changes.tag_styles = Some(StyleList::new(&next.model.tag_styles));
        changes.table_styles = Some(StyleList::new(&next.model.table_styles));
        changes.guide_styles = Some(StyleList::new(&next.model.guide_styles));
        changes.furniture_styles = Some(StyleList::new(&next.model.furniture_styles));
        changes.element_styles = Some(StyleList::new(&next.model.element_styles));
        changes.annotation_styles = Some(StyleList::new(&next.model.annotation_styles));
        changes.opening_elevation_styles =
            Some(StyleList::new(&next.model.opening_elevation_styles));
        changes.own_profile_styles = Some(StyleList::new(&next.model.own_profile_styles));
        changes.tables = Some(TableList::new(&next.model.tables));
        changes.document_fields = Some(next.model.document_fields.clone());
        self.state = next;
        Ok(changes)
    }

    /// Nothing, with numbers written as they are now.
    fn empty(&self) -> State {
        State {
            format: self.state.format,
            ..State::default()
        }
    }

    /// Write the numbers in texts another way. Answers the objects that this changes.
    pub fn set_format(&mut self, format: Format) -> Result<Changes> {
        format.check()?;
        let next = State {
            format,
            ..self.state.clone()
        };
        let changes = changes(&self.state, &next)?;
        self.state = next;
        Ok(changes)
    }

    /// Tell the layers of objects, so that a field limited to layers shows only on those. Answers the texts that this
    /// changes.
    pub fn set_object_layers(
        &mut self,
        layers: std::collections::BTreeMap<Id, String>,
    ) -> Result<Changes> {
        let mut next = self.state.clone();
        for (id, layer) in layers {
            if layer.is_empty() {
                next.model.object_layers.remove(&id);
            } else {
                next.model.object_layers.insert(id, layer);
            }
        }
        if next.model.object_layers == self.state.model.object_layers {
            return Ok(Changes::default());
        }
        let changes = changes(&self.state, &next)?;
        self.state = next;
        Ok(changes)
    }

    /// Apply edits as one action. When one of them fails, nothing changes.
    pub fn apply(&mut self, edits: &[Edit]) -> Result<Changes> {
        let mut next = self.after(&self.state, edits, false)?;
        let mut changes = changes(&self.state, &next)?;
        changes.problems.extend(self.sizes_after(edits, &next));
        let id = Id::nil();
        let notes = std::mem::take(&mut next.model.field_notes);
        changes
            .problems
            .extend(notes.into_iter().map(|message| Problem { id, message }));
        changes
            .problems
            .extend(tool_notes(&self.state.model, edits));
        // Alone, as after another edit the slabs would not be these ones any more.
        if let [edit] = edits {
            let areas = slab::with_areas(&self.state.model, edit)?;
            changes.untouched = areas.untouched;
            let id = Id::nil();
            let told = areas.left_out.into_iter();
            changes
                .problems
                .extend(told.map(|message| Problem { id, message }));
        }
        self.state = next;
        Ok(changes)
    }

    /// The doors that got a size OPO does not allow, because the file got another unit.
    fn sizes_after(&self, edits: &[Edit], next: &State) -> Vec<Problem> {
        let ids = edits.iter().flat_map(|e| match e {
            Edit::ChangeUnit { ids, .. } => ids.as_slice(),
            _ => &[],
        });
        ids.filter_map(|id| {
            let door = next.model.doors.get(id)?;
            let refused = self.engine.check_door_size(door).err()?;
            Some(Problem {
                id: *id,
                message: format!(
                    "The file's new unit gives {0} a size that it cannot have, so it keeps \
                     its last shape. {refused}",
                    door.kind.one()
                ),
            })
        })
        .collect()
    }

    /// What edits would change, with the full shapes, to show how it would look. The model stays as it is.
    pub fn trial(&self, edits: &[Edit]) -> Result<Changes> {
        changes(&self.state, &self.after(&self.state, edits, false)?)
    }

    /// What edits would change, as lines to draw. The model stays as it is.
    pub fn preview(&self, edits: &[Edit]) -> Result<Preview> {
        let next = self.after(&self.state, edits, true)?;
        Ok(preview(&self.state, &next))
    }

    /// The same as if the model had no objects, only its styles: to show one object in a window. That
    /// does not take longer in a large model.
    pub fn example(&self, edits: &[Edit]) -> Result<Preview> {
        let before = State {
            model: self.state.model.only_styles(),
            ..self.empty()
        };
        Ok(preview(&before, &self.after(&before, edits, true)?))
    }

    /// The corners of a roof's outline in the model; edge n runs from corner n-1 to corner n.
    pub fn roof_outline(&self, id: Id) -> Result<Vec<crate::plan::Point>> {
        crate::roof::outline(self.model(), id)
    }

    /// The slopes of a roof with a slope for each edge, each over its own outline in the model.
    pub fn roof_faces(&self, id: Id) -> Result<Vec<crate::roof_faces::Face>> {
        crate::roof::faces(self.model(), id)
    }

    /// Objects with their shapes, as if they had just changed.
    pub fn shapes(&self, ids: &[Id]) -> Result<Changes> {
        let mut all = changes(&self.empty(), &self.state)?;
        all.walls.retain(|w| ids.contains(&w.record.id));
        all.doors.retain(|d| ids.contains(&d.record.id));
        all.slabs.retain(|s| ids.contains(&s.record.id));
        all.roofs.retain(|r| ids.contains(&r.record.id));
        all.members.retain(|m| ids.contains(&m.record.id));
        all.stairs.retain(|s| ids.contains(&s.record.id));
        all.railings.retain(|r| ids.contains(&r.record.id));
        all.curtain_walls.retain(|w| ids.contains(&w.record.id));
        all.spaces.retain(|s| ids.contains(&s.record.id));
        all.tags.retain(|t| ids.contains(&t.record.id));
        all.sections.retain(|s| ids.contains(&s.record.id));
        all.guides.retain(|g| ids.contains(&g.record.id));
        all.furniture.retain(|f| ids.contains(&f.record.id));
        all.problems.retain(|p| ids.contains(&p.id));
        Ok(all)
    }

    /// Make again the walls and slabs that are shown without what was given up, once a late result has
    /// arrived (see [`crate::late_results`]). The model does not change, so it is no step to undo.
    pub fn renew(&mut self) -> Result<Changes> {
        let mut before = self.state.clone();
        before
            .built
            .walls
            .retain(|_, w| !(*w.shape).as_ref().is_ok_and(|s| s.uncut.is_some()));
        before
            .built
            .slabs
            .retain(|_, w| !(*w.shape).as_ref().is_ok_and(|s| s.uncut.is_some()));
        let built = &self.state.built;
        if before.built.walls.len() == built.walls.len()
            && before.built.slabs.len() == built.slabs.len()
        {
            return Ok(Changes::default());
        }
        let next = State {
            model: self.state.model.clone(),
            built: rebuild(&self.engine, &self.state.model, &before.built, false)?,
            format: self.state.format,
        };
        let changes = changes(&self.state, &next)?;
        self.state = next;
        Ok(changes)
    }

    /// The state after edits. An object that the user changed must be usable; one that is put
    /// back from a file or by undo may have no shape. `fast` is for a preview: see [`rebuild`].
    fn after(&self, before: &State, edits: &[Edit], fast: bool) -> Result<State> {
        let mut model = before.model.clone();
        for e in edits {
            apply(&mut model, e)?;
        }
        // A slab that is new, or that lies somewhere else, comes after those that it lies over, as one drawn there. Slabs
        // that are made or changed in one go stay whole against each other.
        let made = model.slabs.values().map(|s| s.order).max().unwrap_or(0) + 1;
        let edited: Vec<Id> = model
            .slabs
            .values()
            .filter(|s| {
                before.model.slabs.get(&s.id).is_none_or(|old| {
                    old.pieces().ne(s.pieces()) || old.settings.elevation != s.settings.elevation
                })
            })
            .map(|s| s.id)
            .collect();
        // Only a slab that lies over another one has an order: it decides who keeps the space. The others stay as
        // they are saved, so that an older Curva Lite reads them.
        let mut ordered = Vec::new();
        for slab in model.slabs.values().filter(|s| edited.contains(&s.id)) {
            let mine = crate::rebuild::slab_box(slab);
            let lies_over = model.slabs.values().any(|other| {
                other.id != slab.id
                    && !edited.contains(&other.id)
                    && other.order >= slab.order
                    && crate::cuts::overlap(&mine, &crate::rebuild::slab_box(other))
                    && crate::area::lie_over(
                        &slab.pieces().cloned().collect::<Vec<_>>(),
                        &other.pieces().cloned().collect::<Vec<_>>(),
                    )
            });
            if lies_over {
                ordered.push(slab.id);
            }
        }
        for id in &ordered {
            if let Some(slab) = model.slabs.get_mut(id) {
                slab.order = made;
            }
        }
        if !ordered.is_empty() {
            model.set_versions();
        }
        check_changed(&before.model.walls, &model.walls, Wall::check)?;
        check_changed(&before.model.doors, &model.doors, Door::check)?;
        check_changed(&before.model.slabs, &model.slabs, Slab::check)?;
        check_changed(&before.model.roofs, &model.roofs, Roof::check)?;
        check_changed(&before.model.members, &model.members, Member::check)?;
        check_changed(&before.model.stairs, &model.stairs, Stair::check)?;
        check_changed(&before.model.railings, &model.railings, Railing::check)?;
        let walls = &before.model.curtain_walls;
        check_changed(walls, &model.curtain_walls, CurtainWall::check)?;
        check_changed(&before.model.sections, &model.sections, Section::check)?;
        check_changed(&before.model.spaces, &model.spaces, Space::check)?;
        check_changed(&before.model.tags, &model.tags, Tag::check)?;
        check_changed(&before.model.guides, &model.guides, Guide::check)?;
        check_changed(&before.model.furniture, &model.furniture, Furniture::check)?;
        let built = rebuild(&self.engine, &model, &before.built, fast)?;
        let mut next = State {
            model,
            built,
            format: before.format,
        };
        space_room::fill(&mut next, edits)?;
        if !edits
            .iter()
            .any(|e| matches!(e, Edit::Restore(_) | Edit::ChangeUnit { .. }))
        {
            self.refuse_styles(&before.model, &next.model)?;
            refuse_unmade(before, &next)?;
        }
        Ok(next)
    }

    /// Refuse a new or changed style whose objects cannot be made, also when nothing has it yet.
    fn refuse_styles(&self, before: &Model, after: &Model) -> Result<()> {
        for kind in [MemberKind::Column, MemberKind::Beam] {
            let known = before.profile_styles(kind);
            for style in after.profile_styles(kind) {
                if !known.contains(style) {
                    self.engine.check_style(style)?;
                }
            }
        }
        for style in &after.window_styles {
            if !before.window_styles.contains(style) {
                self.engine.check_window_style(style)?;
            }
        }
        for style in &after.door_styles {
            if !before.door_styles.contains(style) {
                self.engine.check_door_style(style)?;
            }
        }
        for style in &after.opening_styles {
            if !before.opening_styles.contains(style) {
                self.engine.check_opening_style(style)?;
            }
        }
        for style in &after.stair_styles {
            if !before.stair_styles.contains(style) {
                self.engine.check_stair_style(style)?;
            }
        }
        for style in &after.railing_styles {
            if !before.railing_styles.contains(style) {
                self.engine.check_railing_style(style)?;
            }
        }
        for style in &after.curtain_wall_styles {
            if !before.curtain_wall_styles.contains(style) {
                self.engine.check_curtain_wall_style(style)?;
            }
        }
        Ok(())
    }
}

/// Refuse a new or changed object with values that cannot be used.
fn check_changed<T: PartialEq>(
    before: &BTreeMap<Id, T>,
    after: &BTreeMap<Id, T>,
    check: fn(&T) -> Result<()>,
) -> Result<()> {
    let mut changed = after.iter().filter(|(id, o)| before.get(id) != Some(*o));
    changed.try_for_each(|(_, object)| check(object))
}

/// Pass on why a changed object has no shape.
fn refuse<T>(shape: &Result<T>, is_changed: bool) -> Result<()> {
    match shape {
        Err(e) if is_changed => Err(e.clone()),
        _ => Ok(()),
    }
}

/// Refuse a change that leaves the changed object without a shape.
fn refuse_unmade(before: &State, after: &State) -> Result<()> {
    let (old, new) = (&before.model, &after.model);
    for (id, wall) in &after.built.walls {
        refuse(wall.shape.as_ref(), old.walls.get(id) != new.walls.get(id))?;
    }
    for (id, slab) in &after.built.slabs {
        refuse(slab.shape.as_ref(), old.slabs.get(id) != new.slabs.get(id))?;
    }
    for (id, roof) in &after.built.roofs {
        refuse(roof.shape.as_ref(), old.roofs.get(id) != new.roofs.get(id))?;
    }
    for (id, member) in &after.built.members {
        // Rhino makes the shape of a Grasshopper style, and keeps the last one when that fails.
        let made_by_rhino = new
            .members
            .get(id)
            .is_some_and(|m| m.style.grasshopper.is_some());
        let is_changed = old.members.get(id) != new.members.get(id) && !made_by_rhino;
        refuse(member.shape.as_ref(), is_changed)?;
    }
    for (id, stair) in &after.built.stairs {
        let is_changed = old.stairs.get(id) != new.stairs.get(id);
        refuse(stair.shape.as_ref(), is_changed)?;
    }
    for (id, railing) in &after.built.railings {
        let made_by_rhino = new
            .railings
            .get(id)
            .is_some_and(|r| r.style.grasshopper.is_some());
        let is_changed = old.railings.get(id) != new.railings.get(id) && !made_by_rhino;
        refuse(railing.shape.as_ref(), is_changed)?;
    }
    for (id, wall) in &after.built.curtain_walls {
        let is_changed = old.curtain_walls.get(id) != new.curtain_walls.get(id);
        refuse(wall.shape.as_ref(), is_changed)?;
    }
    for (id, door) in &after.built.doors {
        if let Err(e) = &door.shape {
            let settings = |s: &State| s.model.doors.get(id).map(|d| d.settings.clone());
            if settings(before) != settings(after) {
                return Err(e.clone());
            }
        }
    }
    Ok(())
}

fn removed(before: &State, after: &State) -> Vec<Id> {
    let gone = before.model.ids().filter(|id| !after.model.has(id));
    gone.copied().collect()
}

/// All styles of a kind, when one of them changed.
fn new_styles<S: Style>(old: &[S], new: &[S]) -> Option<StyleList<S>> {
    (old != new).then(|| StyleList::new(new))
}

fn changes(before: &State, after: &State) -> Result<Changes> {
    let mut out = Changes {
        removed: removed(before, after),
        styles: new_styles(&before.model.styles, &after.model.styles),
        slab_styles: new_styles(&before.model.slab_styles, &after.model.slab_styles),
        roof_styles: new_styles(&before.model.roof_styles, &after.model.roof_styles),
        column_styles: new_styles(&before.model.column_styles, &after.model.column_styles),
        beam_styles: new_styles(&before.model.beam_styles, &after.model.beam_styles),
        window_styles: new_styles(&before.model.window_styles, &after.model.window_styles),
        door_styles: new_styles(&before.model.door_styles, &after.model.door_styles),
        opening_styles: new_styles(&before.model.opening_styles, &after.model.opening_styles),
        stair_styles: new_styles(&before.model.stair_styles, &after.model.stair_styles),
        railing_styles: new_styles(&before.model.railing_styles, &after.model.railing_styles),
        curtain_wall_styles: new_styles(
            &before.model.curtain_wall_styles,
            &after.model.curtain_wall_styles,
        ),
        space_styles: new_styles(&before.model.space_styles, &after.model.space_styles),
        tag_styles: new_styles(&before.model.tag_styles, &after.model.tag_styles),
        table_styles: new_styles(&before.model.table_styles, &after.model.table_styles),
        guide_styles: new_styles(&before.model.guide_styles, &after.model.guide_styles),
        furniture_styles: new_styles(
            &before.model.furniture_styles,
            &after.model.furniture_styles,
        ),
        element_styles: new_styles(&before.model.element_styles, &after.model.element_styles),
        annotation_styles: new_styles(
            &before.model.annotation_styles,
            &after.model.annotation_styles,
        ),
        opening_elevation_styles: new_styles(
            &before.model.opening_elevation_styles,
            &after.model.opening_elevation_styles,
        ),
        own_profile_styles: new_styles(
            &before.model.own_profile_styles,
            &after.model.own_profile_styles,
        ),
        tables: (before.model.tables != after.model.tables)
            .then(|| TableList::new(&after.model.tables)),
        document_fields: (before.model.document_fields != after.model.document_fields)
            .then(|| after.model.document_fields.clone()),
        ..Changes::default()
    };
    changed_walls(before, after, &mut out)?;
    changed_doors(before, after, &mut out);
    changed_slabs(before, after, &mut out);
    changed_roofs(before, after, &mut out);
    changed_members(before, after, &mut out);
    changed_stairs(before, after, &mut out);
    changed_railings(before, after, &mut out);
    changed_curtain_walls(before, after, &mut out);
    changed_spaces(before, after, &mut out);
    changed_tags(before, after, &mut out);
    out.guides = changed_guides(before, after);
    out.furniture = changed_furniture(before, after);
    for (id, record) in &after.model.sections {
        let old = before.model.sections.get(id);
        if old != Some(record) {
            out.sections.push(record.changed(old));
        }
    }
    Ok(out)
}

pub(crate) fn problem(id: Id, error: Option<&Error>) -> Option<Problem> {
    error.map(|e| Problem {
        id,
        message: e.0.clone(),
    })
}

/// Shapes are made in the sizes of their style.
pub(crate) fn enlarge(object: Option<&mut PreviewObject>, by: f64) {
    let lines = object.map(|o| o.lines.iter_mut().chain(&mut o.details));
    for value in lines.into_iter().flatten().flatten().flatten() {
        *value *= by;
    }
}

/// The section lines that change, with the edge of what they see.
fn sections_preview(before: &State, after: &State) -> Vec<PreviewObject> {
    let new = after.model.sections.iter();
    let changed = new.filter(|(id, s)| before.model.sections.get(id) != Some(*s));
    let object = |(id, s): (&Id, &Section)| {
        let mut object = PreviewObject {
            id: *id,
            frame: s.frame(),
            lines: s.drawing().0,
            details: vec![s.area()],
            length: Some(distance(s.start, s.end)),
            space: None,
            labels: Vec::new(),
        };
        enlarge(Some(&mut object), s.scale);
        object
    };
    changed.map(object).collect()
}

fn preview(before: &State, after: &State) -> Preview {
    let mut objects = walls_preview(before, after);
    objects.extend(slabs_preview(before, after));
    objects.extend(roofs_preview(before, after));
    objects.extend(members_preview(before, after));
    objects.extend(stairs_preview(before, after));
    objects.extend(railings_preview(before, after));
    objects.extend(curtain_walls_preview(before, after));
    objects.extend(spaces_preview(before, after));
    objects.extend(tags_preview(before, after));
    objects.extend(sections_preview(before, after));
    objects.extend(guides_preview(before, after));
    objects.extend(furniture_preview(before, after));
    Preview {
        objects,
        styles: new_styles(&before.model.styles, &after.model.styles),
        slab_styles: new_styles(&before.model.slab_styles, &after.model.slab_styles),
        roof_styles: new_styles(&before.model.roof_styles, &after.model.roof_styles),
        column_styles: new_styles(&before.model.column_styles, &after.model.column_styles),
        beam_styles: new_styles(&before.model.beam_styles, &after.model.beam_styles),
        window_styles: new_styles(&before.model.window_styles, &after.model.window_styles),
        door_styles: new_styles(&before.model.door_styles, &after.model.door_styles),
        opening_styles: new_styles(&before.model.opening_styles, &after.model.opening_styles),
        stair_styles: new_styles(&before.model.stair_styles, &after.model.stair_styles),
        railing_styles: new_styles(&before.model.railing_styles, &after.model.railing_styles),
        curtain_wall_styles: new_styles(
            &before.model.curtain_wall_styles,
            &after.model.curtain_wall_styles,
        ),
        space_styles: new_styles(&before.model.space_styles, &after.model.space_styles),
        tag_styles: new_styles(&before.model.tag_styles, &after.model.tag_styles),
        table_styles: new_styles(&before.model.table_styles, &after.model.table_styles),
        guide_styles: new_styles(&before.model.guide_styles, &after.model.guide_styles),
        furniture_styles: new_styles(
            &before.model.furniture_styles,
            &after.model.furniture_styles,
        ),
        element_styles: new_styles(&before.model.element_styles, &after.model.element_styles),
        annotation_styles: new_styles(
            &before.model.annotation_styles,
            &after.model.annotation_styles,
        ),
        opening_elevation_styles: new_styles(
            &before.model.opening_elevation_styles,
            &after.model.opening_elevation_styles,
        ),
        own_profile_styles: new_styles(
            &before.model.own_profile_styles,
            &after.model.own_profile_styles,
        ),
        removed: removed(before, after),
    }
}

/// What the edit tools say about what they did: how many parts, and what was left alone.
fn tool_notes(model: &Model, edits: &[Edit]) -> Vec<Problem> {
    let tools = edits.iter().filter_map(|e| match e {
        Edit::Tool(tool) => Some(tool),
        _ => None,
    });
    let said = tools.flat_map(|tool| crate::edit_tools::notes(model, tool));
    said.map(|message| Problem {
        id: Id::nil(),
        message,
    })
    .collect()
}
