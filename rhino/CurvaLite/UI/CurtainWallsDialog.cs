using CurvaLite.Core;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The window with the curtain wall styles.</summary>
internal sealed class CurtainWallsDialog : ValuesWindow<CurtainWallStyle>
{
    private static readonly ProfileChoice[] Members =
        [new(CurtainWallStyle.Mullions, "Mullions", []), new(CurtainWallStyle.Transoms, "Transoms", [])];

    public CurtainWallsDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        AddLength("height", "Height", s => s.Height, (s, v) => s with { Height = v });
        AddLength("cell_width", "Width of cells, about", s => s.CellWidth, (s, v) => s with { CellWidth = v });
        AddLength("storey_height", "Storey height", s => s.StoreyHeight, (s, v) => s with { StoreyHeight = v });
        AddLength("spandrel_height", "Spandrel height", s => s.SpandrelHeight, (s, v) => s with { SpandrelHeight = v });
        AddLength("mullion_width", "Mullion width", s => s.MullionWidth, (s, v) => s with { MullionWidth = v });
        AddLength("mullion_depth", "Mullion depth", s => s.MullionDepth, (s, v) => s with { MullionDepth = v });
        AddLength("transom_width", "Transom width", s => s.TransomWidth, (s, v) => s with { TransomWidth = v });
        AddLength("transom_depth", "Transom depth", s => s.TransomDepth, (s, v) => s with { TransomDepth = v });
        AddChoice("through", "Run through", Members, s => s.Through, (s, key) => s with { Through = key });
        AddToggle("mullion_caps", "Caps on mullions", s => s.MullionCaps, (s, v) => s with { MullionCaps = v });
        AddToggle("transom_caps", "Caps on transoms", s => s.TransomCaps, (s, v) => s with { TransomCaps = v });
        AddLength("cap_depth", "Cap depth", s => s.CapDepth, (s, v) => s with { CapDepth = v });
        AddLength("glass_thickness", "Glass thickness", s => s.GlassThickness, (s, v) => s with { GlassThickness = v });
        AddLength("glass_gap", "Gap behind glass", s => s.GlassGap, (s, v) => s with { GlassGap = v });
        Fill(Table(), new TableRow { ScaleHeight = true });
    }

    /// <inheritdoc/>
    protected override void ShowParts()
    {
        base.ShowParts();
        Show("cap_depth", "Cap depth", Chosen is { MullionCaps: true } or { TransomCaps: true });
    }
}
