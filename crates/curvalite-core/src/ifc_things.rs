//! The objects of an IFC file that stand on their own: slabs, roofs, columns, beams, stairs, railings and curtain
//! walls. Each is the OPO object that Curva Lite makes its shape from, at its place. OPO's writer takes only such an
//! object, turned about the vertical and moved, so what Curva Lite does to a shape afterwards is not in the file.

use std::collections::{BTreeMap, BTreeSet};

use crate::fields::ObjectValues;
use crate::ifc_export::{Storeys, info_of};
use crate::model::Id;
use crate::opo_ifc::{IfcThing, Made};
use crate::profile::MemberKind;
use crate::rebuild::Frame;
use crate::session::Session;

/// What an object is, for the message.
pub(crate) const KINDS: [&str; 7] = [
    "slab",
    "roof",
    "column",
    "beam",
    "stair",
    "railing",
    "curtain wall",
];

/// What an object brings with it, apart from its shape.
pub(crate) struct Record<'a> {
    pub(crate) id: Id,
    pub(crate) kind: &'static str,
    pub(crate) name: &'a str,
    pub(crate) description: &'a str,
    pub(crate) tag: &'a str,
    pub(crate) elevation: f64,
}

/// The objects for a file, and what stays out of it.
#[derive(Default)]
pub(crate) struct Gathered<'a> {
    pub(crate) things: Vec<IfcThing<'a>>,
    /// The kind and the id of each of them.
    pub(crate) owners: Vec<(&'static str, Id)>,
    /// How many objects of a kind stay out, by kind and reason.
    pub(crate) left: BTreeMap<(&'static str, String), usize>,
    /// Objects with own fields, which the writer takes none of.
    pub(crate) with_fields: BTreeSet<Id>,
    /// Objects with solids added or taken away, or a coating, which are written without them.
    pub(crate) with_extras: BTreeSet<Id>,
    /// Objects that others cut in the model, which are written whole.
    pub(crate) uncut: BTreeSet<Id>,
}

impl<'a> Gathered<'a> {
    pub(crate) fn leave(&mut self, kind: &'static str, why: impl Into<String>) {
        *self.left.entry((kind, why.into())).or_default() += 1;
    }

    /// Note what of an object the writer cannot take.
    pub(crate) fn note(&mut self, id: Id, fields: &ObjectValues, extras: bool) {
        if !fields.is_empty() {
            self.with_fields.insert(id);
        }
        if extras {
            self.with_extras.insert(id);
        }
    }

    /// Put an object in the file, once for each shape that it is made of. It stays out when the writer cannot place it.
    fn put(
        &mut self,
        storeys: &Storeys,
        record: &Record<'_>,
        frame: &Frame,
        scale: f64,
        shapes: Vec<Made<'a>>,
    ) {
        let Some(storey) = storeys.index_of(record.elevation) else {
            return self.leave(record.kind, "on another level than the one of the file");
        };
        if frame.axes.is_some() {
            return self.leave(record.kind, "it leans, and OPO's writer only turns a shape");
        }
        if (scale - 1.0).abs() > 1e-9 {
            return self.leave(record.kind, "it is not of the size of its style");
        }
        for (n, made) in shapes.into_iter().enumerate() {
            let mut info = info_of(record.name, record.description, record.tag, record.id);
            if n > 0 {
                info.key = Some(format!("{}/{n}", record.id));
            }
            self.things.push(IfcThing {
                made,
                at: [frame.origin[0], frame.origin[1]],
                rotation: frame.x_axis[1].atan2(frame.x_axis[0]).to_degrees(),
                height: frame.origin[2] - storeys.elevation(storey),
                storey,
                info,
            });
            self.owners.push((record.kind, record.id));
        }
    }
}

/// Every object of the wanted ones that stands on its own.
pub(crate) fn gather<'a>(
    session: &'a Session,
    storeys: &Storeys,
    wanted: &impl Fn(&Id) -> bool,
) -> Gathered<'a> {
    let mut all = Gathered::default();
    slabs(session, storeys, wanted, &mut all);
    roofs(session, storeys, wanted, &mut all);
    members(session, storeys, wanted, &mut all);
    stairs(session, storeys, wanted, &mut all);
    railings(session, storeys, wanted, &mut all);
    curtain_walls(session, storeys, wanted, &mut all);
    all
}

const NOT_MADE: &str = "its shape cannot be made";

fn slabs<'a>(
    session: &'a Session,
    storeys: &Storeys,
    wanted: &impl Fn(&Id) -> bool,
    all: &mut Gathered<'a>,
) {
    for (id, slab) in session.model().slabs.iter().filter(|(id, _)| wanted(id)) {
        let built = session.built().slabs.get(id);
        let Some(built) = built.filter(|b| b.shape.is_ok()) else {
            all.leave("slab", NOT_MADE);
            continue;
        };
        let s = &slab.settings;
        all.note(*id, &slab.fields, !slab.solids.is_empty());
        if built.shape.as_ref().as_ref().is_ok_and(|s| s.is_cut) {
            all.uncut.insert(*id);
        }
        let record = Record {
            id: *id,
            kind: "slab",
            name: &s.name,
            description: &s.description,
            tag: &s.tag,
            elevation: s.elevation,
        };
        let pieces = built.plan.pieces.iter();
        let pieces = pieces.map(|p| Made::Slab(&built.plan, p)).collect();
        all.put(storeys, &record, &built.frame, built.scale, pieces);
    }
}

fn roofs<'a>(
    session: &'a Session,
    storeys: &Storeys,
    wanted: &impl Fn(&Id) -> bool,
    all: &mut Gathered<'a>,
) {
    for (id, roof) in session.model().roofs.iter().filter(|(id, _)| wanted(id)) {
        let built = session.built().roofs.get(id);
        let Some(built) = built.filter(|b| b.shape.is_ok()) else {
            all.leave("roof", NOT_MADE);
            continue;
        };
        let s = &roof.settings;
        all.note(*id, &roof.fields, !roof.solids.is_empty());
        let record = Record {
            id: *id,
            kind: "roof",
            name: &s.name,
            description: &s.description,
            tag: &s.tag,
            elevation: s.elevation,
        };
        let made = vec![Made::Roof(&built.plan)];
        all.put(storeys, &record, &built.frame, built.scale, made);
    }
}

fn members<'a>(
    session: &'a Session,
    storeys: &Storeys,
    wanted: &impl Fn(&Id) -> bool,
    all: &mut Gathered<'a>,
) {
    for (id, member) in session.model().members.iter().filter(|(id, _)| wanted(id)) {
        let kind = match member.kind {
            MemberKind::Column => "column",
            MemberKind::Beam => "beam",
        };
        if member.style.grasshopper.is_some() {
            all.leave(
                kind,
                "made from a Grasshopper file, which OPO's writer cannot take",
            );
            continue;
        }
        let built = session.built().members.get(id);
        let Some(built) = built.filter(|b| b.shape.is_ok()) else {
            all.leave(kind, NOT_MADE);
            continue;
        };
        if built.plan.own.is_some() {
            all.leave(
                kind,
                "its profile is one of the file, which OPO does not have",
            );
            continue;
        }
        if built.plan.mirrored {
            all.leave(
                kind,
                "its profile is mirrored, and OPO's writer only turns a shape",
            );
            continue;
        }
        let s = &member.settings;
        let extras = !member.solids.is_empty() || built.plan.coating.is_some();
        all.note(*id, &member.fields, extras);
        let record = Record {
            id: *id,
            kind,
            name: &s.name,
            description: &s.description,
            tag: &s.tag,
            elevation: s.elevation,
        };
        let made = vec![Made::Member(&built.plan)];
        all.put(storeys, &record, &built.frame, built.scale, made);
    }
}

fn stairs<'a>(
    session: &'a Session,
    storeys: &Storeys,
    wanted: &impl Fn(&Id) -> bool,
    all: &mut Gathered<'a>,
) {
    for (id, stair) in session.model().stairs.iter().filter(|(id, _)| wanted(id)) {
        let built = session.built().stairs.get(id);
        let made = built.filter(|b| b.shape.is_ok());
        let Some((built, Ok(plan))) = made.map(|b| (b, &b.plan)) else {
            all.leave("stair", NOT_MADE);
            continue;
        };
        let s = &stair.settings;
        all.note(*id, &stair.fields, !stair.solids.is_empty());
        let record = Record {
            id: *id,
            kind: "stair",
            name: &s.name,
            description: &s.description,
            tag: &s.tag,
            elevation: s.elevation,
        };
        let made = vec![Made::Stair(plan)];
        all.put(storeys, &record, &built.frame, built.scale, made);
    }
}

fn railings<'a>(
    session: &'a Session,
    storeys: &Storeys,
    wanted: &impl Fn(&Id) -> bool,
    all: &mut Gathered<'a>,
) {
    for (id, railing) in session.model().railings.iter().filter(|(id, _)| wanted(id)) {
        let built = session.built().railings.get(id);
        let made = built.filter(|b| b.shape.is_ok());
        let Some((built, Ok(plan))) = made.map(|b| (b, &b.plan)) else {
            all.leave("railing", NOT_MADE);
            continue;
        };
        let s = &railing.settings;
        all.note(*id, &railing.fields, !railing.solids.is_empty());
        let record = Record {
            id: *id,
            kind: "railing",
            name: &s.name,
            description: &s.description,
            tag: &s.tag,
            elevation: s.elevation,
        };
        let made = vec![Made::Railing(plan)];
        all.put(storeys, &record, &built.frame, built.scale, made);
    }
}

fn curtain_walls<'a>(
    session: &'a Session,
    storeys: &Storeys,
    wanted: &impl Fn(&Id) -> bool,
    all: &mut Gathered<'a>,
) {
    let walls = session.model().curtain_walls.iter();
    for (id, wall) in walls.filter(|(id, _)| wanted(id)) {
        let built = session.built().curtain_walls.get(id);
        let Some(built) = built.filter(|b| b.shape.is_ok()) else {
            all.leave("curtain wall", NOT_MADE);
            continue;
        };
        // Parts, corners and cells of its own are made after OPO, which the writer does not see.
        let changed = built.plan.style.split.is_some()
            || built.plan.neighbours.iter().any(Option::is_some)
            || !wall.cell_materials.is_empty();
        if changed {
            all.leave(
                "curtain wall",
                "with parts, a shared corner or cells of its own, which OPO's writer cannot take",
            );
            continue;
        }
        let s = &wall.settings;
        all.note(*id, &wall.fields, !wall.solids.is_empty());
        let record = Record {
            id: *id,
            kind: "curtain wall",
            name: &s.name,
            description: &s.description,
            tag: &s.tag,
            elevation: s.elevation,
        };
        let made = vec![Made::CurtainWall(&built.plan)];
        all.put(storeys, &record, &built.frame, built.scale, made);
    }
}
