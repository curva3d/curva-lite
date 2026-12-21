using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Railings, as docs/behaviour/13-railings.md says: drawing and changing them.</summary>
public sealed class RailingTests : RailingsTest
{
    [Test]
    public void BalustersAndPostsAreSpreadOverEachStretch()
    {
        Guid railing = default;
        OneAction(() => railing = Railing(Corner));
        Assert.That(Middles(Posts(railing)), Is.EqualTo(new[] { (0.0, 0.0), (1, 0), (2, 0), (3, 0), (3, 1), (3, 2) }));
        Assert.That(Posts(railing).Select(p => (p.Min.Z, p.Max.Z)), Is.All.EqualTo((0, 0.95)).Using<double>((a, b) => Math.Abs(a - b) < 1e-6 ? 0 : 1));
        (double X, double Y)[] balusters = Middles(Infill(railing));
        Assert.That(balusters, Has.Length.EqualTo(44));
        Assert.That(balusters.Take(26).Select(b => b.X), Is.EqualTo(Enumerable.Range(0, 26).Select(i => i * 3 / 26.0)).Within(1e-4));
        Assert.That(balusters.Skip(26).Select(b => b.Y), Is.EqualTo(Enumerable.Range(0, 18).Select(i => i * 2 / 18.0)).Within(1e-4));
        Assert.That(Rail(railing), Has.Length.EqualTo(2));
        AssertBox(railing, new(-0.025, -0.025, 0), new(3.025, 2.025, 1));
        Assert.That(Known(railing).Sizes!.Length, Is.EqualTo(5).Within(1e-9));
        // The core adds up straight pieces of round parts, so the two differ a little.
        Assert.That(Volume(railing), Is.EqualTo(Known(railing).Sizes!.Volume).Within(1e-5));
        Assert.That(OnRhino.Get(() => Doc.Layers[Doc.Objects.FindId(railing).Attributes.LayerIndex].FullPath), Is.EqualTo("Railings"));
    }

    [Test]
    public void BarsRunAlongThePath()
    {
        Guid railing = default;
        OneAction(() => railing = Bars(Corner));
        BoundingBox[] bars = Infill(railing);
        Assert.That(bars, Has.Length.EqualTo(14));
        Assert.That(bars.Select(b => Math.Round(b.Min.Z, 4)).Distinct(), Is.EqualTo(Enumerable.Range(0, 7).Select(i => 0.05 + (i * 0.116))).Within(1e-4));
        Assert.That(Posts(railing), Has.Length.EqualTo(6));
        Assert.That(Volume(railing), Is.EqualTo(Known(railing).Sizes!.Volume).Within(1e-5));
    }

    /// <summary>After each railing the command asks for the next start, until Enter ends it.</summary>
    [Test]
    public void SeveralRailingsFollowOneAfterAnotherInOneCommand()
    {
        int Railings() => OnRhino.Get(() => Doc.Objects.Count(o => Doc.Layers[o.Attributes.LayerIndex].FullPath == "Railings"));
        OneAction(() => Type("_-Railing 0,0 3,0 _Enter 0,5 3,5 _Enter _Enter"));
        Assert.That(Railings(), Is.EqualTo(2));
    }

    [TestCase(BalusterStyle)]
    [TestCase(BarStyle)]
    public void APathCanSlope(string style)
    {
        Guid railing = default;
        OneAction(() => railing = Railing("0,0,1 2,0,2 4,0,2", $"_Style={style.Replace(' ', '_')}"));
        Assert.That(Number(railing, "elevation"), Is.EqualTo(1).Within(1e-9));
        Assert.That(Posts(railing).Select(p => p.Min.Z), Is.EqualTo(Posts(railing).Select(p => 1 + (Math.Min(p.Center.X, 2) / 2))).Within(1e-6));
        Assert.That(Known(railing).Sizes!.Length, Is.EqualTo(2 + Math.Sqrt(5)).Within(1e-9));
        AssertBox(railing, new(-0.025, -0.025, 1), new(4.025, 0.025, 3), 0.02);
    }

    [Test]
    public void EscMakesNothingAndAnImpossiblePointIsAskedAgain()
    {
        string before = State();
        Type("_-Railing 0,0 3,0 !");
        Assert.That(State(), Is.EqualTo(before));
        Type("_-Railing 0,0 _Enter _Enter");
        Assert.That(State(), Is.EqualTo(before));
        // Straight back, straight up, the same point and too near.
        Guid railing = Railing("0,0 3,0 1,0 3,0,2 3,0 3.03,0 3,2");
        Assert.That(Path(railing), Is.EqualTo(new[] { (0.0, 0.0, 0.0), (3, 0, 0), (3, 2, 0) }));
    }

    [Test]
    public void TheSettingsOnTheCommandLineAreThoseOfTheRailing()
    {
        Guid railing = Railing("0,0 3,0", "_Height=1.1 _Elevation=0.5 _LoadBearing=_Yes _Alignment=Left _AlignmentOffset=0.2");
        // Its left side is 200 mm to the left of the path.
        AssertBox(railing, new(-0.025, 0.15, 0.5), new(3.025, 0.2, 1.6));
        Assert.That(Setting(railing, "load_bearing")!.GetValue<bool>(), Is.True);
    }

    [TestCase("Left", -0.025)]
    [TestCase("Centre", 0)]
    [TestCase("Right", 0.025)]
    public void TheAlignmentSaysWhichSideLiesOnThePath(string alignment, double middle)
    {
        Guid railing = Railing(Corner, $"_Alignment={alignment}");
        AssertBox(railing, new(-0.025, middle - 0.025, 0), new(3 - middle + 0.025, 2.025, 1));
        Assert.That(Path(railing)[1], Is.EqualTo((3.0, 0.0, 0.0)));
    }

    [Test]
    public void EachOpenCurveGivesOneRailingAndTheRestIsSkipped()
    {
        Guid[] curves = OnRhino.Get(() => new[]
        {
            Doc.Objects.AddLine(new Point3d(0, 0, 3), new Point3d(4, 0, 5)),
            Doc.Objects.AddPolyline([new(0, 5, 3), new(4, 5, 3), new(4, 9, 3)]),
            Doc.Objects.AddPolyline([new(0, 15, 0), new(4, 15, 0), new(4, 19, 0), new(0, 15, 0)]),
            Doc.Objects.AddArc(new Arc(new Point3d(30, 0, 0), new Point3d(31, 1, 0), new Point3d(32, 0, 0))),
            Doc.Objects.AddLine(new Point3d(40, 0, 0), new Point3d(40, 0, 5)),
        });
        string macro = $"_-Railing _FromCurves {string.Join(" ", curves.Select(c => $"_SelID {c}"))} _Enter _Enter";
        OneAction(() => Type(macro));
        // The last command was a redo, so ask again what it says.
        Type("_Undo");
        Type(macro);
        AssertRight();
        Assert.That(History, Does.Contain("Skipped: 1 closed curve, as a railing has two ends; 1 curve that is not straight, as railings are; 1 curve (The path goes straight up."));
        Assert.That(Ids(ObjectKind.Railing).Select(r => Math.Round(Known(r).Sizes!.Length!.Value, 4)), Is.EquivalentTo(new[] { Math.Round(Math.Sqrt(20), 4), 8 }));
        Assert.That(curves.All(Exists), "the curves stay");
    }

    [Test]
    public void EachPointMovesInPlanAndUpAndDown()
    {
        Guid railing = Railing(Corner);
        Activate("Top");
        Select(railing);
        Assert.That(OnRhino.Get(() => Handles.Shown(Doc).Select(h => h.Name).ToArray()), Is.EqualTo(new[] { "Point1", "Point2", "Point3" }));
        OneAction(() => Type("_MoveObjectPoint _Point2 4,0"));
        Assert.That(Path(railing), Is.EqualTo(new[] { (0.0, 0.0, 0.0), (4, 0, 0), (3, 2, 0) }));
        Select(railing);
        OneAction(() => Type("_MoveObjectPoint _Point1 1,-1"));
        Assert.That(Path(railing)[0], Is.EqualTo((1.0, -1.0, 0.0)));
        // From aside a point goes up and down.
        Activate("Front");
        Select(railing);
        OneAction(() => Type("_MoveObjectPoint _Point3 w3,2,1.5"));
        Assert.That(Path(railing), Is.EqualTo(new[] { (1.0, -1.0, 0.0), (4, 0, 0), (3, 2, 1.5) }));
        Select(railing);
        OneAction(() => Type("_MoveObjectPoint _Point2 w4,0,-0.5"));
        Assert.That(Number(railing, "elevation"), Is.EqualTo(-0.5).Within(1e-9), "that of the lowest point");
        Assert.That(Path(railing), Is.EqualTo(new[] { (1.0, -1.0, 0.0), (4, 0, -0.5), (3, 2, 1.5) }));
        Assert.That(Box(railing).Min.Z, Is.EqualTo(-0.5).Within(1e-6));
    }

    [Test]
    public void APointThatCannotBeThereIsRefusedWithTheReason()
    {
        Guid railing = Railing(Corner);
        Activate("Top");
        string before = State();
        foreach ((string point, string to, string why) in new[] { ("Point1", "2.97,0", "too short"), ("Point3", "1,0", "turns back") })
        {
            Select(railing);
            Type($"_MoveObjectPoint _{point} {to}");
            Assert.That(History, Does.Contain(why));
            AssertRight();
            Assert.That(State(), Is.EqualTo(before));
        }
    }

    [Test]
    public void ThePanelChangesThemAndShowsTheLengthAndTheVolume()
    {
        Guid[] railings = [Railing(Corner), Railing("10,0 13,0")];
        string Shown(string key, params Guid[] of) => PanelTests.Shown(ObjectKind.Railing, of.Length > 0 ? of : railings, key);
        void Set(string key, string typed) => OneAction(() => PanelTests.Change(ObjectKind.Railing, railings, key, typed));
        Assert.That(Shown("height"), Is.EqualTo("(Automatic (1.000 m))"));
        Assert.That((Shown("length", railings[0]), Shown("length", railings[1])), Is.EqualTo(("5.000 m", "3.000 m")));
        Assert.That(Shown("volume", railings[1]), Does.EndWith(" m³"));
        Set("height", "1200 mm");
        Assert.That(Box(railings[1]).Max.Z, Is.EqualTo(1.2).Within(1e-5));
        Set("height", "Automatic");
        Assert.That(Box(railings[1]).Max.Z, Is.EqualTo(1).Within(1e-5));
        Set("alignment", "Right");
        Assert.That(Box(railings[1]).Min.Y, Is.EqualTo(0).Within(1e-5));
        Set("alignment_offset", "0.3");
        Assert.That(Box(railings[1]).Min.Y, Is.EqualTo(0.3).Within(1e-5));
        Set("elevation", "0.5");
        Assert.That(Box(railings[1]).Min.Z, Is.EqualTo(0.5).Within(1e-5));
        Set("style", BarStyle);
        Assert.That(Infill(railings[1]), Has.Length.EqualTo(7));
        Set("load_bearing", "Yes");
        Set("link_to_level", "No");
        Set("name", "Balcony");
        Set("description", "To the garden");
        Set("tag", "R1");
        OnRhino.Do(() =>
        {
            SettingsPage page = new(ObjectKind.Railing);
            page.Show(Doc, railings);
            Assert.That(new[] { "length", "volume" }.Select(k => page.Settings.Control(k)), Is.All.InstanceOf<Label>(), "they cannot be typed");
        });
    }

    [TestCase("height", "0.5")]
    [TestCase("height", "3")]
    [TestCase("alignment_offset", "2")]
    public void WhatCannotBeMadeIsRefused(string key, string typed)
    {
        Guid railing = Railing(Corner);
        string before = State();
        PanelTests.Change(ObjectKind.Railing, [railing], key, typed);
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
    }

    /// <summary>Rhino moves ordinary points with the same command, and every corner must be where those are.</summary>
    [TestCase("_Move 0,0 10,3,2", TestName = "MovingRailings")]
    [TestCase("_Rotate 0,0 37", TestName = "RotatingRailings")]
    [TestCase("_Mirror _Copy=_No 0,5 7,6", TestName = "MirroringRailings")]
    public void Moved(string command)
    {
        Guid[] all = [Railing("0,0 3,0 3,2,1", "_Alignment=Left _AlignmentOffset=0.1"), Bars("0,5 2,5 3,8")];
        AssertMovesLikePoints(command, all);
    }

    [Test]
    public void CopiesAreTheSameRailingAndCanBeEditedApart()
    {
        Guid railing = Railing(Corner);
        Select(railing);
        OneAction(() => Type("_Copy 0,0 10,3 _Enter"));
        Guid copy = Ids(ObjectKind.Railing).Single(s => s != railing);
        Assert.That(Path(copy)[0], Is.EqualTo((10.0, 3.0, 0.0)));
        OneAction(() => PanelTests.Change(ObjectKind.Railing, [copy], "height", "1.2"));
        Assert.That((Box(railing).Max.Z, Box(copy).Max.Z), Is.EqualTo((1.0, 1.2)).Using<double>((a, b) => Math.Abs(a - b) < 1e-5 ? 0 : 1));
        Select(copy);
        OneAction(() => Type("_Mirror _Copy=_Yes 0,9 1,9"));
        Assert.That(Ids(ObjectKind.Railing), Has.Length.EqualTo(3));
        Select(Ids(ObjectKind.Railing));
        OneAction(() => Type("_Delete"));
    }

    [Test]
    public void TiltingIsPutBackAndExplodingLeavesSolids()
    {
        Guid railing = Railing(Corner);
        string before = State();
        Select(railing);
        Type("_Rotate3D 0,0,0 1,0,0 30");
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Select(railing);
        OneAction(() => Type("_Explode"));
        Assert.That(OnRhino.Get(() => Doc.Objects.GetObjectList(ObjectType.Brep).Count(b => ((Brep)b.Geometry).IsSolid)), Is.EqualTo(6 + 44 + 2));
    }

    /// <summary>Shaded views draw these meshes. Curva Lite makes them, so each has to lie on its own face.</summary>
    [Test]
    public void EveryFaceHasItsOwnMesh()
    {
        Guid[] all = [Railing("0,0 3,0 3,2,1"), Wall(0, 5, 4, 5), Column(0, 9)];
        OnRhino.Do(() =>
        {
            foreach (BrepFace face in all.SelectMany(id => ((InstanceObject)Doc.Objects.FindId(id)).InstanceDefinition.GetObjects())
                .SelectMany(p => ((Brep)p.Geometry).Faces))
            {
                Point3d[] points = face.GetMesh(MeshType.Render)?.Vertices.ToPoint3dArray() ?? [];
                Assert.That(points, Is.Not.Empty);
                Assert.That(points.Select(p => face.ClosestPoint(p, out double u, out double v) ? face.PointAt(u, v).DistanceTo(p) : 1), Is.All.LessThan(1e-5));
            }
        });
    }

    [Test]
    public void ThePreviewShowsTheWholeRailing()
    {
        OnRhino.Do(() =>
        {
            using PreviewConduit conduit = new(Doc);
            conduit.Show(Edits.AddRailing(Guid.NewGuid(), [[0, 0, 0], [3, 0, 0], [3, 2, 0]], SettingField.Starting(ObjectKind.Railing)));
            double[][] points = [.. conduit.Last!.Objects.Single().Lines.SelectMany(l => l)];
            Assert.That((points.Max(p => p[0]), points.Max(p => p[1]), points.Max(p => p[2])),
                Is.EqualTo((3.025, 2.025, 1)).Using<double>((a, b) => Math.Abs(a - b) < 1e-6 ? 0 : 1));
        });
        Assert.That(Ids(ObjectKind.Railing), Is.Empty);
    }

    [Test]
    public void ItWorksWithThePanelOpen()
    {
        OneAction(() => Type("_Railing 0,0 3,0 3,2 _Enter _Enter"));
        Assert.That(OnRhino.Get(() => Application.Instance.Windows.OfType<SettingsForm>().Count(f => f.Visible)), Is.Zero);
        Assert.That(Ids(ObjectKind.Railing), Has.Length.EqualTo(1));
    }
}
