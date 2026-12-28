using CurvaLite.Core;
using Eto.Forms;
using Rhino;
using WindowStyle = CurvaLite.Core.WindowStyle;

namespace CurvaLite.UI;

/// <summary>The window with the window styles.</summary>
internal sealed class WindowsDialog : HoleStylesDialog<WindowStyle>
{
    private const int MostLeaves = 3;

    private static readonly ProfileChoice[] Counts =
        [.. Enumerable.Range(1, MostLeaves).Select(n => new ProfileChoice($"{n}", $"{n}", []))];

    private static readonly ProfileChoice[] Ways =
    [
        new("fixed", "Fixed", []), new("side_start", "Opens at the side, hinges at start", []),
        new("side_end", "Opens at the side, hinges at end", []), new("tilt", "Hopper: hinged at the bottom", []),
        new("awning", "Awning: hinged at the top", []), new("sliding_start", "Slides towards the start", []),
        new("sliding_end", "Slides towards the end", []),
    ];

    protected override WizardQuestions? Questions => StyleWizardQuestions.Window;

    public WindowsDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        AddLength("width", "Width", s => s.Width, (s, v) => s with { Width = v });
        AddLength("height", "Height", s => s.Height, (s, v) => s with { Height = v });
        // The sizes are beside Width and Height, which are the first of them.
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
        AddFrame(s => s.Frame != false, (s, v) => s with { Frame = v ? null : false });
        AddLength("frame_width", "Frame width", s => s.FrameWidth, (s, v) => s with { FrameWidth = v });
        AddToggle("frame_follows", "Frame depth follows the wall", s => s.FrameFollows == true, (s, v) => s with { FrameFollows = v ? true : null });
        AddLength("frame_depth", "Frame depth", s => s.FrameDepth, (s, v) => s with { FrameDepth = v });
        AddChoice("frame_material", "Frame material", draft.Windows.Materials, s => s.FrameMaterial, (s, key) => s with { FrameMaterial = key });
        AddLength("leaf_width", "Sash width", s => s.LeafWidth, (s, v) => s with { LeafWidth = v });
        AddLength("leaf_depth", "Sash depth", s => s.LeafDepth, (s, v) => s with { LeafDepth = v });
        AddLength("sash_angle", "Sash opening angle (0: closed)", s => s.SashAngle ?? 0, (s, v) => s with { SashAngle = v == 0 ? null : v });
        AddLength("glass_thickness", "Glass thickness", s => s.GlassThickness, (s, v) => s with { GlassThickness = v });
        AddToggle("bars", "Glazing bars", s => s.BarRows > 0 || s.BarColumns > 0, (s, v) => s with { BarRows = v ? 1 : 0, BarColumns = v ? 1 : 0 });
        AddCount("bar_rows", "Glazing bar rows", s => s.BarRows, (s, v) => s with { BarRows = v });
        AddCount("bar_columns", "Glazing bar columns", s => s.BarColumns, (s, v) => s with { BarColumns = v });
        AddLength("bar_width", "Glazing bar width", s => s.BarWidth, (s, v) => s with { BarWidth = v });
        AddChoice("leaf_place", "Leaves in the frame", Places, s => s.LeafPlace ?? "interior", (s, key) => s with { LeafPlace = key == "interior" ? null : key });
        AddChoice("opening", "Opening kind", [new("swing", "Swing", []), new("sliding", "Sliding", []), new("hung", "Hung", []), new("top_bottom_hung", "Top and bottom hung", []), new("awning", "Awning", []), new("hopper", "Hopper", [])],
            s => s.Opening ?? "swing", (s, key) => s with { Opening = key == "swing" ? null : key });
        AddToggle("glass", "Glass", s => s.Glass != false, (s, v) => s with { Glass = v ? null : false });
        AddToggle("glass_frame", "Frame of the glass", s => s.GlassFrame != false, (s, v) => s with { GlassFrame = v ? null : false });
        AddToggle("handle", "Handle", s => s.Handle, (s, v) => s with { Handle = v });
        AddLength("handle_height", "Handle height (0: middle)", s => s.HandleHeight, (s, v) => s with { HandleHeight = v });
        AddChoice("handle_from", "Handle height from", [new("floor", "Bottom of the leaf", []), new("middle", "Middle of the leaf", []), new("top", "Top of the leaf", [])],
            s => s.HandleFrom ?? "floor", (s, key) => s with { HandleFrom = key == "floor" ? null : key });
        AddChoice("handle_kind", "Handle type", [new("lever", "Lever", []), new("knob", "Knob", []), new("embedded", "Set into the leaf", [])],
            s => s.HandleKind, (s, key) => s with { HandleKind = key });
        AddChoice("handle_plate", "Plate", [new("none", "None", []), new("rectangle", "Rectangle", []), new("square", "Square", []), new("round", "Round", [])],
            s => s.HandlePlate, (s, key) => s with { HandlePlate = key });
        AddChoice("handle_plate_direction", "Plate direction", [new("upright", "Upright", []), new("level", "Level", [])],
            s => s.HandlePlateDirection, (s, key) => s with { HandlePlateDirection = key });
        AddToggle("interior_sill", "Interior sill", s => s.InteriorSill, (s, v) => s with { InteriorSill = v });
        AddToggle("exterior_sill", "Exterior sill", s => s.ExteriorSill, (s, v) => s with { ExteriorSill = v });
        AddLength("sill_projection", "Sill projection", s => s.SillProjection, (s, v) => s with { SillProjection = v });
        AddChoice("shape", "Shape", ReadyShapes.Choices, s => ReadyShapes.KeyOf(s.Shape), (s, key) => key == "own" ? s : s with { Shape = ReadyShapes.Of(key) });
        AddChoice("model_block", "Block for the model", BlockLibrary.Choices(doc), s => s.Blocks?.Model ?? "", (s, key) => s with { Blocks = BlockLibrary.With(s.Blocks, true, key) });
        AddChoice("plan_block", "Block for plans", BlockLibrary.Choices(doc), s => s.Blocks?.Plan ?? "", (s, key) => s with { Blocks = BlockLibrary.With(s.Blocks, false, key) });
        Fill(PartsAndValues(
            new("General", ["width", "height", .. SizeKeys, "shape", "opening", "leaves", .. Enumerable.Range(1, MostLeaves).Select(n => $"leaf_{n}"), .. HostKeys]),
            new("Frame", ["frame_width", "frame_follows", "frame_depth", "frame_material"], "frame"),
            new("Sash", ["leaf_width", "leaf_depth", "leaf_place", "sash_angle"]),
            new("Glass", ["glass_thickness"], "glass"),
            new("Glass frame", [], "glass_frame"),
            new("Glazing bars", ["bar_rows", "bar_columns", "bar_width"], "bars"),
            new("Handle", ["handle_height", "handle_from", "handle_kind", "handle_plate", "handle_plate_direction"], "handle"),
            new("Interior sill", ["sill_projection"], "interior_sill"),
            new("Exterior sill", ["sill_projection"], "exterior_sill"),
            new("Blocks", ["model_block", "plan_block"])));
    }

    /// <inheritdoc/>
    protected override void ShowParts()
    {
        base.ShowParts();
        WindowStyle? s = Chosen;
        Show("frame_depth", "Frame depth", s is { FrameFollows: not true });
        for (int i = 1; i <= MostLeaves; i++)
        {
            Show($"leaf_{i}", $"Leaf {i}", i <= s?.Leaves.Length);
        }
        // What does nothing now is not shown.
        bool hasSash = s is not null && s.Leaves.Any(l => l != "fixed");
        Show("leaf_width", "Sash width", hasSash);
        Show("leaf_depth", "Sash depth", hasSash);
        Show("sash_angle", "Sash opening angle (0: closed)", hasSash && s is { Opening: null or "swing" });
        Show("bar_width", "Glazing bar width", IsOn("bars"));
        Show("handle_height", "Handle height (0: middle)", s is { Handle: true });
        Show("handle_from", "Handle height from", s is { Handle: true });
        Show("handle_kind", "Handle type", s is { Handle: true });
        Show("handle_plate", "Plate", s is { Handle: true });
        Show("handle_plate_direction", "Plate direction", s is { Handle: true, HandlePlate: "rectangle" });
        Show("sill_projection", "Sill projection", s is { InteriorSill: true } or { ExteriorSill: true });
    }

    protected override bool FirstSizeStays => true;

    /// <summary>The window's own size is the first, <c>Default</c>; the others follow.</summary>
    protected override NamedSize[] SizesOf(WindowStyle style) =>
        [new NamedSize("Default", style.Width, style.Height), .. style.Sizes ?? []];

    protected override WindowStyle WithSizes(WindowStyle style, NamedSize[] sizes) =>
        style with { Width = sizes[0].Width, Height = sizes[0].Height, Sizes = sizes.Length > 1 ? sizes[1..] : null };

    /// <summary>A window goes into walls, curtain walls and roofs; the core leaves the choice out of a style that has the starting one.</summary>
    protected override GoesInto GoesOf(WindowStyle style) => style.GoesInto ?? new GoesInto(true, true, false, false);

    protected override WindowStyle WithGoes(WindowStyle style, GoesInto goes) =>
        style with { GoesInto = goes == new GoesInto(true, true, false, false) ? null : goes };
}
