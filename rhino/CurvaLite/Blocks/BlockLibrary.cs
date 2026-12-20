using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>
/// The blocks of the file that a style can draw its objects from, and a way to bring a block in from another file. The
/// blocks that Curva Lite made for its own objects are not offered: they change with the objects.
/// </summary>
internal static class BlockLibrary
{
    private const string Own = "Curva Lite ";

    /// <summary>The names of the blocks that the user made or brought in.</summary>
    public static string[] Names(RhinoDoc doc) =>
        [.. doc.InstanceDefinitions.GetList(true).Where(d => !d.IsDeleted && !d.Name.StartsWith(Own, StringComparison.Ordinal)).Select(d => d.Name).Order()];

    /// <summary>
    /// The outline of a block at scale 1, for a style: its size and where its lower left corner at the bottom lies from the
    /// base point. Both are in metres. A block without anything to see is one metre across.
    /// </summary>
    public static (double[] Size, double[] Origin) Measure(RhinoDoc doc, string name)
    {
        BoundingBox box = BoundingBox.Empty;
        if (doc.InstanceDefinitions.Find(name) is { } definition)
        {
            foreach (RhinoObject part in definition.GetObjects())
            {
                box.Union(part.Geometry.GetBoundingBox(true));
            }
        }
        if (!box.IsValid)
        {
            return ([1, 1, 1], [0, 0, 0]);
        }
        Units units = Units.Of(doc);
        double[] size = [.. new[] { box.Diagonal.X, box.Diagonal.Y, box.Diagonal.Z }.Select(v => v / units.Scale)];
        // A flat block, such as a symbol of a plan, still has a size in height that the core would refuse.
        size = [.. size.Select(v => v > 1e-6 ? v : 1e-3)];
        return (size, units.Metres(box.Min));
    }

    /// <summary>The choices of a block for a list: none, and what the file holds.</summary>
    public static ProfileChoice[] Choices(RhinoDoc doc) =>
        [new ProfileChoice("", "(none)", []), .. Names(doc).Select(n => new ProfileChoice(n, n, []))];

    /// <summary>The blocks of a style with the block for the model or for plans changed. Nothing chosen is none.</summary>
    public static BlockSource With(BlockSource? blocks, bool isModel, string key)
    {
        string? name = key.Length == 0 ? null : key;
        return isModel ? new BlockSource(name, blocks?.Plan) : new BlockSource(blocks?.Model, name);
    }

    /// <summary>The style that a block makes, with the size and place of its outline.</summary>
    public static FurnitureStyle StyleOf(RhinoDoc doc, ObjectKind kind, string name, string styleName)
    {
        BlockSource blocks = kind == ObjectKind.Annotation ? new BlockSource(null, name) : new BlockSource(name, null);
        (double[] size, double[] origin) = Measure(doc, name);
        return new FurnitureStyle(kind.Key(), styleName, size, origin, blocks);
    }

    /// <summary>
    /// Bring the objects of a file in as a block, in the units of this document. Blocks inside it are left out: they would
    /// need their definitions too.
    /// </summary>
    /// <returns>The name of the block, or null when the file holds nothing that can be a block.</returns>
    /// <exception cref="CoreException">The file cannot be read.</exception>
    public static string? Import(RhinoDoc doc, string path)
    {
        using File3dm? file = File3dm.Read(path);
        if (file is null)
        {
            throw new CoreException($"{path} is not a file that Rhino can read.");
        }
        double scale = RhinoMath.UnitScale(file.Settings.ModelUnitSystem, doc.ModelUnitSystem);
        List<GeometryBase> geometry = [];
        List<ObjectAttributes> attributes = [];
        foreach (File3dmObject item in file.Objects)
        {
            if (item.Geometry is null or InstanceReferenceGeometry || item.Attributes.IsInstanceDefinitionObject)
            {
                continue;
            }
            GeometryBase copy = item.Geometry.Duplicate();
            copy.Transform(Transform.Scale(Point3d.Origin, scale));
            geometry.Add(copy);
            // Its layer is one of the other file.
            ObjectAttributes own = item.Attributes.Duplicate();
            own.LayerIndex = doc.Layers.CurrentLayerIndex;
            own.ObjectId = Guid.Empty;
            attributes.Add(own);
        }
        if (geometry.Count == 0)
        {
            return null;
        }
        string name = Free(doc, Path.GetFileNameWithoutExtension(path));
        int index = doc.InstanceDefinitions.Add(name, "", Point3d.Origin, geometry, attributes);
        return index < 0 ? null : name;
    }

    private static string Free(RhinoDoc doc, string wanted)
    {
        string name = wanted.StartsWith(Own, StringComparison.Ordinal) ? wanted[Own.Length..] : wanted;
        string free = name;
        for (int number = 2; doc.InstanceDefinitions.Find(free) is not null; number++)
        {
            free = $"{name} {number}";
        }
        return free;
    }
}
