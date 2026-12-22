using CurvaLite.Core;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The window with the railing styles.</summary>
internal sealed class RailingsDialog : ValuesWindow<RailingStyle>
{
    /// <summary>The diameter that a top rail starts with.</summary>
    private const double Rail = 0.05;

    private static readonly ProfileChoice[] Infills =
        [new(RailingStyle.Balusters, "Balusters", []), new(RailingStyle.Bars, "Horizontal bars", []), new(RailingStyle.Glass, "Glass panel", []), new(RailingStyle.Mesh, "Mesh panel", [])];

    public RailingsDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        AddLength("height", "Height", s => s.Height, (s, v) => s with { Height = v });
        AddLength("post_spacing", "Distance of posts", s => s.PostSpacing, (s, v) => s with { PostSpacing = v });
        AddLength("post_size", "Size of posts", s => s.PostSize, (s, v) => s with { PostSize = v });
        // Balusters hang from the top rail.
        AddChoice("infill", "Infill", Infills, s => s.Infill,
            (s, key) => s with { Infill = key, TopRail = key == RailingStyle.Balusters ? s.TopRail ?? Rail : s.TopRail });
        AddToggle("has_top_rail", "Top rail", s => s.TopRail is not null, (s, v) => s with { TopRail = v ? Rail : null });
        AddLength("top_rail", "Top rail diameter", s => s.TopRail ?? 0, (s, v) => s with { TopRail = v });
        AddLength("clear_gap", "Gap", s => s.ClearGap, (s, v) => s with { ClearGap = v });
        AddLength("infill_diameter", "Diameter", s => s.InfillDiameter, (s, v) => s with { InfillDiameter = v });
        AddLength("panel_thickness", "Panel thickness", s => s.PanelThickness, (s, v) => s with { PanelThickness = v });
        AddLength("bottom_gap", "Gap at the bottom", s => s.BottomGap, (s, v) => s with { BottomGap = v });
        Fill(Table(), new TableRow { ScaleHeight = true });
    }

    /// <inheritdoc/>
    protected override void ShowParts()
    {
        base.ShowParts();
        bool hasBars = Chosen?.Infill == RailingStyle.Bars;
        bool hasPanel = Chosen?.Infill is RailingStyle.Glass or RailingStyle.Mesh;
        Show("has_top_rail", "Top rail", hasBars || hasPanel);
        Show("top_rail", "Top rail diameter", Chosen?.TopRail is not null);
        Show("clear_gap", hasBars ? "Gap between bars" : "Gap of balusters", !hasPanel);
        Show("infill_diameter", hasBars ? "Bar diameter" : "Baluster diameter", !hasPanel);
        Show("panel_thickness", "Panel thickness", hasPanel);
    }
}
