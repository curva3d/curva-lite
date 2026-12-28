using CurvaLite.Commands;
using CurvaLite.Display;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Walls from curves, as docs/behaviour/04-walls-from-curves.md says.</summary>
public sealed class CurveTests : RhinoTest
{
    private static Guid Add(Curve curve) => OnRhino.Get(() => Doc.Objects.AddCurve(curve));

    private static PolylineCurve Through(params Point3d[] points) => new(points);

    /// <summary>Run the command and pick these curves. Everything else must stay, also after undo and redo.</summary>
    private void Make(string options, params Guid[] curves)
    {
        OneAction(() => Run(options, curves));
        OnRhino.Do(() => Assert.That(curves.All(c => Doc.Objects.FindId(c) is { IsDeleted: false }), Is.True, "the curves stay"));
    }

    private void Run(string options, params Guid[] curves) =>
        Type($"_-Wall {options} _FromCurves {string.Join(" ", curves.Select(c => $"_SelID {c}"))} _Enter{(curves.Length > 0 ? " _Enter" : "")}");

    /// <summary>Start and end of each wall in metres, in the order they were drawn.</summary>
    private static double[][] Lines() => OnRhino.Get(() => Models.Find(Doc)!.Objects.Values
        .Where(o => o.Kind == ObjectKind.Wall)
        .OrderBy(o => System.Text.Json.Nodes.JsonNode.Parse(o.Record.Text)!["order"]!.GetValue<int>())
        .Select(o => new[]
        {
            o.WallHandles!.Start[0], o.WallHandles.Start[1], o.WallHandles.End[0], o.WallHandles.End[1], o.WallHandles.Start[2],
        }).ToArray());

    private static void AssertLines(params double[][] wanted)
    {
        double[][] found = Lines();
        Assert.That(found, Has.Length.EqualTo(wanted.Length));
        for (int i = 0; i < wanted.Length; i++)
        {
            Assert.That(found[i], Is.EqualTo(wanted[i]).Within(1e-6));
        }
    }

    [Test]
    public void APolylineGivesOneWallForEachPieceInItsDirection()
    {
        Guid curve = Add(Through(new(0, 0, 0), new(4, 0, 0), new(4, 3, 0)));
        Make("", curve);
        AssertLines([0, 0, 4, 0, 0], [4, 0, 4, 3, 0]);
        Assert.That(History, Does.Not.Contain("Skipped"));
        // They are joined: the corner is whole and counted once.
        Assert.That(Ids(ObjectKind.Wall).Sum(Volume), Is.EqualTo((4.15 + 2.85) * 0.3 * 2.7).Within(1e-5));
    }

    [Test]
    public void AClosedPolylineGivesAClosedRoom()
    {
        Make("", Add(Through(new(0, 0, 0), new(4, 0, 0), new(4, 3, 0), new(0, 3, 0), new(0, 0, 0))));
        AssertLines([0, 0, 4, 0, 0], [4, 0, 4, 3, 0], [4, 3, 0, 3, 0], [0, 3, 0, 0, 0]);
        Assert.That(Ids(ObjectKind.Wall).Sum(Volume), Is.EqualTo(14 * 0.3 * 2.7).Within(1e-5));
    }

    [Test]
    public void ALineGivesAWallWithTheSettingsAtItsHeight()
    {
        Make("_Style Partition_100_mm _Height 3 _Elevation 0.5", Add(new LineCurve(new Point3d(0, 0, 2), new Point3d(4, 0, 2))));
        AssertLines([0, 0, 4, 0, 2.5]);
        AssertVolume(Ids(ObjectKind.Wall).Single(), 4 * 0.1 * 3);
    }

    [Test]
    public void APolycurveOfStraightPiecesIsAPolyline()
    {
        PolyCurve curve = new();
        curve.Append(new Line(new Point3d(0, 0, 0), new Point3d(4, 0, 0)));
        curve.Append(Through(new(4, 0, 0), new(4, 3, 0), new(0, 3, 0)));
        Make("", Add(curve));
        AssertLines([0, 0, 4, 0, 0], [4, 0, 4, 3, 0], [4, 3, 0, 3, 0]);
        Assert.That(History, Does.Not.Contain("Skipped"));
    }

    [Test]
    public void TheArcsOfAPolycurveBecomeCurvedWalls()
    {
        PolyCurve curve = new();
        curve.Append(new Line(new Point3d(0, 0, 0), new Point3d(4, 0, 0)));
        curve.Append(new Arc(new Point3d(4, 0, 0), new Vector3d(1, 0, 0), new Point3d(5, 1, 0)));
        curve.Append(new Line(new Point3d(5, 1, 0), new Point3d(5, 4, 0)));
        Make("", Add(curve));
        AssertLines([0, 0, 4, 0, 0], [4, 0, 5, 1, 0], [5, 1, 5, 4, 0]);
        Assert.That(History, Does.Not.Contain("Skipped"));
    }

    [Test]
    public void ACircleBecomesTwoJoinedCurvedWalls()
    {
        Make("", Add(new ArcCurve(new Circle(new Point3d(20, 0, 0), 2))));
        Assert.That(Lines(), Has.Length.EqualTo(2));
        Assert.That(Ids(ObjectKind.Wall).Sum(Volume), Is.EqualTo(4 * Math.PI * 0.3 * 2.7).Within(0.01));
        Assert.That(History, Does.Not.Contain("Skipped"));
    }

    [Test]
    public void OneMessageSaysWhatWasSkippedAndTheRestBecomesWalls()
    {
        Run(
            "",
            Add(new LineCurve(new Point3d(0, 0, 0), new Point3d(4, 0, 1))),
            Add(Through(new(0, 1, 0), new(4, 1, 0), new(4, 4, 1))),
            Add(Curve.CreateInterpolatedCurve([new Point3d(20, 0, 0), new Point3d(22, 1, 0), new Point3d(24, 0, 0), new Point3d(26, -1, 0)], 3)),
            Add(Through(new(0, 9, 0), new(4, 9, 0), new(4, 9.005, 0), new(8, 9.005, 0))));
        AssertRight();
        AssertLines([0, 9, 4, 9, 0], [4, 9.005, 8, 9.005, 0]);
        Assert.That(History, Does.Contain(
            "Skipped: 2 curves that are not level; 1 free curve (curved walls take arcs and circles for now); 1 piece shorter than 0.010 m."));
    }

    [Test]
    public void NothingChangesWhenNoCurveFits()
    {
        Guid free = Add(Curve.CreateInterpolatedCurve([Point3d.Origin, new Point3d(2, 1, 0), new Point3d(4, 0, 0), new Point3d(6, -1, 0)], 3));
        string before = State();
        Run("", free);
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(History, Does.Contain("Skipped: 1 free curve (curved walls take arcs and circles for now)."));
    }

    [Test]
    public void CurvesSelectedBeforeTheCommandAreUsedAtOnce()
    {
        Guid first = Add(new LineCurve(new Point3d(0, 0, 0), new Point3d(4, 0, 0)));
        Guid second = Add(new LineCurve(new Point3d(0, 5, 0), new Point3d(4, 5, 0)));
        Guid other = Add(new LineCurve(new Point3d(0, 9, 0), new Point3d(4, 9, 0)));
        Select(first, second);
        OneAction(() => Type("_-Wall _FromCurves _Enter"));
        AssertLines([0, 0, 4, 0, 0], [0, 5, 4, 5, 0]);
        // They do not stay selected, so the next command asks again.
        Run("", other);
        AssertRight();
        Assert.That(Lines(), Has.Length.EqualTo(3));
    }

    [Test]
    public void ItWorksWithThePanelOpen()
    {
        Guid curve = Add(new LineCurve(new Point3d(0, 0, 0), new Point3d(4, 0, 0)));
        OneAction(() => Type($"_Wall _FromCurves _SelID {curve} _Enter _Enter"));
        AssertLines([0, 0, 4, 0, 0]);
        Assert.That(OnRhino.Get(() => Eto.Forms.Application.Instance.Windows.OfType<SettingsForm>().Count(f => f.Visible)), Is.Zero);
    }

    [Test]
    public void EnterWithoutCurvesMakesNothing()
    {
        Add(new LineCurve(new Point3d(0, 0, 0), new Point3d(4, 0, 0)));
        Select();
        Run("");
        AssertRight();
        Assert.That(Ids(ObjectKind.Wall), Is.Empty);
    }

    [Test]
    public void AFileInMillimetresGivesTheSameWalls()
    {
        NewModel(UnitSystem.Millimeters);
        Make("", Add(Through(new(0, 0, 1000), new(4000, 0, 1000), new(4000, 3000, 1000))));
        AssertLines([0, 0, 4, 0, 1], [4, 0, 4, 3, 1]);
    }

    [Test]
    public void ThePreviewShowsTheWallsOfThePickedCurves()
    {
        Guid curve = Add(Through(new(0, 0, 0), new(4, 0, 0), new(4, 3, 0)));
        Guid circle = Add(new ArcCurve(new Circle(new Point3d(20, 0, 0), 2)));
        Select(curve, circle);
        OnRhino.Do(() =>
        {
            using PreviewConduit preview = new(Doc);
            ObjectsFromCurves picking = new(Models.For(Doc), ObjectKind.Wall, SettingField.Starting(ObjectKind.Wall), new(Doc), null, preview);
            picking.ShowSelected();
            Assert.That(preview.Last!.Objects, Has.Length.EqualTo(4), "two walls of the polyline, and two halves of the circle");
            Doc.Objects.UnselectAll();
            picking.ShowSelected();
            Assert.That(preview.Last!.Objects, Is.Empty);
            Assert.That(Models.For(Doc).Objects, Is.Empty);
        });
    }
}
