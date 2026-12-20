using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Curtain walls, as docs/behaviour/15-curtain-walls.md says: drawing and changing them.</summary>
public sealed class CurtainWallTests : CurtainWallsTest
{
    [Test]
    public void ItFillsTheLengthBetweenTwoPoints()
    {
        Guid wall = default;
        OneAction(() => wall = Curtain("0,0", "6,0"));
        Assert.That(Grid(wall), Is.EqualTo((4, 1)));
        Assert.That(Members(wall), Has.Length.EqualTo(26), "mullions, transoms and their caps");
        AssertBox(wall, new(0, -Half, 0), new(6, Half, 3));
        ShownSizes sizes = Known(wall).Sizes!;
        Assert.That(new[] { sizes.Length!.Value, sizes.Area!.Value, sizes.Thickness!.Value }, Is.EqualTo(new[] { 6, 18, 2 * Half }).Within(1e-9));
        AssertVolume(wall, sizes.Volume);
        Assert.That(OnRhino.Get(() => Doc.Layers[Doc.Objects.FindId(wall).Attributes.LayerIndex].FullPath), Is.EqualTo("Curtain walls"));
        Assert.That(OnRhino.Get(() => Doc.Objects.FindId(wall).Attributes.GetUserString("CurvaLiteCurtainWall")), Is.Not.Null);
    }

    [TestCase("3.5", "3", 2, 1)]
    [TestCase("3.7", "3", 3, 1)]
    [TestCase("1", "2", 1, 1)]
    [TestCase("6", "6", 4, 2)]
    [TestCase("6", "7", 4, 3)]
    public void TheCellsDivideTheLengthAndWhatIsLeftOverIsALowerStorey(string length, string height, int columns, int rows)
    {
        Guid wall = Curtain("0,0", $"{length},0", $"_Height={height}");
        Assert.That(Grid(wall), Is.EqualTo((columns, rows)));
        Assert.That(Panels(wall).Select(p => p.Max.X - p.Min.X).Distinct().Max() - Panels(wall).Min(p => p.Max.X - p.Min.X), Is.LessThan(1e-6));
        double[] heights = [.. Panels(wall).OrderBy(p => p.Min.Z).Select(p => p.Max.Z - p.Min.Z)];
        Assert.That(heights[^1], Is.LessThanOrEqualTo(heights[0] + 1e-6));
        Assert.That(Box(wall).Max.Z, Is.EqualTo(double.Parse(height)).Within(1e-5));
    }

    [Test]
    public void OneCommandDrawsSeveralAndEscKeepsWhatWasMade()
    {
        Type("_-CurtainWall 0,0 6,0 0,5 3,5 _Enter");
        AssertRight();
        Assert.That(Ids(ObjectKind.CurtainWall).Select(w => Ends(w)[0].Y), Is.EquivalentTo(new[] { 0.0, 5 }));
        string before = State();
        Type("_-CurtainWall 0,9 !");
        Assert.That(State(), Is.EqualTo(before));
        // Too near is refused, and then it can start again.
        Guid typed = Curtain("0,9", "0.05,9 0,9 r0,4");
        Assert.That(History, Does.Contain("at least 110.1 mm"));
        Assert.That(Ends(typed), Is.EqualTo(new[] { (0.0, 9.0), (0, 13) }));
    }

    [Test]
    public void TheSettingsOnTheCommandLineAreThoseOfTheCurtainWall()
    {
        Guid wall = Curtain("0,0", "3,0", "_Style=Glass_with_spandrels _Height=4.5 _Elevation=0.5 _Alignment=Right _AlignmentOffset=0.2 _LinkToLevel=_No");
        AssertBox(wall, new(0, 0.2, 0.5), new(3, 0.2 + Known(wall).Sizes!.Thickness!.Value, 5));
        Assert.That(Setting(wall, "link_to_level")!.GetValue<bool>(), Is.False);
        // Two storeys with a spandrel each, and a panel behind every spandrel.
        Assert.That(Panels(wall), Has.Length.EqualTo(2 * (4 + 2)));
    }

    [TestCase("Left", -2 * Half)]
    [TestCase("Centre", -Half)]
    [TestCase("Right", 0)]
    public void TheAlignmentSaysWhichSideLiesOnTheLine(string alignment, double front)
    {
        Guid wall = Curtain("0,0", "3,0", $"_Alignment={alignment}");
        AssertBox(wall, new(0, front, 0), new(3, front + (2 * Half), 3));
        Assert.That(Ends(wall), Is.EqualTo(new[] { (0.0, 0.0), (3, 0) }));
    }

    [Test]
    public void EachStraightPieceOfACurveGivesOneAndTheRestIsSkipped()
    {
        Guid[] curves = OnRhino.Get(() => new[]
        {
            Doc.Objects.AddPolyline([new(0, 0, 3), new(6, 0, 3), new(6, 4, 3), new(6.05, 4, 3)]),
            Doc.Objects.AddLine(new Point3d(0, 9, 0), new Point3d(4, 9, 1)),
            Doc.Objects.AddArc(new Arc(new Point3d(30, 0, 0), new Point3d(31, 1, 0), new Point3d(32, 0, 0))),
        });
        string macro = $"_-CurtainWall _FromCurves {string.Join(" ", curves.Select(c => $"_SelID {c}"))} _Enter _Enter";
        OneAction(() => Type(macro));
        // The last command was a redo, so ask again what it says.
        Type("_Undo");
        Type(macro);
        AssertRight();
        Assert.That(History, Does.Contain("1 piece (").And.Contain("at least 110.1 mm").And.Contain("1 curve that is not level"));
        Assert.That(Ids(ObjectKind.CurtainWall).Select(w => Math.Round(Known(w).Sizes!.Length!.Value, 4)), Is.EquivalentTo(new[] { 6.0, 4 }));
        Assert.That(Ids(ObjectKind.CurtainWall).Select(w => Number(w, "elevation")), Is.All.EqualTo(3).Within(1e-9));
        Assert.That(curves.All(Exists), "the curves stay");
    }

    [Test]
    public void EachPointAndArrowChangesIt()
    {
        Guid wall = Curtain("0,0", "6,0");
        void Drag(string view, string point, string to)
        {
            Activate(view);
            Select(wall);
            OneAction(() => Type($"_MoveObjectPoint _{point} {to}"));
        }
        Select(wall);
        Assert.That(OnRhino.Get(() => Handles.Shown(Doc).Select(h => h.Name).ToArray()),
            Is.EqualTo(new[] { "StartPoint", "EndPoint", "StartArrow", "EndArrow", "TopArrow", "BottomArrow" }));
        Drag("Top", "EndPoint", "4,3");
        Assert.That(Ends(wall), Is.EqualTo(new[] { (0.0, 0.0), (4, 3) }));
        Drag("Top", "StartPoint", "4,-1");
        Assert.That(Ends(wall), Is.EqualTo(new[] { (4.0, -1.0), (4, 3) }));
        Drag("Top", "EndArrow", "4,5");
        Drag("Top", "StartArrow", "4,1");
        Assert.That(Ends(wall), Is.EqualTo(new[] { (4.0, 1.0), (4, 5) }));
        Drag("Front", "TopArrow", "w4,3,4.5");
        Assert.That(Number(wall, "height"), Is.EqualTo(4.5).Within(1e-9));
        Drag("Front", "BottomArrow", "w4,3,0.5");
        Assert.That((Number(wall, "elevation"), Number(wall, "height")), Is.EqualTo((0.5, 4.5)).Using<double>((a, b) => Math.Abs(a - b) < 1e-9 ? 0 : 1));
        AssertBox(wall, new(4 - Half, 1, 0.5), new(4 + Half, 5, 5));
    }

    [Test]
    public void APlaceThatCannotBeIsRefusedWithTheReason()
    {
        Guid wall = Curtain("0,0", "6,0");
        string before = State();
        foreach ((string view, string point, string to, string why) in new[]
        {
            ("Top", "EndPoint", "0.05,0", "at least 110.1 mm"), ("Top", "EndArrow", "-1,0", "past its other end"),
            ("Front", "TopArrow", "w3,0,3.08", "top storey"), ("Front", "TopArrow", "w3,0,-1", "more than zero"),
        })
        {
            Activate(view);
            Select(wall);
            Type($"_MoveObjectPoint _{point} {to}");
            Assert.That(History, Does.Contain(why));
            AssertRight();
            Assert.That(State(), Is.EqualTo(before));
        }
    }

    [Test]
    public void ThePanelChangesThemAndShowsTheirSizes()
    {
        Guid[] walls = [Curtain("0,0", "6,0"), Curtain("0,5", "3,5")];
        string Shown(string key) => PanelTests.Shown(ObjectKind.CurtainWall, [walls[1]], key);
        void Set(string key, string typed) => OneAction(() => PanelTests.Change(ObjectKind.CurtainWall, walls, key, typed));
        Assert.That((Shown("height"), Shown("length"), Shown("area"), Shown("thickness")), Is.EqualTo(("(Automatic (3.000 m))", "3.000 m", "9 m²", "0.202 m")));
        Assert.That(Shown("volume"), Does.EndWith(" m³"));
        Set("height", "4500 mm");
        Assert.That((Box(walls[1]).Max.Z, Shown("area")), Is.EqualTo((4.5, "13.5 m²")).Using<double>((a, b) => Math.Abs(a - b) < 1e-5 ? 0 : 1));
        Set("height", "Automatic");
        Assert.That(Box(walls[1]).Max.Z, Is.EqualTo(3).Within(1e-5));
        Set("alignment", "Right");
        Assert.That(Box(walls[1]).Min.Y, Is.EqualTo(5).Within(1e-5));
        Set("alignment_offset", "0.3");
        Assert.That(Box(walls[1]).Min.Y, Is.EqualTo(5.3).Within(1e-5));
        Set("elevation", "0.5");
        Assert.That(Box(walls[1]).Min.Z, Is.EqualTo(0.5).Within(1e-5));
        Set("style", Spandrels);
        Assert.That(Panels(walls[1]), Has.Length.EqualTo(2 * 3));
        Set("link_to_level", "No");
        Set("name", "Front");
        Set("description", "To the street");
        Set("tag", "C1");
        OnRhino.Do(() =>
        {
            SettingsPage page = new(ObjectKind.CurtainWall);
            Assert.That(page.EnglishPageTitle, Is.EqualTo("Curtain wall"));
            page.Show(Doc, walls);
            Assert.That(new[] { "length", "area", "thickness", "volume" }.Select(k => page.Settings.Control(k)), Is.All.InstanceOf<Label>(), "they cannot be typed");
        });
    }

    [TestCase("height", "3.08")]
    [TestCase("height", "0.05")]
    [TestCase("height", "0")]
    public void WhatCannotBeMadeIsRefused(string key, string typed)
    {
        Guid wall = Curtain("0,0", "6,0");
        string before = State();
        PanelTests.Change(ObjectKind.CurtainWall, [wall], key, typed);
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
    }

    /// <summary>Rhino moves ordinary points with the same command, and every corner must be where those are.</summary>
    [TestCase("_Move 0,0 10,3,2", TestName = "MovingCurtainWalls")]
    [TestCase("_Rotate 0,0 37", TestName = "RotatingCurtainWalls")]
    [TestCase("_Mirror _Copy=_No 0,5 7,6", TestName = "MirroringCurtainWalls")]
    public void Moved(string command) =>
        AssertMovesLikePoints(command, [Curtain("0,0", "3,0", "_Alignment=Left _AlignmentOffset=0.1"), Curtain("0,5", "2,8", "_Style=Glass_with_spandrels")]);

    [Test]
    public void CopiesCanBeEditedApart()
    {
        Guid wall = Curtain("0,0", "6,0");
        Select(wall);
        OneAction(() => Type("_Copy 0,0 10,3 _Enter"));
        Guid copy = Ids(ObjectKind.CurtainWall).Single(w => w != wall);
        Assert.That(Ends(copy)[0], Is.EqualTo((10.0, 3.0)));
        OneAction(() => PanelTests.Change(ObjectKind.CurtainWall, [copy], "height", "4"));
        Assert.That((Box(wall).Max.Z, Box(copy).Max.Z), Is.EqualTo((3.0, 4.0)).Using<double>((a, b) => Math.Abs(a - b) < 1e-5 ? 0 : 1));
        Select(copy);
        OneAction(() => Type("_Mirror _Copy=_Yes 0,9 1,9"));
        Assert.That(Ids(ObjectKind.CurtainWall), Has.Length.EqualTo(3));
        Select(Ids(ObjectKind.CurtainWall));
        OneAction(() => Type("_Delete"));
    }

    [Test]
    public void TiltingIsPutBackAndExplodingLeavesSolids()
    {
        Guid wall = Curtain("0,0", "6,0");
        string before = State();
        Select(wall);
        Type("_Rotate3D 0,0,0 1,0,0 30");
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Select(wall);
        OneAction(() => Type("_Explode"));
        Assert.That(OnRhino.Get(() => Doc.Objects.GetObjectList(ObjectType.Brep).Count(b => ((Brep)b.Geometry).IsSolid)), Is.EqualTo(30));
    }

    [Test]
    public void ItWorksWithThePanelOpen()
    {
        OneAction(() => Type("_CurtainWall 0,0 3,0 _Enter"));
        Assert.That(OnRhino.Get(() => Application.Instance.Windows.OfType<SettingsForm>().Count(f => f.Visible)), Is.Zero);
        Assert.That(Ids(ObjectKind.CurtainWall), Has.Length.EqualTo(1));
    }
}
