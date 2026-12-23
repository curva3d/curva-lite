//! Whether what lies in a slab or a roof fits there. An opening may reach over an edge, a hip or a ridge: only what is on its
//! slab or plane is cut. A door or window has parts of its own, which would stick out, so it has to fit as a whole.

use std::collections::BTreeMap;

use crate::area::{self, Area, SMALLEST};
use crate::model::{Door, DoorKind, Id, Model};
use crate::slab::Slab;
use crate::{Error, Result, Roof};

/// What lies in a slab or a roof before an edit, and what those slabs and roofs were.
pub(crate) struct Lying {
    doors: BTreeMap<Id, Door>,
    slabs: BTreeMap<Id, Slab>,
    roofs: BTreeMap<Id, Roof>,
}

pub(crate) fn lying(model: &Model) -> Lying {
    let mut all = Lying {
        doors: BTreeMap::new(),
        slabs: BTreeMap::new(),
        roofs: BTreeMap::new(),
    };
    for door in model.doors.values().filter(|d| is_lying(d)) {
        all.doors.insert(door.id, door.clone());
        if let Some((id, slab)) = door
            .slab
            .as_ref()
            .and_then(|h| Some((h.slab, model.slabs.get(&h.slab)?)))
        {
            all.slabs.entry(id).or_insert_with(|| slab.clone());
        }
        if let Some((id, roof)) = door
            .roof
            .as_ref()
            .and_then(|h| Some((h.roof, model.roofs.get(&h.roof)?)))
        {
            all.roofs.entry(id).or_insert_with(|| roof.clone());
        }
    }
    all
}

impl Lying {
    /// Whether the slab or roof of a door is still there and has another outline or other slopes now.
    fn has_new_host(&self, model: &Model, door: &Door) -> bool {
        let slab = door.slab.as_ref().is_some_and(|h| {
            match (self.slabs.get(&h.slab), model.slabs.get(&h.slab)) {
                (Some(old), Some(new)) => {
                    !old.pieces().eq(new.pieces()) || old.settings.slope != new.settings.slope
                }
                _ => false,
            }
        });
        let roof = door.roof.as_ref().is_some_and(|h| {
            match (self.roofs.get(&h.roof), model.roofs.get(&h.roof)) {
                (Some(old), Some(new)) => old.area != new.area || old.settings != new.settings,
                _ => false,
            }
        });
        slab || roof
    }
}

const NO_FIT_ROOF: &str = "A door or window has to fit on one side of the roof: move it away from the ridge, the hips and the edges, or make it smaller.";
const NO_FIT_SLAB: &str = "A door or window has to fit on the slab: move it away from the edges and the holes, or make it smaller.";

fn is_lying(door: &Door) -> bool {
    door.slab.is_some() || door.roof.is_some()
}

/// Refuse an edit that draws or changes one that does not fit, or that makes its slab or roof so much smaller that it
/// no longer does. One that the edit and its host left alone is not looked at. `moved` says that the edit moves whole
/// objects, which may leave one behind.
pub(crate) fn check(model: &Model, before: &Lying, moved: bool) -> Result<()> {
    // A door or window that was left in the air by its host made smaller.
    for old in before
        .doors
        .values()
        .filter(|d| !moved && d.kind != DoorKind::Opening)
    {
        let now = model.doors.get(&old.id);
        if now.is_some_and(|d| !is_lying(d))
            && before.has_new_host(model, old)
            && now.is_some_and(|d| d.point == old.point)
        {
            return Err(Error::new(if old.roof.is_some() {
                NO_FIT_ROOF
            } else {
                NO_FIT_SLAB
            }));
        }
    }
    let new = model.doors.values().filter(|d| {
        is_lying(d) && (before.doors.get(&d.id) != Some(*d) || before.has_new_host(model, d))
    });
    for door in new {
        let sloped = door.slab.as_ref().and_then(|h| model.slabs.get(&h.slab));
        if door.kind != DoorKind::Opening && sloped.is_some_and(|s| s.settings.slope.is_some()) {
            return Err(Error::new(
                "A sloped slab cannot hold a door or a window yet, only an opening.",
            ));
        }
        let least = SMALLEST * door.scale * door.scale;
        let (whole, cut) = if door.roof.is_some() {
            crate::roof_hole::areas(model, door)
        } else {
            on_its_slab(model, door)
        };
        if cut < least {
            return Err(Error::new(
                "Nothing would be cut here: move it down from the ridge, or further onto the slab or roof.",
            ));
        }
        if door.kind != DoorKind::Opening && whole - cut > least {
            return Err(Error::new(if door.roof.is_some() {
                NO_FIT_ROOF
            } else {
                NO_FIT_SLAB
            }));
        }
    }
    Ok(())
}

/// The area of the hole, and how much of it is on the slab.
fn on_its_slab(model: &Model, door: &Door) -> (f64, f64) {
    let ring = crate::slab_hole::ring(door);
    let whole = area::ring_area(&ring).abs();
    let Some(slab) = door.slab.as_ref().and_then(|h| model.slabs.get(&h.slab)) else {
        return (whole, whole);
    };
    let pieces: Vec<Area> = slab.pieces().cloned().collect();
    let hole = Area {
        boundary: ring,
        holes: Vec::new(),
    };
    let outside = area::minus(&[hole], &pieces, slab.scale).pieces;
    let outside: f64 = outside
        .iter()
        .map(|a| area::ring_area(&a.boundary).abs())
        .sum();
    (whole, whole - outside)
}
