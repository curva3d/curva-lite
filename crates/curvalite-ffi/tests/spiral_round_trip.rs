//! A spiral stair must have the same shape before it is saved and after the file is opened. The Rhino block name
//! is made from that shape, so a difference here makes a block name that does not match after reopening.

use curvalite::answer;
use serde_json::{Value, json};

fn ask(request: &Value) -> Value {
    serde_json::from_str(&answer(request.to_string().as_bytes())).unwrap()
}

fn ok(request: &Value) -> Value {
    let a = ask(request);
    assert!(a.get("error").is_none(), "{a}");
    a["ok"].clone()
}

fn open() -> Value {
    let objects = concat!(env!("CARGO_MANIFEST_DIR"), "/../../opo");
    ok(&json!({"do": "open", "objects": objects}))
}

const STAIR: &str = "00000000-0000-4000-8000-0000000000c1";

#[test]
fn a_spiral_stair_has_the_same_shape_after_saving_and_opening() {
    let s = open();
    ok(&json!({"do": "apply", "session": s, "edits": [
        {"do": "add_stair", "id": STAIR, "start": [0.0, 0.0, 0.0], "turns": [[1.0, 0.0]],
         "settings": {"radius": 1.0}}
    ]}));
    let before = ok(&json!({"do": "shapes", "session": s, "ids": [STAIR]}));
    let saved = ok(&json!({"do": "save", "session": s}));

    let again = open();
    ok(&json!({"do": "load", "session": again, "file": saved}));
    let after = ok(&json!({"do": "shapes", "session": again, "ids": [STAIR]}));

    let a = &before["stairs"][0];
    let b = &after["stairs"][0];
    assert!(
        a.is_object(),
        "no stair in the shapes before saving: {before}"
    );
    assert!(
        b.is_object(),
        "no stair in the shapes after opening: {after}"
    );
    let mut differ: Vec<String> = Vec::new();
    for key in a
        .as_object()
        .unwrap()
        .keys()
        .chain(b.as_object().unwrap().keys())
    {
        if a[key] != b[key] {
            differ.push(key.clone());
        }
    }
    differ.sort();
    differ.dedup();
    assert!(
        differ.is_empty(),
        "keys that differ after opening: {differ:?}"
    );
}
