using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Eto.Forms;
using Rhino;
using Rhino.Geometry;
using WindowStyle = CurvaLite.Core.WindowStyle;

namespace CurvaLite.Gh;

/// <summary>Opens the wizard from the style list of a kind, and turns what it makes into a style.</summary>
internal static class GhStyleDialogs
{
    /// <summary>Which kinds can have a style from a Grasshopper file: columns, beams, doors, windows, railings, curtain walls, walls and what is placed from blocks.</summary>
    public static bool Supports(ObjectKind kind) => kind is ObjectKind.Column or ObjectKind.Beam || IsHosted(kind) || IsAlongPath(kind) || IsFromBlocks(kind);

    /// <summary>Whether a kind is placed at a point: furniture, elements and annotations.</summary>
    public static bool IsFromBlocks(ObjectKind kind) => kind is ObjectKind.Furniture or ObjectKind.Element or ObjectKind.Annotation;

    /// <summary>Whether a kind runs along a path, which its definition gets as a curve.</summary>
    public static bool IsAlongPath(ObjectKind kind) => kind is ObjectKind.Railing or ObjectKind.CurtainWall or ObjectKind.Wall;

    /// <summary>Whether a kind stands in a hole of a wall, so that its style says what makes the hole.</summary>
    public static bool IsHosted(ObjectKind kind) => kind is ObjectKind.Door or ObjectKind.Window;

    /// <summary>The definition of a style, when it has one.</summary>
    public static GhStyle? Of(IStyle? style) => style switch
    {
        ProfileStyle s => s.Grasshopper,
        DoorStyle s => s.Grasshopper,
        WindowStyle s => s.Grasshopper,
        RailingStyle s => s.Grasshopper,
        CurtainWallStyle s => s.Grasshopper,
        FurnitureStyle s => s.Grasshopper,
        LayerStyle s => s.Grasshopper,
        _ => null,
    };

    /// <summary>A style with another definition.</summary>
    public static IStyle With(IStyle style, GhStyle gh) => style switch
    {
        ProfileStyle s => s with { Grasshopper = gh },
        DoorStyle s => s with { Grasshopper = gh },
        WindowStyle s => s with { Grasshopper = gh },
        RailingStyle s => s with { Grasshopper = gh },
        CurtainWallStyle s => s with { Grasshopper = gh },
        FurnitureStyle s => s with { Grasshopper = gh },
        LayerStyle s => s with { Grasshopper = gh },
        _ => throw new InvalidOperationException("This kind of style cannot be made from a Grasshopper file."),
    };

    /// <summary>How tests answer the wizard instead of showing it.</summary>
    internal static Func<GhWizard, GhStyle?>? Show { get; set; }

    /// <summary>
    /// The style to add or change, or null when the wizard was cancelled. A new door or window style takes what
    /// the definition does not say from <paramref name="first"/>, the first style of its kind.
    /// </summary>
    public static IStyle? Run(RhinoDoc doc, ObjectKind kind, IEnumerable<string> used, IStyle? old, Control? owner, IStyle? first = null)
    {
        (string, GhStyle)? existing = Of(old) is { } gh ? (old!.Name, gh) : null;
        string[] others = [.. used.Where(n => n != old?.Name)];
        using GhWizard wizard = new(doc, kind.Words(), existing, others, IsHosted(kind), IsAlongPath(kind), kind == ObjectKind.Wall);
        GhStyle? made = Show is { } test ? test(wizard) : wizard.ShowModal(owner);
        if (made is null)
        {
            return null;
        }
        if (kind is ObjectKind.Column or ObjectKind.Beam)
        {
            return Basis(kind, wizard.Name, made, old as ProfileStyle);
        }
        if (IsFromBlocks(kind))
        {
            return Placed(doc, kind, wizard.Name, made, old as FurnitureStyle);
        }
        return (old ?? first) is { } basis ? With(basis, made).Named(wizard.Name) : null;
    }

    /// <summary>The style of a column or beam that holds this definition. A beam's input called Length gets the length of each beam, so nobody else sets it.</summary>
    public static ProfileStyle Basis(ObjectKind kind, string name, GhStyle made, ProfileStyle? old = null)
    {
        ProfileStyle basis = old ?? (kind == ObjectKind.Beam
            ? new ProfileStyle("beam", name, new Profile("rectangle", 0.25, 0.5, 0.008, 0.012, 0.008), "reinforced_concrete", null)
            : new ProfileStyle("column", name, new Profile("rectangle", 0.3, 0.3, 0.008, 0.012, 0.008), "reinforced_concrete", 3.0));
        if (kind == ObjectKind.Beam)
        {
            made = made with { Inputs = [.. made.Inputs.Select(i => i.Name == BeamLength ? i with { Editable = "definition" } : i)] };
        }
        return basis with { Name = name, Grasshopper = made };
    }

    /// <summary>
    /// The style of furniture, an element or an annotation that holds this definition. Its outline is the box around what the
    /// definition makes with the values of the style.
    /// </summary>
    public static FurnitureStyle Placed(RhinoDoc doc, ObjectKind kind, string name, GhStyle made, FurnitureStyle? old = null)
    {
        FurnitureStyle basis = old ?? new FurnitureStyle(kind.Key(), name, [1, 1, 1], [0, 0, 0], new BlockSource());
        BoundingBox box = BoundingBox.Empty;
        try
        {
            Dictionary<string, JsonNode> values = made.Inputs.ToDictionary(i => i.Name, i => i.Editable == "definition" ? i.Default : i.OfStyle);
            string key = Convert.ToHexString(SHA1.HashData(made.Bytes())) + JsonSerializer.Serialize(values);
            GhResult result = GhRunner.Run(key, made, values);
            foreach ((_, GeometryBase part) in result.Copies(made.Pieces.Where(p => p.Model).Select(p => p.Name)))
            {
                box.Union(part.GetBoundingBox(true));
            }
        }
        catch (Exception e) when (e is GhException or IOException or InvalidOperationException or FormatException)
        {
            // The wizard showed what is wrong; the style keeps the outline that it has.
        }
        if (!box.IsValid)
        {
            return basis with { Name = name, Grasshopper = made, Blocks = new BlockSource() };
        }
        double scale = Units.Of(doc).Scale;
        // A flat shape still needs an outline that can be picked.
        double[] size = [.. new[] { box.Diagonal.X, box.Diagonal.Y, box.Diagonal.Z }.Select(d => Math.Max(d / scale, 0.001))];
        return basis with { Name = name, Grasshopper = made, Blocks = new BlockSource(), Size = size, Origin = [box.Min.X / scale, box.Min.Y / scale, box.Min.Z / scale] };
    }

    /// <summary>
    /// Show the inputs that a Grasshopper style sets for all its objects in a table of its style window.
    /// </summary>
    /// <param name="change">Called with the style when the user changes a value.</param>
    public static void ShowInputs(TableLayout table, Dictionary<string, Control> editors, GhStyle gh, Action<GhInput, System.Text.Json.Nodes.JsonNode> change)
    {
        foreach (GhInput input in gh.Listed.Where(i => i.Editable == "style"))
        {
            Control editor = GhEditors.Make(input, input.OfStyle, value => change(input, value));
            table.Rows.Add(new TableRow(new Label { Text = input.Name }, new TableCell(editor, true)));
            editors[input.Name] = editor;
        }
    }

    /// <summary>The input of a beam style that gets the length of the beam.</summary>
    public const string BeamLength = "Length";
}
