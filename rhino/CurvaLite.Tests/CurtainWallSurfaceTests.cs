using CurvaLite.Core;
using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Curtain walls from surfaces, as docs/behaviour/34 says: the surface gives the place and the height.</summary>
public sealed class CurtainWallSurfaceTests : CurtainWallsTest
{
    [Test]
    public void AnUprightSurfaceMakesOneCurtainWallOfItsOwnHeight()
    {
        // 6 m long and 2 m high: the wall is 2 m high, not the 3 m of the style.
        Guid surface = OnRhino.Get(() => Doc.Objects.AddSurface(Surface.CreateExtrusion(
            new LineCurve(new Point3d(0, 0, 0), new Point3d(6, 0, 0)), new Vector3d(0, 0, 2))));
        Guid wall = default;
        OneAction(() =>
        {
            OnRhino.Get(() => Doc.Objects.Select(surface));
            Type("_-CurtainWall _FromSurfaces _Enter");
            wall = OnRhino.Get(() => Doc.Objects.GetObjectList(ObjectType.InstanceReference)
                .Where(o => Doc.Layers[o.Attributes.LayerIndex].FullPath == "Curtain walls")
                .Select(o => o.Id).Single());
        });
        ShownSizes sizes = Known(wall).Sizes!;
        Assert.That(sizes.Area!.Value, Is.EqualTo(12).Within(1e-9));
        Assert.That(OnRhino.Get(() => Doc.Objects.FindId(surface)), Is.Not.Null, "the surface stays in the model");
    }

    [Test]
    public void ALeaningSurfaceMakesACurtainWallThatLeansAsItDoes()
    {
        // 2 m high, its top 1 m towards -y.
        Guid surface = OnRhino.Get(() => Doc.Objects.AddBrep(
            Brep.CreateFromCornerPoints(new(0, 0, 0), new(6, 0, 0), new(6, -1, 2), new(0, -1, 2), 0.001)));
        OnRhino.Get(() => Doc.Objects.Select(surface));
        Type("_-CurtainWall _FromSurfaces _Enter");
        AssertRight();
        Guid wall = Ids(ObjectKind.CurtainWall).Single();
        BoundingBox box = Box(wall);
        Assert.That(box.Max.Z, Is.EqualTo(2).Within(0.1));
        Assert.That(box.Min.Y, Is.EqualTo(-1).Within(0.15));
        Assert.That(box.Max.Y, Is.EqualTo(0).Within(0.15));
        Assert.That(Known(wall).Sizes!.Area!.Value, Is.EqualTo(6 * Math.Sqrt(5)).Within(1e-4));
    }
}
