//! Carrying styles between files: the file of our own, and what an import does to a model.
//!
//! The file is JSON text: `{"format": "curvalite-styles", "version": 1, "kinds": {"wall": <list>, ...}, "layers": [...],
//! "materials": [...]}`. Each list is a saved list of styles, with its own version, so a kind that is added later needs no
//! change here: see `style_kinds`.

use std::collections::BTreeMap;

use serde::{Deserialize, Serialize};
use serde_json::Value;

use crate::model::Model;
use crate::style_kinds::{self, Imported, Used};
use crate::{Error, Result};

/// What the first line of the file says.
pub const FORMAT: &str = "curvalite-styles";
/// The version of the file itself.
pub const VERSION: u32 = 1;

const NEWER_FILE: &str =
    "This file of styles was made by a newer version of Curva Lite. Update Curva Lite to read it.";

/// A Rhino layer that the styles name, as far as it matters for the styles.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct CarriedLayer {
    /// Its full name.
    pub name: String,
    /// Its colour, as `#rrggbb`.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub colour: Option<String>,
    /// Whether it shows.
    #[serde(default = "yes")]
    pub visible: bool,
    /// The colour on paper, as `#rrggbb`.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub print_colour: Option<String>,
    /// The width of lines on paper, in millimetres.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub print_width: Option<f64>,
}

/// A render material that the styles name.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct CarriedMaterial {
    /// Its name.
    pub name: String,
    /// Its colour, as `#rrggbb`.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub colour: Option<String>,
    /// How see-through it is, from 0 to 1.
    #[serde(default)]
    pub transparency: f64,
}

fn yes() -> bool {
    true
}

/// A file of styles.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct StylesFile {
    /// Always [`FORMAT`].
    pub format: String,
    /// The version of the file.
    pub version: u32,
    /// The saved list of each kind that the file has, by the name of the kind.
    pub kinds: BTreeMap<String, Value>,
    /// The layers that its styles name.
    #[serde(default)]
    pub layers: Vec<CarriedLayer>,
    /// The materials that its styles name.
    #[serde(default)]
    pub materials: Vec<CarriedMaterial>,
}

/// Which styles to take: every one, the styles of some kinds, or some styles of a kind.
#[derive(Debug, Clone, Default, PartialEq, Serialize, Deserialize)]
pub struct Selection {
    /// The kinds. With nothing here and in `styles`, all of them.
    #[serde(default)]
    pub kinds: Vec<String>,
    /// For a kind: the names of the styles to take. A kind that is not here but is in `kinds` gives all its styles.
    #[serde(default)]
    pub styles: BTreeMap<String, Vec<String>>,
}

impl Selection {
    /// The names to take of this kind, `Ok(None)` for all of them, `Err(())` when the kind is not wanted.
    fn of(&self, key: &str) -> std::result::Result<Option<&[String]>, ()> {
        if let Some(names) = self.styles.get(key) {
            return Ok(Some(names));
        }
        if self.kinds.is_empty() && self.styles.is_empty() || self.kinds.iter().any(|k| k == key) {
            return Ok(None);
        }
        Err(())
    }

    /// Whether this is not a selection of any kind that exists.
    fn check(&self) -> Result<()> {
        let unknown = self
            .kinds
            .iter()
            .chain(self.styles.keys())
            .find(|k| style_kinds::find(k).is_none());
        match unknown {
            Some(k) => Err(Error(format!("Curva Lite has no styles of kind “{k}”."))),
            None => Ok(()),
        }
    }
}

/// What a file would give, to show before it is imported and after.
#[derive(Debug, Clone, Default, PartialEq, Serialize)]
pub struct Plan {
    /// By kind: the names of the styles in the file, in order.
    pub contents: BTreeMap<String, Vec<String>>,
    /// By kind: what taking the chosen styles does.
    pub kinds: BTreeMap<String, Imported>,
    /// Kinds in the file that this version does not know. Their styles are left out.
    pub unknown: Vec<String>,
    /// The layers and materials that the chosen styles name.
    pub used: BTreeMap<String, Vec<String>>,
    /// The definitions of them that the file has.
    pub layers: Vec<CarriedLayer>,
    /// The same for materials.
    pub materials: Vec<CarriedMaterial>,
    /// What is left out, and why, to tell the user.
    pub notes: Vec<String>,
}

impl StylesFile {
    /// Read and check a file. A damaged or newer one is refused, with what is wrong.
    pub fn parse(text: &str) -> Result<StylesFile> {
        let raw: Value = serde_json::from_str(text).map_err(|_| {
            Error::new(
                "This is not a file of Curva Lite styles: it cannot be read as text of styles.",
            )
        })?;
        if raw.get("format").and_then(Value::as_str) != Some(FORMAT) {
            return Err(Error::new("This is not a file of Curva Lite styles."));
        }
        if raw
            .get("version")
            .and_then(Value::as_u64)
            .is_some_and(|v| v > u64::from(VERSION))
        {
            return Err(Error::new(NEWER_FILE));
        }
        let file: StylesFile = serde_json::from_value(raw)
            .map_err(|e| Error(format!("This file of styles is damaged ({e}).")))?;
        file.check()?;
        Ok(file)
    }

    fn check(&self) -> Result<()> {
        if self.version == 0 {
            return Err(Error::new(
                "This file of styles is damaged (it has no version).",
            ));
        }
        for (key, list) in &self.kinds {
            if let Some(kind) = style_kinds::find(key) {
                kind.read(list)?;
            }
        }
        let bad = |what: &str| Error(format!("This file of styles is damaged ({what})."));
        if self.layers.iter().any(|l| l.name.trim().is_empty())
            || self.materials.iter().any(|m| m.name.trim().is_empty())
        {
            return Err(bad("a layer or a material has no name"));
        }
        let colour = |c: &Option<String>| c.as_ref().is_none_or(|c| is_colour(c));
        if !self
            .layers
            .iter()
            .all(|l| colour(&l.colour) && colour(&l.print_colour))
            || !self
                .materials
                .iter()
                .all(|m| colour(&m.colour) && (0.0..=1.0).contains(&m.transparency))
        {
            return Err(bad("a colour or a transparency cannot be used"));
        }
        Ok(())
    }

    /// The text to write.
    pub fn text(&self) -> String {
        serde_json::to_string_pretty(self).unwrap_or_default()
    }

    /// What taking the chosen styles into a model would do. The model stays as it is.
    pub fn plan(&self, model: &Model, only: &Selection) -> Result<Plan> {
        only.check()?;
        let mut trial = model.only_styles();
        self.put_in(&mut trial, only)
    }

    /// Put the chosen styles into the styles of a model. Nothing of the file changes.
    pub(crate) fn put_in(&self, model: &mut Model, only: &Selection) -> Result<Plan> {
        only.check()?;
        let mut plan = Plan::default();
        let mut carried = Used::default();
        for (key, list) in &self.kinds {
            let Some(kind) = style_kinds::find(key) else {
                plan.unknown.push(key.clone());
                continue;
            };
            plan.contents.insert(key.clone(), kind.read(list)?);
            let Ok(names) = only.of(key) else { continue };
            let done = kind.import(model, list, names)?;
            let used = kind.used(list, names)?;
            carried.layers.extend(used.layers);
            carried.materials.extend(used.materials);
            plan.kinds.insert(key.clone(), done);
        }
        for key in &plan.unknown {
            plan.notes.push(format!(
                "The styles of kind “{key}” are not known to this version of Curva Lite, so they were left out."
            ));
        }
        for list in self.kinds.values() {
            if mentions_blocks(list) {
                plan.notes
                    .push("Blocks that a style names are left out for now.".into());
                break;
            }
        }
        carried.layers.sort();
        carried.layers.dedup();
        carried.materials.sort();
        carried.materials.dedup();
        plan.layers = self
            .layers
            .iter()
            .filter(|l| carried.layers.contains(&l.name))
            .cloned()
            .collect();
        plan.materials = self
            .materials
            .iter()
            .filter(|m| carried.materials.contains(&m.name))
            .cloned()
            .collect();
        plan.used.insert("layers".into(), carried.layers);
        plan.used.insert("materials".into(), carried.materials);
        Ok(plan)
    }
}

/// Whether a list of styles has a field that names a block.
fn mentions_blocks(list: &Value) -> bool {
    match list {
        Value::Object(map) => map
            .iter()
            .any(|(k, v)| k == "block" || k == "block_name" || mentions_blocks(v)),
        Value::Array(all) => all.iter().any(mentions_blocks),
        _ => false,
    }
}

fn is_colour(text: &str) -> bool {
    text.len() == 7 && text.starts_with('#') && text[1..].bytes().all(|b| b.is_ascii_hexdigit())
}

/// Write styles of a model to a file. Layers and materials are those the chosen styles name, taken from the definitions
/// that Rhino gave.
pub fn export(
    model: &Model,
    only: &Selection,
    layers: &[CarriedLayer],
    materials: &[CarriedMaterial],
) -> Result<StylesFile> {
    only.check()?;
    let mut file = StylesFile {
        format: FORMAT.into(),
        version: VERSION,
        kinds: BTreeMap::new(),
        layers: Vec::new(),
        materials: Vec::new(),
    };
    let mut used = Used::default();
    for kind in style_kinds::kinds() {
        let Ok(names) = only.of(kind.key()) else {
            continue;
        };
        if let Some(list) = kind.export(model, names) {
            let found = kind.used(&list, None)?;
            used.layers.extend(found.layers);
            used.materials.extend(found.materials);
            file.kinds.insert(kind.key().to_owned(), list);
        }
    }
    if file.kinds.is_empty() {
        return Err(Error::new("There are no styles to write."));
    }
    file.layers = layers
        .iter()
        .filter(|l| used.layers.contains(&l.name))
        .cloned()
        .collect();
    file.materials = materials
        .iter()
        .filter(|m| used.materials.contains(&m.name))
        .cloned()
        .collect();
    Ok(file)
}

/// The file of the styles that a new file has: for a template.
pub fn starting() -> StylesFile {
    let model = Model::default();
    export(&model, &Selection::default(), &[], &[]).unwrap_or_else(|_| StylesFile {
        format: FORMAT.into(),
        version: VERSION,
        kinds: BTreeMap::new(),
        layers: Vec::new(),
        materials: Vec::new(),
    })
}

/// The names of the styles of each kind in a model, in order, for a window that lets the user choose.
pub fn contents(model: &Model) -> BTreeMap<String, Vec<String>> {
    style_kinds::kinds()
        .iter()
        .map(|k| (k.key().to_owned(), k.names(model)))
        .collect()
}

/// Import into a model as one edit. Answers what it did.
pub(crate) fn import(model: &mut Model, text: &str, only: &Selection) -> Result<Plan> {
    StylesFile::parse(text)?.put_in(model, only)
}
