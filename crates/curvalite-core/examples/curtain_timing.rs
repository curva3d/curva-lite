//! Times the making of a curtain wall of 30 by 12 m, the case of the speed tests in Rhino, without Rhino.
//!
//! Run it with `cargo run --release -p curvalite-core --example curtain_timing`. It makes a fresh model each
//! time, and prints the median of the times, which is what the Rhino speed test reports too.

use std::path::Path;
use std::time::{Duration, Instant};

use curvalite_core::{Edit, Id, Session};
use serde_json::json;

const TIMES: usize = 9;

fn make(objects: &Path) -> Duration {
    let mut session = Session::open(objects).unwrap();
    let add = json!({
        "do": "add_curtain_wall", "id": Id::from_u128(1), "start": [0.0, 0.0], "end": [30.0, 0.0],
        "settings": { "height": 12.0 },
    });
    let edit: Edit = serde_json::from_value(add).unwrap();
    let start = Instant::now();
    session.apply(&[edit]).unwrap();
    start.elapsed()
}

fn main() {
    let objects = Path::new(env!("CARGO_MANIFEST_DIR")).join("../../opo");
    make(&objects);
    let mut times: Vec<Duration> = (0..TIMES).map(|_| make(&objects)).collect();
    times.sort();
    println!(
        "making a 30 x 12 m curtain wall: median {:.1} ms, fastest {:.1} ms, slowest {:.1} ms, {TIMES} times",
        times[TIMES / 2].as_secs_f64() * 1000.0,
        times[0].as_secs_f64() * 1000.0,
        times[TIMES - 1].as_secs_f64() * 1000.0,
    );
}
