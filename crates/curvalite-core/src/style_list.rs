//! The lists of section styles and of drawing styles. Like the list of levels, a list stands alone: the
//! caller keeps it with the document and gives it with each change. Objects keep a whole copy of
//! their style, so a style in a list is only what a new object starts from.

use serde::{Deserialize, Serialize};
use serde_json::Value as Json;

use crate::drawing::DrawingKind;
use crate::drawing_style::DrawingStyle;
use crate::section_style::SectionStyle;
use crate::{Error, Result};

/// The newest version of a saved list that can be read.
const VERSION: u32 = 1;

/// What every kind of style in these lists has in common.
pub trait Named: Clone + PartialEq + Serialize + for<'a> Deserialize<'a> {
    /// What it is for, for the user.
    const OF: &'static str;
    /// The styles of a new file. The first one cannot be deleted.
    fn starting() -> Vec<Self>;
    /// Its name.
    fn name(&self) -> &str;
    /// Give it a name.
    fn set_name(&mut self, name: String);
    /// Whether its values can be used.
    fn check(&self) -> Result<()>;
    /// Whether it has something that the published 0.1.3 does not know. Its list then has the new version.
    fn needs_next(&self) -> bool {
        false
    }
}

impl Named for SectionStyle {
    const OF: &'static str = "section lines";
    fn starting() -> Vec<Self> {
        vec![SectionStyle::default()]
    }
    fn name(&self) -> &str {
        &self.name
    }
    fn set_name(&mut self, name: String) {
        self.name = name;
    }
    fn check(&self) -> Result<()> {
        SectionStyle::check(self)
    }
    fn needs_next(&self) -> bool {
        SectionStyle::needs_next(self)
    }
}

/// A style of plan drawings, in a list of its own.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(transparent)]
pub struct PlanStyle(pub DrawingStyle);

/// A style of section drawings, in a list of its own.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(transparent)]
pub struct SectionViewStyle(pub DrawingStyle);

macro_rules! drawing_list {
    ($name:ident, $kind:expr, $of:expr) => {
        impl Named for $name {
            const OF: &'static str = $of;
            fn starting() -> Vec<Self> {
                vec![$name(DrawingStyle::starting($kind))]
            }
            fn name(&self) -> &str {
                &self.0.name
            }
            fn set_name(&mut self, name: String) {
                self.0.name = name;
            }
            fn check(&self) -> Result<()> {
                if self.0.of != $kind {
                    return Err(Error::new("This style is for the other kind of drawing."));
                }
                self.0.check()
            }
            fn needs_next(&self) -> bool {
                self.0.needs_next()
            }
        }
    };
}

drawing_list!(PlanStyle, DrawingKind::Plan, "plan drawings");
drawing_list!(SectionViewStyle, DrawingKind::Section, "section drawings");

/// A list of styles as it is saved.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct StyleList<T> {
    /// Version of the saved data.
    pub version: u32,
    /// The styles, in the order they were made.
    pub styles: Vec<T>,
}

/// A change to a list.
#[derive(Debug, Clone, Deserialize)]
#[serde(tag = "do", rename_all = "snake_case", deny_unknown_fields)]
pub enum StyleEdit<T> {
    /// A new style. A name that is taken gets a number.
    Add {
        /// The style.
        style: T,
    },
    /// A copy of a style with a new name.
    Duplicate {
        /// The name of the style to copy.
        name: String,
    },
    /// Change a style, and maybe its name.
    Change {
        /// The name that it has now.
        name: String,
        /// How it is to be.
        style: T,
    },
    /// Take a style away. `used` are the names that objects still have: those stay.
    Delete {
        /// The style.
        name: String,
        /// Names that are in use.
        #[serde(default)]
        used: Vec<String>,
    },
}

impl<T: Named> StyleList<T> {
    /// The list of a new file.
    pub fn starting() -> StyleList<T> {
        StyleList {
            version: VERSION,
            styles: T::starting(),
        }
    }

    /// The list that a file has. Damaged data and no data give the list of a new file.
    pub fn read(saved: &Json) -> Result<StyleList<T>> {
        if saved
            .get("version")
            .and_then(Json::as_u64)
            .is_some_and(|v| v > u64::from(crate::versions::DRAWING_STYLES))
        {
            return Err(Error::new(
                "The styles of this file were made by a newer version of Curva Lite. They stay as \
                 they are. Update Curva Lite to change them.",
            ));
        }
        let read = StyleList::<T>::deserialize(saved).ok();
        Ok(read
            .filter(|l| !l.styles.is_empty() && l.styles.iter().all(|s| s.check().is_ok()))
            .unwrap_or_else(StyleList::starting))
    }

    fn position(&self, name: &str) -> Result<usize> {
        let same = |s: &T| s.name().eq_ignore_ascii_case(name.trim());
        self.styles
            .iter()
            .position(same)
            .ok_or_else(|| Error(format!("There is no style “{name}” for {}.", T::OF)))
    }

    fn is_free(&self, name: &str, but: Option<usize>) -> bool {
        let same =
            |(i, s): (usize, &T)| Some(i) != but && s.name().eq_ignore_ascii_case(name.trim());
        !self.styles.iter().enumerate().any(same)
    }

    fn free_name(&self, base: &str) -> String {
        let base = base.trim();
        if self.is_free(base, None) {
            return base.to_owned();
        }
        (2..)
            .map(|n| format!("{base} {n}"))
            .find(|n| self.is_free(n, None))
            .unwrap_or_default()
    }

    /// Change the list. When the change is refused, it stays as it was.
    pub fn apply(&self, edit: &StyleEdit<T>) -> Result<StyleList<T>> {
        let mut next = self.clone();
        match edit {
            StyleEdit::Add { style } => {
                style.check()?;
                let mut style = style.clone();
                style.set_name(next.free_name(style.name()));
                next.styles.push(style);
            }
            StyleEdit::Duplicate { name } => {
                let mut style = next.styles[next.position(name)?].clone();
                style.set_name(next.free_name(&format!("{} copy", style.name())));
                next.styles.push(style);
            }
            StyleEdit::Change { name, style } => {
                style.check()?;
                let at = next.position(name)?;
                if !next.is_free(style.name(), Some(at)) {
                    return Err(Error(format!(
                        "There is a style “{}” already.",
                        style.name().trim()
                    )));
                }
                // The first style keeps its place, and a change never moves it.
                next.styles[at] = style.clone();
            }
            StyleEdit::Delete { name, used } => {
                let at = next.position(name)?;
                if at == 0 {
                    return Err(Error(format!(
                        "“{}” is the style that new objects start with. It cannot be deleted.",
                        next.styles[0].name()
                    )));
                }
                if used.iter().any(|u| u.eq_ignore_ascii_case(name.trim())) {
                    return Err(Error(format!(
                        "“{}” is still used by {}. Give them another style first.",
                        next.styles[at].name(),
                        T::OF
                    )));
                }
                next.styles.remove(at);
            }
        }
        next.version = if next.styles.iter().any(Named::needs_next) {
            crate::versions::DRAWING_STYLES
        } else {
            VERSION
        };
        Ok(next)
    }

    /// The style with this name.
    pub fn find(&self, name: &str) -> Option<&T> {
        self.position(name).ok().map(|i| &self.styles[i])
    }
}
