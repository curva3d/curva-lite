//! The C interface that Curva Lite's Rhino layer calls. Requests and answers are JSON; see
//! `docs/architecture.md` for their shapes.

mod c_interface;
mod requests;
mod styles_requests;

pub use c_interface::{CurvaliteText, curvalite_call, curvalite_free};
pub use requests::answer;
