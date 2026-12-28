//! The requests C# can make, and their answers.

use std::collections::{BTreeMap, HashMap};
use std::path::PathBuf;
use std::sync::{Arc, LazyLock, Mutex, MutexGuard, PoisonError};

use crate::styles_requests;
use curvalite_core::curtain_wall::starting_curtain_wall_styles;
use curvalite_core::door_style::starting_door_styles;
use curvalite_core::drawing::Source;
use curvalite_core::elevation_style::starting_elevation_styles;
use curvalite_core::field_view;
use curvalite_core::fields::{FieldKind, FieldValue};
use curvalite_core::guide::starting_guide_styles;
use curvalite_core::guide_follow::PlainObject;
use curvalite_core::level_view::{Band, LevelView, ViewEdit};
use curvalite_core::model::{DoorKind, SHORTEST_WALL};
use curvalite_core::opening_style::starting_opening_styles;
use curvalite_core::placeholder::Format;
use curvalite_core::plan::Point;
use curvalite_core::profile::MemberKind;
use curvalite_core::railing::starting_railing_styles;
use curvalite_core::saved::Saved;
use curvalite_core::space::starting_space_styles;
use curvalite_core::stair::starting_stair_styles;
use curvalite_core::style_list::{
    Named, PlanStyle, SectionViewStyle, StyleEdit, StyleList as NamedList,
};
use curvalite_core::style_transfer::{self, CarriedLayer, CarriedMaterial, Selection};
use curvalite_core::styles::{StyleList, starting_slab_styles, starting_styles};
use curvalite_core::table::{TableList, TableSettings, starting_table_styles};
use curvalite_core::table_export::Written;
use curvalite_core::table_rows::TableView;
use curvalite_core::tag::starting_tag_styles;
use curvalite_core::window::starting_window_styles;
use curvalite_core::{
    CurtainWall, CurtainWallSettings, Door, DoorSettings, Drawing, DrawingEdit, DrawingSettings,
    Edit, Error, Guide, GuideSettings, Id, LevelEdit, LevelList, Member, MemberSettings, Model,
    Railing, RailingSettings, Result, Section, SectionSettings, Session, Slab, SlabSettings, Space,
    SpaceSettings, Stair, StairSettings, Tag, TagSettings, Wall, WallSettings,
};
use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json, json};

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
    /// Replace the whole model with what a file has.
    Load { session: u64, file: Box<Saved> },
    /// Every saved object.
    Save { session: u64 },
    /// Change the model.
    Apply { session: u64, edits: Vec<Edit> },
    /// Lines to draw for a change that is not made.
    Preview { session: u64, edits: Vec<Edit> },
    /// The full shapes and looks after a change that is not made.
    Trial { session: u64, edits: Vec<Edit> },
    /// Lines to draw for objects that are made in a model with only the styles of this one.
    Example { session: u64, edits: Vec<Edit> },
    /// Objects with their full shapes.
    Shapes { session: u64, ids: Vec<Id> },
    /// Another number each time a join or cut that had run out of time has ended after all.
    Late,
    /// Give up every join and cut at once, or no longer. For tests.
    Hurry { on: bool },
    /// Make again what is shown without what was given up. Answers what this changes.
    Renew { session: u64 },
    /// The corners of a roof's outline in the model. Edge n runs from corner n-1 to corner n.
    RoofOutline { session: u64, id: Id },
    /// How numbers in texts are written. Answers what this changes.
    Format { session: u64, format: Format },
    /// The Rhino layer of objects, by id, so that fields limited to layers show where they should in texts. An empty
    /// name forgets one. Answers what this changes.
    ObjectLayers {
        session: u64,
        layers: std::collections::BTreeMap<curvalite_core::model::Id, String>,
    },
    /// Own fields: the fields of the file, and of one object when `id` is given, with the values they show
    /// in the units of the file. `layer` is the Rhino layer of the object; `unit` is how many units are in a metre.
    Fields {
        session: u64,
        #[serde(default)]
        id: Option<Id>,
        #[serde(default)]
        layer: String,
        unit: f64,
    },
    /// What was typed for a field of this kind, as the value to save: in metres, square metres and so on. Empty
    /// text answers `null`. `unit` is how many units of the file are in a metre.
    /// The fields that fit a plain Rhino object on `layer`, with the values it keeps itself, in metres and so on.
    PlainFields {
        session: u64,
        #[serde(default)]
        own: curvalite_core::fields::ObjectValues,
        #[serde(default)]
        layer: String,
        unit: f64,
    },
    FieldValue {
        session: u64,
        kind: FieldKind,
        text: String,
        unit: f64,
    },
    /// The wall a door would snap into.
    InCurtainWall {
        session: u64,
        point: [f64; 3],
        #[serde(default)]
        settings: DoorSettings,
    },
    FindWall {
        session: u64,
        point: [f64; 3],
        #[serde(default)]
        settings: DoorSettings,
        #[serde(default)]
        snap: Option<f64>,
        #[serde(default)]
        seen: Option<Vec<Band>>,
        #[serde(default)]
        hidden: Vec<Id>,
    },
    /// What a floor plan shows besides the solids, cut at this height. `low` and `top` are where the level starts and ends.
    CutLines {
        session: u64,
        z: f64,
        #[serde(default)]
        low: Option<f64>,
        #[serde(default)]
        top: Option<f64>,
    },
    /// The doors, windows and openings that a floor plan cuts at a height of their own.
    OwnCuts {
        session: u64,
        z: f64,
        #[serde(default)]
        low: Option<f64>,
        #[serde(default)]
        top: Option<f64>,
    },
    /// The lines between the layers of walls on an upright plane through a point.
    WallLayers {
        session: u64,
        start: [f64; 2],
        looks: [f64; 2],
    },
    /// The lines of beams and stairs above a cut at this height, up to where the next level starts.
    Overhead {
        session: u64,
        z: f64,
        #[serde(default)]
        top: Option<f64>,
    },
    /// Where walls or beams of the same style join.
    Joints { session: u64 },
    /// The levels of a file, after a change when there is one.
    Levels {
        /// The saved list, or `null` for a file without.
        #[serde(default)]
        saved: Json,
        #[serde(default)]
        edit: Option<LevelEdit>,
        /// How many of the file's units are in a metre.
        unit: f64,
        /// The same for when a list was written that does not say it.
        written: f64,
    },
    /// The names and elevations that the window for several levels would make.
    AddLevelsPlan {
        /// As for `levels`.
        #[serde(default)]
        saved: Json,
        unit: f64,
        written: f64,
        /// What the window says. One id for each level.
        window: Box<curvalite_core::level_add::AddLevels>,
    },
    /// A list of section styles, of plan styles or of section drawing styles, after a change when
    /// there is one.
    DrawingStyles {
        /// Which list.
        of: StylesOf,
        /// The saved list, or `null` for a file without.
        #[serde(default)]
        saved: Json,
        /// The change: `add`, `duplicate`, `change` or `delete`, as in `style_list`.
        #[serde(default)]
        edit: Option<Json>,
    },
    /// What a view shows of the levels, after a change when there is one.
    LevelView {
        /// As for `levels`.
        #[serde(default)]
        saved: Json,
        unit: f64,
        written: f64,
        /// What the view shows now.
        view: LevelView,
        #[serde(default)]
        edit: Option<ViewEdit>,
    },
    /// The section lines by reference, and the reference for a new one.
    Sections { session: u64 },
    /// A plan or section drawing after a change, how to make it and whether it is up to date.
    Drawing {
        session: u64,
        /// As for `levels`.
        #[serde(default)]
        saved: Json,
        unit: f64,
        written: f64,
        /// The saved drawing, or `null` for a new one.
        #[serde(default)]
        drawing: Option<Box<Drawing>>,
        /// How many times larger another unit made it since it was saved.
        #[serde(default = "one")]
        factor: f64,
        #[serde(default)]
        edit: Option<Box<DrawingEdit>>,
        /// All objects that can be drawn, to know what it shows.
        #[serde(default)]
        objects: Option<Vec<Source>>,
        /// Whether it is made from them now.
        #[serde(default)]
        make: bool,
    },
    /// How doors and windows share opening elevations.
    OpeningGroups { session: u64, ids: Vec<Id> },
    /// What follows from the settings and the clicks of a stair that is not finished.
    StairFacts {
        session: u64,
        #[serde(default)]
        settings: Map<String, Json>,
        start: [f64; 3],
        #[serde(default)]
        turns: Vec<Point>,
        #[serde(default)]
        levels: Option<LevelList>,
    },
    /// The materials that solids name.
    Materials { session: u64 },
    /// The profiles and materials for the styles of columns or beams.
    Profiles { session: u64, of: MemberKind },
    /// The outline of the hole that a stair needs, for the command `StairClearanceContour`.
    StairClearance {
        session: u64,
        id: Id,
        free_height: f64,
        slab_thickness: f64,
    },
    /// The steel sections by name that a column or a beam can have.
    SteelSections { session: u64, of: MemberKind },
    /// What a window style can be made of.
    WindowChoices { session: u64 },
    /// What a table shows now, or a new one with these settings would show.
    Table {
        session: u64,
        #[serde(default)]
        id: Option<Id>,
        #[serde(default)]
        settings: Map<String, Json>,
        #[serde(default)]
        view: TableView,
        /// Changes to the styles that are only shown yet, made before a new table.
        #[serde(default)]
        edits: Vec<Edit>,
    },
    /// Write what a table shows now to an Excel or CSV file, by the extension of the path.
    TableExport {
        session: u64,
        id: Id,
        #[serde(default)]
        view: TableView,
        path: PathBuf,
        /// Whether lengths show their unit.
        #[serde(default)]
        units: bool,
        /// Whether areas show theirs.
        #[serde(default)]
        areas: bool,
        /// Whether volumes show theirs.
        #[serde(default)]
        volumes: bool,
        /// Whether angles show theirs.
        #[serde(default)]
        angles: bool,
        /// Whether numbers have a decimal comma.
        #[serde(default)]
        comma: bool,
        /// Whether a CSV file separates its values with a semicolon.
        #[serde(default)]
        semicolon: bool,
    },
    /// Write the walls, doors and windows of one level to an IFC file.
    IfcExport {
        session: u64,
        saved: Json,
        unit: f64,
        written: f64,
        #[serde(default)]
        options: curvalite_core::ifc_export::IfcOptions,
        path: PathBuf,
    },
    /// The guides that a view from aside shows, looking in a level direction. With a `cut`, a
    /// point on the plane of a live section, only what is behind it.
    SeenGuides {
        session: u64,
        looks: Point,
        #[serde(default)]
        cut: Option<[f64; 3]>,
    },
    /// The plain Rhino objects that move with guides: those with a corner on one.
    PlainOnGuides {
        session: u64,
        guides: Vec<Id>,
        objects: Vec<PlainObject>,
        /// Objects that were let go from their guides.
        #[serde(default)]
        free: Vec<Id>,
    },
    /// The label for a new guide: the next free one after `after`, or the first free of 1, 2, 3.
    GuideLabel {
        session: u64,
        #[serde(default)]
        after: Option<String>,
    },
    /// The column and row of the cell of a curtain wall that is nearest to a place.
    CurtainWallCell { session: u64, id: Id, at: [f64; 3] },
    /// The line and height that a curtain wall from an upright rectangle would have. Needs no model.
    CurtainWallFromSurface { corners: Vec<[f64; 3]> },
    /// The starting settings of every kind of object.
    Defaults,
    /// What a file of styles has and what taking from it would do. Fails for a damaged or newer file.
    StylesPlan {
        session: u64,
        text: String,
        #[serde(default)]
        only: Selection,
    },
    /// The text of a file with the chosen styles.
    StylesExport {
        session: u64,
        #[serde(default)]
        only: Selection,
        #[serde(default)]
        layers: Vec<CarriedLayer>,
        #[serde(default)]
        materials: Vec<CarriedMaterial>,
    },
    /// The names of the styles of each kind in the model.
    StylesContents { session: u64 },
    /// The file of the styles that a new file has.
    StylesStarting,
    /// A file made of the saved lists of a Rhino file, by the name of the kind.
    StylesFromLists {
        lists: BTreeMap<String, Option<String>>,
        #[serde(default)]
        layers: Vec<CarriedLayer>,
        #[serde(default)]
        materials: Vec<CarriedMaterial>,
    },
}

fn one() -> f64 {
    1.0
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

fn text_of(value: &impl Serialize) -> Result<String> {
    text(value)
}

fn text(value: &impl Serialize) -> Result<String> {
    serde_json::to_string(value)
        .map_err(|e| Error::new(format!("Curva Lite could not write its answer: {e}.")))
}

fn handle(request: Request) -> Result<String> {
    match request {
        Request::Open { objects } => text(&open(Session::open(&objects)?)),
        Request::Close { session } => text(&close(session)),
        Request::Load { session, file } => {
            text(&lock(&*find(session)?).load_all(&Edit::Restore(file))?)
        }
        Request::Save { session } => save(lock(&*find(session)?).model()),
        Request::Apply { session, edits } => text(&lock(&*find(session)?).apply(&edits)?),
        Request::Preview { session, edits } => text(&lock(&*find(session)?).preview(&edits)?),
        Request::Trial { session, edits } => text(&lock(&*find(session)?).trial(&edits)?),
        Request::Example { session, edits } => text(&lock(&*find(session)?).example(&edits)?),
        Request::Shapes { session, ids } => text(&lock(&*find(session)?).shapes(&ids)?),
        Request::Late => text(&curvalite_core::late_results()),
        Request::Hurry { on } => {
            curvalite_core::hurry(on);
            text(&on)
        }
        Request::Renew { session } => text(&lock(&*find(session)?).renew()?),
        Request::RoofOutline { session, id } => text(&lock(&*find(session)?).roof_outline(id)?),
        Request::Format { session, format } => text(&lock(&*find(session)?).set_format(format)?),
        Request::ObjectLayers { session, layers } => {
            text(&lock(&*find(session)?).set_object_layers(layers)?)
        }
        Request::Fields {
            session,
            id,
            layer,
            unit,
        } => text(&field_answer(&lock(&*find(session)?), id, &layer, unit)?),
        Request::PlainFields {
            session,
            own,
            layer,
            unit,
        } => text(&field_view::plain_lines(
            lock(&*find(session)?).model(),
            &layer,
            &own,
            unit,
        )),
        Request::FieldValue {
            kind,
            text: typed,
            unit,
            session,
        } => {
            find(session)?;
            let value = FieldValue::parse(kind, &typed)?;
            text(&json!(value.map(|v| field_view::to_metres(kind, v, unit))))
        }
        Request::FindWall {
            session,
            point,
            settings,
            snap,
            seen,
            hidden,
        } => text(&lock(&*find(session)?).find_wall(
            point,
            &settings,
            snap,
            seen.as_deref(),
            &hidden,
        )),
        Request::InCurtainWall {
            session,
            point,
            settings,
        } => text(&json!(
            lock(&*find(session)?).in_curtain_wall(point, &settings)
        )),
        Request::CutLines {
            session,
            z,
            low,
            top,
        } => {
            let session = find(session)?;
            let session = lock(&*session);
            text(&session.plan_lines(z, &session.own_cuts(z, low, top)))
        }
        Request::OwnCuts {
            session,
            z,
            low,
            top,
        } => text(&lock(&*find(session)?).own_cuts(z, low, top)),
        Request::Overhead { session, z, top } => text(&lock(&*find(session)?).overhead(z, top)),
        Request::WallLayers {
            session,
            start,
            looks,
        } => text(&lock(&*find(session)?).wall_layers_at(start, looks)),
        Request::Joints { session } => text(&lock(&*find(session)?).joints()),
        Request::Levels {
            saved,
            edit,
            unit,
            written,
        } => levels(&saved, edit.as_ref(), written, unit),
        Request::AddLevelsPlan {
            saved,
            unit,
            written,
            window,
        } => {
            let list = LevelList::read(&saved)?.in_unit(written, unit);
            text(&window.planned(&list)?)
        }
        Request::DrawingStyles { of, saved, edit } => drawing_styles(of, &saved, edit),
        Request::LevelView {
            saved,
            unit,
            written,
            view,
            edit,
        } => level_view(&saved, written, unit, &view, edit.as_ref()),
        Request::Sections { session } => text(&lock(&*find(session)?).model().section_list()),
        Request::Drawing {
            session,
            saved,
            unit,
            written,
            mut drawing,
            factor,
            edit,
            objects,
            make,
        } => {
            let levels = LevelList::read(&saved)?.in_unit(written, unit);
            if let Some(drawing) = &mut drawing {
                drawing.enlarge(factor);
            }
            let drawing = drawing.map(|d| *d);
            let shared = find(session)?;
            let session = lock(&shared);
            text(&session.drawing(&levels, drawing, edit.as_deref(), objects.as_deref(), make)?)
        }
        Request::OpeningGroups { session, ids } => {
            text(&lock(&*find(session)?).opening_groups(&ids))
        }
        Request::StairFacts {
            session,
            settings,
            start,
            turns,
            levels,
        } => {
            let shared = find(session)?;
            let session = lock(&shared);
            let model = session.model();
            text(&model.stair_facts(&settings, start, &turns, levels.as_ref())?)
        }
        Request::Materials { session } => text(&lock(&*find(session)?).materials()),
        Request::Profiles { session, of } => text(&lock(&*find(session)?).profile_choices(of)?),
        Request::StairClearance {
            session,
            id,
            free_height,
            slab_thickness,
        } => text(&lock(&*find(session)?).model().stair_clearance(
            id,
            free_height,
            slab_thickness,
        )?),
        Request::SteelSections { session, of } => {
            find(session)?;
            text(&curvalite_core::steel_sections::sections(of))
        }
        Request::WindowChoices { session } => text(&lock(&*find(session)?).window_choices()),
        Request::Table {
            session,
            id,
            settings,
            view,
            edits,
        } => {
            let shared = find(session)?;
            let session = lock(&shared);
            match id {
                Some(id) => text(&session.table(&id, &view)?),
                None => text(&session.new_table(&settings, &view, &edits)?),
            }
        }
        Request::TableExport {
            session,
            id,
            view,
            path,
            units,
            areas,
            volumes,
            angles,
            comma,
            semicolon,
        } => {
            let written = Written {
                units,
                areas,
                volumes,
                angles,
                comma,
                semicolon,
            };
            lock(&*find(session)?).export_table(&id, &view, &path, written)?;
            text(&Json::Null)
        }
        Request::IfcExport {
            session,
            saved,
            unit,
            written,
            options,
            path,
        } => {
            let levels = LevelList::read(&saved)?.in_unit(written, unit);
            text(&lock(&*find(session)?).export_ifc(&levels, &options, &path)?)
        }
        Request::SeenGuides {
            session,
            looks,
            cut,
        } => text(&lock(&*find(session)?).model().seen_guides(looks, cut)),
        Request::PlainOnGuides {
            session,
            guides,
            objects,
            free,
        } => text(
            &lock(&*find(session)?)
                .model()
                .plain_on_guides(&guides, &objects, &free),
        ),
        Request::GuideLabel { session, after } => text(
            &lock(&*find(session)?)
                .model()
                .next_guide_label(after.as_deref()),
        ),
        Request::CurtainWallCell { session, id, at } => {
            text(&lock(&*find(session)?).curtain_wall_cell(id, at)?)
        }
        Request::CurtainWallFromSurface { corners } => text(
            &curvalite_core::curtain_wall_surface::from_surface(&corners)?,
        ),
        Request::Defaults => defaults(),
        Request::StylesPlan {
            session,
            text,
            only,
        } => text_of(&styles_requests::plan(
            lock(&*find(session)?).model(),
            &text,
            &only,
        )?),
        Request::StylesExport {
            session,
            only,
            layers,
            materials,
        } => text_of(&styles_requests::export(
            lock(&*find(session)?).model(),
            &only,
            &layers,
            &materials,
        )?),
        Request::StylesContents { session } => {
            text_of(&style_transfer::contents(lock(&*find(session)?).model()))
        }
        Request::StylesStarting => text_of(&styles_requests::starting()),
        Request::StylesFromLists {
            lists,
            layers,
            materials,
        } => text_of(&styles_requests::from_lists(&lists, layers, materials)?),
    }
}

/// Keep a session, and give its number.
fn open(session: Session) -> u64 {
    let mut all = lock(&SESSIONS);
    all.last += 1;
    let number = all.last;
    all.open.insert(number, Arc::new(Mutex::new(session)));
    number
}

fn close(session: u64) {
    lock(&SESSIONS).open.remove(&session);
}

/// Every record and style, to save in a file.
fn save(model: &Model) -> Result<String> {
    let walls: Vec<&Wall> = model.walls.values().collect();
    let doors: Vec<&Door> = model.doors.values().collect();
    let sections: Vec<&Section> = model.sections.values().collect();
    let slabs: Vec<&Slab> = model.slabs.values().collect();
    let roofs: Vec<&curvalite_core::Roof> = model.roofs.values().collect();
    let members: Vec<&Member> = model.members.values().collect();
    let stairs: Vec<&Stair> = model.stairs.values().collect();
    let railings: Vec<&Railing> = model.railings.values().collect();
    let curtain_walls: Vec<&CurtainWall> = model.curtain_walls.values().collect();
    let spaces: Vec<&Space> = model.spaces.values().collect();
    let tags: Vec<&Tag> = model.tags.values().collect();
    let guides: Vec<&Guide> = model.guides.values().collect();
    let furniture: Vec<&curvalite_core::Furniture> = model.furniture.values().collect();
    text(&json!({
        "walls": walls,
        "doors": doors,
        "sections": sections,
        "slabs": slabs,
        "roofs": roofs,
        "members": members,
        "stairs": stairs,
        "railings": railings,
        "curtain_walls": curtain_walls,
        "spaces": spaces,
        "tags": tags,
        "guides": guides,
        "furniture": furniture,
        "document_fields": &model.document_fields,
        "styles": StyleList::new(&model.styles),
        "slab_styles": StyleList::new(&model.slab_styles),
        "roof_styles": StyleList::new(&model.roof_styles),
        "column_styles": StyleList::new(&model.column_styles),
        "beam_styles": StyleList::new(&model.beam_styles),
        "window_styles": StyleList::new(&model.window_styles),
        "door_styles": StyleList::new(&model.door_styles),
        "opening_styles": StyleList::new(&model.opening_styles),
        "stair_styles": StyleList::new(&model.stair_styles),
        "railing_styles": StyleList::new(&model.railing_styles),
        "curtain_wall_styles": StyleList::new(&model.curtain_wall_styles),
        "space_styles": StyleList::new(&model.space_styles),
        "tag_styles": StyleList::new(&model.tag_styles),
        "table_styles": StyleList::new(&model.table_styles),
        "guide_styles": StyleList::new(&model.guide_styles),
        "furniture_styles": StyleList::new(&model.furniture_styles),
        "element_styles": StyleList::new(&model.element_styles),
        "annotation_styles": StyleList::new(&model.annotation_styles),
        "opening_elevation_styles": StyleList::new(&model.opening_elevation_styles),
        "own_profile_styles": StyleList::new(&model.own_profile_styles),
        "tables": TableList::new(&model.tables),
    }))
}

/// What a view does with the levels after an edit, and the heights it shows.
fn level_view(
    saved: &Json,
    written: f64,
    unit: f64,
    view: &LevelView,
    edit: Option<&ViewEdit>,
) -> Result<String> {
    let list = LevelList::read(saved)?.in_unit(written, unit);
    let view = edit.map_or(Ok(view.clone()), |e| view.apply(&list, e))?;
    let pieces = list
        .buildings
        .iter()
        .any(|b| b.boundary.is_some())
        .then(|| view.pieces(&list));
    text(&json!({ "bands": view.bands(&list), "pieces": pieces, "view": view }))
}

/// The list to save, and where its levels are.
fn levels(saved: &Json, edit: Option<&LevelEdit>, written: f64, unit: f64) -> Result<String> {
    let mut list = LevelList::read(saved)?.in_unit(written, unit);
    if let Some(edit) = edit {
        list = list.apply(edit)?;
    }
    text(&json!({ "places": list.places(), "note": list.note(), "list": list }))
}

/// The starting settings, and the styles of a new file.
fn defaults() -> Result<String> {
    let starting = |kind: DoorKind| {
        let mut settings = json!(kind.starting_settings());
        kind.strip(&mut settings);
        settings
    };
    // Before it is drawn, its height is that of its level.
    let mut stair = json!(StairSettings::default());
    stair["height"] = Json::Null;
    let mut space = json!(SpaceSettings::default());
    space["height"] = Json::Null;
    text(&json!({
        "wall": WallSettings::default(),
        "door": starting(DoorKind::Door),
        "opening": starting(DoorKind::Opening),
        "window": starting(DoorKind::Window),
        "slab": SlabSettings::default(),
        "roof": curvalite_core::RoofSettings::default(),
        "column": MemberSettings::starting(MemberKind::Column),
        "beam": MemberSettings::starting(MemberKind::Beam),
        "stair": stair,
        "railing": RailingSettings::default(),
        "curtain_wall": CurtainWallSettings::default(),
        "space": space,
        "tag": TagSettings::default(),
        "section": SectionSettings::default(),
        "guide": GuideSettings::default(),
        "furniture": curvalite_core::FurnitureSettings::default(),
        "element": curvalite_core::FurnitureSettings::default(),
        "annotation": curvalite_core::FurnitureSettings::default(),
        "drawing": DrawingSettings::default(),
        "wall_styles": StyleList::new(starting_styles()),
        "slab_styles": StyleList::new(starting_slab_styles()),
        "roof_styles": StyleList::new(curvalite_core::roof_style::starting_roof_styles()),
        "column_styles": StyleList::new(MemberKind::Column.starting_styles()),
        "beam_styles": StyleList::new(MemberKind::Beam.starting_styles()),
        "window_styles": StyleList::new(starting_window_styles()),
        "door_styles": StyleList::new(starting_door_styles()),
        "opening_styles": StyleList::new(starting_opening_styles()),
        "stair_styles": StyleList::new(starting_stair_styles()),
        "railing_styles": StyleList::new(starting_railing_styles()),
        "curtain_wall_styles": StyleList::new(starting_curtain_wall_styles()),
        "space_styles": StyleList::new(starting_space_styles()),
        "tag_styles": StyleList::new(starting_tag_styles()),
        "table": TableSettings::default(),
        "table_styles": StyleList::new(starting_table_styles()),
        "table_list_of_0_1_3": StyleList::new(curvalite_core::table::legacy_table_styles()),
        "guide_styles": StyleList::new(starting_guide_styles()),
        "furniture_styles": StyleList::<curvalite_core::furniture::FurnitureStyle>::new(&[]),
        "element_styles": StyleList::<curvalite_core::furniture::FurnitureStyle>::new(&[]),
        "annotation_styles": StyleList::<curvalite_core::furniture::FurnitureStyle>::new(&[]),
        "opening_elevation_styles": StyleList::new(starting_elevation_styles()),
        "own_profile_styles": StyleList::<curvalite_core::own_profile::OwnProfile>::new(&[]),
        "shortest_wall": SHORTEST_WALL,
    }))
}

/// Which list of styles.
#[derive(Debug, Clone, Copy, Deserialize)]
#[serde(rename_all = "snake_case")]
enum StylesOf {
    /// The styles of section lines.
    Section,
    /// The styles of plan drawings.
    Plan,
    /// The styles of section drawings.
    SectionView,
}

/// A list of styles after a change.
fn drawing_styles(of: StylesOf, saved: &Json, edit: Option<Json>) -> Result<String> {
    fn go<T: Named>(saved: &Json, edit: Option<Json>) -> Result<String> {
        let mut list = NamedList::<T>::read(saved)?;
        if let Some(edit) = edit {
            let edit: StyleEdit<T> = serde_json::from_value(edit)
                .map_err(|e| Error(format!("This change of styles cannot be read: {e}")))?;
            list = list.apply(&edit)?;
        }
        text(&list)
    }
    match of {
        StylesOf::Section => go::<curvalite_core::section_style::SectionStyle>(saved, edit),
        StylesOf::Plan => go::<PlanStyle>(saved, edit),
        StylesOf::SectionView => go::<SectionViewStyle>(saved, edit),
    }
}

/// The own fields of the file, and of one object, with the values they show in the units of the file.
fn field_answer(session: &Session, id: Option<Id>, layer: &str, unit: f64) -> Result<Json> {
    let model = session.model();
    let object = match id {
        Some(id) => Some(field_view::object_lines(model, &id, layer, unit)?),
        None => None,
    };
    let kinds: Vec<Json> = FieldKind::ALL
        .iter()
        .map(|kind| json!({ "kind": kind, "label": kind.label(), "unit": kind.has_unit() }))
        .collect();
    Ok(json!({
        "document": field_view::document_lines(model, unit),
        "object": object,
        "kinds": kinds,
        "objects": field_view::OBJECT_KINDS,
    }))
}
