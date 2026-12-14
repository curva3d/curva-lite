//! A model being edited, with its shapes: apply edits, preview them, and report what changed.

use std::collections::BTreeMap;
use std::path::Path;

use opo_engine::{Body, Part};
use serde::Serialize;

use crate::apply::apply;
use crate::curtain_wall::{CurtainWall, CurtainWallStyle};
use crate::curtain_wall_view::{ChangedCurtainWall, changed_curtain_walls, curtain_walls_preview};
use crate::edit::Edit;
use crate::hosting::{self, Snap};
use crate::level_view::Band;
use crate::member::Member;
use crate::member_view::{ChangedMember, changed_members, members_preview};
use crate::model::{Depth, Door, DoorKind, DoorSettings, Id, Model, Wall};
use crate::opo::{self, Engine, Material};
use crate::opo_profile::ProfileChoices;
use crate::opo_window::WindowChoices;
use crate::plan::{distance, flat, offset};
use crate::preview::{Line, curve_line, solid_lines};
use crate::profile::{MemberKind, ProfileStyle};
use crate::railing::{Railing, RailingStyle};
use crate::railing_view::{ChangedRailing, changed_railings, railings_preview};
use crate::rebuild::{Built, BuiltDoor, BuiltWall, Frame, Joint, rebuild};
use crate::section::{ChangedSection, Section};
use crate::slab::Slab;
use crate::slab_view::{ChangedSlab, changed_slabs, slabs_preview};
use crate::stair::{Stair, StairStyle};
use crate::stair_view::{ChangedStair, changed_stairs, stairs_preview};
use crate::styles::{Layered, SlabStyle, Style, StyleList};
use crate::window::WindowStyle;
use crate::{Error, Result, rules};

/// The points a user drags on a wall, in the world.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct WallHandles {
    /// The start of the line, also the place of that side's arrow.
    pub start: [f64; 3],
    /// The end of the line, also the place of that side's arrow.
    pub end: [f64; 3],
    /// The top arrow.
    pub top: [f64; 3],
    /// The bottom arrow.
    pub bottom: [f64; 3],
}

/// The points a user drags on a door, in the world.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct DoorHandles {
    /// The insertion point.
    pub point: [f64; 3],
    /// The point on the side it opens to. An opening has none.
    pub opening_side: Option<[f64; 3]>,
    /// The left, the centre and the right of the base of a door or a window.
    pub base: Option<[[f64; 3]; 3]>,
    /// The sides of an opening. A door has none: it is made in the sizes that doors have.
    pub sides: Option<SideHandles>,
}

/// The middle of each side of an opening, in the world.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct SideHandles {
    /// The side towards the start of the wall.
    pub start: [f64; 3],
    /// The side towards the end of the wall.
    pub end: [f64; 3],
    /// The top.
    pub top: [f64; 3],
    /// The bottom.
    pub bottom: [f64; 3],
}

/// A wall that changed: what to save and what to draw.
#[derive(Debug, Clone, Serialize)]
pub struct ChangedWall {
    /// What to save.
    pub record: Wall,
    /// Where it stands.
    pub frame: Frame,
    /// False when only its place or its settings changed, so the solid is as it was.
    pub shape_changed: bool,
    /// The solid is this many times larger than `solid` says.
    pub scale: f64,
    /// The solid, in the frame. `None` when it could not be made.
    pub solid: Option<Body>,
    /// The lines between its layers, on top of the solid, in the frame. A wall of one layer has
    /// none.
    pub layer_lines: Vec<Line>,
    /// The material of the solid: that of its core.
    pub material: &'static str,
    /// Length of the drawn line.
    pub length: f64,
    /// Control points.
    pub handles: WallHandles,
}

/// A door that changed: what to save and what to draw.
#[derive(Debug, Clone, Serialize)]
pub struct ChangedDoor {
    /// What to save.
    pub record: Door,
    /// Where it stands.
    pub frame: Frame,
    /// False when only its place or its settings changed, so the solids are as they were.
    pub shape_changed: bool,
    /// The solids are this many times larger than `parts` says.
    pub scale: f64,
    /// The solids, in the frame. Empty when they could not be made, and for an opening.
    pub parts: Vec<Part>,
    /// The edges of an opening on both faces of the wall, in the frame.
    pub outline: Vec<Line>,
    /// Whether it is in a wall.
    pub in_wall: bool,
    /// Control points.
    pub handles: DoorHandles,
    /// Settings the solids do not show yet.
    pub not_shown: Vec<&'static str>,
}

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
    /// Columns and beams that are new or changed.
    pub members: Vec<ChangedMember>,
    /// Stairs that are new or changed.
    pub stairs: Vec<ChangedStair>,
    /// Railings that are new or changed.
    pub railings: Vec<ChangedRailing>,
    /// Curtain walls that are new or changed.
    pub curtain_walls: Vec<ChangedCurtainWall>,
    /// Section lines that are new or changed.
    pub sections: Vec<ChangedSection>,
    /// Objects that are gone.
    pub removed: Vec<Id>,
    /// All wall styles, when one of them changed and after loading.
    pub styles: Option<StyleList>,
    /// The same for the slab styles.
    pub slab_styles: Option<StyleList<SlabStyle>>,
    /// The same for the column styles.
    pub column_styles: Option<StyleList<ProfileStyle>>,
    /// The same for the beam styles.
    pub beam_styles: Option<StyleList<ProfileStyle>>,
    /// The same for the window styles.
    pub window_styles: Option<StyleList<WindowStyle>>,
    /// The same for the stair styles.
    pub stair_styles: Option<StyleList<StairStyle>>,
    /// The same for the railing styles.
    pub railing_styles: Option<StyleList<RailingStyle>>,
    /// The same for the curtain wall styles.
    pub curtain_wall_styles: Option<StyleList<CurtainWallStyle>>,
    /// Objects without a shape, and doors that another unit made too large or too small.
    pub problems: Vec<Problem>,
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
    /// The same for the column styles.
    pub column_styles: Option<StyleList<ProfileStyle>>,
    /// The same for the beam styles.
    pub beam_styles: Option<StyleList<ProfileStyle>>,
    /// The same for the window styles.
    pub window_styles: Option<StyleList<WindowStyle>>,
    /// The same for the stair styles.
    pub stair_styles: Option<StyleList<StairStyle>>,
    /// The same for the railing styles.
    pub railing_styles: Option<StyleList<RailingStyle>>,
    /// The same for the curtain wall styles.
    pub curtain_wall_styles: Option<StyleList<CurtainWallStyle>>,
    /// Objects that would be gone.
    pub removed: Vec<Id>,
}

/// The saved objects with their shapes.
#[derive(Debug, Clone, Default)]
pub(crate) struct State {
    pub(crate) model: Model,
    pub(crate) built: Built,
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
        self.load_all(&Edit::Restore {
            walls,
            doors,
            sections,
            slabs: Vec::new(),
            members: Vec::new(),
            stairs: Vec::new(),
            railings: Vec::new(),
            curtain_walls: Vec::new(),
            removed: Vec::new(),
            styles,
            slab_styles: None,
            column_styles: None,
            beam_styles: None,
            window_styles: None,
            stair_styles: None,
            railing_styles: None,
            curtain_wall_styles: None,
        })
    }

    /// The same for everything that a file can have: what one edit restores.
    pub fn load_all(&mut self, file: &Edit) -> Result<Changes> {
        let empty = State::default();
        let next = self.after(&empty, std::slice::from_ref(file), false)?;
        let mut changes = changes(&empty, &next)?;
        changes.removed = removed(&self.state, &next);
        changes.styles = Some(StyleList::new(&next.model.styles));
        changes.slab_styles = Some(StyleList::new(&next.model.slab_styles));
        changes.column_styles = Some(StyleList::new(&next.model.column_styles));
        changes.beam_styles = Some(StyleList::new(&next.model.beam_styles));
        changes.window_styles = Some(StyleList::new(&next.model.window_styles));
        changes.stair_styles = Some(StyleList::new(&next.model.stair_styles));
        changes.railing_styles = Some(StyleList::new(&next.model.railing_styles));
        changes.curtain_wall_styles = Some(StyleList::new(&next.model.curtain_wall_styles));
        self.state = next;
        Ok(changes)
    }

    /// Apply edits as one action. When one of them fails, nothing changes.
    pub fn apply(&mut self, edits: &[Edit]) -> Result<Changes> {
        let next = self.after(&self.state, edits, false)?;
        let mut changes = changes(&self.state, &next)?;
        changes.problems.extend(self.sizes_after(edits, &next));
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

    /// What edits would change, as lines to draw. The model stays as it is.
    pub fn preview(&self, edits: &[Edit]) -> Result<Preview> {
        let next = self.after(&self.state, edits, true)?;
        Ok(preview(&self.state, &next))
    }

    /// Objects with their shapes, as if they had just changed.
    pub fn shapes(&self, ids: &[Id]) -> Result<Changes> {
        let mut all = changes(&State::default(), &self.state)?;
        all.walls.retain(|w| ids.contains(&w.record.id));
        all.doors.retain(|d| ids.contains(&d.record.id));
        all.slabs.retain(|s| ids.contains(&s.record.id));
        all.members.retain(|m| ids.contains(&m.record.id));
        all.stairs.retain(|s| ids.contains(&s.record.id));
        all.railings.retain(|r| ids.contains(&r.record.id));
        all.curtain_walls.retain(|w| ids.contains(&w.record.id));
        all.sections.retain(|s| ids.contains(&s.record.id));
        all.problems.retain(|p| ids.contains(&p.id));
        Ok(all)
    }

    /// The state after edits. An object that the user changed must be usable; one that is put
    /// back from a file or by undo may have no shape. `fast` is for a preview: see [`rebuild`].
    fn after(&self, before: &State, edits: &[Edit], fast: bool) -> Result<State> {
        let mut model = before.model.clone();
        for e in edits {
            apply(&mut model, e)?;
        }
        check_changed(&before.model.walls, &model.walls, Wall::check)?;
        check_changed(&before.model.doors, &model.doors, Door::check)?;
        check_changed(&before.model.slabs, &model.slabs, Slab::check)?;
        check_changed(&before.model.members, &model.members, Member::check)?;
        check_changed(&before.model.stairs, &model.stairs, Stair::check)?;
        check_changed(&before.model.railings, &model.railings, Railing::check)?;
        let walls = &before.model.curtain_walls;
        check_changed(walls, &model.curtain_walls, CurtainWall::check)?;
        check_changed(&before.model.sections, &model.sections, Section::check)?;
        let built = rebuild(&self.engine, &model, &before.built, fast)?;
        let next = State { model, built };
        if !edits
            .iter()
            .any(|e| matches!(e, Edit::Restore { .. } | Edit::ChangeUnit { .. }))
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
    for (id, member) in &after.built.members {
        let is_changed = old.members.get(id) != new.members.get(id);
        refuse(member.shape.as_ref(), is_changed)?;
    }
    for (id, stair) in &after.built.stairs {
        let is_changed = old.stairs.get(id) != new.stairs.get(id);
        refuse(stair.shape.as_ref(), is_changed)?;
    }
    for (id, railing) in &after.built.railings {
        let is_changed = old.railings.get(id) != new.railings.get(id);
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

fn same_wall(old: &BuiltWall, new: &BuiltWall) -> bool {
    old.frame == new.frame && old.same_shape(new)
}

fn same_door(old: &BuiltDoor, new: &BuiltDoor) -> bool {
    old.frame == new.frame && old.in_wall == new.in_wall && old.same_shape(new)
}

fn changes(before: &State, after: &State) -> Result<Changes> {
    let mut out = Changes {
        removed: removed(before, after),
        styles: new_styles(&before.model.styles, &after.model.styles),
        slab_styles: new_styles(&before.model.slab_styles, &after.model.slab_styles),
        column_styles: new_styles(&before.model.column_styles, &after.model.column_styles),
        beam_styles: new_styles(&before.model.beam_styles, &after.model.beam_styles),
        window_styles: new_styles(&before.model.window_styles, &after.model.window_styles),
        stair_styles: new_styles(&before.model.stair_styles, &after.model.stair_styles),
        railing_styles: new_styles(&before.model.railing_styles, &after.model.railing_styles),
        curtain_wall_styles: new_styles(
            &before.model.curtain_wall_styles,
            &after.model.curtain_wall_styles,
        ),
        ..Changes::default()
    };
    for (id, record) in &after.model.walls {
        let Some(new) = after.built.walls.get(id) else {
            continue;
        };
        let old = before.built.walls.get(id);
        if old.is_some_and(|o| same_wall(o, new)) && before.model.walls.get(id) == Some(record) {
            continue;
        }
        let shape = new.shape.as_ref().as_ref();
        out.problems.extend(problem(*id, shape.err()));
        out.walls.push(ChangedWall {
            record: record.clone(),
            frame: new.frame,
            shape_changed: !old.is_some_and(|o| o.same_shape(new)),
            scale: record.scale,
            solid: shape.ok().map(|s| s.solid.clone()),
            layer_lines: shape.map_or(Vec::new(), |s| s.layer_lines.clone()),
            material: opo::wall_material(record.style()?.main_kind()),
            length: record.length(),
            handles: wall_handles(record)?,
        });
    }
    for (id, record) in &after.model.doors {
        let Some(new) = after.built.doors.get(id) else {
            continue;
        };
        let old = before.built.doors.get(id);
        if old.is_some_and(|o| same_door(o, new)) && before.model.doors.get(id) == Some(record) {
            continue;
        }
        out.problems.extend(problem(*id, new.shape.as_ref().err()));
        out.doors.push(ChangedDoor {
            record: record.clone(),
            frame: new.frame,
            shape_changed: !old.is_some_and(|o| o.same_shape(new)),
            scale: record.scale,
            parts: new.shape.as_ref().map_or(Vec::new(), |s| s.parts.clone()),
            outline: new.shape.as_ref().map_or(Vec::new(), |s| s.outline.clone()),
            in_wall: new.in_wall,
            handles: door_handles(record, &new.frame),
            not_shown: not_shown(record, host_thickness(&after.model, record)),
        });
    }
    changed_slabs(before, after, &mut out);
    changed_members(before, after, &mut out);
    changed_stairs(before, after, &mut out);
    changed_railings(before, after, &mut out);
    changed_curtain_walls(before, after, &mut out);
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

fn wall_handles(wall: &Wall) -> Result<WallHandles> {
    let s = &wall.settings;
    let middle = rules::middle_of_wall(s, wall.thickness()?);
    let m = offset(wall.start, wall.direction(), wall.length() / 2.0, middle);
    Ok(WallHandles {
        start: [wall.start[0], wall.start[1], s.elevation],
        end: [wall.end[0], wall.end[1], s.elevation],
        top: [m[0], m[1], s.elevation + wall.height()?],
        bottom: [m[0], m[1], s.elevation],
    })
}

fn door_handles(door: &Door, frame: &Frame) -> DoorHandles {
    let is_opening = door.kind == DoorKind::Opening;
    let (width, height) = door.size();
    let half = width / 2.0;
    // The frame of an opening is at the middle of its bottom.
    let at = |along: f64, up: f64| {
        let p = offset(flat(frame.origin), frame.x_axis, along, 0.0);
        [p[0], p[1], frame.origin[2] + up]
    };
    DoorHandles {
        point: door.point,
        opening_side: (!is_opening).then(|| hosting::opening_side_point(door)),
        base: (!is_opening).then(|| hosting::base_points(door)),
        sides: is_opening.then(|| SideHandles {
            start: at(-half, height / 2.0),
            end: at(half, height / 2.0),
            top: at(0.0, height),
            bottom: at(0.0, 0.0),
        }),
    }
}

/// The thickness of the wall a door is in.
fn host_thickness(model: &Model, door: &Door) -> Option<f64> {
    let wall = model.walls.get(&door.host.as_ref()?.wall)?;
    wall.thickness().ok()
}

/// The settings that the shape does not show yet, for a door in a wall this thick.
fn not_shown(door: &Door, wall: Option<f64>) -> Vec<&'static str> {
    let s = &door.settings;
    if door.is_window() {
        return Vec::new();
    }
    if door.kind == DoorKind::Opening {
        let part = |t: f64| s.cut_depth.is_some_and(|depth| depth < t - 1e-9);
        let hidden = s.alignment == Depth::Centre && wall.is_some_and(part);
        return hidden.then_some("cut_depth").into_iter().collect();
    }
    [
        (rules::opening_angle(s) > 0.0, "aperture"),
        (s.cut_depth.is_some(), "cut_depth"),
    ]
    .into_iter()
    .filter_map(|(hidden, name)| hidden.then_some(name))
    .collect()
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
            lines: s.lines(),
            details: vec![s.area()],
            length: Some(distance(s.start, s.end)),
        };
        enlarge(Some(&mut object), s.scale);
        object
    };
    changed.map(object).collect()
}

fn preview(before: &State, after: &State) -> Preview {
    let mut objects = Vec::new();
    for (id, new) in &after.built.walls {
        if before
            .built
            .walls
            .get(id)
            .is_some_and(|o| same_wall(o, new))
        {
            continue;
        }
        let (mut lines, mut details) = (Vec::new(), Vec::new());
        if let Ok(shape) = new.shape.as_ref() {
            solid_lines(&shape.solid, &mut lines, &mut details);
            details.extend(shape.layer_lines.iter().cloned());
        }
        objects.push(PreviewObject {
            id: *id,
            frame: new.frame,
            lines,
            details,
            length: after.model.walls.get(id).map(Wall::length),
        });
        enlarge(objects.last_mut(), new.scale);
    }
    for (id, new) in &after.built.doors {
        if before
            .built
            .doors
            .get(id)
            .is_some_and(|o| same_door(o, new))
        {
            continue;
        }
        let (mut lines, mut cuts, mut details) = (Vec::new(), Vec::new(), Vec::new());
        if let Ok(shape) = &new.shape {
            for part in &shape.parts {
                solid_lines(&part.body, &mut lines, &mut cuts);
            }
            lines.append(&mut cuts);
            lines.extend(shape.outline.iter().cloned());
            details.extend(shape.swing.iter().map(curve_line));
        }
        objects.push(PreviewObject {
            id: *id,
            frame: new.frame,
            lines,
            details,
            length: None,
        });
        enlarge(objects.last_mut(), new.scale);
    }
    objects.extend(slabs_preview(before, after));
    objects.extend(members_preview(before, after));
    objects.extend(stairs_preview(before, after));
    objects.extend(railings_preview(before, after));
    objects.extend(curtain_walls_preview(before, after));
    objects.extend(sections_preview(before, after));
    Preview {
        objects,
        styles: new_styles(&before.model.styles, &after.model.styles),
        slab_styles: new_styles(&before.model.slab_styles, &after.model.slab_styles),
        column_styles: new_styles(&before.model.column_styles, &after.model.column_styles),
        beam_styles: new_styles(&before.model.beam_styles, &after.model.beam_styles),
        window_styles: new_styles(&before.model.window_styles, &after.model.window_styles),
        stair_styles: new_styles(&before.model.stair_styles, &after.model.stair_styles),
        railing_styles: new_styles(&before.model.railing_styles, &after.model.railing_styles),
        curtain_wall_styles: new_styles(
            &before.model.curtain_wall_styles,
            &after.model.curtain_wall_styles,
        ),
        removed: removed(before, after),
    }
}
