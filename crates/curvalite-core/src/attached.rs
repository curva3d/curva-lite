//! Solids that belong to an object but are not its own shape: solids added to it or taken from it, solids that
//! cut it while staying where they are (interferences), and the solid that gives a wall its whole shape.
//!
//! The core keeps them and the rules about them. It cannot build or cut them, because that is what Rhino does with
//! its own solids, so each one is an opaque text that the Rhino layer writes and reads. The shape of an object is
//! made from its own body, then its added and subtracted solids in the order they were attached, then its
//! interferences. They sit in the record of the object, so they come along with copy, paste, undo and saving.
//!
//! Why here and not in `rebuild.rs`: every kind of object has its solids made there, each in its own way, and
//! OPO's `Body` cannot hold a solid that is not an extrusion. Solids that are attached to an object are the same for
//! all kinds, so they have one home, and the Rhino layer puts them on the shape that the core describes.

use serde::{Deserialize, Serialize};

use crate::curtain_wall::CurtainWall;
use crate::member::Member;
use crate::model::{Door, Id, Model, Wall};
use crate::railing::Railing;
use crate::roof::Roof;
use crate::slab::Slab;
use crate::stair::Stair;
use crate::{Error, Result};

/// Whether a version of a record is newer than a Curva Lite can read, when that one reads up to `newest`.
/// Solids have no version of their own: they come with the one that everything new since 0.1.0 shares.
pub(crate) fn too_new(version: u32, newest: u32) -> bool {
    version > newest
}

/// What a solid does to its object.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Way {
    /// Its volume is added to the object.
    Add,
    /// Its volume is taken away from the object.
    Subtract,
    /// It cuts the object but stays an object of its own where it is.
    Interfere,
    /// It is the whole shape of a wall, instead of the shape that the style makes.
    Base,
}

/// One solid of an object.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Attached {
    /// Its id, to name it when it is taken out again.
    pub id: Id,
    /// What it does.
    pub way: Way,
    /// The solid, as the Rhino layer wrote it. For an interference it is in the model, for the others in the
    /// frame of the object. In metres.
    pub solid: String,
    /// Its volume on its own, in cubic metres.
    #[serde(default)]
    pub volume: f64,
    /// For an interference: the object that cuts. It can be gone: the hole stays.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub cutter: Option<Id>,
    /// For the solid of a wall: the length of its line and its height when it took the solid. A wall that is
    /// longer or higher stretches the solid by the same factors.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub size: Option<[f64; 2]>,
}

/// All solids of an object, and what they leave of its volume.
#[derive(Debug, Clone, Default, PartialEq, Serialize, Deserialize)]
pub struct Attachments {
    /// The solids, in the order that they were attached.
    #[serde(default)]
    pub items: Vec<Attached>,
    /// The volume of the object with them, in cubic metres, as the Rhino layer measured it. Nothing before it did.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub measured: Option<f64>,
}

impl Attachments {
    /// Whether there is nothing attached.
    pub fn is_empty(&self) -> bool {
        self.items.is_empty()
    }

    /// Whether the shape is the same, whatever was measured.
    pub fn same_shape(&self, other: &Attachments) -> bool {
        self.items == other.items
    }

    /// The solid that is the shape of a wall.
    pub fn base(&self) -> Option<&Attached> {
        self.items.iter().find(|a| a.way == Way::Base)
    }

    /// The volume to show: the measured one, or what the solid of a wall comes to, or that of the object itself.
    pub fn volume(&self, own: f64, stretch: Option<[f64; 2]>) -> f64 {
        match (self.measured, self.base()) {
            (Some(measured), _) => measured,
            (None, Some(base)) => base.volume * stretch.map_or(1.0, |[x, z]| x * z),
            (None, None) => own,
        }
    }
}

/// An object that can carry solids.
pub(crate) trait Carries {
    fn solids(&self) -> &Attachments;
    fn solids_mut(&mut self) -> &mut Attachments;
}

macro_rules! carries {
    ($kind:ty) => {
        impl Carries for $kind {
            fn solids(&self) -> &Attachments {
                &self.solids
            }
            fn solids_mut(&mut self) -> &mut Attachments {
                &mut self.solids
            }
        }
    };
}

carries!(Wall);
carries!(Door);
carries!(Slab);
carries!(Roof);
carries!(Member);
carries!(Stair);
carries!(Railing);
carries!(CurtainWall);

/// One solid for one object.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct AttachTo {
    /// The object.
    pub object: Id,
    /// The solid.
    pub solid: Attached,
}

/// What was measured of an object.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Measured {
    /// The object.
    pub object: Id,
    /// Its volume with its solids, in cubic metres.
    pub volume: f64,
}

/// A solid that has another place or shape now: moved by its control point, or turned over with a mirrored object.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Replaced {
    /// The object that carries it.
    pub object: Id,
    /// The solid.
    pub solid: Id,
    /// What it is now, in the frame of the object.
    pub blob: String,
    /// Its volume.
    pub volume: f64,
}

/// A change to the solids of objects.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(tag = "do", rename_all = "snake_case", deny_unknown_fields)]
pub enum SolidsEdit {
    /// Attach solids. A solid of a wall replaces the one it has. An interference by an object that already cuts
    /// replaces that one.
    AttachSolids {
        /// The solids.
        items: Vec<AttachTo>,
    },
    /// Make added and subtracted solids separate again: those that are named, or all of them.
    ExtractSolids {
        /// The objects.
        objects: Vec<Id>,
        /// The solids. Nothing for all.
        #[serde(default)]
        which: Option<Vec<Id>>,
    },
    /// Take interferences away: those by these cutters, or all.
    RemoveInterferences {
        /// The objects that were cut.
        objects: Vec<Id>,
        /// The objects that cut. Nothing for all.
        #[serde(default)]
        cutters: Option<Vec<Id>>,
    },
    /// Put an added, subtracted or given solid in another place. Interferences follow their cutters instead.
    ReplaceSolids {
        /// The solids.
        items: Vec<Replaced>,
    },
    /// An object that cuts others is somewhere else or looks otherwise: the cuts follow.
    RefreshCutter {
        /// The object that cuts.
        cutter: Id,
        /// What it is now, in the model.
        solid: String,
        /// Its volume.
        volume: f64,
    },
    /// Say how large the objects are with their solids.
    MeasureSolids {
        /// What was measured.
        items: Vec<Measured>,
    },
}

const NOT_THERE: &str = "The object is not in the model.";
const NOT_A_CARRIER: &str = "Solids can be added to walls, doors, windows, openings, slabs, roofs, columns, beams, \
    stairs, railings and curtain walls.";

/// Run something on an object that can carry solids.
pub(crate) fn with_carrier<R>(
    model: &mut Model,
    id: Id,
    f: impl FnOnce(&mut dyn Carries) -> R,
) -> Option<R> {
    if let Some(o) = model.walls.get_mut(&id) {
        return Some(f(o));
    }
    if let Some(o) = model.doors.get_mut(&id) {
        return Some(f(o));
    }
    if let Some(o) = model.slabs.get_mut(&id) {
        return Some(f(o));
    }
    if let Some(o) = model.roofs.get_mut(&id) {
        return Some(f(o));
    }
    if let Some(o) = model.members.get_mut(&id) {
        return Some(f(o));
    }
    if let Some(o) = model.stairs.get_mut(&id) {
        return Some(f(o));
    }
    if let Some(o) = model.railings.get_mut(&id) {
        return Some(f(o));
    }
    model.curtain_walls.get_mut(&id).map(|o| f(o))
}

/// Every object that can carry solids.
fn each(model: &mut Model, mut f: impl FnMut(&mut dyn Carries)) {
    model.walls.values_mut().for_each(|o| f(o));
    model.doors.values_mut().for_each(|o| f(o));
    model.slabs.values_mut().for_each(|o| f(o));
    model.roofs.values_mut().for_each(|o| f(o));
    model.members.values_mut().for_each(|o| f(o));
    model.stairs.values_mut().for_each(|o| f(o));
    model.railings.values_mut().for_each(|o| f(o));
    model.curtain_walls.values_mut().for_each(|o| f(o));
}

fn solids_of(model: &Model, id: Id) -> Option<&Attachments> {
    let found = model.walls.get(&id).map(|o| &o.solids);
    let found = found.or_else(|| model.doors.get(&id).map(|o| &o.solids));
    let found = found.or_else(|| model.slabs.get(&id).map(|o| &o.solids));
    let found = found.or_else(|| model.roofs.get(&id).map(|o| &o.solids));
    let found = found.or_else(|| model.members.get(&id).map(|o| &o.solids));
    let found = found.or_else(|| model.stairs.get(&id).map(|o| &o.solids));
    let found = found.or_else(|| model.railings.get(&id).map(|o| &o.solids));
    found.or_else(|| model.curtain_walls.get(&id).map(|o| &o.solids))
}

fn missing(model: &Model, id: Id) -> Error {
    let is_other = model.spaces.contains_key(&id)
        || model.tags.contains_key(&id)
        || model.sections.contains_key(&id)
        || model.guides.contains_key(&id);
    Error::new(if is_other { NOT_A_CARRIER } else { NOT_THERE })
}

/// Apply an edit of solids.
pub(crate) fn apply(model: &mut Model, edit: &SolidsEdit) -> Result<()> {
    match edit {
        SolidsEdit::AttachSolids { items } => items.iter().try_for_each(|i| attach(model, i)),
        SolidsEdit::ExtractSolids { objects, which } => {
            let is_taken = |a: &Attached| {
                matches!(a.way, Way::Add | Way::Subtract)
                    && which.as_ref().is_none_or(|w| w.contains(&a.id))
            };
            take_out(model, objects, is_taken)
        }
        SolidsEdit::RemoveInterferences { objects, cutters } => {
            let is_taken = |a: &Attached| {
                a.way == Way::Interfere
                    && cutters
                        .as_ref()
                        .is_none_or(|c| a.cutter.is_some_and(|x| c.contains(&x)))
            };
            take_out(model, objects, is_taken)
        }
        SolidsEdit::RefreshCutter {
            cutter,
            solid,
            volume,
        } => {
            check_volume(*volume)?;
            each(model, |o| {
                let own = o.solids_mut();
                for a in own.items.iter_mut().filter(|a| a.cutter == Some(*cutter)) {
                    a.solid.clone_from(solid);
                    a.volume = *volume;
                }
            });
            Ok(())
        }
        SolidsEdit::ReplaceSolids { items } => {
            for item in items {
                check_volume(item.volume)?;
                let found = with_carrier(model, item.object, |o| {
                    let own = o.solids_mut();
                    let mut found = false;
                    for a in own
                        .items
                        .iter_mut()
                        .filter(|a| a.id == item.solid && a.way != Way::Interfere)
                    {
                        a.solid.clone_from(&item.blob);
                        a.volume = item.volume;
                        found = true;
                    }
                    found
                });
                if found != Some(true) {
                    return Err(Error::new("The object has no such solid."));
                }
            }
            Ok(())
        }
        SolidsEdit::MeasureSolids { items } => {
            for item in items {
                check_volume(item.volume)?;
                // An object that was deleted meanwhile does not matter.
                with_carrier(model, item.object, |o| {
                    o.solids_mut().measured = Some(item.volume);
                });
            }
            Ok(())
        }
    }
}

fn check_volume(volume: f64) -> Result<()> {
    if volume.is_finite() && volume >= 0.0 {
        Ok(())
    } else {
        Err(Error::new("A solid has an unusable volume."))
    }
}

fn attach(model: &mut Model, to: &AttachTo) -> Result<()> {
    let solid = &to.solid;
    if solid.solid.is_empty() {
        return Err(Error::new("A solid has no shape."));
    }
    check_volume(solid.volume)?;
    if solid.way == Way::Base {
        if !model.walls.contains_key(&to.object) {
            return Err(Error::new(
                "Only a wall can take a solid as its whole shape.",
            ));
        }
        if solid
            .size
            .is_none_or(|s| s.iter().any(|v| !(v.is_finite() && *v > 0.0)))
        {
            return Err(Error::new(
                "The solid of a wall needs the length and height of the wall.",
            ));
        }
    }
    if solid.way == Way::Interfere {
        let Some(cutter) = solid.cutter else {
            return Err(Error::new("An interference needs the object that cuts."));
        };
        if cutter == to.object {
            return Err(Error::new("An object cannot cut itself."));
        }
        let cut_by_it = solids_of(model, cutter).is_some_and(|s| {
            s.items
                .iter()
                .any(|a| a.way == Way::Interfere && a.cutter == Some(to.object))
        });
        if cut_by_it {
            return Err(Error::new(
                "These two objects would cut each other. Remove the cut of one of them first.",
            ));
        }
    }
    let solid = solid.clone();
    let done = with_carrier(model, to.object, |o| {
        let items = &mut o.solids_mut().items;
        let same = |a: &Attached| match solid.way {
            Way::Base => a.way == Way::Base,
            Way::Interfere => a.way == Way::Interfere && a.cutter == solid.cutter,
            _ => a.id == solid.id,
        };
        match items.iter_mut().find(|a| same(a)) {
            Some(old) => *old = solid,
            None => items.push(solid),
        }
    });
    done.ok_or_else(|| missing(model, to.object))
}

fn take_out(model: &mut Model, objects: &[Id], is_taken: impl Fn(&Attached) -> bool) -> Result<()> {
    for id in objects {
        let taken = with_carrier(model, *id, |o| {
            let items = &mut o.solids_mut().items;
            let before = items.len();
            items.retain(|a| !is_taken(a));
            before - items.len()
        });
        match taken {
            None => return Err(missing(model, *id)),
            Some(0) => return Err(Error::new("An object has none of these solids.")),
            Some(_) => {}
        }
    }
    Ok(())
}

/// Drop what was measured when nothing is attached. The versions are set with the others, in `Model::set_versions`.
pub(crate) fn set_versions(model: &mut Model) {
    each(model, |o| {
        if o.solids().is_empty() {
            o.solids_mut().measured = None;
        }
    });
}

#[cfg(test)]
/// The objects that are cut by this one.
pub(crate) fn cut_by(model: &Model, cutter: Id) -> Vec<Id> {
    let cuts = |a: &Attachments| {
        a.items
            .iter()
            .any(|i| i.way == Way::Interfere && i.cutter == Some(cutter))
    };
    let walls = model.walls.iter().map(|(i, o)| (*i, &o.solids));
    let doors = model.doors.iter().map(|(i, o)| (*i, &o.solids));
    let slabs = model.slabs.iter().map(|(i, o)| (*i, &o.solids));
    let roofs = model.roofs.iter().map(|(i, o)| (*i, &o.solids));
    let members = model.members.iter().map(|(i, o)| (*i, &o.solids));
    let stairs = model.stairs.iter().map(|(i, o)| (*i, &o.solids));
    let railings = model.railings.iter().map(|(i, o)| (*i, &o.solids));
    let curtains = model.curtain_walls.iter().map(|(i, o)| (*i, &o.solids));
    let all = walls.chain(doors).chain(slabs).chain(roofs).chain(members);
    let all = all.chain(stairs).chain(railings).chain(curtains);
    all.filter(|(_, a)| cuts(a)).map(|(i, _)| i).collect()
}

/// Whether the solids of an object differ from what they were, so that its shape must be made again.
pub(crate) fn changed(before: Option<&Attachments>, now: &Attachments) -> bool {
    match before {
        Some(old) => !old.same_shape(now),
        None => !now.is_empty(),
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn next() -> Id {
        static COUNT: std::sync::atomic::AtomicU64 = std::sync::atomic::AtomicU64::new(1);
        Id::from_u128(u128::from(
            COUNT.fetch_add(1, std::sync::atomic::Ordering::Relaxed),
        ))
    }

    fn wall(model: &mut Model) -> Id {
        let id = next();
        model
            .walls
            .insert(id, Wall::new(id, [0.0, 0.0], [4.0, 0.0]));
        id
    }

    fn item(way: Way) -> Attached {
        Attached {
            id: next(),
            way,
            solid: "x".into(),
            volume: 1.0,
            cutter: None,
            size: None,
        }
    }

    #[test]
    fn a_wall_takes_a_solid_and_gives_it_back() {
        let mut model = Model::default();
        let id = wall(&mut model);
        let added = item(Way::Add);
        let edit = SolidsEdit::AttachSolids {
            items: vec![AttachTo {
                object: id,
                solid: added.clone(),
            }],
        };
        apply(&mut model, &edit).unwrap();
        assert_eq!(model.walls[&id].solids.items, vec![added.clone()]);
        let back = SolidsEdit::ExtractSolids {
            objects: vec![id],
            which: Some(vec![added.id]),
        };
        apply(&mut model, &back).unwrap();
        assert!(model.walls[&id].solids.is_empty());
    }

    #[test]
    fn nothing_is_taken_out_that_is_not_there() {
        let mut model = Model::default();
        let id = wall(&mut model);
        let back = SolidsEdit::ExtractSolids {
            objects: vec![id],
            which: None,
        };
        assert!(apply(&mut model, &back).is_err());
    }

    #[test]
    fn two_objects_cannot_cut_each_other() {
        let mut model = Model::default();
        let (a, b) = (wall(&mut model), wall(&mut model));
        let cut = |object, cutter| {
            let mut solid = item(Way::Interfere);
            solid.cutter = Some(cutter);
            SolidsEdit::AttachSolids {
                items: vec![AttachTo { object, solid }],
            }
        };
        apply(&mut model, &cut(a, b)).unwrap();
        assert!(apply(&mut model, &cut(b, a)).is_err());
        assert!(apply(&mut model, &cut(a, a)).is_err());
    }

    #[test]
    fn a_cutter_that_moves_changes_every_cut() {
        let mut model = Model::default();
        let (a, b, cutter) = (wall(&mut model), wall(&mut model), next());
        for object in [a, b] {
            let mut solid = item(Way::Interfere);
            solid.cutter = Some(cutter);
            let items = vec![AttachTo { object, solid }];
            apply(&mut model, &SolidsEdit::AttachSolids { items }).unwrap();
        }
        let refresh = SolidsEdit::RefreshCutter {
            cutter,
            solid: "moved".into(),
            volume: 2.0,
        };
        apply(&mut model, &refresh).unwrap();
        assert_eq!(cut_by(&model, cutter).len(), 2);
        assert!(
            model.walls[&a]
                .solids
                .items
                .iter()
                .all(|i| i.solid == "moved" && i.volume == 2.0)
        );
    }

    #[test]
    fn only_a_wall_takes_a_solid_as_its_shape() {
        let mut model = Model::default();
        let id = next();
        let mut base = item(Way::Base);
        base.size = Some([4.0, 2.7]);
        let edit = SolidsEdit::AttachSolids {
            items: vec![AttachTo {
                object: id,
                solid: base,
            }],
        };
        assert!(apply(&mut model, &edit).is_err());
    }

    #[test]
    fn records_with_solids_have_the_one_version_of_everything_new() {
        let mut model = Model::default();
        let id = wall(&mut model);
        let edit = SolidsEdit::AttachSolids {
            items: vec![AttachTo {
                object: id,
                solid: item(Way::Add),
            }],
        };
        apply(&mut model, &edit).unwrap();
        model.set_versions();
        assert_eq!(model.walls[&id].version, crate::model::VERSION_OF_LOOKS);
        assert!(!too_new(crate::model::VERSION, crate::model::VERSION));
        assert!(too_new(crate::model::VERSION + 1, crate::model::VERSION));
        let back = SolidsEdit::ExtractSolids {
            objects: vec![id],
            which: None,
        };
        apply(&mut model, &back).unwrap();
        model.set_versions();
        assert_eq!(model.walls[&id].version, 1);
    }

    #[test]
    fn the_volume_shown_is_the_measured_one() {
        let mut all = Attachments::default();
        assert_eq!(all.volume(3.0, None), 3.0);
        let mut base = item(Way::Base);
        base.volume = 2.0;
        all.items.push(base);
        assert_eq!(all.volume(3.0, Some([2.0, 0.5])), 2.0);
        all.measured = Some(1.5);
        assert_eq!(all.volume(3.0, None), 1.5);
    }
}
