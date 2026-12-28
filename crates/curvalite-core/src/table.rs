//! Tables: lists of objects with their values, such as a door schedule. OPO has nothing for them, so they are
//! records of Curva Lite itself. What a table shows is worked out in `table_rows`.

use std::collections::BTreeMap;
use std::sync::LazyLock;

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json};

use crate::attributes::{self, StyleAttributes};
use crate::edit::{Edit, changed};
use crate::model::{Id, Model};
use crate::styles::{self, Style, Styled, check_name};
use crate::{Error, Result};

/// The newest version of saved tables and table styles that can be read.
pub(crate) const VERSION: u32 = 2;
/// The version of a record that has what the published 0.1.2 does not know, so that 0.1.2 refuses it and drops nothing.
pub(crate) const LATEST: u32 = VERSION + 1;
/// The version of a table that has nothing that version 1 did not have, so that an older Curva Lite reads it whole.
pub(crate) const PLAIN: u32 = 1;

/// The first starting table style, and the style that a new table has.
pub const DOOR_TABLE: &str = "Openings";

/// The value of a column that counts the objects of its row.
pub const QUANTITY: &str = "quantity";

/// The names of values that 0.1.3 does not have. It drops a table style that shows one.
const VALUES_AFTER_0_1_3: [&str; 3] = ["opens_to", "layer", "block.name"];

/// The kinds of plain Rhino objects that a table can list. Their values come from the caller, in `TableView::plain`.
pub const PLAIN_KINDS: [&str; 8] = [
    "point",
    "curve",
    "surface",
    "polysurface",
    "extrusion",
    "mesh",
    "block",
    "annotation_text",
];

/// The kinds of objects that a table can list.
pub const KINDS: [&str; 24] = [
    "wall",
    "door",
    "opening",
    "window",
    "slab",
    "roof",
    "column",
    "beam",
    "stair",
    "railing",
    "curtain_wall",
    "space",
    "section",
    "furniture",
    "element",
    "annotation",
    "point",
    "curve",
    "surface",
    "polysurface",
    "extrusion",
    "mesh",
    "block",
    "annotation_text",
];

const NO_TABLE: &str = "The table is not in the model.";

/// What the last row shows of a column.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Total {
    /// Nothing.
    #[default]
    None,
    /// The values added up.
    Sum,
    /// Their average.
    Average,
    /// How many different values there are.
    Count,
}

/// A column of a table style.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct TableColumn {
    /// What its header says.
    pub title: String,
    /// The name of the value it shows, as in the text of a tag, or `quantity`.
    pub value: String,
    /// Another value for some kinds of objects, by kind.
    #[serde(default)]
    pub by_kind: BTreeMap<String, String>,
    /// Whether numbers show their unit.
    #[serde(default)]
    pub unit: bool,
    /// Whether numbers have a decimal comma instead of a point.
    #[serde(default)]
    pub comma: bool,
    /// What the last row shows.
    #[serde(default)]
    pub total: Total,
    /// A text around the total, such as `Total: %<sum>%`. Empty for the number alone.
    #[serde(default)]
    pub total_text: String,
    /// Whether the cell with the total has a heavier border around it.
    #[serde(default, skip_serializing_if = "std::ops::Not::not")]
    pub total_border: bool,
}

/// A column to sort by.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
pub struct SortKey {
    /// Which column, from 0.
    pub column: usize,
    /// Whether the largest comes first.
    #[serde(default)]
    pub descending: bool,
}

/// A table style: which objects a table lists and how.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct TableStyle {
    /// Name. No other table style in the file has it.
    pub name: String,
    /// The kinds of objects it lists.
    pub kinds: Vec<String>,
    /// The columns, in order.
    pub columns: Vec<TableColumn>,
    /// What to sort by. The first counts most.
    #[serde(default)]
    pub sort: Vec<SortKey>,
    /// Whether the last row with totals is shown. One switch for the whole table, as VisualARQ has.
    #[serde(default = "shown_total")]
    pub show_total: bool,
    /// The columns that must be the same for objects to share a row.
    #[serde(default)]
    pub group: Vec<usize>,
    /// The height of its letters on paper, in millimetres.
    pub text_height: f64,
    /// The colour of its lines, as `#rrggbb`.
    pub line_colour: String,
    /// The font of its letters, or none for the file's own.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub font: Option<String>,
    /// The name of a Rhino annotation style whose font and text height the table takes, or none.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub annotation_style: Option<String>,
    /// How its objects look, where that is not as the object itself says.
    #[serde(default, skip_serializing_if = "StyleAttributes::is_plain")]
    pub attributes: StyleAttributes,
}

impl TableColumn {
    /// The value for an object of a kind and a style: the line of its style wins over the line of the kind, and that over
    /// the line for all.
    pub fn value_for(&self, kind: &str, style: &str) -> &str {
        self.by_kind
            .get(&format!("{kind}/{style}"))
            .or_else(|| self.by_kind.get(kind))
            .unwrap_or(&self.value)
    }
}

/// A total row is shown unless a style says otherwise.
fn shown_total() -> bool {
    true
}

fn column(title: &str, value: &str, unit: bool) -> TableColumn {
    TableColumn {
        title: title.into(),
        value: value.into(),
        by_kind: BTreeMap::new(),
        unit,
        comma: false,
        total: Total::None,
        total_text: String::new(),
        total_border: false,
    }
}

/// A list of doors or windows, one row for each mark, with how many there are.
fn openings(name: &str, kind: &str) -> TableStyle {
    let count = TableColumn {
        total: Total::Sum,
        total_text: "Total: %<sum>%".into(),
        ..column("Quantity", QUANTITY, false)
    };
    TableStyle {
        name: name.into(),
        show_total: true,
        kinds: vec![kind.into()],
        columns: vec![
            column("Mark", "tag", false),
            count,
            column("Width", "width", false),
            column("Height", "height", false),
            column("Style", "style.name", false),
        ],
        sort: vec![SortKey {
            column: 0,
            descending: false,
        }],
        group: vec![0, 2, 3, 4],
        text_height: 2.5,
        line_colour: "#000000".into(),
        font: None,
        annotation_style: None,
        attributes: StyleAttributes::default(),
    }
}

/// The table styles that files had up to 0.1.3. A table of such a file still finds its style here when the file holds no list.
static LEGACY: LazyLock<[TableStyle; 3]> = LazyLock::new(|| {
    let area = TableColumn {
        total: Total::Sum,
        total_text: "Total: %<sum>%".into(),
        ..column("Area", "area", true)
    };
    let rooms = TableStyle {
        name: "Rooms".into(),
        show_total: true,
        kinds: vec!["space".into()],
        columns: vec![
            column("Number", "tag", false),
            column("Name", "name", false),
            area,
            column("Height", "height", true),
        ],
        sort: vec![SortKey {
            column: 0,
            descending: false,
        }],
        group: Vec::new(),
        text_height: 2.5,
        line_colour: "#000000".into(),
        font: None,
        annotation_style: None,
        attributes: StyleAttributes::default(),
    };
    [
        openings("Doors", "door"),
        openings("Windows", "window"),
        rooms,
    ]
});

/// A list of doors, windows and openings, one row for each kind that is the same in every value that it shows.
fn all_openings() -> TableStyle {
    let count = TableColumn {
        total: Total::Sum,
        total_text: "Total: %<sum>%".into(),
        ..column("Quantity", QUANTITY, false)
    };
    TableStyle {
        name: DOOR_TABLE.into(),
        show_total: true,
        kinds: vec!["door".into(), "window".into(), "opening".into()],
        columns: vec![
            column("Type", "style.name", false),
            column("Reference", "tag", false),
            column("Width", "width", false),
            column("Height", "height", false),
            column("Elevation", "elevation", false),
            count,
        ],
        sort: [0, 2, 3]
            .map(|column| SortKey {
                column,
                descending: false,
            })
            .into(),
        group: vec![0, 1, 2, 3, 4],
        text_height: 2.5,
        line_colour: "#000000".into(),
        font: None,
        annotation_style: None,
        attributes: StyleAttributes::default(),
    }
}

static STARTING: LazyLock<[TableStyle; 2]> = LazyLock::new(|| {
    let mut spaces = LEGACY[2].clone();
    spaces.name = "Spaces".into();
    [all_openings(), spaces]
});

/// The table styles of files made up to 0.1.3: `Doors`, `Windows` and `Rooms`.
pub fn legacy_table_styles() -> &'static [TableStyle] {
    &*LEGACY
}

/// A style by its name: the one of the model, or else one that older files had.
pub(crate) fn find_style<'a>(styles: &'a [TableStyle], name: &str) -> Result<&'a TableStyle> {
    crate::styles::find(styles, name).or_else(|e| LEGACY.iter().find(|s| s.name == name).ok_or(e))
}

/// The table styles that a new file has.
pub fn starting_table_styles() -> &'static [TableStyle] {
    &*STARTING
}

impl Style for TableStyle {
    const VERSION: u32 = 2;
    const LATEST: u32 = LATEST;
    const PLAIN: u32 = 1;
    const HAS_BODY: bool = false;

    fn needs_latest(&self) -> bool {
        self.annotation_style.is_some() || self.kinds.iter().any(|k| k == "roof")
    }

    fn needs_next(&self) -> bool {
        // 0.1.3 drops a table style with a kind or a value that it does not know, without a word.
        self.kinds.iter().any(|k| PLAIN_KINDS.contains(&k.as_str()))
            || self.columns.iter().any(|column| {
                std::iter::once(&column.value)
                    .chain(column.by_kind.values())
                    .any(|value| {
                        let value = value.as_str();
                        VALUES_AFTER_0_1_3.contains(&value)
                            || crate::tag_values::NEW_VALUE_NAMES.contains(&value)
                    })
            })
    }

    fn needs_016(&self) -> bool {
        !self.show_total
    }

    fn needs_newest(&self) -> bool {
        self.font.is_some()
            || self
                .columns
                .iter()
                .any(|c| c.total_border || c.by_kind.keys().any(|k| k.contains('/')))
    }
    const PART: &'static str = "columns";

    fn of(&self) -> &'static str {
        "table"
    }

    fn starting_like(&self) -> &'static [TableStyle] {
        starting_table_styles()
    }

    fn name(&self) -> &str {
        &self.name
    }

    fn set_name(&mut self, name: String) {
        self.name = name;
    }

    fn attributes(&self) -> &StyleAttributes {
        &self.attributes
    }

    fn attributes_mut(&mut self) -> &mut StyleAttributes {
        &mut self.attributes
    }

    fn check(&self) -> Result<()> {
        check_name(&self.name)?;
        attributes::check(self)?;
        if self.kinds.is_empty() || !self.kinds.iter().all(|k| KINDS.contains(&k.as_str())) {
            return Err(Error::new(
                "A table style needs at least one kind of objects that it knows.",
            ));
        }
        if self.columns.is_empty() {
            return Err(Error::new("A table style needs at least one column."));
        }
        let count = self.columns.len();
        let sorted = self.sort.iter().map(|s| s.column);
        if !sorted.chain(self.group.iter().copied()).all(|c| c < count) {
            return Err(Error::new(
                "A table style sorts or groups by a column that it does not have.",
            ));
        }
        for column in &self.columns {
            let values = std::iter::once(column.value.as_str())
                .chain(column.by_kind.values().map(String::as_str));
            for value in values {
                if value != QUANTITY && !crate::tag_values::is_value_name(value) {
                    return Err(Error::new(format!(
                        "The column “{}” shows “{value}”, which is not a value a table can show.",
                        column.title
                    )));
                }
            }
        }
        if !self.group.is_empty() && !self.columns.iter().any(|c| c.value == QUANTITY) {
            return Err(Error::new(
                "Objects can only share a row with a quantity column, which says how many there are.",
            ));
        }
        if !(self.text_height.is_finite() && self.text_height > 0.0 && self.text_height <= 100.0) {
            return Err(Error::new(
                "The text height must be more than 0 and at most 100 mm.",
            ));
        }
        if !attributes::is_colour(&self.line_colour) {
            return Err(Error::new("The line colour must be written as #rrggbb."));
        }
        Ok(())
    }
}

/// The settings of a table.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct TableSettings {
    /// Name.
    pub name: String,
    /// Style name.
    pub style: String,
    /// Whether it lists every object of the kinds of its style, also those made later. Otherwise only `objects`.
    pub dynamic: bool,
    /// Objects on these levels are left out.
    pub levels: Vec<Id>,
    /// Objects with these styles are left out.
    pub styles: Vec<String>,
    /// Objects on these layers are left out.
    pub layers: Vec<String>,
    /// The objects that the user picked, for a table that is not dynamic.
    pub objects: Vec<Id>,
    /// What the user says about it.
    #[serde(skip_serializing_if = "String::is_empty")]
    pub description: String,
}

impl Default for TableSettings {
    fn default() -> Self {
        TableSettings {
            name: String::new(),
            style: DOOR_TABLE.into(),
            dynamic: true,
            levels: Vec::new(),
            styles: Vec::new(),
            layers: Vec::new(),
            objects: Vec::new(),
            description: String::new(),
        }
    }
}

impl TableSettings {
    /// The version of a table with these settings: the older one when they have nothing new.
    pub(crate) fn version(&self) -> u32 {
        if self.description.is_empty() {
            PLAIN
        } else {
            VERSION
        }
    }
}

/// A table as it is saved.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Table {
    /// Version of the saved data.
    pub version: u32,
    /// Id.
    pub id: Id,
    /// Settings.
    pub settings: TableSettings,
}

/// The tables of a file, as they are saved in it.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct TableList {
    /// Version of the saved data.
    pub version: u32,
    /// The tables, in the order that the user sees.
    pub tables: Vec<Table>,
}

impl TableList {
    /// These tables, to save.
    pub fn new(tables: &[Table]) -> TableList {
        TableList {
            version: tables.iter().map(|t| t.version).max().unwrap_or(PLAIN),
            tables: tables.to_vec(),
        }
    }

    /// Put the tables of a file in a model. Those of a newer version are left out.
    pub(crate) fn restore(&self, model: &mut Model) -> Result<()> {
        if self.version > crate::versions::TABLE {
            return Err(Error::new(crate::model::NEWER));
        }
        let usable = self
            .tables
            .iter()
            .filter(|t| t.version <= crate::versions::TABLE);
        model.tables = usable.cloned().collect();
        Ok(())
    }
}

/// A table names its style, and takes it from the model each time: it makes no shape that the style must come along
/// with to another file.
impl Styled for Table {
    type Style = TableStyle;

    fn style_name(&self) -> &str {
        &self.settings.style
    }

    fn own_style(&self) -> Result<&TableStyle> {
        Err(Error::new("A table keeps no style of its own."))
    }

    fn set_style(&mut self, style: &TableStyle) {
        self.settings.style.clone_from(&style.name);
    }
}

/// Apply an edit that is about tables or their styles.
pub(crate) fn apply(model: &mut Model, edit: &Edit) -> Result<()> {
    match edit {
        Edit::AddTableStyle { style } => styles::add(&mut model.table_styles, style)?,
        Edit::ChangeTableStyle { name, style } => {
            styles::change(
                &mut model.table_styles,
                model.tables.iter_mut(),
                name,
                style,
            )?;
        }
        Edit::DeleteTableStyle { name } => {
            styles::delete(&mut model.table_styles, model.tables.iter(), name)?;
        }
        Edit::AddTable { id, settings } => add(model, *id, settings)?,
        Edit::ChangeTables { ids, settings } => {
            for id in ids {
                change(model, *id, settings)?;
            }
        }
        Edit::DeleteTables { ids } => model.tables.retain(|t| !ids.contains(&t.id)),
        _ => {}
    }
    Ok(())
}

fn add(model: &mut Model, id: Id, settings: &Map<String, Json>) -> Result<()> {
    if model.tables.iter().any(|t| t.id == id) || model.has(&id) {
        return Err(Error::new("There is already an object with this id."));
    }
    let table = draft(model, id, settings)?;
    model.tables.push(table);
    Ok(())
}

/// A table with these settings, which is not in the model. Without a name it gets the first free one.
pub(crate) fn draft(model: &Model, id: Id, settings: &Map<String, Json>) -> Result<Table> {
    let mut settings = changed_table(&TableSettings::default(), settings)?;
    styles::find(&model.table_styles, &settings.style)?;
    if settings.name.trim().is_empty() {
        let taken = |n: usize| {
            model
                .tables
                .iter()
                .any(|t| t.settings.name == format!("Table {n}"))
        };
        let free = (1..).find(|n| !taken(*n)).unwrap_or(1);
        settings.name = format!("Table {free}");
    }
    Ok(Table {
        version: settings.version(),
        id,
        settings,
    })
}

/// Settings with some values replaced. The description is left out of what is saved when it is empty, so it is set apart.
fn changed_table(old: &TableSettings, new: &Map<String, Json>) -> Result<TableSettings> {
    let mut rest = new.clone();
    let description = rest.remove("description");
    let mut out: TableSettings = changed(old, &rest)?;
    match description {
        Some(Json::String(text)) => out.description = text,
        Some(_) => return Err(Error::new("The description must be text.")),
        None => {}
    }
    Ok(out)
}

fn change(model: &mut Model, id: Id, settings: &Map<String, Json>) -> Result<()> {
    let known = &model.table_styles;
    let table = model.tables.iter_mut().find(|t| t.id == id);
    let table = table.ok_or_else(|| Error::new(NO_TABLE))?;
    let next = changed_table(&table.settings, settings)?;
    styles::find(known, &next.style)?;
    if next.name.trim().is_empty() {
        return Err(Error::new("A table needs a name."));
    }
    table.version = next.version();
    table.settings = next;
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn the_starting_styles_can_be_used() {
        for style in starting_table_styles() {
            assert_eq!(style.check(), Ok(()), "{}", style.name);
        }
    }

    #[test]
    fn a_style_that_cannot_be_is_refused() {
        let good = starting_table_styles()[0].clone();
        let mut bad = vec![
            TableStyle {
                kinds: vec!["tree".into()],
                ..good.clone()
            },
            TableStyle {
                columns: Vec::new(),
                sort: Vec::new(),
                group: Vec::new(),
                ..good.clone()
            },
            TableStyle {
                group: vec![9],
                ..good.clone()
            },
            TableStyle {
                text_height: 0.0,
                ..good.clone()
            },
            TableStyle {
                line_colour: "black".into(),
                ..good.clone()
            },
        ];
        let mut unknown = good.clone();
        unknown.columns[0].value = "colour".into();
        let message = unknown.check().unwrap_err().to_string();
        assert!(
            message.contains("colour") && message.contains(&unknown.columns[0].title),
            "{message}"
        );
        bad.push(unknown);
        let mut no_count = good.clone();
        let count = no_count
            .columns
            .iter()
            .position(|c| c.value == QUANTITY)
            .unwrap();
        no_count.columns.remove(count);
        no_count.group = vec![0];
        no_count.sort.clear();
        bad.push(no_count);
        for style in bad {
            assert!(style.check().is_err(), "{style:?}");
        }
    }
}
