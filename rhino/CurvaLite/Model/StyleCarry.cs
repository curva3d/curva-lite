using System.Drawing;
using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Render;

namespace CurvaLite;

/// <summary>
/// The layers and materials that styles name, which a file of styles carries along: what Rhino has of them in a document or a
/// file, and making them in another document. What a document has already is left as it is.
/// </summary>
internal static class StyleCarry
{
    /// <summary>The layers of a document.</summary>
    public static CarriedLayer[] Layers(RhinoDoc doc) =>
        [.. doc.Layers.Where(l => !l.IsDeleted).Select(l => Of(l.FullPath, l.Color, l.IsVisible, l.PlotColor, l.PlotWeight))];

    /// <summary>The render materials of a document.</summary>
    public static CarriedMaterial[] Materials(RhinoDoc doc) =>
        [.. doc.RenderMaterials.Where(m => m.Name.Length > 0).Select(m => new CarriedMaterial(m.Name, Hex(m.ToMaterial(RenderTexture.TextureGeneration.Skip).DiffuseColor), 0))];

    /// <summary>The layers and materials of a Rhino file.</summary>
    public static (CarriedLayer[] Layers, CarriedMaterial[] Materials) Of(File3dm file) =>
        ([.. file.AllLayers.Select(l => Of(l.FullPath, l.Color, l.IsVisible, l.PlotColor, l.PlotWeight))],
         [.. file.AllMaterials.Where(m => m.Name.Length > 0).Select(m => new CarriedMaterial(m.Name, Hex(m.DiffuseColor), m.Transparency))]);

    /// <summary>Make the layers and materials that the document does not have. They are part of the undo step that is open.</summary>
    /// <returns>How many layers and materials were made.</returns>
    public static (int Layers, int Materials) Ensure(RhinoDoc doc, IEnumerable<CarriedLayer> layers, IEnumerable<CarriedMaterial> materials)
    {
        int madeLayers = 0, madeMaterials = 0;
        foreach (CarriedLayer carried in layers)
        {
            if (doc.Layers.FindByFullPath(carried.Name, -1) >= 0)
            {
                continue;
            }
            int index = doc.Layers.AddPath(carried.Name);
            if (index < 0)
            {
                continue;
            }
            madeLayers++;
            Layer layer = doc.Layers[index];
            layer.Color = Colour(carried.Colour) ?? layer.Color;
            layer.IsVisible = carried.Visible;
            layer.PlotColor = Colour(carried.PrintColour) ?? layer.PlotColor;
            layer.PlotWeight = carried.PrintWidth ?? layer.PlotWeight;
            doc.Layers.Modify(layer, index, true);
        }
        foreach (CarriedMaterial carried in materials)
        {
            if (doc.RenderMaterials.Any(m => m.Name == carried.Name))
            {
                continue;
            }
            Material material = new() { Name = carried.Name, DiffuseColor = Colour(carried.Colour) ?? Color.Gray, Transparency = carried.Transparency };
            doc.RenderMaterials.Add(RenderMaterial.CreateBasicMaterial(material, doc));
            madeMaterials++;
        }
        return (madeLayers, madeMaterials);
    }

    private static CarriedLayer Of(string path, Color colour, bool visible, Color print, double width) =>
        new(path, Hex(colour), visible, print.IsEmpty || print.A == 0 ? null : Hex(print), width);

    private static string Hex(Color c) => $"#{c.R:x2}{c.G:x2}{c.B:x2}";

    private static Color? Colour(string? text) =>
        text is { Length: 7 } && int.TryParse(text.AsSpan(1), System.Globalization.NumberStyles.HexNumber, null, out int rgb)
            ? Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255) : null;
}
