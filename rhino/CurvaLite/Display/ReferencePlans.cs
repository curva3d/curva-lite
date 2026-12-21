using CurvaLite.Core;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>
/// The reference plan of a level: what its cut plane cuts, drawn faint on the construction plane of a view, in the colour of locked
/// objects. It is no object: nothing can select it, and plan drawings never show it. What is cut is worked out again only when the
/// model changes.
/// </summary>
internal sealed class ReferencePlans : DisplayConduit
{
    internal const string Key = "CurvaLiteReference";

    private static int revision;
    private static (uint Doc, int Revision, Guid Level, double Z, Polyline[] Lines)? cached;

    static ReferencePlans()
    {
        // Any change to the objects makes the next draw cut again.
        RhinoDoc.AddRhinoObject += (_, _) => revision++;
        RhinoDoc.DeleteRhinoObject += (_, _) => revision++;
        RhinoDoc.ReplaceRhinoObject += (_, _) => revision++;
        RhinoDoc.UndeleteRhinoObject += (_, _) => revision++;
        RhinoDoc.ModifyObjectAttributes += (_, _) => revision++;
    }

    /// <summary>The levels whose reference plan the view shows.</summary>
    public static Guid[] Of(RhinoViewport view) =>
        [.. (view.GetUserString(Key) ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => Guid.TryParse(t, out Guid id) ? id : Guid.Empty).Where(id => id != Guid.Empty)];

    /// <summary>Turn the reference plan of these levels on or off in a view.</summary>
    public static void Set(RhinoViewport view, IEnumerable<Guid> levels, bool isOn)
    {
        HashSet<Guid> now = [.. Of(view)];
        foreach (Guid level in levels)
        {
            _ = isOn ? now.Add(level) : now.Remove(level);
        }
        view.SetUserString(Key, now.Count == 0 ? null : string.Join(",", now));
    }

    /// <summary>What the cut plane at this height cuts, as closed or open lines in the file's unit, flat at that height.</summary>
    public static Polyline[] Cut(RhinoDoc doc, Guid level, double z)
    {
        if (cached is { } c && c.Doc == doc.RuntimeSerialNumber && c.Revision == revision && c.Level == level && c.Z == z)
        {
            return c.Lines;
        }
        Plane plane = new(new Point3d(0, 0, z), Vector3d.ZAxis);
        double tolerance = doc.ModelAbsoluteTolerance;
        List<Polyline> lines = [];
        foreach (RhinoObject item in doc.Objects.GetObjectList(new ObjectEnumeratorSettings { NormalObjects = true, HiddenObjects = false, DeletedObjects = false, ReferenceObjects = true }))
        {
            BoundingBox box = item.Geometry.GetBoundingBox(true);
            if (!box.IsValid || box.Min.Z > z || box.Max.Z < z)
            {
                continue;
            }
            Add(lines, item.Geometry, Transform.Identity, plane, tolerance, doc, 0);
        }
        Polyline[] result = [.. lines];
        cached = (doc.RuntimeSerialNumber, revision, level, z, result);
        return result;
    }

    private static void Add(List<Polyline> lines, GeometryBase geometry, Transform place, Plane plane, double tolerance, RhinoDoc doc, int depth)
    {
        switch (geometry)
        {
            case InstanceReferenceGeometry reference when depth < 3 && doc.InstanceDefinitions.FindId(reference.ParentIdefId) is { } definition:
                foreach (RhinoObject part in definition.GetObjects())
                {
                    Add(lines, part.Geometry, place * reference.Xform, plane, tolerance, doc, depth + 1);
                }
                break;
            case Extrusion extrusion when extrusion.ToBrep() is { } brep:
                Add(lines, brep, place, plane, tolerance, doc, depth);
                break;
            case Brep brep:
                using (Brep copy = brep.DuplicateBrep())
                {
                    copy.Transform(place);
                    if (Rhino.Geometry.Intersect.Intersection.BrepPlane(copy, plane, tolerance, out Curve[] curves, out _))
                    {
                        lines.AddRange(curves.Select(c => c.TryGetPolyline(out Polyline p) ? p : c.ToPolyline(0, 0, 0.1, 0, 0, tolerance, 0, 0, true)?.TryGetPolyline(out Polyline q) == true ? q : null).OfType<Polyline>());
                    }
                }
                break;
            case Mesh mesh:
                using (Mesh copy = mesh.DuplicateMesh())
                {
                    copy.Transform(place);
                    if (Rhino.Geometry.Intersect.Intersection.MeshPlane(copy, plane) is { } cut)
                    {
                        lines.AddRange(cut);
                    }
                }
                break;
        }
    }

    /// <inheritdoc/>
    protected override void PostDrawObjects(DrawEventArgs e)
    {
        if (e.RhinoDoc is not { } doc || e.Viewport.ParentView is RhinoPageView || Of(e.Viewport) is not { Length: > 0 } levels || LevelStore.Find(doc) is not { } store)
        {
            return;
        }
        double unit = Units.Of(doc).Scale, base_ = e.Viewport.ConstructionPlane().OriginZ;
        System.Drawing.Color colour = Rhino.ApplicationSettings.AppearanceSettings.LockedObjectColor;
        foreach (LevelPlace place in store.Places.Where(p => levels.Contains(p.Id)))
        {
            foreach (Polyline line in Cut(doc, place.Id, place.CutZ * unit))
            {
                Polyline flat = new(line.Select(p => new Point3d(p.X, p.Y, base_)));
                e.Display.DrawPolyline(flat, colour, 1);
            }
        }
    }
}
