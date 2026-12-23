using Rhino.Geometry;

namespace CurvaLite.Gh;

/// <summary>
/// Cuts what a Grasshopper definition made: the holes of doors, windows and openings in a wall, a slab or a roof.
/// </summary>
internal static class GhCut
{
    /// <summary>The pieces with the cutters taken out of their solids and meshes. Curves stay as they are.</summary>
    /// <param name="pieces">What the definition made, by the name of the part, in the document's unit.</param>
    /// <param name="cutters">Closed solids, in the same place and unit.</param>
    /// <param name="scale">How many of the document's unit are in a metre of the object.</param>
    /// <returns>Null when Rhino could not cut every piece: an open surface, say.</returns>
    public static List<(string Name, GeometryBase Geometry)>? Subtract(
        IEnumerable<(string Name, GeometryBase Geometry)> pieces, IReadOnlyList<Brep> cutters, double scale)
    {
        List<(string Name, GeometryBase Geometry)> made = [];
        Mesh[]? meshes = null;
        try
        {
            foreach ((string name, GeometryBase geometry) in pieces)
            {
                if (geometry is Brep or Extrusion or Surface)
                {
                    Brep solid = geometry is Brep b ? b.DuplicateBrep() : geometry is Extrusion e ? e.ToBrep() : ((Surface)geometry).ToBrep();
                    if (!solid.IsSolid)
                    {
                        return null;
                    }
                    if (solid.SolidOrientation == BrepSolidOrientation.Inward)
                    {
                        solid.Flip();
                    }
                    made.AddRange(SolidBuilder.Cut([solid], [.. cutters.Select(c => c.DuplicateBrep())], scale).Select(s => (name, (GeometryBase)s)));
                }
                else if (geometry is Mesh mesh)
                {
                    meshes ??= [.. cutters.SelectMany(c => Mesh.CreateFromBrep(c, MeshingParameters.FastRenderMesh) ?? [])];
                    if (!mesh.IsClosed || Mesh.CreateBooleanDifference([mesh], meshes) is not { } rest)
                    {
                        return null;
                    }
                    made.AddRange(rest.Select(m => (name, (GeometryBase)m)));
                }
                else
                {
                    made.Add((name, geometry));
                }
            }
        }
        catch (InvalidOperationException)
        {
            return null;
        }
        return made;
    }
}
