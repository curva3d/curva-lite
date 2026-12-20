using System.Text.Json.Nodes;
using CurvaLite.Core;
using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>A test with slabs.</summary>
public abstract class SlabsTest : DrawingsTest
{
    /// <summary>The first style: 60 mm, 30 mm and 200 mm, from the top down.</summary>
    protected const string Floor = "Floor 290 mm", Concrete = "Concrete 200 mm";

    protected const double Thick = 0.29;

    private protected Guid Slab(double x1, double y1, double x2, double y2, string options = "") =>
        Make($"_-FloorSlab {options} {Text(x1)},{Text(y1)} {Text(x2)},{Text(y2)} _Enter", ObjectKind.Slab);

    /// <summary>A closed curve through these points.</summary>
    private protected static Guid Closed(params Point3d[] points) =>
        OnRhino.Get(() => Doc.Objects.AddPolyline([.. points, points[0]]));

    private protected static Guid Square(double x1, double y1, double x2, double y2, double z = 0) =>
        Closed(new(x1, y1, z), new(x2, y1, z), new(x2, y2, z), new(x1, y2, z));

    /// <summary>Add to a slab, or subtract from it.</summary>
    private protected void Area(string command, Guid slab, params Guid[] curves)
    {
        // A slab that is selected already would be taken.
        Select();
        Type($"_-{command} _SelID {slab} _Enter {string.Join(" ", curves.Select(c => $"_SelID {c}"))} _Enter");
    }

    /// <summary>A slab of 6 by 4 m with a hole of 1 by 1 m.</summary>
    private protected Guid WithHole(string options = "")
    {
        Guid slab = Slab(0, 0, 6, 4, options);
        Guid curve = Square(2, 1, 3, 2);
        Area("SlabSubtract", slab, curve);
        AssertRight();
        OnRhino.Do(() => Doc.Objects.Delete(curve, true));
        Assert.That(Corners(slab), Has.Length.EqualTo(2), History);
        return slab;
    }

    private protected static Tracked Known(Guid id) => OnRhino.Get(() => Models.Find(Doc)!.Get(id)!);

    /// <summary>The corners of the boundary and of each hole, in metres.</summary>
    private protected static double[][][] Corners(Guid id) => Known(id).SlabCorners!;

    private protected static Curve[] LayerLines(Guid id) => OnRhino.Get(() =>
        ((InstanceObject)Doc.Objects.FindId(id)).InstanceDefinition.GetObjects().Select(o => o.Geometry).OfType<Curve>().ToArray());

    private protected static void Edit(params JsonObject[] edits) => OnRhino.Do(() => Models.For(Doc).EditAsAction("Slabs", edits));

    private protected static void Set(Guid slab, string key, JsonNode value) => Edit(Edits.Change(ObjectKind.Slab, [slab], key, value));
}
