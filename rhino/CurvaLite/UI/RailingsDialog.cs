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
        // The spacing is axis to axis, as VisualARQ measures it. The core stores the clear gap, so the gap is the spacing less the
        // diameter, and a change of the diameter keeps the spacing.
        AddLength("spacing", "Distance", s => s.ClearGap + s.InfillDiameter, (s, v) => s with { ClearGap = v - s.InfillDiameter });
        AddLength("infill_diameter", "Diameter", s => s.InfillDiameter, (s, v) => s with { InfillDiameter = v, ClearGap = s.ClearGap + s.InfillDiameter - v });
        AddLength("panel_thickness", "Panel thickness", s => s.PanelThickness, (s, v) => s with { PanelThickness = v });
        AddLength("bottom_gap", "Gap at the bottom", s => s.BottomGap, (s, v) => s with { BottomGap = v });
        railingParts = new StylePartList(
            [new("Parts", [])], _ => true, (_, _) => { }, ShowStyle, MovePart, RemovePart,
            [.. RailingPartList.Kinds.Select(kind => (RailingPartList.Label(kind), (Action)(() => AddPart(kind))))]);
        AddControl("railing_parts", "Parts", railingParts, _ => { });
        // The page of values of the chosen part: its size and its distance. A baluster or bar has its distance axis to axis,
        // and a change of its size keeps that distance.
        AddLength("part_size", "Size", s => PartOf(s).Size,
            (s, v) => EditPart(s, (kind, size, spacing) => (v, IsInfill(kind) ? spacing + size - v : spacing)));
        AddLength("part_spacing", "Distance", s => IsInfill(PartOf(s).Kind) ? PartOf(s).Spacing + PartOf(s).Size : PartOf(s).Spacing,
            (s, v) => EditPart(s, (kind, size, _) => (size, IsInfill(kind) ? v - size : v)));
        Fill(Table(), new TableRow { ScaleHeight = true });
    }

    /// <summary>The list of the parts of the chosen style, with its arrows, for tests.</summary>
    internal StylePartList? RailingParts => railingParts;

    private StylePartList? railingParts;

    /// <summary>Show the chosen style's parts in the list: its own list, or those its fixed values give.</summary>
    private void RefreshParts()
    {
        if (railingParts is null || Chosen is not { } style)
        {
            return;
        }
        string[] titles = RailingPartList.Titles(RailingPartList.Of(style));
        railingParts.SetParts([.. titles.Select(t => new StylePartEntry(t, []))]);
    }

    /// <summary>Save the chosen style with this list of parts. The rows and the list are shown again here: a change made
    /// in the draft is not followed by a new selection.</summary>
    private void SaveParts(RailingStyle style, System.Text.Json.Nodes.JsonArray parts)
    {
        TryChange(style, style with { Parts = parts });
        RefreshParts();
        ShowParts();
    }

    /// <summary>Add a part of the kind at the end of the chosen style's list, with the size and spacing its fixed values give.</summary>
    private void AddPart(string kind)
    {
        if (Chosen is not { } style)
        {
            return;
        }
        (double size, double spacing) = RailingPartList.Defaults(style, kind);
        SaveParts(style, RailingPartList.Added(RailingPartList.Of(style), kind, size, spacing));
    }

    /// <summary>Take the part with this number out of the chosen style's list. A style keeps at least one part.</summary>
    private void RemovePart(int index)
    {
        if (Chosen is not { } style)
        {
            return;
        }
        System.Text.Json.Nodes.JsonArray parts = RailingPartList.Of(style);
        if (index >= 0 && index < parts.Count && parts.Count > 1)
        {
            SaveParts(style, RailingPartList.Removed(parts, index));
        }
    }

    /// <summary>Move a part of the chosen style one place up or down, and save the style with its list.</summary>
    private void MovePart(int index, bool up)
    {
        if (Chosen is not { } style)
        {
            return;
        }
        System.Text.Json.Nodes.JsonArray parts = RailingPartList.Of(style);
        if (RailingPartList.CanMove(parts, index, up))
        {
            SaveParts(style, RailingPartList.Moved(parts, index, up));
        }
    }

    /// <summary>The kind, size and spacing of the chosen part of a style: its own list, or the parts its fixed values give.</summary>
    private (string Kind, double Size, double Spacing) PartOf(RailingStyle style)
    {
        System.Text.Json.Nodes.JsonArray parts = RailingPartList.Of(style);
        System.Text.Json.Nodes.JsonObject part = parts[Math.Min(railingParts?.Index ?? 0, parts.Count - 1)]!.AsObject();
        return (RailingPartList.KindOf(part), part["size"]!.GetValue<double>(), part["spacing"]?.GetValue<double>() ?? 0);
    }

    private static bool IsInfill(string kind) => kind is "baluster" or "bar";

    /// <summary>The style with its chosen part changed. The function gives the new size and spacing from the kind and the old ones.</summary>
    private RailingStyle EditPart(RailingStyle style, Func<string, double, double, (double Size, double Spacing)> next)
    {
        System.Text.Json.Nodes.JsonArray parts = RailingPartList.Of(style);
        System.Text.Json.Nodes.JsonObject part = parts[Math.Min(railingParts?.Index ?? 0, parts.Count - 1)]!.AsObject();
        (double size, double spacing) = next(RailingPartList.KindOf(part), part["size"]!.GetValue<double>(), part["spacing"]?.GetValue<double>() ?? 0);
        part["size"] = size;
        part["spacing"] = spacing;
        return style with { Parts = parts };
    }

    /// <inheritdoc/>
    protected override void ShowParts()
    {
        base.ShowParts();
        bool hasBars = Chosen?.Infill == RailingStyle.Bars;
        bool hasPanel = Chosen?.Infill is RailingStyle.Glass or RailingStyle.Mesh;
        Show("has_top_rail", "Top rail", hasBars || hasPanel);
        Show("top_rail", "Top rail diameter", Chosen?.TopRail is not null);
        Show("spacing", hasBars ? "Distance between bars" : "Distance between balusters", !hasPanel);
        Show("infill_diameter", hasBars ? "Bar diameter" : "Baluster diameter", !hasPanel);
        // The chosen part of the list has its own size and distance.
        // A style without a list of its own shows its fixed values, not the parts; its first change makes the list.
        string partKind = Chosen is { Parts: not null } chosenStyle ? PartOf(chosenStyle).Kind : "";
        Show("part_size", partKind switch { "post" => "Size", "glass" or "mesh" => "Thickness", _ => "Diameter" }, partKind != "");
        Show("part_spacing", partKind switch { "post" => "Distance of posts", "bar" => "Distance between bars", _ => "Distance between balusters" },
            partKind is "post" or "baluster" or "bar");
        Show("panel_thickness", "Panel thickness", hasPanel);
        // A style with its own list takes its posts, rail and infill from the list, so the fixed values of those are not
        // shown: a value that the core no longer reads must not be changed unseen.
        if (Chosen?.Parts is not null)
        {
            Show("post_spacing", "Distance of posts", false);
            Show("post_size", "Size of posts", false);
            Show("infill", "Infill", false);
            Show("has_top_rail", "Top rail", false);
            Show("top_rail", "Top rail diameter", false);
            Show("spacing", "Distance", false);
            Show("infill_diameter", "Diameter", false);
            Show("panel_thickness", "Panel thickness", false);
            Show("bottom_gap", "Gap at the bottom", false);
        }
    }

    /// <inheritdoc/>
    protected override void AfterParts()
    {
        RefreshParts();
        // A style that has just got its own list must hide the fixed values that the list replaces, so its rows are shown again.
        ShowParts();
    }
}
