//! A part of an OPO object with another body. OPO's `Part` cannot be built with a struct literal or copied
//! with `..`, so the body is changed through this instead.

use opo_engine::{Body, Part};

pub(crate) trait PartBody {
    /// The same part with `body` in place of its own solid or face: its material, name and category stay.
    fn with_body(self, body: Body) -> Part;
}

impl PartBody for Part {
    fn with_body(self, body: Body) -> Part {
        let mut part = Part::new(body);
        if let Some(material) = self.material {
            part = part.with_material(material);
        }
        if let Some(name) = self.part {
            part = part.with_part(name);
        }
        if let Some(category) = self.category {
            part = part.with_category(category);
        }
        part
    }
}
