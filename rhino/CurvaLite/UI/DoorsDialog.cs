using System;
using System.Linq;
using CurvaLite.Core;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The window with the door styles.</summary>
internal sealed class DoorsDialog : HoleStylesDialog<DoorStyle>
{
    protected override WizardQuestions? Questions => StyleWizardQuestions.Door;

    public DoorsDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        AddFrame(s => s.Frame != false, (s, v) => s with { Frame = v ? null : false });
        AddLength("frame_width", "Frame width", s => s.FrameWidth, (s, v) => s with { FrameWidth = v });
        AddToggle("frame_follows", "Frame depth follows the wall", s => s.FrameDepth is null, (s, v) => s with { FrameDepth = v ? null : 0.1 });
        AddLength("frame_depth", "Frame depth", s => s.FrameDepth ?? 0.1, (s, v) => s with { FrameDepth = v });
        AddToggle("stop", "Stop", s => s.StopWidth > 0, (s, v) => s with { StopWidth = v ? 0.02 : 0 });
        AddLength("stop_width", "Stop width", s => s.StopWidth, (s, v) => s with { StopWidth = v });
        AddLength("leaf_thickness", "Leaf thickness", s => s.LeafThickness, (s, v) => s with { LeafThickness = v });
        AddToggle("handle", "Handle", s => s.Handle, (s, v) => s with { Handle = v });
        AddLength("handle_height", "Handle height", s => s.HandleHeight, (s, v) => s with { HandleHeight = v });
        AddChoice("handle_from", "Handle height from", [new("floor", "The floor", []), new("bottom", "Bottom of the leaf", []), new("middle", "Middle of the leaf", []), new("top", "Top of the leaf", [])],
            s => s.HandleFrom ?? "floor", (s, key) => s with { HandleFrom = key == "floor" ? null : key });
        AddLength("stop_depth", "Stop depth", s => s.StopDepth ?? 0.038, (s, v) => s with { StopDepth = v });
        AddLength("handle_edge", "Handle from the edge", s => s.HandleEdge ?? 0.055, (s, v) => s with { HandleEdge = v });
        AddToggle("invert_opening", "Leaf opens the other way", s => s.InvertOpening == true, (s, v) => s with { InvertOpening = v ? true : null });
        AddChoice("leaf_place", "Leaf in the frame", Places, s => s.LeafPlace ?? "interior", (s, key) => s with { LeafPlace = key == "interior" ? null : key });
        AddChoice("opening", "Opening kind", [new("swing", "Swing", []), new("sliding", "Sliding", []), new("folding", "Folding", []), new("double_swing", "Double swing", []), new("pocket", "Pocket", []), new("entrance", "Entrance", [])],
            s => s.Opening ?? "swing", (s, key) => key == "entrance" ? EntranceSized(s with { Opening = key }) : s with { Opening = key == "swing" ? null : key });
        AddChoice("handle_side", "Handle side", [new("both", "Both sides", []), new("interior", "Interior", []), new("exterior", "Exterior", [])],
            s => s.HandleSide ?? "both", (s, key) => s with { HandleSide = key == "both" ? null : key });
        AddChoice("handle_kind", "Handle type", [new("lever", "Lever", []), new("knob", "Knob", []), new("embedded", "Set into the leaf", [])],
            s => s.HandleKind ?? "lever", (s, key) => s with { HandleKind = key == "lever" ? null : key });
        AddChoice("handle_plate", "Plate", [new("none", "None", []), new("rectangle", "Rectangle", []), new("square", "Square", []), new("round", "Round", [])],
            s => s.HandlePlate ?? "none", (s, key) => s with { HandlePlate = key == "none" ? null : key });
        AddChoice("handle_plate_direction", "Plate direction", [new("upright", "Upright", []), new("level", "Level", [])],
            s => s.HandlePlateDirection ?? "upright", (s, key) => s with { HandlePlateDirection = key == "upright" ? null : key });
        AddChoice("model_block", "Block for the model", BlockLibrary.Choices(doc), s => s.Blocks?.Model ?? "", (s, key) => s with { Blocks = BlockLibrary.With(s.Blocks, true, key) });
        AddChoice("plan_block", "Block for plans", BlockLibrary.Choices(doc), s => s.Blocks?.Plan ?? "", (s, key) => s with { Blocks = BlockLibrary.With(s.Blocks, false, key) });
        Fill(PartsAndValues(
            new("General", [.. SizeKeys, .. HostKeys]),
            new("Frame", ["frame_width", "frame_follows", "frame_depth"], "frame"),
            new("Stop", ["stop_width", "stop_depth"], "stop"),
            new("Leaf", ["opening", "leaf_thickness", "leaf_place", "invert_opening"]),
            new("Handle", ["handle_height", "handle_from", "handle_edge", "handle_side", "handle_kind", "handle_plate", "handle_plate_direction"], "handle"),
            new("Blocks", ["model_block", "plan_block"])));
    }

    /// <inheritdoc/>
    protected override void ShowParts()
    {
        base.ShowParts();
        DoorStyle? s = Chosen;
        // What does nothing now is not shown.
        Show("frame_depth", "Frame depth", s is { FrameDepth: not null });
        Show("handle_height", "Handle height", s is { Handle: true });
        foreach ((string key, string label) in new[] { ("handle_from", "Handle height from"), ("handle_edge", "Handle from the edge"), ("handle_side", "Handle side"), ("handle_kind", "Handle type"), ("handle_plate", "Plate") })
        {
            Show(key, label, s is { Handle: true });
        }

        Show("handle_plate_direction", "Plate direction", s is { Handle: true, HandlePlate: "rectangle" });
        Show("stop_depth", "Stop depth", s is { FrameDepth: null });
    }

    /// <summary>The narrowest entrance the entrance object makes, with its side lights; a size narrower than it moves to this.</summary>
    /// <summary>Tells the person of a change the dialog made by itself. Tests replace it, since a box would wait for a click.</summary>
    internal static Action<string> Notify { get; set; } = text => MessageBox.Show(text, MessageBoxType.Information);

    private const double EntranceWidth = 1.6;
    private const double EntranceHeight = 2.2;

    /// <summary>An entrance cannot be made at a size narrower than its side lights allow, so its sizes move up to the least one it can make.</summary>
    private static DoorStyle EntranceSized(DoorStyle style)
    {
        bool narrow = style.Sizes.Any(z => z.Width < EntranceWidth);
        if (narrow)
        {
            Notify("An entrance is made at least 1.6 m wide and 2.2 m high, so its sizes have moved up to that.");
        }
        return style with { Sizes = [.. style.Sizes.Select(z => z.Width < EntranceWidth ? z with { Width = EntranceWidth, Height = Math.Max(z.Height, EntranceHeight) } : z)] };
    }
    protected override NamedSize[] SizesOf(DoorStyle style) => style.Sizes;

    protected override DoorStyle WithSizes(DoorStyle style, NamedSize[] sizes) => style with { Sizes = sizes };

    protected override GoesInto GoesOf(DoorStyle style) => style.GoesInto;

    protected override DoorStyle WithGoes(DoorStyle style, GoesInto goes) => style with { GoesInto = goes };
}
