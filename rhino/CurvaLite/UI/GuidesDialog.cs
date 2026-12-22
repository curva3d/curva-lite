using CurvaLite.Core;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The window with the guide styles.</summary>
internal sealed class GuidesDialog : ValuesWindow<GuideStyle>
{
    public GuidesDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        AddChoice("text_direction", "Text direction", [new("horizontal", "Horizontal", []), new("vertical", "Vertical", []), new("along", "Along the guide", [])],
            s => s.TextDirection, (s, key) => s with { TextDirection = key });
        AddChoice("text_place", "Text place", [new("both", "Both ends", []), new("start", "Start", []), new("end", "End", [])],
            s => s.TextPlace, (s, key) => s with { TextPlace = key });
        AddChoice("label", "Label shape",
            [new("none", "None", []), new("rounded", "Rounded", []), new("rectangle", "Rectangle", []), new("hexagon", "Hexagon", [])],
            s => s.Label, (s, key) => s with { Label = key });
        AddLength("text_height", "Text height", s => s.TextHeight, (s, v) => s with { TextHeight = v });
        string[] fonts = [.. Eto.Drawing.Fonts.AvailableFontFamilies.Select(f => f.Name).Order()];
        AddChoice("font", "Font", fonts.Select(name => new ProfileChoice(name, name, [])).Prepend(new ProfileChoice("", "Default (Arial)", [])),
            s => s.Font ?? "", (s, key) => s with { Font = key.Length == 0 ? null : key });
        AddChoice("annotation_style", "Rhino annotation style",
            AnnotationLook.Names(doc).Select(n => new ProfileChoice(n, n, [])).Prepend(new ProfileChoice("", "None", [])),
            s => s.AnnotationStyle ?? "", (s, key) => s with { AnnotationStyle = key.Length == 0 ? null : key });
        AddToggle("walls", "Holds walls", s => s.Holds.Walls, (s, v) => s with { Holds = s.Holds with { Walls = v } });
        AddToggle("curtain_walls", "Holds curtain walls", s => s.Holds.CurtainWalls, (s, v) => s with { Holds = s.Holds with { CurtainWalls = v } });
        AddToggle("columns", "Holds columns", s => s.Holds.Columns, (s, v) => s with { Holds = s.Holds with { Columns = v } });
        AddToggle("beams", "Holds beams", s => s.Holds.Beams, (s, v) => s with { Holds = s.Holds with { Beams = v } });
        AddToggle("slabs", "Holds slabs", s => s.Holds.Slabs, (s, v) => s with { Holds = s.Holds with { Slabs = v } });
        AddToggle("roofs", "Holds roofs", s => s.Holds.Roofs, (s, v) => s with { Holds = s.Holds with { Roofs = v } });
        AddToggle("stairs", "Holds stairs", s => s.Holds.Stairs, (s, v) => s with { Holds = s.Holds with { Stairs = v } });
        AddToggle("railings", "Holds railings", s => s.Holds.Railings, (s, v) => s with { Holds = s.Holds with { Railings = v } });
        AddToggle("others", "Holds other objects", s => s.Holds.Others, (s, v) => s with { Holds = s.Holds with { Others = v } });
        AddToggle("furniture", "Holds furniture", s => s.Holds.Furniture, (s, v) => s with { Holds = s.Holds with { Furniture = v } });
        AddToggle("elements", "Holds elements", s => s.Holds.Elements, (s, v) => s with { Holds = s.Holds with { Elements = v } });
        AddToggle("annotations", "Holds annotations", s => s.Holds.Annotations, (s, v) => s with { Holds = s.Holds with { Annotations = v } });
        AddToggle("spaces", "Holds spaces", s => s.Holds.Spaces, (s, v) => s with { Holds = s.Holds with { Spaces = v } });
        AddChoice("shows", "Shows",
            [new("nowhere", "Nowhere", []), new("every_level", "On every level", []), new("current_plane", "On the current construction plane", [])],
            s => s.Shows, (s, key) => s with { Shows = key });
        AddToggle("in_front", "Drawn over objects in front", s => s.InFront, (s, v) => s with { InFront = v });
        AddLength("snap_radius", "Snap radius", s => s.SnapRadius, (s, v) => s with { SnapRadius = v });
        Fill(Table(), new Eto.Forms.TableRow { ScaleHeight = true });
    }

    /// <summary>A new style catches objects as near as 0.001 in the units of the file, as tried in VisualARQ. Styles from older files keep a millimetre.</summary>
    protected override IStyle Started(IStyle copy) =>
        copy is GuideStyle guide ? guide with { SnapRadius = 0.001 / Units.Of(Draft.Doc).Scale } : copy;
}
