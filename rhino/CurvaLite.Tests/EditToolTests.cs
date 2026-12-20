using CurvaLite.Core;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The edit tools of docs/behaviour/22-edit-tools.md: flip, split, another path and fillet, each as one undo step.</summary>
public sealed class EditToolTests : RhinoTest
{
    private static Guid Line(double x1, double y1, double x2, double y2) =>
        OnRhino.Get(() => Doc.Objects.AddLine(new Point3d(x1, y1, 0), new Point3d(x2, y2, 0)));

    private static double[] Ends(Guid wall) => OnRhino.Get(() => Models.Find(Doc)!.Get(wall)!.WallHandles!.Start.Concat(Models.Find(Doc)!.Get(wall)!.WallHandles!.End).ToArray());

    [Test]
    public void FlippingAWallSwapsItsEndsInOneStep()
    {
        Guid wall = Wall(0, 0, 4, 0);
        OneAction(() => Type($"_-FlipDirection _SelID {wall} _Enter"));
        double[] ends = Ends(wall);
        Assert.That(ends[0], Is.EqualTo(4).Within(1e-6));
        Assert.That(ends[3], Is.EqualTo(0).Within(1e-6));
    }

    [Test]
    public void SplittingAtAPointMakesTwoWalls()
    {
        Guid wall = Wall(0, 0, 6, 0);
        OneAction(() => Type($"_-SplitObjects _SelID {wall} _Enter _Point 2,0 _Enter"));
        Assert.That(Ids(ObjectKind.Wall), Has.Length.EqualTo(2));
    }

    [Test]
    public void AWallTakesThePathOfACurve()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid curve = Line(0, 3, 5, 3);
        OneAction(() => Type($"_-WallSetPath _SelID {wall} _Enter _SelID {curve} _Enter"));
        double[] ends = Ends(wall);
        Assert.That(ends[1], Is.EqualTo(3).Within(1e-6));
        Assert.That(ends[3], Is.EqualTo(5).Within(1e-6));
    }

    [Test]
    public void TwoWallsMeetInACornerWithAFilletOfNoRadius()
    {
        Guid first = Wall(0, 0, 4, 0);
        Guid second = Wall(6, -3, 6, 3);
        OneAction(() => Type($"_-FilletObjects _Radius 0 _SelID {first} _SelID {second} _Enter"));
        Assert.That(Ends(first)[3], Is.EqualTo(6).Within(1e-6));
    }
}
