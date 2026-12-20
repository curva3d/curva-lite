using CurvaLite.Core;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The window with the door styles.</summary>
internal sealed class DoorsDialog : HoleStylesDialog<DoorStyle>
{
    public DoorsDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        AddLength("frame_width", "Frame width", s => s.FrameWidth, (s, v) => s with { FrameWidth = v });
        AddToggle("frame_follows", "Frame depth follows the wall", s => s.FrameDepth is null, (s, v) => s with { FrameDepth = v ? null : 0.1 });
        AddLength("frame_depth", "Frame depth", s => s.FrameDepth ?? 0.1, (s, v) => s with { FrameDepth = v });
        AddLength("stop_width", "Stop width", s => s.StopWidth, (s, v) => s with { StopWidth = v });
        AddLength("leaf_thickness", "Leaf thickness", s => s.LeafThickness, (s, v) => s with { LeafThickness = v });
        AddToggle("handle", "Handle", s => s.Handle, (s, v) => s with { Handle = v });
        AddLength("handle_height", "Handle height", s => s.HandleHeight, (s, v) => s with { HandleHeight = v });
        AddChoice("model_block", "Block for the model", BlockLibrary.Choices(doc), s => s.Blocks?.Model ?? "", (s, key) => s with { Blocks = BlockLibrary.With(s.Blocks, true, key) });
        AddChoice("plan_block", "Block for plans", BlockLibrary.Choices(doc), s => s.Blocks?.Plan ?? "", (s, key) => s with { Blocks = BlockLibrary.With(s.Blocks, false, key) });
        Fill(Table(), new TableRow { ScaleHeight = true });
    }

    /// <inheritdoc/>
    protected override void ShowParts()
    {
        base.ShowParts();
        DoorStyle? s = Chosen;
        // What does nothing now is not shown.
        Show("frame_depth", "Frame depth", s is { FrameDepth: not null });
        Show("handle_height", "Handle height", s is { Handle: true });
    }

    protected override NamedSize[] SizesOf(DoorStyle style) => style.Sizes;

    protected override DoorStyle WithSizes(DoorStyle style, NamedSize[] sizes) => style with { Sizes = sizes };

    protected override GoesInto GoesOf(DoorStyle style) => style.GoesInto;

    protected override DoorStyle WithGoes(DoorStyle style, GoesInto goes) => style with { GoesInto = goes };
}
