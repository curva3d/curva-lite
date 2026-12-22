//! Writing a table to a file that a spreadsheet opens: Excel or CSV. The file does not change afterwards.

use std::path::Path;

use rust_xlsxwriter::{Format as Look, Workbook, XlsxError};

use crate::table_rows::{Cell, Grid};
use crate::{Error, Result};

/// How numbers are written in the file.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default)]
pub struct Written {
    /// Whether lengths show their unit.
    pub units: bool,
    /// Whether areas show theirs.
    pub areas: bool,
    /// Whether volumes show theirs.
    pub volumes: bool,
    /// Whether angles show theirs.
    pub angles: bool,
    /// Whether numbers have a decimal comma. Only CSV needs to know: Excel shows numbers as its user wants them.
    pub comma: bool,
}

impl Written {
    /// Whether a number with this unit shows it. Areas end in ², volumes in ³, angles in °; the rest are lengths.
    pub(crate) fn shows(self, unit: &str) -> bool {
        match unit {
            "" => false,
            u if u.ends_with('²') => self.areas,
            u if u.ends_with('³') => self.volumes,
            u if u.ends_with('°') => self.angles,
            _ => self.units,
        }
    }
}

/// Write a table to a file. Its extension says which kind: `.xlsx` for Excel, any other for CSV.
pub(crate) fn export(grid: &Grid, path: &Path, written: Written) -> Result<()> {
    let is_excel = path
        .extension()
        .is_some_and(|e| e.eq_ignore_ascii_case("xlsx"));
    let made = if is_excel {
        excel(grid, path, written).map_err(|e| e.to_string())
    } else {
        std::fs::write(path, csv(grid, written)).map_err(|e| e.to_string())
    };
    made.map_err(|e| Error(format!("The file could not be written: {e}")))
}

/// All lines of a table: the headers, the rows and the totals.
fn lines(grid: &Grid) -> Vec<Vec<Cell>> {
    let titles = grid.titles.iter().map(|t| Cell::text(t.clone()));
    let mut all = vec![titles.collect()];
    all.extend(grid.rows.iter().map(|r| r.cells.clone()));
    all.extend(grid.total.clone());
    all
}

/// A CSV text. Excel takes a comma between values where numbers have a decimal point, and a semicolon where they
/// have a comma. The mark at the start tells it that the text is UTF-8, for m² and names in other scripts.
pub(crate) fn csv(grid: &Grid, written: Written) -> String {
    let between = if written.comma { ';' } else { ',' };
    let field = |cell: &Cell| {
        let text = cell.shown(written.shows(cell.unit()), written.comma);
        if text.contains(['"', between, '\n', '\r']) {
            format!("\"{}\"", text.replace('"', "\"\""))
        } else {
            text
        }
    };
    let rows = lines(grid).into_iter().map(|line| {
        let fields: Vec<String> = line.iter().map(field).collect();
        fields.join(&between.to_string())
    });
    let text: Vec<String> = rows.collect();
    format!("\u{feff}{}\r\n", text.join("\r\n"))
}

/// An Excel file. Numbers stay numbers, so that Excel can add them up. Their unit is part of how they look.
fn excel(grid: &Grid, path: &Path, written: Written) -> std::result::Result<(), XlsxError> {
    let mut book = Workbook::new();
    let sheet = book.add_worksheet();
    let bold = Look::new().set_bold();
    for (r, line) in lines(grid).iter().enumerate() {
        let r = u32::try_from(r).unwrap_or(u32::MAX);
        for (c, cell) in line.iter().enumerate() {
            let c = u16::try_from(c).unwrap_or(u16::MAX);
            match cell.number {
                Some(n) if written.shows(cell.unit()) => {
                    let look = Look::new().set_num_format(format!("General\" {}\"", cell.unit()));
                    sheet.write_number_with_format(r, c, n, &look)?;
                }
                Some(n) => {
                    sheet.write_number(r, c, n)?;
                }
                None if r == 0 => {
                    sheet.write_string_with_format(r, c, &cell.text, &bold)?;
                }
                None => {
                    sheet.write_string(r, c, &cell.text)?;
                }
            }
        }
    }
    sheet.autofit();
    book.save(path)
}
