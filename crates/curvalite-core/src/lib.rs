//! The building rules and calculations of Curva Lite: walls that join, doors that cut their
//! openings, slabs, columns, beams, stairs, railings, curtain walls, spaces and tags, and the edits that change them.
//! It knows nothing about Rhino.
//!
//! All lengths are metres and all angles are degrees. A [`Session`] holds one model. Give it
//! [`Edit`]s and it returns the objects that changed, with the solids to draw.

mod apply;
pub mod area;
pub mod cleanup;
pub mod curtain_wall;
mod curtain_wall_corner;
pub mod curtain_wall_view;
mod cut;
pub mod door;
pub mod drawing;
pub mod edit;
mod error;
mod follow;
pub mod hosting;
mod joints;
pub mod label;
mod layers;
pub mod level_view;
pub mod levels;
pub mod member;
pub mod member_view;
pub mod model;
pub mod opo;
pub mod opo_curtain_wall;
pub mod opo_profile;
pub mod opo_railing;
pub mod opo_stair;
pub mod opo_window;
mod order;
pub mod placeholder;
pub mod plan;
pub mod preview;
pub mod profile;
pub mod railing;
mod railing_path;
pub mod railing_view;
pub mod rebuild;
pub mod room;
pub mod rules;
pub mod saved;
pub mod section;
pub mod session;
pub mod slab;
pub mod slab_view;
pub mod space;
mod space_room;
pub mod space_view;
pub mod stair;
mod stair_layout;
pub mod stair_view;
pub mod styles;
pub mod tag;
mod tag_follow;
mod tag_values;
pub mod tag_view;
mod tidy;
pub mod transform;
mod wall_view;
pub mod window;

pub use curtain_wall::{CurtainWall, CurtainWallSettings};
pub use drawing::{Drawing, DrawingEdit, DrawingSettings};
pub use edit::Edit;
pub use error::{Error, Result};
pub use levels::{LevelEdit, LevelList};
pub use member::{Member, MemberSettings};
pub use model::{Door, DoorSettings, Id, Model, Wall, WallSettings};
pub use railing::{Railing, RailingSettings};
pub use section::{Section, SectionSettings};
pub use session::{Changes, Preview, Session};
pub use slab::{Slab, SlabSettings};
pub use space::{Space, SpaceSettings};
pub use stair::{Stair, StairSettings};
pub use tag::{Tag, TagSettings};
pub use transform::Transform;
