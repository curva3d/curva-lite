using CurvaLite.Core;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The window with the space styles.</summary>
internal sealed class SpacesDialog : ValuesWindow<SpaceStyle>
{
    /// <summary>The key of no hatch in the list of patterns.</summary>
    internal const string NoHatch = "none";

    /// <summary>The colour that a hatch starts with when it gets one of its own.</summary>
    private const string Grey = "#c8c8c8";

    public SpacesDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        // A style can have a pattern that is not in this document.
        IEnumerable<string> patterns = SpaceShape.PatternNames(doc).Union(draft.Styles.OfType<SpaceStyle>().Select(s => s.Hatch.Pattern))
            .Where(p => p.Length > 0);
        AddChoice("pattern", "Hatch", [new(NoHatch, "None", []), .. patterns.Select(p => new ProfileChoice(p, p, []))],
            s => s.Hatch.Pattern.Length > 0 ? s.Hatch.Pattern : NoHatch, (s, key) => s with { Hatch = s.Hatch with { Pattern = key == NoHatch ? "" : key } });
        AddNumber("hatch_scale", "Hatch scale", s => s.Hatch.Scale, (s, v) => s with { Hatch = s.Hatch with { Scale = v } });
        AddNumber("hatch_rotation", "Hatch turn, in degrees", s => s.Hatch.Rotation, (s, v) => s with { Hatch = s.Hatch with { Rotation = v } });
        AddToggle("own_colour", "Hatch has own colour", s => s.Hatch.Colour is not null,
            (s, v) => s with { Hatch = s.Hatch with { Colour = v ? Grey : null } });
        AddColour("colour", "Hatch colour", s => s.Hatch.Colour, (s, v) => s with { Hatch = s.Hatch with { Colour = v } });
        AddToggle("outline_in_plan", "Outline in plan", s => s.OutlineInPlan, (s, v) => s with { OutlineInPlan = v });
        AddToggle("outline_elsewhere", "Outline in other views", s => s.OutlineElsewhere, (s, v) => s with { OutlineElsewhere = v });
        AddText("text", "Label", s => s.Text, (s, v) => s with { Text = v }, ValueCodes.With(doc, ValueCodes.OfSpaces), (text, code) => $"{text}{ValueCodes.InText(code)}", lines: true);
        AddLength("text_height", "Text height", s => s.TextHeight, (s, v) => s with { TextHeight = v });
        AddToggle("border", "Border around label", s => s.Border, (s, v) => s with { Border = v });
        AddToggle("hatch_below_label", "Hatch below label", s => s.HatchBelowLabel, (s, v) => s with { HatchBelowLabel = v });
        AddChoice("annotation_style", "Rhino annotation style",
            AnnotationLook.Names(doc).Select(n => new ProfileChoice(n, n, [])).Prepend(new ProfileChoice("", "None", [])),
            s => s.AnnotationStyle ?? "", (s, key) => s with { AnnotationStyle = key.Length == 0 ? null : key });
        Fill(Table(), new Eto.Forms.TableRow { ScaleHeight = true });
    }

    /// <inheritdoc/>
    protected override void ShowParts()
    {
        base.ShowParts();
        bool hasHatch = Chosen is { Hatch.Pattern.Length: > 0 };
        bool hasLines = hasHatch && Chosen?.Hatch.Pattern != "Solid";
        Show("hatch_scale", "Hatch scale", hasLines);
        Show("hatch_rotation", "Hatch turn, in degrees", hasLines);
        Show("own_colour", "Hatch has own colour", hasHatch);
        Show("colour", "Hatch colour", hasHatch && Chosen?.Hatch.Colour is not null);
        Show("hatch_below_label", "Hatch below label", hasHatch);
    }
}
