//! How the cells of a curtain wall are counted: along it by a module, a number or a width, and up it by a
//! number or a height. The defaults are the style's module across and its storeys up, so a style without a
//! grid is the same as before.

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json};

use crate::{Error, Result};

/// Fewest and most cells that a number of them can ask for, as OPO takes them.
const MOST_CELLS: u32 = 40;
/// Smallest and largest width or height of a cell, in metres, as OPO takes them.
const CELL_SIZE: (f64, f64) = (0.3, 6.0);

/// Where the cells start when the run or the height does not fit them exactly.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum From {
    /// At the start of the run, or at the bottom.
    #[default]
    Start,
    /// In the middle, with what is left over at both ends.
    Centre,
    /// At the end of the run, or at the top.
    End,
}

impl From {
    fn opo(self) -> &'static str {
        match self {
            From::Start => "start",
            From::Centre => "center",
            From::End => "end",
        }
    }
}

/// One way to divide a run, or the height, into cells.
#[derive(Debug, Clone, Copy, PartialEq, Serialize, Deserialize)]
#[serde(tag = "by", rename_all = "snake_case")]
pub enum Divide {
    /// A fixed number of cells, all equal. One is a single cell.
    Count {
        /// How many cells.
        number: u32,
    },
    /// Cells of a fixed size. What is left over is a narrower cell at the end the cells do not start from.
    Size {
        /// The width, or the height, of each full cell.
        size: f64,
        /// Where the cells start.
        #[serde(default)]
        from: From,
    },
}

/// The cells of a curtain wall, counted along it and up it. `None` keeps the default for that direction.
#[derive(Debug, Clone, Copy, Default, PartialEq, Serialize, Deserialize)]
pub struct Grid {
    /// Along the curtain wall. `None` is the module of the style.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub across: Option<Divide>,
    /// Up the curtain wall. `None` is one row for each storey.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub up: Option<Divide>,
}

impl Grid {
    /// Refuses a number or a size that OPO cannot make, with a message the user can read.
    pub fn check(&self) -> Result<()> {
        for divide in [self.across, self.up].into_iter().flatten() {
            match divide {
                Divide::Count { number } if !(1..=MOST_CELLS).contains(&number) => {
                    return Err(Error::new(format!(
                        "A grid has from 1 to {MOST_CELLS} cells, not {number}."
                    )));
                }
                Divide::Size { size, .. } if !(CELL_SIZE.0..=CELL_SIZE.1).contains(&size) => {
                    return Err(Error::new(format!(
                        "A cell of a grid is from {} to {} m wide or high, not {size} m.",
                        CELL_SIZE.0, CELL_SIZE.1
                    )));
                }
                _ => {}
            }
        }
        Ok(())
    }

    /// Writes the values that the curtain wall object takes for these cells. A direction left out is not
    /// written, so OPO keeps its own default for it.
    pub fn opo_values(&self, values: &mut Map<String, Json>) {
        if let Some(divide) = self.across {
            divide.opo_values("columns", "column_size", values);
        }
        if let Some(divide) = self.up {
            divide.opo_values("rows", "row_size", values);
        }
    }
}

impl Divide {
    /// `prefix` names the mode, the number and the anchor, as OPO does: `columns` gives `columns_mode`.
    fn opo_values(self, prefix: &str, size_key: &str, values: &mut Map<String, Json>) {
        match self {
            Divide::Count { number } => {
                values.insert(format!("{prefix}_mode"), Json::from("count"));
                values.insert(format!("{prefix}_count"), Json::from(number));
            }
            Divide::Size { size, from } => {
                values.insert(format!("{prefix}_mode"), Json::from("size"));
                values.insert(size_key.to_owned(), Json::from(size));
                values.insert(format!("{prefix}_anchor"), Json::from(from.opo()));
            }
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use serde_json::json;

    #[test]
    fn a_count_and_a_size_are_written_as_opo_names_them() {
        let grid = Grid {
            across: Some(Divide::Count { number: 3 }),
            up: Some(Divide::Size {
                size: 1.2,
                from: From::End,
            }),
        };
        let mut values = Map::new();
        grid.opo_values(&mut values);
        assert_eq!(values["columns_mode"], json!("count"));
        assert_eq!(values["columns_count"], json!(3));
        assert_eq!(values["rows_mode"], json!("size"));
        assert_eq!(values["row_size"], json!(1.2));
        assert_eq!(values["rows_anchor"], json!("end"));
    }

    #[test]
    fn a_direction_left_out_keeps_opos_default() {
        let mut values = Map::new();
        Grid::default().opo_values(&mut values);
        assert!(values.is_empty());
    }

    #[test]
    fn a_number_or_size_out_of_range_is_refused() {
        let zero = Grid {
            across: Some(Divide::Count { number: 0 }),
            up: None,
        };
        assert!(zero.check().is_err());
        let thin = Grid {
            across: Some(Divide::Size {
                size: 0.1,
                from: From::Start,
            }),
            up: None,
        };
        assert!(thin.check().is_err());
        let fine = Grid {
            across: Some(Divide::Count { number: 4 }),
            up: None,
        };
        assert!(fine.check().is_ok());
    }
}
