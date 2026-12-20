using System.Drawing;
using Rhino;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;

namespace CurvaLite.Dwg;

/// <summary>
/// Puts objects into the file that is made for a layout, with the layer, the line type, the print width and the hatch pattern
/// that they had in the model. Each is made in the file once, the first time an object needs it.
/// </summary>
internal sealed class DwgTable(RhinoDoc source, File3dm file)
{
    private readonly Dictionary<int, int> layers = [];
    private readonly Dictionary<int, int> linetypes = [];
    private readonly Dictionary<string, int> named = [];
    private readonly Dictionary<string, int> patterns = [];

    /// <summary>Add a piece of the drawing.</summary>
    public void Add(DwgPiece piece)
    {
        ObjectAttributes attributes = Look(piece.Attributes);
        if (piece.Dashes is { } dashes)
        {
            attributes.LinetypeSource = ObjectLinetypeSource.LinetypeFromObject;
            attributes.LinetypeIndex = Dashed(dashes);
        }
        if (piece.Geometry is Hatch hatch)
        {
            hatch.PatternIndex = piece.Solid ? Pattern(HatchPattern.Defaults.Solid) : Pattern(piece.Pattern is { } name ? source.HatchPatterns.FindName(name) : null);
        }
        file.Objects.Add(piece.Geometry, attributes);
    }

    /// <summary>Add an object of the model with its own looks.</summary>
    public void Add(GeometryBase geometry, ObjectAttributes attributes)
    {
        if (geometry is Hatch hatch)
        {
            hatch.PatternIndex = Pattern(hatch.PatternIndex >= 0 && hatch.PatternIndex < source.HatchPatterns.Count ? source.HatchPatterns[hatch.PatternIndex] : null);
        }
        file.Objects.Add(geometry, Look(attributes));
    }

    /// <summary>Add a line of the drawing that is not in the model, such as the edge of a detail, on a layer that has its name.</summary>
    public void Add(GeometryBase geometry, string layer) =>
        file.Objects.Add(geometry, new ObjectAttributes { LayerIndex = Named(layer) });

    /// <summary>The attributes of an object, with the layer and the line type of the file. The space is the model space, where Rhino writes.</summary>
    private ObjectAttributes Look(ObjectAttributes from)
    {
        ObjectAttributes write = from.Duplicate();
        write.LayerIndex = Layer(from.LayerIndex);
        // Parts of a block are marked as parts of a definition, and the writer leaves such objects out.
        write.Mode = ObjectMode.Normal;
        write.Space = ActiveSpace.ModelSpace;
        write.ViewportId = Guid.Empty;
        write.LinetypeIndex = from.LinetypeIndex >= 0 && from.LinetypeIndex < source.Linetypes.Count ? Linetype(from.LinetypeIndex) : -1;
        return write;
    }

    private int Layer(int from)
    {
        if (layers.TryGetValue(from, out int to))
        {
            return to;
        }
        Layer original = source.Layers[from];
        Guid parent = original.ParentLayerId != Guid.Empty && source.Layers.FindId(original.ParentLayerId) is { } up
            ? file.AllLayers.FindIndex(Layer(up.Index))?.Id ?? Guid.Empty : Guid.Empty;
        to = file.AllLayers.AddLayer(original.Name, original.Color, parent);
        if (file.AllLayers.FindIndex(to) is { } made)
        {
            made.PlotColor = original.PlotColor;
            made.PlotWeight = original.PlotWeight;
        }
        layers[from] = to;
        return to;
    }

    private int Named(string name)
    {
        if (!named.TryGetValue(name, out int index))
        {
            index = file.AllLayers.AddLayer(name, Color.Black);
            named[name] = index;
        }
        return index;
    }

    private int Linetype(int from)
    {
        if (linetypes.TryGetValue(from, out int to))
        {
            return to;
        }
        Linetype original = source.Linetypes[from];
        Linetype copy = new() { Name = original.Name };
        for (int i = 0; i < original.SegmentCount; i++)
        {
            original.GetSegment(i, out double length, out bool isSpace);
            copy.AppendSegment(length, isSpace);
        }
        file.AllLinetypes.Add(copy);
        to = file.AllLinetypes.FindName(copy.Name)?.Index ?? -1;
        linetypes[from] = to;
        return to;
    }

    /// <summary>The line type for what is above a cut: dashes in metres of the model, which are short at the scale of a plan.</summary>
    private int Dashed(string name)
    {
        if (linetypes.TryGetValue(name == "Dashed" ? -1 : -2, out int found))
        {
            return found;
        }
        double metre = RhinoMath.UnitScale(UnitSystem.Meters, source.ModelUnitSystem);
        double[] pattern = name == "Dashed" ? [0.1, 0.05] : [0.2, 0.05, 0.02, 0.05];
        Linetype made = new() { Name = name };
        for (int i = 0; i < pattern.Length; i++)
        {
            made.AppendSegment(pattern[i] * metre, i % 2 == 1);
        }
        file.AllLinetypes.Add(made);
        int index = file.AllLinetypes.FindName(made.Name)?.Index ?? -1;
        linetypes[name == "Dashed" ? -1 : -2] = index;
        return index;
    }

    /// <summary>The pattern in the file. The one of the model by its name; the solid one when the model has none.</summary>
    private int Pattern(HatchPattern? wanted)
    {
        // A solid fill with a name of our own is written as the plain solid one, which every DWG reader knows.
        HatchPattern pattern = wanted is null || wanted.FillType == HatchPatternFillType.Solid ? HatchPattern.Defaults.Solid : wanted;
        if (!patterns.TryGetValue(pattern.Name, out int index))
        {
            file.AllHatchPatterns.Add(pattern);
            index = file.AllHatchPatterns.FindName(pattern.Name)?.Index ?? -1;
            patterns[pattern.Name] = index;
        }
        return index;
    }
}
