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

    private static System.Drawing.Color ColorFromHue(int degrees) =>
        new ColorHSV(degrees / 360.0, 0.35, 0.75).ToArgbColor();
}
