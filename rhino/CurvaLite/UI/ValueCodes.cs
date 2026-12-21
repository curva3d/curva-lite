using System.Text.RegularExpressions;

namespace CurvaLite.UI;

/// <summary>The values that a label or a column can show, with the codes by which styles name them. The core reads the codes.</summary>
internal static partial class ValueCodes
{
    private const string Quantity = "quantity";

    /// <summary>What the labels of spaces can show.</summary>
    public static readonly (string Name, string Code)[] OfSpaces =
    [
        ("Name", "name"), ("Description", "description"), ("Tag", "tag"), ("Style", "style.name"), ("Height", "height"),
        ("Area", "area"), ("Perimeter", "perimeter"), ("Volume", "volume"),
    ];

    /// <summary>What tags can show.</summary>
    public static readonly (string Name, string Code)[] OfObjects =
    [
        .. OfSpaces, ("Elevation", "elevation"), ("Width", "width"), ("Length", "length"),
        ("Profile width", "profile.width"), ("Profile height", "profile.height"), ("Thickness of the first layer", "layerThicknesses[0]"),
    ];

    /// <summary>What the columns of tables can show.</summary>
    public static readonly (string Name, string Code)[] OfColumns = [.. OfObjects, ("Quantity", Quantity)];

    /// <summary>The kinds of objects that a table can list.</summary>
    public static readonly (string Name, string Code)[] Kinds =
    [
        .. new[]
        {
            ObjectKind.Wall, ObjectKind.Door, ObjectKind.Opening, ObjectKind.Window, ObjectKind.Slab, ObjectKind.Roof, ObjectKind.Column, ObjectKind.Beam,
            ObjectKind.Stair, ObjectKind.Railing, ObjectKind.CurtainWall, ObjectKind.Space, ObjectKind.Section,
        }.Select(k => (k.Words(), k.Key())),
    ];

    /// <summary>A value inside the text of a label.</summary>
    public static string InText(string code) => $"%<{code}>%";

    /// <summary>The plain name of a value for a list, or the code itself when it has none.</summary>
    public static string NameOf(string code) => Array.Find(OfColumns, c => c.Code == code).Name ?? code;

    /// <summary>The code of a value that was chosen by its plain name. What is no name is taken as a code.</summary>
    public static string CodeOf(string name) =>
        Array.Find(OfColumns, c => c.Name.Equals(name.Trim(), StringComparison.CurrentCultureIgnoreCase)).Code ?? name.Trim();

    /// <summary>Whether a column with this code can show something.</summary>
    public static bool IsKnown(string code) =>
        Array.Exists(OfColumns, c => c.Code == code) || OfLayer().IsMatch(code) || OfField().IsMatch(code);

    /// <summary>These values, and after them the own fields of the file: its own value, and the value of its style.</summary>
    public static (string Name, string Code)[] With(Rhino.RhinoDoc doc, (string Name, string Code)[] values)
    {
        string[] names = [.. Models.For(doc).Core.Fields(null, "", 1).Document.Select(f => f.Name)];
        return [.. values, .. names.Select(n => ($"Field: {n}", $"parameters[\"{n}\"]")), .. names.Select(n => ($"Field of the style: {n}", $"style.parameters[\"{n}\"]"))];
    }

    [GeneratedRegex(@"^(style\.)?parameters\[""[^""]+""\]$")]
    private static partial Regex OfField();

    [GeneratedRegex(@"^layer(Thicknesses|TopOffsets|BottomOffsets)\[\s*\d+\s*\]$")]
    private static partial Regex OfLayer();
}
