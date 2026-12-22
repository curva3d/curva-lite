using CurvaLite.Core;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The window with the tag styles.</summary>
internal sealed class TagsDialog : ValuesWindow<TagStyle>
{
    public TagsDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        AddText("text", "Text", s => s.Text, (s, v) => s with { Text = v }, ValueCodes.With(doc, ValueCodes.OfObjects), (text, code) => $"{text}{ValueCodes.InText(code)}", lines: true);
        AddLength("text_height", "Text height", s => s.TextHeight, (s, v) => s with { TextHeight = v });
        string[] fonts = [.. Eto.Drawing.Fonts.AvailableFontFamilies.Select(f => f.Name).Order()];
        AddChoice("font", "Font", fonts.Select(name => new ProfileChoice(name, name, [])).Prepend(new ProfileChoice("", "Default (Arial)", [])),
            s => s.Font ?? "", (s, key) => s with { Font = key.Length == 0 ? null : key });
        AddChoice("annotation_style", "Rhino annotation style",
            AnnotationLook.Names(doc).Select(n => new ProfileChoice(n, n, [])).Prepend(new ProfileChoice("", "None", [])),
            s => s.AnnotationStyle ?? "", (s, key) => s with { AnnotationStyle = key.Length == 0 ? null : key });
        AddChoice("alignment", "Alignment of lines",
            [new("left", "Left", []), new("centre", "Centre", []), new("right", "Right", [])], s => s.Alignment, (s, key) => s with { Alignment = key });
        // The blocks of the file are the choices of a frame from a block, which is only there when the file has one.
        // The blocks of the user, and not those that Curva Lite makes for its own objects.
        string[] blocks = [.. doc.InstanceDefinitions.Where(d => !d.IsDeleted && !Definitions.IsOurs(d)).Select(d => d.Name)];
        List<ProfileChoice> frames = [new("none", "None", []), new("rounded", "Rounded", []), new("rectangle", "Rectangle", []), new("hexagon", "Hexagon", [])];
        if (blocks.Length > 0)
        {
            frames.Add(new("block", "From block", []));
        }
        // A frame from a block needs a block, so the first one is taken until the user chooses.
        AddChoice("frame", "Frame", frames, s => s.Frame,
            (s, key) => s with { Frame = key, Block = key == "block" ? s.Block ?? blocks[0] : s.Block });
        if (blocks.Length > 0)
        {
            AddChoice("block", "Block", blocks.Select(name => new ProfileChoice(name, name, [])), s => s.Block, (s, name) => s with { Block = name });
        }
        Fill(Table(), new Eto.Forms.TableRow { ScaleHeight = true });
    }
}
