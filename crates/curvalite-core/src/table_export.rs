//! Writing a table to a file that a spreadsheet opens: Excel XML 2003, Excel, or CSV. The file does not change afterwards.

use std::path::Path;

use rust_xlsxwriter::{Format as Look, Workbook, XlsxError};

use crate::table_rows::{Cell, Grid};
use crate::{Error, Result};

/// How a table is written: which unit shows, the decimal mark, and the CSV delimiter.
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
    /// Whether numbers have a decimal comma. Excel shows numbers as its user wants them, so only the text files use it.
    pub comma: bool,
    /// Whether a CSV file separates its values with a semicolon instead of a comma. It follows the file type chosen, not the decimal mark.
    pub semicolon: bool,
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

/// Write a table to a file. Its extension says which kind: `.xlsx` for Excel, `.xml` for Excel XML 2003, else CSV.
pub(crate) fn export(grid: &Grid, path: &Path, written: Written) -> Result<()> {
    let ext = path
        .extension()
        .and_then(|e| e.to_str())
        .map(str::to_ascii_lowercase)
        .unwrap_or_default();
    let made = match ext.as_str() {
        "xlsx" => excel(grid, path, written).map_err(|e| e.to_string()),
        "xml" => std::fs::write(path, xml(grid, written)).map_err(|e| e.to_string()),
        _ => std::fs::write(path, csv(grid, written)).map_err(|e| e.to_string()),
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

/// A CSV text. Every line, the header too, ends with one extra delimiter, as VisualARQ writes it. A field with the
/// delimiter, the decimal comma, a quote or a line break is put in double quotes. The mark at the start tells the
/// spreadsheet that the text is UTF-8.
pub(crate) fn csv(grid: &Grid, written: Written) -> String {
    let between = if written.semicolon { ';' } else { ',' };
    let field = |cell: &Cell| {
        let text = cell.shown(written.shows(cell.unit()), written.comma);
        if text.contains(['"', ',', ';', '\n', '\r']) {
            format!("\"{}\"", text.replace('"', "\"\""))
        } else {
            text
        }
    };
    let rows: Vec<String> = lines(grid)
        .iter()
        .map(|line| {
            line.iter()
                .map(|c| format!("{}{between}", field(c)))
                .collect()
        })
        .collect();
    format!("\u{feff}{}\r\n", rows.join("\r\n"))
}

/// An Excel XML 2003 workbook with one sheet named Table. The header is bold white on a teal fill, every cell has a
/// thin border, and every value is text, as VisualARQ writes it.
pub(crate) fn xml(grid: &Grid, written: Written) -> String {
    const BORDERS: &str = "<Borders>\
        <Border ss:Position=\"Top\" ss:LineStyle=\"Continuous\" ss:Weight=\"1\"/>\
        <Border ss:Position=\"Bottom\" ss:LineStyle=\"Continuous\" ss:Weight=\"1\"/>\
        <Border ss:Position=\"Left\" ss:LineStyle=\"Continuous\" ss:Weight=\"1\"/>\
        <Border ss:Position=\"Right\" ss:LineStyle=\"Continuous\" ss:Weight=\"1\"/>\
        </Borders>";
    let mut out = String::from(
        "<?xml version=\"1.0\"?>\n<?mso-application progid=\"Excel.Sheet\"?>\n\
         <Workbook xmlns=\"urn:schemas-microsoft-com:office:spreadsheet\" \
         xmlns:ss=\"urn:schemas-microsoft-com:office:spreadsheet\">\n<Styles>\n",
    );
    out.push_str(&format!(
        "<Style ss:ID=\"Header\">{BORDERS}<Font ss:Bold=\"1\" ss:Color=\"#FFFFFF\"/>\
         <Interior ss:Color=\"#008080\" ss:Pattern=\"Solid\"/></Style>\n"
    ));
    out.push_str(&format!(
        "<Style ss:ID=\"Cell\">{BORDERS}</Style>\n</Styles>\n"
    ));
    out.push_str("<Worksheet ss:Name=\"Table\">\n<Table>\n");
    for (r, line) in lines(grid).iter().enumerate() {
        let style = if r == 0 { "Header" } else { "Cell" };
        out.push_str("<Row>");
        for cell in line {
            let text = cell.shown(written.shows(cell.unit()), written.comma);
            out.push_str(&format!(
                "<Cell ss:StyleID=\"{style}\"><Data ss:Type=\"String\">{}</Data></Cell>",
                escape(&text)
            ));
        }
        out.push_str("</Row>\n");
    }
    out.push_str("</Table>\n</Worksheet>\n</Workbook>\n");
    out
}

/// The text with the characters that XML does not allow in text.
fn escape(text: &str) -> String {
    text.replace('&', "&amp;")
        .replace('<', "&lt;")
        .replace('>', "&gt;")
        .replace('"', "&quot;")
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
