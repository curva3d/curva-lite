using Rhino;
using Rhino.Display;

namespace CurvaLite;

/// <summary>The Rhino materials for parts that a user gave a material of their own, such as the panel of one cell.</summary>
internal static class PartMaterials
{
    private const string Prefix = "Curva Lite: ";

    /// <summary>The index of the material for an OPO key. It is made when the document has none yet.</summary>
    public static int Index(RhinoDoc doc, string key)
    {
        string name = Prefix + key;
        int found = doc.Materials.Find(name, true);
        if (found >= 0)
        {
            return found;
        }
        bool isGlass = key.Contains("glass", StringComparison.OrdinalIgnoreCase);
        // The same key always gets the same colour.
        int hash = key.Aggregate(17, (h, c) => (h * 31) + c) & 0x7fffffff;
        System.Drawing.Color colour = isGlass ? System.Drawing.Color.FromArgb(160, 200, 220) : ColorFromHue(hash % 360);
        Rhino.DocObjects.Material material = new() { Name = name, DiffuseColor = colour, Transparency = isGlass ? 0.6 : 0 };
        return doc.Materials.Add(material);
    }

    /// <summary>
    /// The name of the material that Rhino shows for a part: its own when it comes from the object, that of its layer when it comes from
    /// the layer, and when it comes from the parent, the same for the object that the part is a part of. An empty name is no
    /// material anywhere. This is the one place that follows the source, for the looks of parts and for the lines that go.
    /// </summary>
    public static string NameOf(Rhino.DocObjects.RhinoObject part, Rhino.DocObjects.RhinoObject item) => Shown(part) ?? Shown(item) ?? "";

    /// <summary>The material of an object by its own source, or null when it comes from the parent.</summary>
    private static string? Shown(Rhino.DocObjects.RhinoObject o)
    {
        RhinoDoc doc = o.Document;
        Rhino.DocObjects.ObjectAttributes attributes = o.Attributes;
        return attributes.MaterialSource switch
        {
            Rhino.DocObjects.ObjectMaterialSource.MaterialFromObject => o.RenderMaterial?.Name
                ?? (attributes.MaterialIndex >= 0 ? doc.Materials[attributes.MaterialIndex].Name : ""),
            Rhino.DocObjects.ObjectMaterialSource.MaterialFromLayer when attributes.LayerIndex >= 0 => doc.Layers[attributes.LayerIndex] is { } layer
                ? layer.RenderMaterial?.Name ?? (layer.RenderMaterialIndex >= 0 ? doc.Materials[layer.RenderMaterialIndex].Name : "") : "",
            Rhino.DocObjects.ObjectMaterialSource.MaterialFromParent => null,
            _ => "",
        };
    }

    private static System.Drawing.Color ColorFromHue(int degrees) =>
        new ColorHSV(degrees / 360.0, 0.35, 0.75).ToArgbColor();
}
