using CurvaLite.Core;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The window with the tag styles.</summary>
internal sealed class TagsDialog : ValuesWindow<TagStyle>
{
    public TagsDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        AddText("text", "Text", s => s.Text, (s, v) => s with { Text = v }, ValueCodes.With(doc, ValueCodes.OfObjects), (text, code) => $"{text}{ValueCodes.InText(code)}");
        AddLength("text_height", "Text height", s => s.TextHeight, (s, v) => s with { TextHeight = v });
        AddChoice("frame", "Frame",
            [new("none", "None", []), new("rounded", "Rounded", []), new("rectangle", "Rectangle", []), new("hexagon", "Hexagon", [])],
            s => s.Frame, (s, key) => s with { Frame = key });
        Fill(Table(), new Eto.Forms.TableRow { ScaleHeight = true });
    }
}
