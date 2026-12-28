//! What a table shows: a row for each object, or for each group of objects that are the same, sorted, and a
//! last row with totals. The values are those that tags show.

use std::cmp::Ordering;
use std::collections::BTreeMap;
use std::path::Path;

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json};

use crate::attributes::Looks;
use crate::levels::LevelList;
use crate::model::{DoorKind, Id, Model};
use crate::placeholder::{Format, Value, fill, number};
use crate::rebuild::Built;
use crate::session::Session;
use crate::styles::Style;
use crate::table::{self, PLAIN_KINDS, QUANTITY, SortKey, Table, TableColumn, TableStyle, Total};
use crate::table_export::{Written, export};
use crate::tag_values::Values;
use crate::{Error, Result};

/// Values that are added up when objects share a row. Any other value shows only when it is the same for all.
const SUMMED: [&str; 4] = ["length", "area", "volume", "perimeter"];

/// What the caller knows that the model does not.
#[derive(Debug, Clone, Default, Deserialize)]
#[serde(default, deny_unknown_fields)]
pub struct TableView {
    /// The levels of the file, to leave out the objects of some.
    pub levels: Option<LevelList>,
    /// The layer of each object, to leave out those of some.
    pub layers: BTreeMap<Id, String>,
    /// Another order than that of the style, as after a click on a column header.
    pub sort: Option<SortKey>,
    /// Plain Rhino objects, which the model does not know, with what a table can show of them.
    pub plain: Vec<PlainRow>,
}

/// A plain Rhino object, as the caller reads it.
#[derive(Debug, Clone, Default, Deserialize)]
#[serde(default, deny_unknown_fields)]
pub struct PlainRow {
    /// Its id.
    pub id: Id,
    /// Its kind, one of `PLAIN_KINDS`.
    pub kind: String,
    /// Its name.
    pub name: String,
    /// Its layer.
    pub layer: String,
    /// Its length in metres: a curve, or the size of a box for others.
    pub length: Option<f64>,
    /// Its area in square metres.
    pub area: Option<f64>,
    /// Its volume in cubic metres.
    pub volume: Option<f64>,
    /// The name of the definition of a block.
    pub block: String,
    /// Its own fields, by name, as the caller reads them from the object.
    pub own: crate::fields::ObjectValues,
}

impl PlainRow {
    /// Its kind, when it is one that a table lists.
    fn listed_kind(&self) -> Option<&'static str> {
        PLAIN_KINDS.iter().copied().find(|k| *k == self.kind)
    }
}

/// One value in a table.
#[derive(Debug, Clone, Default, PartialEq)]
pub(crate) struct Cell {
    /// The text, for one that is no number.
    pub(crate) text: String,
    /// The number, in the unit that is shown.
    pub(crate) number: Option<f64>,
    /// The most decimals of the number.
    decimals: usize,
    /// The unit of the number.
    unit: &'static str,
}

impl Cell {
    pub(crate) fn text(text: String) -> Cell {
        Cell {
            text,
            ..Cell::default()
        }
    }

    fn count(n: usize) -> Cell {
        Cell {
            number: Some(n as f64),
            ..Cell::default()
        }
    }

    /// As it is written, with its unit or not and with a decimal point or comma.
    pub(crate) fn shown(&self, unit: bool, comma: bool) -> String {
        let Some(n) = self.number else {
            return self.text.clone();
        };
        let mut text = number(n, self.decimals);
        if comma {
            text = text.replace('.', ",");
        }
        if unit && !self.unit.is_empty() {
            text = format!("{text} {}", self.unit);
        }
        text
    }

    /// Its unit, for a file that keeps numbers as numbers.
    pub(crate) fn unit(&self) -> &'static str {
        self.unit
    }
}

/// A row: its objects, its values, and the setting that each value can be typed in.
#[derive(Debug, Clone)]
pub(crate) struct GridRow {
    pub(crate) ids: Vec<Id>,
    pub(crate) cells: Vec<Cell>,
    keys: Vec<Option<String>>,
}

/// A table worked out, before it is written.
#[derive(Debug, Clone)]
pub(crate) struct Grid {
    pub(crate) titles: Vec<String>,
    pub(crate) rows: Vec<GridRow>,
    pub(crate) total: Option<Vec<Cell>>,
}

/// A row as the user sees it.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct ShownRow {
    /// Its objects.
    pub ids: Vec<Id>,
    /// Its values.
    pub cells: Vec<String>,
    /// For each value, the setting of all its objects that can be typed there, or nothing.
    pub keys: Vec<Option<String>>,
}

/// What a table shows.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct TableContent {
    /// Its name.
    pub name: String,
    /// The headers.
    pub titles: Vec<String>,
    /// The rows, in order.
    pub rows: Vec<ShownRow>,
    /// The last row, when a column has a total.
    pub total: Option<Vec<String>>,
    /// For each column, whether the cell with its total has a heavier border. Empty when no column has one.
    #[serde(skip_serializing_if = "Vec::is_empty")]
    pub total_borders: Vec<bool>,
    /// The height of the letters on paper, in millimetres.
    pub text_height: f64,
    /// The colour of the lines, as `#rrggbb`.
    pub line_colour: String,
    /// The font of the letters, when the style has one.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub font: Option<String>,
    /// The Rhino annotation style whose font and text height the table takes.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub annotation_style: Option<String>,
    /// How it looks, where that is not as the object itself says.
    #[serde(skip_serializing_if = "Looks::is_empty")]
    pub looks: Looks,
}

/// An object with its values.
struct Listed {
    id: Id,
    cells: Vec<Cell>,
    keys: Vec<Option<String>>,
    /// The name of the value in each column.
    names: Vec<String>,
}

impl Model {
    /// The table with this id.
    pub(crate) fn table(&self, id: &Id) -> Result<&Table> {
        let found = self.tables.iter().find(|t| t.id == *id);
        found.ok_or_else(|| Error::new("The table is not in the model."))
    }

    /// What a table shows now.
    pub(crate) fn table_grid(
        &self,
        built: &Built,
        format: &Format,
        table: &Table,
        view: &TableView,
    ) -> Result<(Grid, &TableStyle)> {
        let style = crate::table::find_style(&self.table_styles, &table.settings.style)?;
        let listed: Vec<Listed> = self
            .listed(table, style, view)
            .into_iter()
            .map(|(id, kind)| self.list(built, format, style, view, id, kind))
            .collect();
        let mut rows: Vec<GridRow> = if style.group.is_empty() {
            listed
                .iter()
                .map(|l| merged(std::slice::from_ref(l), &style.columns))
                .collect()
        } else {
            groups(&listed, &style.group)
                .iter()
                .map(|g| merged(g, &style.columns))
                .collect()
        };
        let sort = view.sort.map_or(style.sort.clone(), |s| vec![s]);
        rows.sort_by(|a: &GridRow, b: &GridRow| {
            let by = |k: &SortKey| {
                let order = compare(&a.cells[k.column], &b.cells[k.column]);
                if k.descending { order.reverse() } else { order }
            };
            sort.iter()
                .filter(|k| k.column < style.columns.len())
                .map(by)
                .find(|o| o.is_ne())
                .unwrap_or(Ordering::Equal)
        });
        let titles = style.columns.iter().map(|c| c.title.clone()).collect();
        let total = totals(&listed, style);
        Ok((
            Grid {
                titles,
                rows,
                total,
            },
            style,
        ))
    }

    /// The objects that a table lists, with their kinds.
    fn listed(
        &self,
        table: &Table,
        style: &TableStyle,
        view: &TableView,
    ) -> Vec<(Id, &'static str)> {
        let s = &table.settings;
        let wanted = |kind: &str| style.kinds.iter().any(|k| k == kind);
        let plain = view
            .plain
            .iter()
            .filter_map(|p| Some((p.id, p.listed_kind()?)));
        let all = self.kinds().chain(plain).filter(|(_, kind)| wanted(kind));
        let all: Vec<(Id, &'static str)> = match s.dynamic {
            true => all.collect(),
            false => {
                let known: BTreeMap<Id, &'static str> = all.collect();
                s.objects
                    .iter()
                    .filter_map(|id| Some((*id, *known.get(id)?)))
                    .collect()
            }
        };
        let level = |id: &Id| {
            let base = self.place_of(id)?.base;
            Some(view.levels.as_ref()?.place_of(base)?.id)
        };
        let style_of = |id: &Id| match Values::of(self, &Built::default(), id).get("style.name") {
            Some(Value::Text(name)) => name,
            _ => String::new(),
        };
        let is_left_out = |id: &Id| {
            level(id).is_some_and(|l| s.levels.contains(&l))
                || (!s.styles.is_empty() && s.styles.contains(&style_of(id)))
                || view.layers.get(id).is_some_and(|l| s.layers.contains(l))
        };
        all.into_iter().filter(|(id, _)| !is_left_out(id)).collect()
    }

    /// Every object that a table can list, with its kind.
    fn kinds(&self) -> impl Iterator<Item = (Id, &'static str)> {
        let doors = self.doors.values().map(|d| {
            let kind = match d.kind {
                DoorKind::Door => "door",
                DoorKind::Opening => "opening",
                DoorKind::Window => "window",
            };
            (d.id, kind)
        });
        let members = self
            .members
            .values()
            .map(|m| (m.id, if m.end.is_none() { "column" } else { "beam" }));
        let with = |kind: &'static str| move |id: &Id| (*id, kind);
        let walls = self.walls.keys().map(with("wall"));
        let all = walls
            .chain(doors)
            .chain(self.slabs.keys().map(with("slab")))
            .chain(self.roofs.keys().map(with("roof")))
            .chain(members);
        let all = all.chain(self.stairs.keys().map(with("stair")));
        let all = all.chain(self.railings.keys().map(with("railing")));
        let all = all.chain(self.curtain_walls.keys().map(with("curtain_wall")));
        let all = all.chain(self.spaces.keys().map(with("space")));
        let all = all.chain(self.sections.keys().map(with("section")));
        all.chain(self.furniture.values().map(|f| (f.id, f.kind.name())))
    }

    /// An object with the values of the columns.
    fn list(
        &self,
        built: &Built,
        format: &Format,
        style: &TableStyle,
        view: &TableView,
        id: Id,
        kind: &str,
    ) -> Listed {
        let mut values = match view.plain.iter().find(|p| p.id == id) {
            Some(plain) => Values::of_plain(plain, &self.document_fields),
            None => Values::of(self, built, &id),
        };
        if let Some(layer) = view.layers.get(&id) {
            values.set_layer(layer);
        }
        let style_name = match values.get("style.name") {
            Some(Value::Text(name)) => name,
            _ => String::new(),
        };
        let settings = self.settings_of(&id);
        let mut listed = Listed {
            id,
            cells: Vec::new(),
            keys: Vec::new(),
            names: Vec::new(),
        };
        for column in &style.columns {
            let name = column.value_for(kind, &style_name).to_string();
            let cell = match name.as_str() {
                QUANTITY => Cell::count(1),
                _ => values
                    .get(&name)
                    .map_or_else(Cell::default, |v| cell(v, &name, format)),
            };
            let key = if name == "style.name" {
                "style"
            } else {
                name.as_str()
            };
            let is_field = crate::placeholder::parameter_name(key).is_some_and(|(style, _)| !style);
            let can_type = is_field
                || !SUMMED.contains(&key)
                    && settings
                        .as_ref()
                        .and_then(|s| s.get(key))
                        .is_some_and(|v| !v.is_object() && !v.is_array());
            listed.cells.push(cell);
            listed.keys.push(can_type.then(|| key.to_owned()));
            listed.names.push(name);
        }
        listed
    }

    /// The settings of an object, as they are saved.
    fn settings_of(&self, id: &Id) -> Option<Json> {
        let json = |s: std::result::Result<Json, serde_json::Error>| s.ok();
        let found = [
            self.walls
                .get(id)
                .map(|o| json(serde_json::to_value(&o.settings))),
            self.doors
                .get(id)
                .map(|o| json(serde_json::to_value(&o.settings))),
            self.slabs
                .get(id)
                .map(|o| json(serde_json::to_value(&o.settings))),
            self.roofs
                .get(id)
                .map(|o| json(serde_json::to_value(&o.settings))),
            self.members
                .get(id)
                .map(|o| json(serde_json::to_value(&o.settings))),
            self.stairs
                .get(id)
                .map(|o| json(serde_json::to_value(&o.settings))),
            self.railings
                .get(id)
                .map(|o| json(serde_json::to_value(&o.settings))),
            self.curtain_walls
                .get(id)
                .map(|o| json(serde_json::to_value(&o.settings))),
            self.spaces
                .get(id)
                .map(|o| json(serde_json::to_value(&o.settings))),
            self.sections
                .get(id)
                .map(|o| json(serde_json::to_value(&o.settings))),
            self.furniture
                .get(id)
                .map(|o| json(serde_json::to_value(&o.settings))),
        ];
        found.into_iter().flatten().next().flatten()
    }
}

/// A value as a cell. Lengths are in the unit of the file, areas and volumes in square and cubic metres, or feet in a
/// file in feet, inches or the like.
fn cell(value: Value, name: &str, format: &Format) -> Cell {
    match value {
        Value::Text(text) => Cell::text(text),
        Value::Length(v) => Cell {
            text: String::new(),
            number: Some(v * format.unit),
            decimals: format.decimals,
            unit: unit_of(format.unit),
        },
        Value::Metres(v) => {
            let (number, unit) = format.measure(v, name == "volume");
            Cell {
                text: String::new(),
                number: Some(number),
                decimals: format.decimals.max(2),
                unit,
            }
        }
        Value::Plain(v) => Cell {
            text: String::new(),
            number: Some(v),
            decimals: format.decimals,
            unit: "",
        },
        Value::Nothing => Cell::default(),
    }
}

/// The symbol of a unit, by how many of it are in a metre.
fn unit_of(per_metre: f64) -> &'static str {
    let known = [
        (1.0, "m"),
        (100.0, "cm"),
        (1000.0, "mm"),
        (1.0 / 0.3048, "ft"),
        (1.0 / 0.0254, "in"),
    ];
    let found = known
        .iter()
        .find(|(n, _)| (per_metre / n - 1.0).abs() < 1e-9);
    found.map_or("", |(_, symbol)| symbol)
}

/// Objects whose values in these columns are the same, in the order in which each group first comes.
fn groups<'a>(listed: &'a [Listed], columns: &[usize]) -> Vec<Vec<&'a Listed>> {
    let mut all: Vec<(Vec<String>, Vec<&Listed>)> = Vec::new();
    for object in listed {
        let key: Vec<String> = columns
            .iter()
            .map(|c| object.cells[*c].shown(false, false))
            .collect();
        match all.iter_mut().find(|(k, _)| *k == key) {
            Some((_, group)) => group.push(object),
            None => all.push((key, vec![object])),
        }
    }
    all.into_iter().map(|(_, group)| group).collect()
}

/// One row for objects that share it: a count, lengths, areas and volumes added up, and any other value
/// only when it is the same for all.
fn merged<L: std::borrow::Borrow<Listed>>(objects: &[L], columns: &[TableColumn]) -> GridRow {
    let objects: Vec<&Listed> = objects.iter().map(std::borrow::Borrow::borrow).collect();
    let mut row = GridRow {
        ids: objects.iter().map(|o| o.id).collect(),
        cells: Vec::new(),
        keys: Vec::new(),
    };
    for c in 0..columns.len() {
        let all: Vec<&Cell> = objects.iter().map(|o| &o.cells[c]).collect();
        let is_summed = objects
            .iter()
            .all(|o| SUMMED.contains(&o.names[c].as_str()) || o.names[c] == QUANTITY);
        let numbers: Option<Vec<f64>> = all.iter().map(|cell| cell.number).collect();
        let cell = match (is_summed, numbers) {
            (true, Some(numbers)) if !all.is_empty() => Cell {
                number: Some(numbers.iter().sum()),
                ..all[0].clone()
            },
            _ if all.windows(2).all(|w| w[0] == w[1]) => {
                all.first().map_or_else(Cell::default, |c| (*c).clone())
            }
            _ => Cell::default(),
        };
        let key = objects.first().and_then(|o| o.keys[c].clone());
        let same_key = objects.iter().all(|o| o.keys[c] == key);
        row.cells.push(cell);
        row.keys.push(key.filter(|_| same_key));
    }
    row
}

/// The last row: for each column nothing, or the sum, the average or how many different values its objects have.
fn totals(listed: &[Listed], style: &TableStyle) -> Option<Vec<Cell>> {
    let columns = &style.columns;
    if !style.show_total || columns.iter().all(|c| c.total == Total::None) {
        return None;
    }
    let total = |(c, column): (usize, &TableColumn)| {
        let cells: Vec<&Cell> = listed.iter().map(|l| &l.cells[c]).collect();
        let numbers: Vec<f64> = cells.iter().filter_map(|cell| cell.number).collect();
        let like = cells
            .iter()
            .find(|cell| cell.number.is_some())
            .map_or_else(Cell::default, |c| (*c).clone());
        let found = match column.total {
            Total::None => return Cell::default(),
            Total::Sum if !numbers.is_empty() => Cell {
                number: Some(numbers.iter().sum()),
                ..like
            },
            Total::Average if !numbers.is_empty() => Cell {
                number: Some(numbers.iter().sum::<f64>() / numbers.len() as f64),
                ..like
            },
            // How many objects have a value, not how many different values they have.
            Total::Count => Cell::count(
                cells
                    .iter()
                    .filter(|c| !c.shown(false, false).is_empty())
                    .count(),
            ),
            _ => Cell::default(),
        };
        if column.total_text.trim().is_empty() || found == Cell::default() {
            return found;
        }
        let written = found.shown(column.unit, column.comma);
        let value = |name: &str| {
            ["sum", "average", "count"]
                .contains(&name)
                .then(|| Value::Text(written.clone()))
        };
        Cell::text(fill(&column.total_text, &Format::default(), value).join(" "))
    };
    Some(columns.iter().enumerate().map(total).collect())
}

/// Numbers by size, and texts as people read them: D2 before D10.
fn compare(a: &Cell, b: &Cell) -> Ordering {
    let number = |c: &Cell| c.number.or_else(|| c.text.trim().parse::<f64>().ok());
    match (number(a), number(b)) {
        (Some(x), Some(y)) => x.total_cmp(&y),
        _ => natural(&a.shown(false, false), &b.shown(false, false)),
    }
}

/// Compare texts piece by piece, where a run of digits counts as a number and capitals do not count.
pub(crate) fn natural(a: &str, b: &str) -> Ordering {
    let pieces = |text: &str| {
        let mut all: Vec<(bool, String)> = Vec::new();
        for c in text.to_lowercase().chars() {
            match all.last_mut() {
                Some((digits, piece)) if *digits == c.is_ascii_digit() => piece.push(c),
                _ => all.push((c.is_ascii_digit(), c.to_string())),
            }
        }
        all
    };
    let (a, b) = (pieces(a), pieces(b));
    for (x, y) in a.iter().zip(&b) {
        let order = match (x, y) {
            ((true, x), (true, y)) => {
                let (x, y) = (x.trim_start_matches('0'), y.trim_start_matches('0'));
                x.len().cmp(&y.len()).then_with(|| x.cmp(y))
            }
            ((_, x), (_, y)) => x.cmp(y),
        };
        if order.is_ne() {
            return order;
        }
    }
    a.len().cmp(&b.len())
}

impl Grid {
    /// What the user sees, with the units and decimal commas of the style.
    pub(crate) fn shown(&self, style: &TableStyle, name: &str) -> TableContent {
        let write = |cells: &[Cell]| -> Vec<String> {
            cells
                .iter()
                .zip(&style.columns)
                .map(|(cell, c)| cell.shown(c.unit, c.comma))
                .collect()
        };
        TableContent {
            name: name.to_owned(),
            titles: self.titles.clone(),
            rows: self
                .rows
                .iter()
                .map(|r| ShownRow {
                    ids: r.ids.clone(),
                    cells: write(&r.cells),
                    keys: r.keys.clone(),
                })
                .collect(),
            total: self.total.as_deref().map(write),
            total_borders: if self.total.is_some() && style.columns.iter().any(|c| c.total_border) {
                style.columns.iter().map(|c| c.total_border).collect()
            } else {
                Vec::new()
            },
            text_height: style.text_height,
            line_colour: style.line_colour.clone(),
            font: style.font.clone(),
            annotation_style: style.annotation_style.clone(),
            looks: style.looks(),
        }
    }
}

impl Session {
    /// What a table shows now.
    pub fn table(&self, id: &Id, view: &TableView) -> Result<TableContent> {
        self.table_content(self.model().table(id)?, view)
    }

    /// What a new table with these settings would show, after these changes. The model stays as it is.
    pub fn new_table(
        &self,
        settings: &Map<String, Json>,
        view: &TableView,
        edits: &[crate::Edit],
    ) -> Result<TableContent> {
        if edits.is_empty() {
            return self.table_content(&table::draft(self.model(), Id::nil(), settings)?, view);
        }
        let next = self.after(self.state(), edits, true)?;
        let table = table::draft(&next.model, Id::nil(), settings)?;
        let (grid, style) = next
            .model
            .table_grid(&next.built, &self.format(), &table, view)?;
        Ok(grid.shown(style, &table.settings.name))
    }

    fn table_content(&self, table: &Table, view: &TableView) -> Result<TableContent> {
        let (grid, style) = self
            .model()
            .table_grid(self.built(), &self.format(), table, view)?;
        Ok(grid.shown(style, &table.settings.name))
    }

    /// Write what a table shows now to a file.
    pub fn export_table(
        &self,
        id: &Id,
        view: &TableView,
        path: &Path,
        written: Written,
    ) -> Result<()> {
        let model = self.model();
        let (grid, _) = model.table_grid(self.built(), &self.format(), model.table(id)?, view)?;
        export(&grid, path, written)
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn texts_are_sorted_as_people_read_them() {
        let mut all = vec!["D10", "d2", "D1", "A", "D02a", ""];
        all.sort_by(|a, b| natural(a, b));
        assert_eq!(all, ["", "A", "D1", "d2", "D02a", "D10"]);
    }

    #[test]
    fn units_are_known_by_their_size() {
        assert_eq!(unit_of(1000.0), "mm");
        assert_eq!(unit_of(1.0 / 0.3048), "ft");
        assert_eq!(unit_of(7.0), "");
    }
}
