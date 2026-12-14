using CurvaLite.Core;
using Eto.Forms;
using Rhino;
using WindowStyle = CurvaLite.Core.WindowStyle;

namespace CurvaLite.UI;

/// <summary>The window with the window styles.</summary>
internal sealed class WindowsDialog : ValuesWindow<WindowStyle>
{
    private const int MostLeaves = 3;

    private static readonly ProfileChoice[] Counts =
        [.. Enumerable.Range(1, MostLeaves).Select(n => new ProfileChoice($"{n}", $"{n}", []))];

    private static readonly ProfileChoice[] Ways =
    [
        new("fixed", "Fixed", []), new("side_start", "Opens at the side, hinges at start", []),
        new("side_end", "Opens at the side, hinges at end", []), new("tilt", "Tilts", []),
    ];

    public WindowsDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        AddLength("width", "Width", s => s.Width, (s, v) => s with { Width = v });
        AddLength("height", "Height", s => s.Height, (s, v) => s with { Height = v });
        // A new leaf opens like the last one.
        AddChoice("leaves", "Leaves", Counts, s => $"{s.Leaves.Length}", (s, count) => s with
        {
            Leaves = [.. Enumerable.Range(0, int.Parse(count)).Select(i => s.Leaves[Math.Min(i, s.Leaves.Length - 1)])],
        });
        for (int leaf = 0; leaf < MostLeaves; leaf++)
        {
            int i = leaf;
            AddChoice($"leaf_{i + 1}", $"Leaf {i + 1}", Ways, s => s.Leaves.ElementAtOrDefault(i),
                (s, way) => s with { Leaves = [.. s.Leaves.Select((old, n) => n == i ? way : old)] });
        }
        AddLength("frame_width", "Frame width", s => s.FrameWidth, (s, v) => s with { FrameWidth = v });
        AddLength("frame_depth", "Frame depth", s => s.FrameDepth, (s, v) => s with { FrameDepth = v });
        AddChoice("frame_material", "Frame material", draft.Windows.Materials, s => s.FrameMaterial, (s, key) => s with { FrameMaterial = key });
        AddLength("leaf_width", "Sash width", s => s.LeafWidth, (s, v) => s with { LeafWidth = v });
        AddLength("leaf_depth", "Sash depth", s => s.LeafDepth, (s, v) => s with { LeafDepth = v });
        AddLength("glass_thickness", "Glass thickness", s => s.GlassThickness, (s, v) => s with { GlassThickness = v });
        AddCount("bar_rows", "Glazing bar rows", s => s.BarRows, (s, v) => s with { BarRows = v });
        AddCount("bar_columns", "Glazing bar columns", s => s.BarColumns, (s, v) => s with { BarColumns = v });
        AddLength("bar_width", "Glazing bar width", s => s.BarWidth, (s, v) => s with { BarWidth = v });
        AddToggle("interior_sill", "Interior sill", s => s.InteriorSill, (s, v) => s with { InteriorSill = v });
        AddToggle("exterior_sill", "Exterior sill", s => s.ExteriorSill, (s, v) => s with { ExteriorSill = v });
        AddLength("sill_projection", "Sill projection", s => s.SillProjection, (s, v) => s with { SillProjection = v });
        Fill(Table(), new TableRow { ScaleHeight = true });
    }

    /// <inheritdoc/>
    protected override void ShowParts()
    {
        base.ShowParts();
        WindowStyle? s = Chosen;
        for (int i = 1; i <= MostLeaves; i++)
        {
            Show($"leaf_{i}", $"Leaf {i}", i <= s?.Leaves.Length);
        }
        // What does nothing now is not shown.
        bool hasSash = s is not null && s.Leaves.Any(l => l != "fixed");
        Show("leaf_width", "Sash width", hasSash);
        Show("leaf_depth", "Sash depth", hasSash);
        Show("bar_width", "Glazing bar width", s is { BarRows: > 0 } or { BarColumns: > 0 });
        Show("sill_projection", "Sill projection", s is { InteriorSill: true } or { ExteriorSill: true });
    }
}
