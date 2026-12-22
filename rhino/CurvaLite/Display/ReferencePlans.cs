using CurvaLite.Core;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>
/// The reference plan of a level: what its cut plane cuts, drawn faint on the construction plane of a view, in the colour of locked
/// objects. It is no object: nothing can select it, and plan drawings never show it. What is cut is kept for each level and height,
/// and made again only when nothing has changed for a moment: until then the old cut is shown.
/// </summary>
internal sealed class ReferencePlans : DisplayConduit
{
    internal const string Key = "CurvaLiteReference";

    /// <summary>The wait after the last change before the cuts are made again, so that a drag does not cut at every frame.</summary>
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(300);

    /// <summary>One cut for each document, level and height.</summary>
    private static readonly Dictionary<(uint Doc, Guid Level, double Z), Made> Cached = [];

    private static int revision;
    private static DateTime lastChange = DateTime.MinValue;
    private static bool isWaiting;

    static ReferencePlans()
    {
        // Any change to the objects makes the cuts out of date. They are made again when nothing happens for a moment.
        RhinoDoc.AddRhinoObject += (_, _) => Changed();
        RhinoDoc.DeleteRhinoObject += (_, _) => Changed();
        RhinoDoc.ReplaceRhinoObject += (_, _) => Changed();
        RhinoDoc.UndeleteRhinoObject += (_, _) => Changed();
        RhinoDoc.ModifyObjectAttributes += (_, _) => Changed();
        RhinoDoc.CloseDocument += (_, e) => Forget(e.Document);
    }

    /// <summary>How often a cut was made, for tests.</summary>
    internal static int Cuts { get; private set; }

    /// <summary>How many cuts are kept, for tests.</summary>
    internal static int Kept => Cached.Count;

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

    /// <summary>Forget what was cut in a document that closed.</summary>
    internal static void Forget(RhinoDoc doc)
    {
        foreach ((uint Doc, Guid, double) key in Cached.Keys.Where(k => k.Doc == doc.RuntimeSerialNumber).ToList())
        {
            _ = Cached.Remove(key);
        }
    }

    /// <summary>What the cut plane at this height cuts, as closed or open lines in the file's unit, flat at that height. Always as the objects are now.</summary>
    public static Polyline[] Cut(RhinoDoc doc, Guid level, double z) => Get(doc, level, z, false);

    /// <summary>The same for drawing: after a change, the old cut until the next moment of quiet, so that a drag stays smooth.</summary>
    internal static Polyline[] Seen(RhinoDoc doc, Guid level, double z) => Get(doc, level, z, true);

    /// <summary>Make again what views asked for and what is out of date. At the moment of quiet this runs by itself.</summary>
    internal static void Renew()
    {
        foreach (((uint Doc, Guid Level, double Z) key, Made made) in Cached.ToList())
        {
            if (!made.IsUsed || RhinoDoc.FromRuntimeSerialNumber(key.Doc) is not { } doc)
            {
                _ = Cached.Remove(key);
            }
            else if (made.Revision != revision)
            {
                Cached[key] = Make(doc, key.Z);
                Cached[key].IsUsed = false;
            }
            else
            {
                made.IsUsed = false;
            }
        }
    }

    private static Polyline[] Get(RhinoDoc doc, Guid level, double z, bool mayBeOld)
    {
        (uint, Guid, double) key = (doc.RuntimeSerialNumber, level, z);
        if (Cached.TryGetValue(key, out Made? made))
        {
            made.IsUsed = true;
            if (made.Revision == revision)
            {
                return made.Lines;
            }
            if (mayBeOld)
            {
                Later();
                return made.Lines;
            }
        }
        return (Cached[key] = Make(doc, z)).Lines;
    }

    private static Made Make(RhinoDoc doc, double z)
    {
        Cuts++;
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
        return new Made(revision, [.. lines]);
    }

    /// <summary>Make the cuts again when Rhino has been quiet for a moment after the last change.</summary>
    private static void Later()
    {
        if (isWaiting)
        {
            return;
        }
        isWaiting = true;
        RhinoApp.Idle += WhenQuiet;
    }

    private static void WhenQuiet(object? sender, EventArgs e)
    {
        if (DateTime.UtcNow - lastChange < Quiet)
        {
            return;
        }
        RhinoApp.Idle -= WhenQuiet;
        isWaiting = false;
        Guard.Run(() =>
        {
            Renew();
            RhinoDoc.ActiveDoc?.Views.Redraw();
        });
    }

    private static void Changed()
    {
        revision++;
        lastChange = DateTime.UtcNow;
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

    /// <summary>
    /// The corners of the reference plans of a view, on its construction plane. A command of ours adds them as snap points: they are
    /// nothing in the file, so nothing is left behind. Rhino's own commands do not see them.
    /// </summary>
    public static Point3d[] SnapPoints(RhinoDoc doc, RhinoViewport view)
    {
        if (Of(view) is not { Length: > 0 } levels || LevelStore.Find(doc) is not { } store)
        {
            return [];
        }
        double unit = Units.Of(doc).Scale, flat = view.ConstructionPlane().OriginZ;
        return [.. store.Places.Where(p => levels.Contains(p.Id))
            .SelectMany(p => Cut(doc, p.Id, p.CutZ * unit))
            .SelectMany(line => line.Select(c => new Point3d(c.X, c.Y, flat)))];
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
            foreach (Polyline line in Seen(doc, place.Id, place.CutZ * unit))
            {
                Polyline flat = new(line.Select(p => new Point3d(p.X, p.Y, base_)));
                e.Display.DrawPolyline(flat, colour, 1);
            }
        }
    }

    private sealed class Made(int revision, Polyline[] lines)
    {
        public int Revision { get; } = revision;

        public Polyline[] Lines { get; } = lines;

        /// <summary>Whether a view asked for it since the cuts were last looked at.</summary>
        public bool IsUsed { get; set; } = true;
    }
}
