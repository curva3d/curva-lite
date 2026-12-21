//! Which size a column or beam has: one of its style, by name, or `Other`, with sizes of its own.

use serde_json::{Map, Value as Json, json};

use crate::member::{Member, MemberSettings};
use crate::profile::{Profile, ProfileStyle};
use crate::rebuild::round;
use crate::{Error, Result};

/// The settings with a size of its own.
const OWN: [&str; 5] = [
    "width",
    "depth",
    "web_thickness",
    "flange_thickness",
    "wall_thickness",
];

impl MemberSettings {
    /// Its own sizes, in the order of `OWN`.
    pub(crate) fn own_sizes_mut(&mut self) -> [&mut Option<f64>; 5] {
        [
            &mut self.width,
            &mut self.depth,
            &mut self.web_thickness,
            &mut self.flange_thickness,
            &mut self.wall_thickness,
        ]
    }

    fn own_sizes(&self) -> [Option<f64>; 5] {
        [
            self.width,
            self.depth,
            self.web_thickness,
            self.flange_thickness,
            self.wall_thickness,
        ]
    }
}

fn numbers(p: &Profile) -> [f64; 5] {
    [
        p.width,
        p.depth,
        p.web_thickness,
        p.flange_thickness,
        p.wall_thickness,
    ]
}

/// Give a saved one from before sizes had names the name of the size that it has.
pub(crate) fn name_old(saved: &mut Json) {
    let sizes = saved["style"]["sizes"].as_array();
    let first = sizes.and_then(|s| s.first()).map(|s| s["name"].clone());
    let Some(settings) = saved.get_mut("settings").and_then(Json::as_object_mut) else {
        return;
    };
    let has_own = OWN
        .iter()
        .any(|k| settings.get(*k).is_some_and(|v| !v.is_null()));
    if !settings.contains_key("profile") && !has_own {
        let name = first.unwrap_or_else(|| json!(crate::profile::ONLY_SIZE));
        settings.insert("profile".into(), name);
    }
}

impl Member {
    /// The profile of its style in the size that it has, or in the first one when it has its own.
    fn profile_of_style(&self) -> Profile {
        let named = self.settings.profile.as_deref();
        let sized = named.and_then(|name| self.style.sized(name));
        sized.unwrap_or(self.style.profile)
    }

    /// Its profile as large as in its style. `size` turns a length of it into one of the style.
    pub(crate) fn profile(&self, size: impl Fn(f64) -> f64) -> Profile {
        let mut profile = self.profile_of_style();
        let own = self.settings.own_sizes();
        let [width, depth, web, flange, wall] = own.map(|v| v.map(&size));
        profile.width = width.unwrap_or(profile.width);
        profile.depth = depth.unwrap_or(profile.depth);
        profile.web_thickness = web.unwrap_or(profile.web_thickness);
        profile.flange_thickness = flange.unwrap_or(profile.flange_thickness);
        profile.wall_thickness = wall.unwrap_or(profile.wall_thickness);
        profile
    }

    /// The width and depth of its profile: its own, or those of its style.
    pub(crate) fn profile_size(&self) -> [f64; 2] {
        let (s, of) = (&self.settings, self.profile_of_style());
        let width = s.width.unwrap_or(of.width * self.scale);
        [width, s.depth.unwrap_or(of.depth * self.scale)]
    }

    /// Whether an older Curva Lite would draw it in another size.
    pub(crate) fn needs_newest(&self) -> bool {
        let [_, _, others @ ..] = self.settings.own_sizes();
        !self.style.sizes.is_empty() || others.iter().any(Option::is_some)
    }

    /// Keep these sizes as its own.
    fn keep(&mut self, profile: &Profile) {
        self.settings.profile = None;
        let scale = self.scale;
        let all = self.settings.own_sizes_mut();
        for (own, of_style) in all.into_iter().zip(numbers(profile)) {
            own.get_or_insert(round(of_style * scale));
        }
    }

    /// Make the settings of its size agree after the user changed those in `keys`. `before` is the
    /// profile that it had.
    pub(crate) fn settle_size(
        &mut self,
        keys: &Map<String, Json>,
        before: Option<&Profile>,
    ) -> Result<()> {
        let has_own = self.settings.own_sizes().iter().any(Option::is_some);
        let names_own = OWN
            .iter()
            .any(|k| keys.get(*k).is_some_and(|v| !v.is_null()));
        let names_size = keys.contains_key("profile");
        if names_own {
            // A typed size makes it `Other`.
            self.settings.profile = None;
            return Ok(());
        }
        if names_size && let Some(name) = self.settings.profile.clone() {
            if self.style.sized(&name).is_none() {
                return Err(Error(format!("There is no size named “{name}”.")));
            }
            for own in self.settings.own_sizes_mut() {
                *own = None;
            }
            return Ok(());
        }
        // Placing sends every setting, so there an empty name is no choice of `Other`.
        if names_size && let Some(before) = before {
            self.keep(before);
            return Ok(());
        }
        // Another style may not have this size, and one without sizes of its own has the first.
        let named = self.settings.profile.as_deref();
        if !has_own && named.and_then(|n| self.style.sized(n)).is_none() {
            let first = self.style.size_names()[0].to_string();
            self.settings.profile = Some(first);
        }
        Ok(())
    }

    /// Take another version of its style. A size that only got another name stays, and one that is gone
    /// becomes its own.
    pub(crate) fn follow_style(&mut self, style: &ProfileStyle) {
        if let Some(name) = self.settings.profile.clone()
            && style.sized(&name).is_none()
        {
            match style.renamed(&self.style, &name) {
                Some(now) => self.settings.profile = Some(now),
                None => self.keep(&self.profile_of_style()),
            }
        }
        self.settings.style.clone_from(&style.name);
        self.style = style.clone();
    }

    /// Check that its size is one of its style, as a record from elsewhere may say anything.
    pub(crate) fn check_size_name(&self) -> Result<()> {
        match self.settings.profile.as_deref() {
            Some(name) if self.style.sized(name).is_none() => {
                Err(Error(format!("There is no size named “{name}”.")))
            }
            _ => Ok(()),
        }
    }

    /// The style in the file, for a member that chooses it anew.
    pub(crate) fn choose_style(&mut self, style: &ProfileStyle) {
        self.settings.style = style.name.clone();
        self.style = style.clone();
        self.keep_values();
    }
}
