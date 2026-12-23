using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>A roof from flat surfaces that are picked: one roof with a sloped slab for each face, and what exploding it leaves.</summary>
public sealed class RoofFromSurfacesTests : SlabsTest
{
    /// <summary>The ids of the objects that are roofs or slabs of Curva Lite, in the document.</summary>
    private static Guid[] Of(ObjectKind kind) => OnRhino.Get(() =>
        Doc.Objects.GetObjectList(new ObjectEnumeratorSettings())
            .Where(o => ObjectRecord.Read(o)?.Kind == kind)
            .Select(o => o.Id)
            .ToArray());

    [Test]
    public void TwoSurfacesMakeOneRoofWithAFaceForEachSurface()
    {
        // Two slopes that meet at a ridge along x = 0..6, one rising to y = 2 and one falling from it to y = 4.
        Guid first = OnRhino.Get(() => Doc.Objects.AddBrep(Brep.CreateFromCornerPoints(
            new Point3d(0, 0, 0), new Point3d(6, 0, 0), new Point3d(6, 2, 1), new Point3d(0, 2, 1), 1e-6)));
        Guid second = OnRhino.Get(() => Doc.Objects.AddBrep(Brep.CreateFromCornerPoints(
            new Point3d(0, 2, 1), new Point3d(6, 2, 1), new Point3d(6, 4, 0), new Point3d(0, 4, 0), 1e-6)));
        Select();
        OneAction(() => Type($"_-RoofFromSurfaces _SelID {first} _SelID {second} _Enter _Enter"));
        Guid[] roofs = Of(ObjectKind.Roof);
        Assert.That(roofs, Has.Length.EqualTo(1), History);
        Assert.That(Volume(roofs[0]), Is.GreaterThan(0), History);
    }

    [Test]
    public void ExplodingASurfaceRoofLeavesOneClosedSlabForEachFaceAndNoRoof()
    {
        Guid first = OnRhino.Get(() => Doc.Objects.AddBrep(Brep.CreateFromCornerPoints(
            new Point3d(0, 0, 0), new Point3d(6, 0, 0), new Point3d(6, 2, 1), new Point3d(0, 2, 1), 1e-6)));
        Guid second = OnRhino.Get(() => Doc.Objects.AddBrep(Brep.CreateFromCornerPoints(
            new Point3d(0, 2, 1), new Point3d(6, 2, 1), new Point3d(6, 4, 0), new Point3d(0, 4, 0), 1e-6)));
        Select();
        OneAction(() => Type($"_-RoofFromSurfaces _SelID {first} _SelID {second} _Enter _Enter"));
        Guid roof = Of(ObjectKind.Roof).Single();
        Select(roof);
        OneAction(() => Type($"_-RoofExplode _SelID {roof} _Enter"));
        Assert.That(Of(ObjectKind.Roof), Is.Empty, History);
        Guid[] slabs = Of(ObjectKind.Slab);
        Assert.That(slabs, Has.Length.EqualTo(2), History);
        foreach (Guid slab in slabs)
        {
            Assert.That(Volume(slab), Is.GreaterThan(0), History);
        }
    }
}
