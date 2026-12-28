//! The casement with glazing bars, from OPO's casement object as it is in library commit b0312fa, vendored as
//! `window-casement-bars`.
//!
//! That object puts its glazing bars on the leaf, over the glass of the sash or of the frame of a fixed panel, and
//! they move with the sash. The old casement object (`window-casement`) puts them between the faces of the wall, which
//! is why a window with bars needed the rule in `FITS` that the bars sit on both sides of the glass.
//!
//! The style decides which object a window uses: `WindowStyle::bars_on_leaf`. It is set for a style with bars that is
//! made or changed in 0.1.5, and it is absent from older files, so their windows keep the old casement. A style with it
//! needs the save number `versions::CASEMENT_BARS`, which 0.1.4 refuses.

use crate::window::WindowStyle;

/// The object, below the folder that ships with the plug-in. It is added beside the old casement, not in its place.
pub(crate) const CASEMENT_BARS: &str = "library/objects/window-casement-bars";

/// Whether a window of this style has glazing bars at all.
pub(crate) fn has_bars(style: &WindowStyle) -> bool {
    style.bar_rows > 0 || style.bar_columns > 0
}

#[cfg(test)]
mod tests {
    use super::has_bars;
    use crate::window::WindowStyle;

    fn starting() -> WindowStyle {
        crate::window::starting_window_styles()[0].clone()
    }

    #[test]
    fn a_style_with_bars_has_them_and_one_without_does_not() {
        let mut style = starting();
        assert!(!has_bars(&style));
        style.bar_rows = 2;
        assert!(has_bars(&style));
    }

    #[test]
    fn an_old_style_file_has_no_bars_on_leaf() {
        let style: WindowStyle = serde_json::from_str(
            &serde_json::to_string(&starting())
                .unwrap()
                .replace(",\"bars_on_leaf\":false", ""),
        )
        .unwrap();
        assert!(!style.bars_on_leaf);
    }
}
