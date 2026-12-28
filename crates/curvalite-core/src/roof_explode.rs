//! Exploding a roof into roof slabs: one sloped slab for each face of a roof made from surfaces (VisualARQ's
//! "Explode to roof slabs"). In VisualARQ 3.2 the roof is removed and the slabs take its place; the public help says
//! the roof is kept, and the program wins. A roof over a rectangle waits on OPO, which does not give its faces.

use crate::model::{Id, Model};
use crate::slab::{Outline, SlabSettings};
use crate::styles::{self, SlabStyle};
use crate::{Error, Result};

/// Make one slab for each face of the roof. Their ids come from the roof and the number of the face, so that exploding
/// the same roof again gives the same slabs. The slabs take a slab style of the roof's name, made from its layers when the
/// file has none.
pub(crate) fn explode(model: &mut Model, id: Id) -> Result<()> {
    let roof = model
        .roofs
        .get(&id)
        .ok_or_else(|| Error::new(crate::roof::NO_ROOF))?
        .clone();
    if !roof.is_composite() {
        return Err(Error::new(
            "Only a roof made from surfaces explodes for now. A roof over a rectangle waits on OPO.",
        ));
    }
    let name = roof.settings.style.clone();
    if !model.slab_styles.iter().any(|s| s.name == name) {
        let style = SlabStyle {
            name: name.clone(),
            layers: roof.style.layers.clone(),
            edge: crate::slab_slope::EdgeCut::Plumb,
            attributes: roof.style.attributes.clone(),
            grasshopper: None,
        };
        styles::add(&mut model.slab_styles, &style)?;
    }
    let settings = SlabSettings {
        style: name,
        alignment: roof.settings.alignment,
        ..SlabSettings::default()
    };
    for (number, face) in roof.faces.iter().enumerate() {
        let slab = Id::new_v5(&id, format!("face {number}").as_bytes());
        crate::slab::add(
            model,
            slab,
            &Outline::Sloped {
                rings: vec![face.clone()],
            },
            &settings,
        )?;
    }
    // The roof goes with its doors and tags, as when it is deleted; the slabs stay in its place.
    crate::apply::delete(model, &[id]);
    Ok(())
}
