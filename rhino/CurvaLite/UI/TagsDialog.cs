using CurvaLite.Core;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The window with the tag styles.</summary>
internal sealed class TagsDialog : ValuesWindow<TagStyle>
{
    public TagsDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        AddText("text", "Text", s => s.Text, (s, v) => s with { Text = v }, ValueCodes.OfObjects, (text, code) => $"{text}{ValueCodes.InText(code)}");
        AddLength("text_height", "Text height", s => s.TextHeight, (s, v) => s with { TextHeight = v });
        // The blocks of the file are the choices of a frame from a block, which is only there when the file has one.
        string[] blocks = [.. doc.InstanceDefinitions.Where(d => !d.IsDeleted).Select(d => d.Name)];
        List<ProfileChoice> frames = [new("none", "None", []), new("rounded", "Rounded", []), new("rectangle", "Rectangle", []), new("hexagon", "Hexagon", [])];
        if (blocks.Length > 0)
        {
            frames.Add(new("block", "From block", []));
        }
        AddChoice("frame", "Frame", frames, s => s.Frame, (s, key) => s with { Frame = key });
        if (blocks.Length > 0)
        {
            AddChoice("block", "Block", blocks.Select(name => new ProfileChoice(name, name, [])), s => s.Block, (s, name) => s with { Block = name });
        }
        Fill(Table(), new Eto.Forms.TableRow { ScaleHeight = true });
    }
}
