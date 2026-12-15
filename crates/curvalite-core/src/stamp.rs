//! A short text that is another one when the data it was made from changes, to see whether a drawing is up to date.

use serde::Serialize;
use serde_json::Value as Json;

/// A short text for a lot of data, the same on every computer (64 bit FNV-1a). Rust's own hashes
/// can differ between its versions, and this is saved in files.
pub(crate) struct Stamp(u64);

impl Stamp {
    pub(crate) fn new() -> Stamp {
        Stamp(0xcbf2_9ce4_8422_2325)
    }

    pub(crate) fn add(&mut self, data: &impl Serialize) {
        let mut value = serde_json::to_value(data).unwrap_or_default();
        rounded(&mut value);
        for byte in value.to_string().bytes() {
            self.0 = (self.0 ^ u64::from(byte)).wrapping_mul(0x0100_0000_01b3);
        }
    }

    pub(crate) fn text(&self) -> String {
        format!("{:016x}", self.0)
    }
}

/// Lengths to a thousandth of a millimetre, so that another way of calculating is no change. The shift keeps sizes
/// such as 1/16 inch away from the place where rounding turns.
fn rounded(value: &mut Json) {
    match value {
        Json::Number(n) => {
            if let Some(v) = n.as_f64() {
                #[allow(clippy::cast_possible_truncation)]
                let whole = (v * 1e6 + 0.1234).round() as i64;
                *value = whole.into();
            }
        }
        Json::Array(all) => all.iter_mut().for_each(rounded),
        Json::Object(all) => all.values_mut().for_each(rounded),
        _ => {}
    }
}
