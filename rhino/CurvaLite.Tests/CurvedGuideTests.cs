using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Guides along curves: one for each curve, with its shape, its labels, and what lies on it.</summary>
public sealed class CurvedGuideTests : GuidesTest
{
    private static Guid Arc() => OnRhino.Get(() =>
        Doc.Objects.AddArc(new Arc(new Point3d(10, 0, 0), new Point3d(Math.Sqrt(50), Math.Sqrt(50), 0), new Point3d(0, 10, 0))));

    private static JsonNode Saved(Guid guide) => JsonNode.Parse(OnRhino.Get(() => Doc.Objects.FindId(guide).Attributes.GetUserString("CurvaLiteGuide")!))!;

    private static int PointsOf(Guid guide) => Saved(guide)["path"]?.AsArray().Count ?? 0;

    private Guid MakeFrom(Guid curve, string label = "A")
    {
        Guid[] before = Ids(ObjectKind.Guide);
        Select(curve);
        OneAction(() => Type($"_-Guide _FromCurves {label} _Enter"));
        return Ids(ObjectKind.Guide).Single(g => !before.Contains(g));
    }

    [Test]
    public void ACurveGivesOneGuideThatKeepsItsShape()
    {
        Guid guide = MakeFrom(Arc());
        Assert.That(PointsOf(guide), Is.GreaterThan(10), "an arc has many points");
        BoundingBox box = Box(guide);
        Assert.That(box.Max.X, Is.GreaterThan(10).And.LessThan(11), "the arc and its label");
        Assert.That(box.Max.Y, Is.GreaterThan(10).And.LessThan(11));
        Assert.That(box.Min.X, Is.LessThan(0.01), "a straight line from end to end would not reach this far out along x and y");
        AssertRight();
        Assert.That(GuideLabelOf(guide), Is.EqualTo("A"));
    }

    [Test]
    public void ACurveOfStraightPiecesIsOneGuideToo()
    {
        Guid curve = OnRhino.Get(() => Doc.Objects.AddPolyline([new(0, 0, 0), new(4, 0, 0), new(4, 3, 0), new(8, 3, 0)]));
        Guid guide = MakeFrom(curve);
        Assert.That(PointsOf(guide), Is.EqualTo(4));
        Guid line = OnRhino.Get(() => Doc.Objects.AddLine(new Point3d(0, 9, 0), new Point3d(5, 9, 0)));
        Guid straight = MakeFrom(line, "B");
        Assert.That(PointsOf(straight), Is.EqualTo(0), "a straight guide has no points of its own, as before");
    }

    [Test]
    public void AClosedCurveGivesOneGuideAndACurveThatIsNotFlatIsSkipped()
    {
        Guid circle = OnRhino.Get(() => Doc.Objects.AddCircle(new Circle(new Point3d(20, 20, 0), 3)));
        Guid guide = MakeFrom(circle);
        Assert.That(PointsOf(guide), Is.GreaterThan(20));
        Guid sloped = OnRhino.Get(() => Doc.Objects.AddLine(new Point3d(0, 0, 0), new Point3d(4, 0, 2)));
        Select(sloped);
        Type("_-Guide _FromCurves _Enter");
        Assert.That(History, Does.Contain("1 curve that is not level"));
        Assert.That(Ids(ObjectKind.Guide), Has.Length.EqualTo(1));
    }

    [Test]
    public void ObjectsOnTheCurveGoAlongWhenItMovesAndOthersStay()
    {
        Guid arc = Arc();
        Point3d on = OnRhino.Get(() => ((Curve)Doc.Objects.FindId(arc).Geometry).PointAtNormalizedLength(0.5));
        Guid guide = MakeFrom(arc);
        Guid column = Column(on.X, on.Y);
        Guid beside = Column(5, 0);
        OneAction(() => MoveWithRhino([guide], 2));
        Assert.That(Middle(column).X, Is.EqualTo(on.X + 2).Within(0.01), "it lies on the curve, so it goes along");
        Assert.That(Middle(beside).X, Is.EqualTo(5).Within(0.01), "it lies beside it, so it stays");
        AssertRight();
    }

    [Test]
    public void TheEndsOfACurvedGuideAreNotHandlesAndItsArrowsAre()
    {
        Guid curved = MakeFrom(Arc());
        Guid straight = Guide(20, 0, 20, 6, "_Label=S");
        Select(curved);
        string[] names = OnRhino.Get(() => Handles.Shown(Doc).Select(h => h.Name).ToArray());
        Assert.That(names, Does.Contain("GuideTop").And.Not.Contain("GuideStart").And.Not.Contain("GuideEnd"));
        Select(straight);
        Assert.That(OnRhino.Get(() => Handles.Shown(Doc).Select(h => h.Name).ToArray()), Does.Contain("GuideStart"));
    }

    [Test]
    public void ACurvedGuideLooksRight()
    {
        _ = Folder;
        Guid guide = MakeFrom(Arc());
        Column(10, 0);
        Column(0, 10);
        Select();
        Show("Top", new(-3, -3, 0, 13, 13, 3));
        Save("curved-guide-top", "Top", "Shaded");
        MoveWithRhino([guide], 2, 1);
        Show("Top", new(-3, -3, 0, 15, 14, 3));
        Save("curved-guide-moved", "Top", "Shaded");
        Show("Front", new(-3, 0, -2, 13, 0, 6));
        Save("curved-guide-front", "Front", "Wireframe");
    }
}
