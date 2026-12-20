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
}
