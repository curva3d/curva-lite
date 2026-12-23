using System.Text.Json.Nodes;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Core;

/// <summary>
/// What a table needs to know of the plain Rhino objects of a file: points, curves, surfaces, polysurfaces, extrusions, meshes,
/// blocks that are not ours, and text. Only RhinoCommon is used, so it is the same on Windows and on Mac.
/// </summary>
internal static class PlainObjects
{
    /// <summary>The kinds that a table style can list, as the core names them.</summary>
    private static readonly string[] Kinds = ["point", "curve", "surface", "polysurface", "extrusion", "mesh", "block", "annotation_text"];

    /// <summary>The core's kind of an object, or <c>null</c> when a table does not list it.</summary>
    public static string? KindOf(RhinoObject item) => item.Geometry switch
    {
        Rhino.Geometry.Point => "point",
        Extrusion => "extrusion",
        Brep brep => brep.Faces.Count == 1 ? "surface" : "polysurface",
        Surface => "surface",
        Curve => "curve",
        Mesh => "mesh",
        InstanceReferenceGeometry => item is InstanceObject block && !Definitions.IsOurs(block.InstanceDefinition) ? "block" : null,
        TextEntity or Rhino.Geometry.Dimension or Leader => "annotation_text",
        _ => null,
    };

    /// <summary>Whether a style lists any plain object.</summary>
    public static bool ListedBy(TableStyle style) => style.Kinds.Any(k => Kinds.Contains(k));

    /// <summary>The plain objects of the file, with their values in metres.</summary>
    public static JsonArray Read(RhinoDoc doc)
    {
        double metre = RhinoMath.UnitScale(doc.ModelUnitSystem, UnitSystem.Meters);
        HashSet<Guid> ours = Models.Find(doc) is { } model ? [.. model.Objects.Keys] : [];
        JsonArray rows = [];
        foreach (RhinoObject item in doc.Objects.GetObjectList(ObjectType.AnyObject))
        {
            if (item.IsDeleted || ours.Contains(item.Id) || KindOf(item) is not { } kind)
            {
                continue;
            }
            rows.Add(Row(doc, item, kind, metre));
        }
        return rows;
    }

    private static JsonObject Row(RhinoDoc doc, RhinoObject item, string kind, double metre)
    {
        double? length = null, area = null, volume = null;
        GeometryBase geometry = item.Geometry;
        if (geometry is Curve curve)
        {
            length = curve.GetLength() * metre;
        }
        else if (geometry is Brep or Extrusion or Mesh or Surface)
        {
            (area, volume) = geometry switch
            {
                Brep brep => (Measure(() => AreaMassProperties.Compute(brep)?.Area, metre * metre), Measure(() => brep.IsSolid ? VolumeMassProperties.Compute(brep)?.Volume : null, metre * metre * metre)),
                Extrusion extrusion => (Measure(() => AreaMassProperties.Compute(extrusion)?.Area, metre * metre), Measure(() => extrusion.IsSolid ? VolumeMassProperties.Compute(extrusion)?.Volume : null, metre * metre * metre)),
                Mesh mesh => (Measure(() => AreaMassProperties.Compute(mesh)?.Area, metre * metre), Measure(() => mesh.IsClosed ? VolumeMassProperties.Compute(mesh)?.Volume : null, metre * metre * metre)),
                Surface surface => (Measure(() => AreaMassProperties.Compute(surface)?.Area, metre * metre), null),
                _ => (null, null),
            };
        }
        return new JsonObject
        {
            ["id"] = item.Id.ToString(),
            ["kind"] = kind,
            ["name"] = item.Attributes.Name ?? "",
            ["layer"] = doc.Layers.FindIndex(item.Attributes.LayerIndex)?.FullPath ?? "",
            ["length"] = length,
            ["area"] = area,
            ["volume"] = volume,
            ["block"] = item is InstanceObject block ? block.InstanceDefinition.Name ?? "" : "",
            ["own"] = CurvaLite.PlainValues.Read(item),
        };
    }

    /// <summary>A measure in the unit that it is wanted in, or <c>null</c> where Rhino cannot measure it, as for an open surface's volume.</summary>
    private static double? Measure(Func<double?> measure, double scale)
    {
        try
        {
            return measure() is { } value and > 0 ? value * scale : null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
