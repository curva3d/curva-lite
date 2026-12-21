//! The one list of the kinds of styles. Carrying styles between files (`style_transfer`), templates and the change of unit go
//! through it, so a new kind of style is carried by adding one line to [`kinds`], and nothing else.

use serde::Serialize;
use serde::de::DeserializeOwned;
use serde_json::Value;

use crate::attributes::{Attribute, Choice};
use crate::model::Model;
use crate::styles::{self, Style, StyleList};
use crate::{Error, Result};

/// What an import did to the styles of one kind.
#[derive(Debug, Clone, Default, PartialEq, Serialize)]
pub struct Imported {
    /// The styles that were new, with the name they have now.
    pub added: Vec<String>,
    /// The styles that are in the model already, the same in every value.
    pub same: Vec<String>,
    /// The styles that had to take another name, with the name they had and have.
    pub renamed: Vec<(String, String)>,
}

/// What styles name that only Rhino has.
#[derive(Debug, Clone, Default, PartialEq)]
pub struct Used {
    /// Layers, by their full name.
    pub layers: Vec<String>,
    /// Render materials, by name.
    pub materials: Vec<String>,
}

/// One kind of style, as a list of the model.
pub(crate) trait Kind {
    /// How the file calls it: what the core calls the kind of object.
    fn key(&self) -> &'static str;
    /// The names of the styles in the model, in the order the user sees.
    fn names(&self, model: &Model) -> Vec<String>;
    /// The list of the model as saved, or only the styles with these names. `None` when it has none of them.
    fn export(&self, model: &Model, only: Option<&[String]>) -> Option<Value>;
    /// Check a list that a file has. It answers the names of its styles, in order.
    fn read(&self, list: &Value) -> Result<Vec<String>>;
    /// Put the styles of a list into the model, or those with these names.
    fn import(&self, model: &mut Model, list: &Value, only: Option<&[String]>) -> Result<Imported>;
    /// Make every length of every style of the model this many times larger.
    fn scale(&self, model: &mut Model, factor: f64) -> Result<()>;
    /// What the styles of a list name that Rhino has, or only those with these names.
    fn used(&self, list: &Value, only: Option<&[String]>) -> Result<Used>;
}

struct Of<S: 'static> {
    key: &'static str,
    get: fn(&Model) -> &Vec<S>,
    get_mut: fn(&mut Model) -> &mut Vec<S>,
}

/// Every kind of style, in the order the styles windows have them. Add a kind here.
pub(crate) fn kinds() -> Vec<Box<dyn Kind>> {
    macro_rules! kinds {
        ($(($key:literal, $field:ident)),* $(,)?) => {
            vec![$(Box::new(Of {
                key: $key,
                get: |m: &Model| &m.$field,
                get_mut: |m: &mut Model| &mut m.$field,
            })),*]
        };
    }
    kinds![
        ("wall", styles),
        ("slab", slab_styles),
        ("roof", roof_styles),
        ("column", column_styles),
        ("beam", beam_styles),
        ("window", window_styles),
        ("stair", stair_styles),
        ("railing", railing_styles),
        ("curtain_wall", curtain_wall_styles),
        ("space", space_styles),
        ("tag", tag_styles),
        ("table", table_styles),
        ("door", door_styles),
        ("opening", opening_styles),
        ("guide", guide_styles),
        ("opening_elevation", opening_elevation_styles),
        ("own_profile", own_profile_styles),
        ("furniture", furniture_styles),
        ("element", element_styles),
        ("annotation", annotation_styles),
    ]
}

/// The kind with this key.
pub(crate) fn find(key: &str) -> Option<Box<dyn Kind>> {
    kinds().into_iter().find(|k| k.key() == key)
}

impl<S: Style + Serialize + DeserializeOwned> Of<S> {
    fn parse(&self, list: &Value) -> Result<StyleList<S>> {
        let damaged = |why: String| {
            Error(format!(
                "The {} styles in the file are damaged ({why}).",
                self.key.replace('_', " ")
            ))
        };
        let list: StyleList<S> =
            serde_json::from_value(list.clone()).map_err(|e| damaged(e.to_string()))?;
        if list.version > S::VERSION {
            return Err(Error::new(crate::model::NEWER));
        }
        for style in &list.styles {
            style
                .check()
                .map_err(|e| damaged(format!("“{}”: {e}", style.name())))?;
            if !style.of().replace(' ', "_").eq(self.key) {
                return Err(damaged(format!(
                    "“{}” is not a style of this kind",
                    style.name()
                )));
            }
        }
        Ok(list)
    }

    fn chosen<'a>(list: &'a StyleList<S>, only: Option<&[String]>) -> Vec<&'a S> {
        list.styles
            .iter()
            .filter(|s| only.is_none_or(|names| names.iter().any(|n| n == s.name())))
            .collect()
    }
}

impl<S: Style + Serialize + DeserializeOwned> Kind for Of<S> {
    fn key(&self) -> &'static str {
        self.key
    }

    fn names(&self, model: &Model) -> Vec<String> {
        (self.get)(model)
            .iter()
            .map(|s| s.name().to_owned())
            .collect()
    }

    fn export(&self, model: &Model, only: Option<&[String]>) -> Option<Value> {
        let all = (self.get)(model);
        let chosen: Vec<S> = all
            .iter()
            .filter(|s| only.is_none_or(|names| names.iter().any(|n| n == s.name())))
            .cloned()
            .collect();
        if chosen.is_empty() {
            return None;
        }
        serde_json::to_value(StyleList::new(&chosen)).ok()
    }

    fn read(&self, list: &Value) -> Result<Vec<String>> {
        let list = self.parse(list)?;
        Ok(list.styles.iter().map(|s| s.name().to_owned()).collect())
    }

    fn import(&self, model: &mut Model, list: &Value, only: Option<&[String]>) -> Result<Imported> {
        let list = self.parse(list)?;
        let known = (self.get_mut)(model);
        let mut done = Imported::default();
        for style in Self::chosen(&list, only) {
            let mut style = styles::tidied(&style.clone().updated(list.version))?;
            let was = style.name().to_owned();
            let before = known.len();
            style = styles::adopt(known, style);
            if known.len() == before {
                done.same.push(was);
            } else if style.name() == was {
                done.added.push(was);
            } else {
                done.renamed.push((was, style.name().to_owned()));
            }
        }
        Ok(done)
    }

    fn scale(&self, model: &mut Model, factor: f64) -> Result<()> {
        let known = (self.get_mut)(model);
        let mut scaled = Vec::with_capacity(known.len());
        for style in known.iter() {
            let mut value = serde_json::to_value(style).map_err(|e| Error(e.to_string()))?;
            crate::style_scale::scale_value(&mut value, factor);
            let next: S = serde_json::from_value(value).map_err(|e| Error(e.to_string()))?;
            next.check()
                .map_err(|e| Error(format!("“{}” cannot be scaled: {e}", style.name())))?;
            scaled.push(next);
        }
        *known = scaled;
        Ok(())
    }

    fn used(&self, list: &Value, only: Option<&[String]>) -> Result<Used> {
        let list = self.parse(list)?;
        let mut used = Used::default();
        for style in Self::chosen(&list, only) {
            for (_, attributes) in style.all_attributes() {
                for (attribute, choice) in attributes {
                    let Choice::Own(Value::String(name)) = choice else {
                        continue;
                    };
                    match attribute {
                        Attribute::Layer => used.layers.push(name.clone()),
                        Attribute::Material => used.materials.push(name.clone()),
                        _ => {}
                    }
                }
            }
        }
        used.layers.sort();
        used.layers.dedup();
        used.materials.sort();
        used.materials.dedup();
        Ok(used)
    }
}
