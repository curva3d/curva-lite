//! What a user sees of furniture, elements and annotations: where the block stands, and the box around it for the
//! live preview. The block itself is drawn by Rhino, from the file.

use serde::Serialize;

use crate::attributes::Looks;
use crate::block_source::BlockSource;
use crate::furniture::Furniture;
use crate::grasshopper::{self, Run};
use crate::preview::Line;
use crate::rebuild::Frame;
use crate::session::{PreviewObject, State};
use crate::styles::Style;

/// A furniture, element or annotation that changed: what to save and what to draw.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct ChangedFurniture {
    /// What to save.
    pub record: Furniture,
    /// Where the base point of its block stands, turned by its rotation.
    pub frame: Frame,
    /// False when the block looks as it did.
    pub shape_changed: bool,
    /// How to run its Grasshopper definition. Rhino makes the shape then, and there are no blocks.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub grasshopper: Option<Run>,
    /// The blocks to draw.
    pub blocks: BlockSource,
    /// How much larger the block is than it was drawn, in x, y and z.
    pub scale: [f64; 3],
    /// The box around it, in the frame. The edges of its outline, for the preview.
    pub lines: Vec<Line>,
    /// The size of its outline, in metres.
    pub size: [f64; 3],
    /// The volume, in cubic metres.
    pub volume: f64,
    /// Its control point: the position.
    pub point: [f64; 3],
    /// How its parts look, where that is not as the object itself says.
    #[serde(skip_serializing_if = "Looks::is_empty")]
    pub looks: Looks,
}

impl Furniture {
    /// Where it stands.
    pub(crate) fn frame(&self) -> Frame {
        // A mirror image has its block flipped inside, so that it still stands upright.
        Frame::upright(self.base_point(), self.directions()[0])
    }

    /// The three scales of the block in its frame. A mirror image has a negative one in y.
    pub(crate) fn frame_scale(&self) -> [f64; 3] {
        let [x, y, z] = self.block_scale();
        [x, if self.mirrored { -y } else { y }, z]
    }

    /// The edges of the box around its outline, in its frame. An annotation has only the rectangle.
    fn box_lines(&self) -> Vec<Line> {
        let [sx, sy, sz] = self.block_scale();
        let [ox, oy, oz] = self.style.origin;
        let low = [ox * sx, oy * sy, oz * sz];
        let flip = if self.mirrored { -1.0 } else { 1.0 };
        let [w, d, h] = self.scaled_size();
        let heights = if self.kind.has_height() {
            vec![low[2], low[2] + h]
        } else {
            vec![low[2]]
        };
        let corner = |i: usize, z: f64| {
            let x = low[0] + if i == 1 || i == 2 { w } else { 0.0 };
            let y = low[1] + if i >= 2 { d } else { 0.0 };
            [x, y * flip, z]
        };
        let mut lines: Vec<Line> = heights
            .iter()
            .map(|z| (0..=4).map(|i| corner(i % 4, *z)).collect())
            .collect();
        if let [bottom, top] = heights[..] {
            lines.extend((0..4).map(|i| vec![corner(i, bottom), corner(i, top)]));
        }
        lines
    }

    /// What it looks like, apart from where it stands: a new definition is needed when this differs.
    fn look(&self) -> (BlockSource, [f64; 3], [f64; 3], Looks) {
        (
            self.style.blocks.clone(),
            self.frame_scale(),
            self.style.origin,
            self.style.looks(),
        )
    }

    /// What to save and draw, after it was `before`.
    pub(crate) fn changed(&self, before: Option<&Furniture>) -> ChangedFurniture {
        ChangedFurniture {
            record: self.clone(),
            frame: self.frame(),
            shape_changed: before.is_none_or(|b| {
                b.look() != self.look()
                    || b.kind != self.kind
                    || grasshopper::run(b) != grasshopper::run(self)
            }),
            grasshopper: grasshopper::run(self),
            blocks: self.style.blocks.clone(),
            scale: self.frame_scale(),
            lines: self.box_lines(),
            size: self.scaled_size(),
            volume: self.volume(),
            point: self.point,
            looks: self.style.looks(),
        }
    }
}

/// The objects that are new or changed.
pub(crate) fn changed_furniture(before: &State, after: &State) -> Vec<ChangedFurniture> {
    let all = after.model.furniture.iter();
    let changed = all.filter(|(id, f)| before.model.furniture.get(id) != Some(*f));
    let out = changed.map(|(id, f)| f.changed(before.model.furniture.get(id)));
    out.collect()
}

/// The box of each object that changes.
pub(crate) fn furniture_preview(before: &State, after: &State) -> Vec<PreviewObject> {
    let object = |f: ChangedFurniture| PreviewObject {
        id: f.record.id,
        frame: f.frame,
        lines: f.lines,
        details: Vec::new(),
        length: None,
        space: None,
        labels: Vec::new(),
    };
    changed_furniture(before, after)
        .into_iter()
        .map(object)
        .collect()
}
