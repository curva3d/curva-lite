//! Flip: the start of an object becomes its end, and its inside its outside.

use crate::model::{Alignment, DoorKind, End, Id, Model};
use crate::profile::MemberKind;
use crate::{Error, Result, rules};

fn other(alignment: Alignment) -> Alignment {
    match alignment {
        Alignment::Left => Alignment::Right,
        Alignment::Centre => Alignment::Centre,
        Alignment::Right => Alignment::Left,
    }
}

fn other_end(end: End) -> End {
    match end {
        End::Start => End::End,
        End::End => End::Start,
    }
}

/// Flip each object. A wall stays where it is, with its layers the other way round, and the doors in it stay too.
pub(crate) fn apply(model: &mut Model, ids: &[Id]) -> Result<()> {
    if ids.is_empty() {
        return Err(Error::new("Select objects to flip."));
    }
    for id in ids {
        if model.walls.contains_key(id) {
            wall(model, *id);
        } else if let Some(w) = model.curtain_walls.get_mut(id) {
            std::mem::swap(&mut w.start, &mut w.end);
            w.settings.alignment = other(w.settings.alignment);
            w.settings.alignment_offset = -w.settings.alignment_offset;
        } else if let Some(r) = model.railings.get_mut(id) {
            r.path.reverse();
            r.settings.alignment = other(r.settings.alignment);
            r.settings.alignment_offset = -r.settings.alignment_offset;
        } else if let Some(m) = model.members.get_mut(id) {
            beam(m)?;
        } else if let Some(d) = model.doors.get_mut(id) {
            if d.kind == DoorKind::Opening {
                return Err(Error::new("An opening has no side to flip."));
            }
            // Half round in its place: the leaf goes to the other side and the hinges to the other end.
            d.settings.opens_to = rules::other_side(d.settings.opens_to);
            d.settings.hinge = other_end(d.settings.hinge);
        } else {
            return Err(Error::new(
                "Only walls, curtain walls, beams, railings, doors and windows can be flipped.",
            ));
        }
    }
    Ok(())
}

fn beam(m: &mut crate::member::Member) -> Result<()> {
    let (Some(_), MemberKind::Beam) = (m.end, m.kind) else {
        return Err(Error::new("A column has no direction to flip."));
    };
    let [a, b] = m.ends();
    m.start = [b[0], b[1]];
    m.end = Some([a[0], a[1]]);
    m.rise = -m.rise;
    m.settings.alignment = m.settings.alignment.mirrored();
    m.settings.horizontal_offset = -m.settings.horizontal_offset;
    m.settings.rotation = -m.settings.rotation;
    Ok(())
}

fn wall(model: &mut Model, id: Id) {
    let Some(w) = model.walls.get_mut(&id) else {
        return;
    };
    let length = w.length();
    std::mem::swap(&mut w.start, &mut w.end);
    w.settings.alignment = other(w.settings.alignment);
    w.settings.alignment_offset = -w.settings.alignment_offset;
    // The doors stay where they are: they are measured from the other end now, and a wall that runs the other way
    // sees them turned round.
    for door in model.doors.values_mut() {
        if let Some(host) = door.host.as_mut().filter(|h| h.wall == id) {
            host.at = length - host.at;
            rules::turn_door(&mut door.settings);
        }
    }
}
