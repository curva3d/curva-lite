using CurvaLite.Core;
using CurvaLite.Display;
using NUnit.Framework;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Extending walls, columns and curtain walls: to slabs and to plain surfaces, the arrow, and letting go. Each is one undo step.</summary>
public sealed class ReachTests : MembersTest
{
    private static double TopOf(Guid wall) => OnRhino.Get(() => Models.Find(Doc)!.Get(wall)!.WallHandles!.Top[2]);

    private static double ColumnTop(Guid column) => OnRhino.Get(() => Models.Find(Doc)!.Get(column)!.MemberEnds![1][2]);

    /// <summary>A slab whose underside is at 3.5 m.</summary>
    private Guid HighSlab()
    {
        Guid slab = Slab(-1, -1, 5, 3);
        double thick = OnRhino.Get(() => Models.Find(Doc)!.Get(slab)!.Sizes!.Thickness!.Value);
        Set(slab, "elevation", System.Text.Json.Nodes.JsonValue.Create(3.5 + thick)!);
        return slab;
    }

    private void Extend(string command, Guid reaching, params Guid[] reached) =>
        Type($"_-{command} _SelID {reaching} _Enter _Enter {string.Join(" ", reached.Select(r => $"_SelID {r}"))} _Enter");

    [Test]
    public void AWallReachesASlabAndFollowsItAndLetsGo()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid slab = HighSlab();
        OneAction(() => Extend("WallExtend", wall, slab));
        Assert.That(TopOf(wall), Is.EqualTo(3.5).Within(1e-6), History);
        Set(slab, "elevation", System.Text.Json.Nodes.JsonValue.Create(5.0)!);
        Assert.That(TopOf(wall), Is.Not.EqualTo(3.5).Within(1e-6), "it follows");
        OneAction(() => Type($"_-WallUnextend _SelID {wall} _Enter _All"));
        Assert.That(TopOf(wall), Is.EqualTo(2.7).Within(1e-6), History);
    }

    [Test]
    public void WithSeveralSlabsTheLowerOneAboveIsReachedAndAWallCanBecomeShorter()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid high = HighSlab();
        Guid higher = Slab(-1, -1, 5, 3);
        double thick = OnRhino.Get(() => Models.Find(Doc)!.Get(higher)!.Sizes!.Thickness!.Value);
        Set(higher, "elevation", System.Text.Json.Nodes.JsonValue.Create(4.5 + thick)!);
        OneAction(() => Extend("WallExtend", wall, higher, high));
        Assert.That(TopOf(wall), Is.EqualTo(3.5).Within(1e-6), "of two above each other the lower one");
        OneAction(() => Type($"_-WallUnextend _SelID {wall} _Enter _All"));
        Set(high, "elevation", System.Text.Json.Nodes.JsonValue.Create(2.0 + thick)!);
        OneAction(() => Extend("WallExtend", wall, high));
        Assert.That(TopOf(wall), Is.EqualTo(2.0).Within(1e-6), "it is made shorter, too");
    }

    [Test]
    public void AWallStepsAtTheEdgeOfASlabOverAPartOfItAndFollowsASlopedOne()
    {
        Guid wall = Wall(0, 0, 4, 0);
        double whole = Volume(wall), each = whole / (4 * 2.7);
        Guid slab = Slab(-1, -1, 2, 3);
        double thick = OnRhino.Get(() => Models.Find(Doc)!.Get(slab)!.Sizes!.Thickness!.Value);
        Set(slab, "elevation", System.Text.Json.Nodes.JsonValue.Create(3.5 + thick)!);
        OneAction(() => Extend("WallExtend", wall, slab));
        Assert.That(Volume(wall), Is.EqualTo(each * ((2 * 3.5) + (2 * 2.7))).Within(1e-4), History);
        Assert.That(Box(wall).Max.Z, Is.EqualTo(3.5).Within(1e-4));
        OneAction(() => Type($"_-WallUnextend _SelID {wall} _Enter _All"));
        Assert.That(Volume(wall), Is.EqualTo(whole).Within(1e-5));
        OnRhino.Do(() => Doc.Objects.Delete(slab, true));
        // Its top rises from 3 m at x = 0 to 4 m at x = 4.
        Guid curve = Closed(new(0, -1, 3), new(4, -1, 4), new(4, 1, 4), new(0, 1, 3));
        Type($"_-FloorSlab _FromCurves _SelID {curve} _Enter _Enter");
        Guid sloped = Ids(ObjectKind.Slab).Single();
        Extend("WallExtend", wall, sloped);
        AssertRight();
        double under = thick * Math.Sqrt(17) / 4;
        Assert.That(Volume(wall), Is.EqualTo(each * 4 * (3.5 - under)).Within(1e-4), History);
    }

    [Test]
    public void AColumnReachesASlabAndLetsGo()
    {
        Guid column = Column(1, 1);
        double own = ColumnTop(column);
        Guid slab = HighSlab();
        OneAction(() => Extend("ColumnExtend", column, slab));
        Assert.That(ColumnTop(column), Is.EqualTo(3.5).Within(1e-6), History);
        OneAction(() => Type($"_-ColumnUnextend _SelID {column} _Enter _All"));
        Assert.That(ColumnTop(column), Is.EqualTo(own).Within(1e-6), History);
    }

    [Test]
    public void ACurtainWallReachesASlabAndLetsGo()
    {
        Guid curtain = Make("_-CurtainWall 0,1 4,1 _Enter", ObjectKind.CurtainWall);
        double own = TopOf(curtain);
        Guid slab = HighSlab();
        OneAction(() => Extend("CurtainWallExtend", curtain, slab));
        Assert.That(TopOf(curtain), Is.EqualTo(3.5).Within(1e-6), History);
        OneAction(() => Type($"_-CurtainWallUnextend _SelID {curtain} _Enter _All"));
        Assert.That(TopOf(curtain), Is.EqualTo(own).Within(1e-6), History);
    }

    [Test]
    public void TheArrowOfAnExtendedWallLetsGoOfIt()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid slab = HighSlab();
        Extend("WallExtend", wall, slab);
        Select(wall);
        Handle arrow = OnRhino.Get(() => Handles.Shown(Doc).Single(h => h.Kind == HandleKind.UnextendArrow));
        Assert.That(arrow.Place.Z, Is.EqualTo(3.5).Within(1e-6));
        OneAction(() => Type("_MoveObjectPoint _UnextendArrow 2,0,2.7"));
        Assert.That(TopOf(wall), Is.EqualTo(2.7).Within(1e-6), History);
        Select(wall);
        Assert.That(OnRhino.Get(() => Handles.Shown(Doc).Any(h => h.Kind == HandleKind.UnextendArrow)), Is.False);
    }

    [Test]
    public void AWallReachesAPlainSurfaceAndFollowsItWhenItMovesOrGoes()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid surface = OnRhino.Get(() => Doc.Objects.AddBrep(Brep.CreateFromCornerPoints(
            new Point3d(-1, -1, 3.2), new Point3d(5, -1, 3.2), new Point3d(5, 3, 3.2), new Point3d(-1, 3, 3.2), 1e-6)));
        OneAction(() => Extend("WallExtend", wall, surface));
        Assert.That(TopOf(wall), Is.EqualTo(3.2).Within(1e-6), History);
        OneAction(() => Type($"_-Move _SelID {surface} _Enter 0,0,0 0,0,0.5"));
        Assert.That(TopOf(wall), Is.EqualTo(3.7).Within(1e-6), History);
        Select(surface);
        OneAction(() => Type("_Delete"));
        Assert.That(TopOf(wall), Is.EqualTo(2.7).Within(1e-6), History);
    }

    [Test]
    public void ASlopingSurfaceIsNotReachedAndSaysSo()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid surface = OnRhino.Get(() => Doc.Objects.AddBrep(Brep.CreateFromCornerPoints(
            new Point3d(-1, -1, 3), new Point3d(5, -1, 3), new Point3d(5, 3, 4), new Point3d(-1, 3, 4), 1e-6)));
        string before = State();
        Extend("WallExtend", wall, surface);
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(History, Does.Contain("level"));
    }

    [Test]
    public void ASlabIsSplitAlongAWholePolylineAndACurveIsRefused()
    {
        Guid slab = Slab(0, 0, 4, 4);
        Guid bent = OnRhino.Get(() => Doc.Objects.AddPolyline([new Point3d(1, -1, 0), new Point3d(1, 2, 0), new Point3d(3, 2, 0)]));
        Activate("Top");
        OneAction(() => Type($"_-SplitObjects _SelID {slab} _Enter _SelID {bent} _Enter"));
        Guid[] slabs = Ids(ObjectKind.Slab);
        Assert.That(slabs, Has.Length.EqualTo(2), History);
        double[] areas = [.. slabs.Select(s => OnRhino.Get(() => Models.Find(Doc)!.Get(s)!.Sizes!.Area!.Value)).Order()];
        Assert.That(areas, Is.EqualTo(new[] { 6.0, 10.0 }).Within(1e-6));
        Guid other = Slab(10, 0, 14, 4);
        Guid arc = OnRhino.Get(() => Doc.Objects.AddArc(new Arc(new Point3d(10, 0, 0), new Point3d(12, 6, 0), new Point3d(14, 0, 0))));
        string before = State();
        Type($"_-SplitObjects _SelID {other} _Enter _SelID {arc} _Enter");
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(History, Does.Contain("curve"));
    }

    [Test]
    public void AWallIsSplitWhereACurveCrossesItInTheView()
    {
        Guid wall = Wall(0, 0, 6, 0);
        Guid cut = OnRhino.Get(() => Doc.Objects.AddLine(new Point3d(2, -1, 0), new Point3d(2, 1, 0)));
        Activate("Top");
        OneAction(() => Type($"_-SplitObjects _SelID {wall} _Enter _SelID {cut} _Enter"));
        Assert.That(Ids(ObjectKind.Wall), Has.Length.EqualTo(2), History);
    }

    [Test]
    public void TheControlPointsOfSeveralObjectsShowWithPointsOnAndMoveTogether()
    {
        Guid a = Wall(0, 0, 4, 0);
        Guid b = Wall(0, 5, 4, 5);
        Select(a, b);
        Assert.That(OnRhino.Get(() => Handles.Shown(Doc)), Is.Empty, "not before PointsOn");
        Type("_PointsOn");
        Handle[] all = OnRhino.Get(() => Handles.Shown(Doc));
        Assert.That(all.Select(h => h.Id).Distinct(), Is.EquivalentTo(new[] { a, b }));
        OnRhino.Do(() =>
        {
            foreach (Handle h in all.Where(h => h.Kind == HandleKind.EndPoint))
            {
                Handles.TogglePicked(h);
            }
        });
        OneAction(() => Type("_MoveObjectPoint _EndPoint1 6,0"));
        Assert.That(OnRhino.Get(() => Models.Find(Doc)!.Get(a)!.WallHandles!.End[0]), Is.EqualTo(6).Within(1e-6), History);
        Assert.That(OnRhino.Get(() => Models.Find(Doc)!.Get(b)!.WallHandles!.End[0]), Is.EqualTo(6).Within(1e-6), "moved by the same distance");
        Type("_PointsOff");
        Assert.That(OnRhino.Get(() => Handles.Shown(Doc)), Is.Empty);
    }

    [Test]
    public void TheThicknessOfOneLayerOfOneWallCanBeTyped()
    {
        Guid wall = Make("_-Wall _Style=\"Outside_wall_350_mm\" 0,0 4,0 _Enter _Enter", ObjectKind.Wall);
        Guid other = Make("_-Wall _Style=\"Outside_wall_350_mm\" 0,3 4,3 _Enter _Enter", ObjectKind.Wall);
        OnRhino.Do(() =>
        {
            CurvaLite.UI.SettingsPage page = new(ObjectKind.Wall);
            page.Show(Doc, [wall]);
            Assert.That(page.HasLayers, Is.True);
            Assert.That(page.Layers!.Boxes, Has.Count.EqualTo(4));
        });
        OneAction(() => OnRhino.Do(() =>
        {
            CurvaLite.UI.SettingsPage page = new(ObjectKind.Wall);
            page.Show(Doc, [wall]);
            page.Layers!.Boxes[1].Text = "0.3";
            page.Layers.Commit(1, false);
        }));
        double Thickness(Guid w) => OnRhino.Get(() => Models.Find(Doc)!.Get(w)!.SlabLayers.Sum(l => l.Thickness));
        Assert.That(Thickness(wall), Is.EqualTo(0.45).Within(1e-6), History);
        Assert.That(Thickness(other), Is.EqualTo(0.35).Within(1e-6));
    }
}
