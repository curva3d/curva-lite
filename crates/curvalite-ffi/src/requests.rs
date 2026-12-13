//! The requests C# can make, and their answers.

use std::collections::HashMap;
use std::path::PathBuf;
use std::sync::{Arc, LazyLock, Mutex, MutexGuard, PoisonError};

use curvalite_core::model::DoorKind;
use curvalite_core::{
    Door, DoorSettings, Edit, Error, Id, Result, Session, Wall, WallSettings, styles,
};
use serde::{Deserialize, Serialize};
use serde_json::{Value as Json, json};

/// A request, by what it does.
#[derive(Debug, Deserialize)]
#[serde(tag = "do", rename_all = "snake_case", deny_unknown_fields)]
enum Request {
    /// Start an empty model for a Rhino document. Answers its session number.
    Open {
        /// The `opo` folder that ships with the plug-in.
        objects: PathBuf,
    },
    /// Forget a model.
    Close { session: u64 },
    /// Replace the whole model with saved objects.
    Load {
        session: u64,
        walls: Vec<Wall>,
        doors: Vec<Door>,
    },
    /// Every saved object.
    Save { session: u64 },
    /// Change the model.
    Apply { session: u64, edits: Vec<Edit> },
    /// Lines to draw for a change that is not made.
    Preview { session: u64, edits: Vec<Edit> },
    /// Objects with their full shapes.
    Shapes { session: u64, ids: Vec<Id> },
    /// The wall a door would snap into.
    FindWall {
        session: u64,
        point: [f64; 3],
        #[serde(default)]
        settings: DoorSettings,
        #[serde(default)]
        snap: Option<f64>,
    },
    /// The materials that solids name.
    Materials { session: u64 },
    /// The starting settings of walls, doors and openings.
    Defaults,
}

type Shared = Arc<Mutex<Session>>;

/// The open models. C# holds a number instead of a pointer, so a wrong one is only an error.
#[derive(Default)]
struct Sessions {
    last: u64,
    open: HashMap<u64, Shared>,
}

static SESSIONS: LazyLock<Mutex<Sessions>> = LazyLock::new(Mutex::default);

/// A session is replaced only when an edit has succeeded, so it is sound even after a panic.
fn lock<T>(mutex: &Mutex<T>) -> MutexGuard<'_, T> {
    mutex.lock().unwrap_or_else(PoisonError::into_inner)
}

fn find(session: u64) -> Result<Shared> {
    lock(&SESSIONS)
        .open
        .get(&session)
        .cloned()
        .ok_or_else(|| Error::new("This document is not open in Curva Lite."))
}

/// Answer a JSON request with JSON text.
pub fn answer(request: &[u8]) -> String {
    let made = serde_json::from_slice(request)
        .map_err(|e| Error::new(format!("Curva Lite could not read a request: {e}.")))
        .and_then(handle);
    match made {
        Ok(text) => format!(r#"{{"ok":{text}}}"#),
        Err(e) => failure(&e.0),
    }
}

/// The answer that reports an error.
pub fn failure(message: &str) -> String {
    json!({ "error": message }).to_string()
}

fn text(value: &impl Serialize) -> Result<String> {
    serde_json::to_string(value)
        .map_err(|e| Error::new(format!("Curva Lite could not write its answer: {e}.")))
}

fn handle(request: Request) -> Result<String> {
    match request {
        Request::Open { objects } => {
            let session = Session::open(&objects)?;
            let mut all = lock(&SESSIONS);
            all.last += 1;
            let number = all.last;
            all.open.insert(number, Arc::new(Mutex::new(session)));
            text(&number)
        }
        Request::Close { session } => {
            lock(&SESSIONS).open.remove(&session);
            text(&Json::Null)
        }
        Request::Load {
            session,
            walls,
            doors,
        } => text(&lock(&*find(session)?).load(walls, doors)?),
        Request::Save { session } => {
            let shared = find(session)?;
            let session = lock(&shared);
            let model = session.model();
            let walls: Vec<&Wall> = model.walls.values().collect();
            let doors: Vec<&Door> = model.doors.values().collect();
            text(&json!({ "walls": walls, "doors": doors }))
        }
        Request::Apply { session, edits } => text(&lock(&*find(session)?).apply(&edits)?),
        Request::Preview { session, edits } => text(&lock(&*find(session)?).preview(&edits)?),
        Request::Shapes { session, ids } => text(&lock(&*find(session)?).shapes(&ids)?),
        Request::FindWall {
            session,
            point,
            settings,
            snap,
        } => text(&lock(&*find(session)?).find_wall(point, &settings, snap)),
        Request::Materials { session } => text(&lock(&*find(session)?).materials()),
        Request::Defaults => defaults(),
    }
}

/// The starting settings, with the values that "automatic" and "from the style" stand for.
fn defaults() -> Result<String> {
    let wall = WallSettings::default();
    let style = styles::wall_style(&wall.style)?;
    let mut opening = json!(DoorKind::Opening.starting_settings());
    DoorKind::Opening.strip(&mut opening);
    text(&json!({
        "wall": wall,
        "door": DoorKind::Door.starting_settings(),
        "opening": opening,
        "wall_style": {
            "name": style.name,
            "height": style.height,
            "thickness": style.thickness(),
            "cleanup_radius": style.thickness() / 2.0,
        },
    }))
}
