//! Roof styles: the layers of a roof, measured square to its slopes, and how its objects look.

use std::sync::LazyLock;

use serde::{Deserialize, Serialize};

use crate::Result;
use crate::attributes::{self, Attributes, Looks, StyleAttributes};
use crate::styles::{Layer, LayerKind, Layered, Style};

/// The starting roof style: the layers that OPO's roof starts with.
pub const ROOF_STYLE: &str = "Concrete roof 365 mm";

/// A roof style.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct RoofStyle {
    /// Name. No other roof style in the file has it.
    pub name: String,
    /// Layers, from the top of the roof to its bottom. They are as thick as measured square to the slope.
    pub layers: Vec<Layer>,
    /// How its objects look, where that is not as the object itself says.
    #[serde(default, skip_serializing_if = "StyleAttributes::is_plain")]
    pub attributes: StyleAttributes,
}

static STARTING_ROOFS: LazyLock<[RoofStyle; 2]> = LazyLock::new(|| {
    use LayerKind::{Core, Finish};
    let style = |name: &str, all: &[(&str, f64, LayerKind)]| RoofStyle {
        name: name.into(),
        layers: all
            .iter()
            .map(|&(name, thickness, kind)| Layer {
                name: name.into(),
                thickness,
                kind,
                attributes: Attributes::new(),
                wrap: Default::default(),
                function: Default::default(),
            })
            .collect(),
        attributes: StyleAttributes::default(),
    };
    [
        style(
            ROOF_STYLE,
            &[
                ("Membrane", 0.005, Finish),
                ("Insulation", 0.16, Finish),
                ("Concrete", 0.2, Core),
            ],
        ),
        style("Concrete 200 mm", &[("Concrete", 0.2, Core)]),
    ]
});

/// The roof styles that a new file has.
pub fn starting_roof_styles() -> &'static [RoofStyle] {
    &*STARTING_ROOFS
}

impl Style for RoofStyle {
    const VERSION: u32 = 2;
    const PLAIN: u32 = 1;
    const PART: &'static str = "layers";

    fn needs_next(&self) -> bool {
        self.layers.iter().any(|l| !l.function.is_none())
    }

    fn of(&self) -> &'static str {
        "roof"
    }

    fn starting_like(&self) -> &'static [RoofStyle] {
        starting_roof_styles()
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

    fn all_attributes(&self) -> Vec<(bool, &Attributes)> {
        let layers = self.layers.iter().map(|l| (true, &l.attributes));
        std::iter::once((false, &self.attributes.own))
            .chain(layers)
            .collect()
    }

    fn all_attributes_mut(&mut self) -> Vec<(bool, &mut Attributes)> {
        let layers = self.layers.iter_mut().map(|l| (true, &mut l.attributes));
        std::iter::once((false, &mut self.attributes.own))
            .chain(layers)
            .collect()
    }

    fn looks(&self) -> Looks {
        let layers: Vec<&Attributes> = self.layers.iter().map(|l| &l.attributes).collect();
        attributes::looks_of_layers(&self.attributes.own, &layers)
    }

    fn check(&self) -> Result<()> {
        self.check_layers()
    }
}

impl Layered for RoofStyle {
    fn layers(&self) -> &[Layer] {
        &self.layers
    }

    /// Those that OPO declares for the layers of a roof.
    fn limits() -> [f64; 2] {
        [0.001, 3.0]
    }
}
