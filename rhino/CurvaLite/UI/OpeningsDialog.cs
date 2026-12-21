using CurvaLite.Core;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The window with the opening styles.</summary>
internal sealed class OpeningsDialog : HoleStylesDialog<OpeningStyle>
{
    public OpeningsDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        AddChoice("shape", "Shape", ReadyShapes.Choices, s => ReadyShapes.KeyOf(s.Shape), (s, key) => key == "own" ? s : s with { Shape = ReadyShapes.Of(key) });
        AddChoice("model_block", "Block for the model", BlockLibrary.Choices(doc), s => s.Blocks?.Model ?? "", (s, key) => s with { Blocks = BlockLibrary.With(s.Blocks, true, key) });
        AddChoice("plan_block", "Block for plans", BlockLibrary.Choices(doc), s => s.Blocks?.Plan ?? "", (s, key) => s with { Blocks = BlockLibrary.With(s.Blocks, false, key) });
        Fill(Table(), new TableRow { ScaleHeight = true });
    }

    protected override NamedSize[] SizesOf(OpeningStyle style) => style.Sizes;

    protected override OpeningStyle WithSizes(OpeningStyle style, NamedSize[] sizes) => style with { Sizes = sizes };

    protected override GoesInto GoesOf(OpeningStyle style) => style.GoesInto;

    protected override OpeningStyle WithGoes(OpeningStyle style, GoesInto goes) => style with { GoesInto = goes };
}
