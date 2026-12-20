//! Requests about carrying styles between files and templates. The format is the core's: see `style_transfer`.

use std::collections::BTreeMap;

use curvalite_core::style_transfer::{self, CarriedLayer, CarriedMaterial, Selection, StylesFile};
use curvalite_core::{Model, Result};
use serde_json::{Value as Json, json};

/// What a file of styles has, and what taking from it would do to a model.
pub fn plan(model: &Model, text: &str, only: &Selection) -> Result<Json> {
    let file = StylesFile::parse(text)?;
    let plan = file.plan(model, only)?;
    Ok(json!({ "plan": plan, "text": file.text() }))
}

/// The text of a file with the chosen styles of a model.
pub fn export(
    model: &Model,
    only: &Selection,
    layers: &[CarriedLayer],
    materials: &[CarriedMaterial],
) -> Result<Json> {
    let file = style_transfer::export(model, only, layers, materials)?;
    Ok(json!({ "text": file.text(), "kinds": file.kinds.keys().collect::<Vec<_>>() }))
}

/// The file of the styles of a new file, for a template.
pub fn starting() -> Json {
    json!({ "text": style_transfer::starting().text() })
}

/// A file made of the saved lists that a Rhino file has, by the name of the kind.
pub fn from_lists(
    lists: &BTreeMap<String, Option<String>>,
    layers: Vec<CarriedLayer>,
    materials: Vec<CarriedMaterial>,
) -> Result<Json> {
    let mut file = StylesFile {
        format: style_transfer::FORMAT.into(),
        version: style_transfer::VERSION,
        kinds: BTreeMap::new(),
        layers,
        materials,
    };
    for (key, text) in lists {
        // A damaged list is left out: objects have their style in their own record too.
        if let Some(Ok(list)) = text.as_deref().map(serde_json::from_str::<Json>) {
            file.kinds.insert(key.clone(), list);
        }
    }
    if file.kinds.is_empty() {
        return Err(curvalite_core::Error::new(
            "This file has no Curva Lite styles.",
        ));
    }
    let text = file.text();
    // The core checks what it made.
    StylesFile::parse(&text)?;
    Ok(json!({ "text": text }))
}
