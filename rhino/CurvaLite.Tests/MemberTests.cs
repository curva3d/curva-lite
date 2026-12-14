using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Columns and beams, as docs/behaviour/10-columns-and-beams.md says: drawing and changing them.</summary>
public sealed class MemberTests : MembersTest
{
    private static readonly double Half = 0.15 * Math.Sqrt(2);

    [Test]
    public void AColumnStandsAtAPointOnItsOwnLayer()
    {
        Guid column = default;
        OneAction(() => column = Column(1, 2));
        AssertBox(column, new(0.85, 1.85, 0), new(1.15, 2.15, 3));
        AssertVolume(column, 0.3 * 0.3 * 3);
        Assert.That(Setting(column, "style")!.GetValue<string>(), Is.EqualTo(ColumnStyle));
        Assert.That(OnRhino.Get(() => Doc.Layers[Doc.Objects.FindId(column).Attributes.LayerIndex].FullPath), Is.EqualTo("Columns"));
    }

    [Test]
    public void TheSecondClickTurnsAColumnAndTheCommandGoesOn()
    {
        OneAction(() => Type("_-Column 0,0 1,1 5,0 5,3 9,0 _Enter _Enter"));
        Guid[] columns = [.. Ids(ObjectKind.Column).OrderBy(c => Box(c).Min.X)];
        Assert.That(columns, Has.Length.EqualTo(3));
        AssertBox(columns[0], new(-Half, -Half, 0), new(Half, Half, 3));
        Assert.That(columns.Select(c => Setting(c, "rotation")!.GetValue<double>()), Is.EqualTo(new[] { 45.0, 90, 0 }).Within(1e-9));
    }

    [Test]
    public void AColumnStandsAtTheHeightOfTheConstructionPlane()
    {
        OnRhino.Do(() =>
        {
            Doc.Views.ActiveView = View("Top");
            View("Top").ActiveViewport.SetConstructionPlane(new Plane(new Point3d(0, 0, 3), Vector3d.ZAxis));
        });
        AssertBox(Column(0, 0), new(-0.15, -0.15, 3), new(0.15, 0.15, 6));
        AssertBox(Column(2, 0, "_Elevation=-0.5"), new(1.85, -0.15, 2.5), new(2.15, 0.15, 5.5));
    }

    /// <summary>Where the low corner of a profile of 0.4 by 0.6 m is, seen from the point or line.</summary>
    [TestCase("Top_left", 0, -0.6)]
    [TestCase("Top_centre", -0.2, -0.6)]
    [TestCase("Top_right", -0.4, -0.6)]
    [TestCase("Middle_left", 0, -0.3)]
    [TestCase("Middle_centre", -0.2, -0.3)]
    [TestCase("Middle_right", -0.4, -0.3)]
    [TestCase("Bottom_left", 0, 0)]
    [TestCase("Bottom_centre", -0.2, 0)]
    [TestCase("Bottom_right", -0.4, 0)]
    public void TheAlignmentSaysWhichPlaceOfTheProfileIsOnThePointOrLine(string alignment, double x, double y)
    {
        string options = $"_Width=0.4 _Depth=0.6 _Alignment={alignment}";
        AssertBox(Column(0, 0, options + " _Height=2"), new(x, y, 0), new(x + 0.4, y + 0.6, 2));
        // Along x, the left of a beam is at a higher y.
        Guid beam = Beam("0,5,3", "4,5,3", options);
        AssertBox(beam, new(0, 5 - (x + 0.4), 3 + y), new(4, 5 - x, 3 + y + 0.6));
    }

    [Test]
    public void ABeamLiesUnderItsLineAndCanSlope()
    {
        Guid level = default, slope = default;
        OneAction(() => level = Beam("0,0,3", "4,0,3"));
        AssertBox(level, new(0, -0.125, 2.5), new(4, 0.125, 3));
        OneAction(() => slope = Beam("0,5,3", "4,5,6"));
        AssertVolume(slope, 0.25 * 0.5 * 5);
        Assert.That(Known(slope).MemberEnds, Is.EqualTo(new double[][] { [0, 5, 3], [4, 5, 6] }));
        // Its ends are square, so the bottom is further along the line than the top.
        AssertBox(slope, new(0, 4.875, 3 - (0.5 * 0.8)), new(4 + (0.5 * 0.6), 5.125, 6));
        AssertVolume(Beam("9,0,0", "9,0,3"), 0.25 * 0.5 * 3);
        Assert.That(OnRhino.Get(() => Doc.Layers[Doc.Objects.FindId(level).Attributes.LayerIndex].FullPath), Is.EqualTo("Beams"));
    }

    [Test]
    public void EachBeamStartsAtANewPoint()
    {
        OneAction(() => Type("_-Beam 0,0,3 4,0,3 0,2,3 4,2,3 _Enter"));
        Assert.That(Ids(ObjectKind.Beam).Select(b => Math.Round(Volume(b), 5)), Is.EqualTo(new[] { 0.5, 0.5 }));
    }

    [Test]
    public void LinesAndPolylinesGiveBeamsAndTheRestIsSkippedWithOneMessage()
    {
        Guid[] curves = OnRhino.Get(() => new[]
        {
            Doc.Objects.AddLine(new Point3d(0, 0, 3), new Point3d(4, 0, 5)),
            Doc.Objects.AddPolyline([new(0, 5, 3), new(4, 5, 3), new(4, 9, 3)]),
            Doc.Objects.AddCircle(new Circle(new Point3d(20, 0, 3), 1)),
            Doc.Objects.AddArc(new Arc(new Point3d(30, 0, 0), new Point3d(31, 1, 0), new Point3d(32, 0, 0))),
        });
        string macro = $"_-Beam _FromCurves {string.Join(" ", curves.Select(c => $"_SelID {c}"))} _Enter";
        OneAction(() => Type(macro));
        // The last command was a redo, so ask again what it says.
        Type("_Undo");
        Type(macro);
        AssertRight();
        Assert.That(History, Does.Contain("Skipped: 2 "));
        Assert.That(Ids(ObjectKind.Beam).Select(b => Math.Round(Known(b).Length, 5)),
            Is.EquivalentTo(new[] { Math.Round(Math.Sqrt(20), 5), 4, 4 }));
        Assert.That(curves.All(Exists), "the curves stay");
    }

    [TestCase("column", 5)]
    [TestCase("beam", 7)]
    public void EveryKindOfProfileGivesOneGoodSolid(string of, int count)
    {
        ObjectKind kind = of == "column" ? ObjectKind.Column : ObjectKind.Beam;
        ProfileChoices choices = OnRhino.Get(() => Models.For(Doc).Core.Profiles(kind));
        Assert.That(choices.Kinds, Has.Length.EqualTo(count));
        ProfileStyle first = (ProfileStyle)OnRhino.Get(() => StyleStore.AllOf(Doc, kind)[0]);
        Profile sizes = first.Profile with { Width = 0.2, Depth = 0.3, WebThickness = 0.01, FlangeThickness = 0.015, WallThickness = 0.012 };
        for (int i = 0; i < choices.Kinds.Length; i++)
        {
            string name = $"Style{i}";
            Edit(Edits.AddStyle(first with { Name = name, Profile = sizes with { Kind = choices.Kinds[i].Key } }, kind));
            Guid made = kind == ObjectKind.Column ? Column(i, 0, $"_Style={name}") : Beam($"{i},0,3", $"{i},2,3", $"_Style={name}");
            // The core works this volume out from the area of the profile, and the other comes from the solid in Rhino.
            Assert.That(Volume(made), Is.EqualTo(Known(made).Sizes!.Volume).Within(1e-5).And.GreaterThan(0.001), choices.Kinds[i].Label);
            Assert.That(OnRhino.Get(() => ((InstanceObject)Doc.Objects.FindId(made)).InstanceDefinition.ObjectCount), Is.EqualTo(1));
        }
    }

    [Test]
    public void AColumnHasAPointAndAnArrowForItsHeight()
    {
        Guid column = Column(0, 0);
        Select(column);
        Assert.That(OnRhino.Get(() => Handles.Shown(Doc).Select(h => h.Name).ToArray()), Is.EqualTo(new[] { "ColumnPoint", "ColumnTop" }));
        OneAction(() => Type("_DragWallDoorPoint _ColumnPoint 2,1"));
        AssertBox(column, new(1.85, 0.85, 0), new(2.15, 1.15, 3));
        OneAction(() => Type("_DragWallDoorPoint _ColumnTop 2,1,4"));
        AssertBox(column, new(1.85, 0.85, 0), new(2.15, 1.15, 4));
        Assert.That(Setting(column, "height")!.GetValue<double>(), Is.EqualTo(4).Within(1e-9));
    }

    [Test]
    public void ABeamHasAPointAndAnArrowAtEachEnd()
    {
        Guid beam = Beam("0,0,3", "4,0,3");
        Activate("Top");
        Select(beam);
        Assert.That(OnRhino.Get(() => Handles.Shown(Doc).Select(h => h.Name).ToArray()),
            Is.EqualTo(new[] { "BeamStart", "BeamEnd", "BeamStartArrow", "BeamEndArrow" }));
        OneAction(() => Type("_DragWallDoorPoint _BeamEnd 4,3"));
        Assert.That(Known(beam).MemberEnds, Is.EqualTo(new double[][] { [0, 0, 3], [4, 3, 3] }).Within(1e-9), "it keeps its height");
        OneAction(() => Type("_DragWallDoorPoint _BeamEndArrow 8,6,3"));
        Assert.That(Known(beam).Length, Is.EqualTo(10).Within(1e-9));
        OneAction(() => Type("_DragWallDoorPoint _BeamStartArrow 4,3,3"));
        Assert.That(Known(beam).MemberEnds, Is.EqualTo(new double[][] { [4, 3, 3], [8, 6, 3] }).Within(1e-9));
    }

    /// <summary>In a view from the front, the end of a beam moves up and down. Points are typed there as x and height.</summary>
    [Test]
    public void AnEndOfABeamGetsAnotherHeightInAViewFromAside()
    {
        Guid beam = Beam("0,5,3", "4,5,3");
        Activate("Front");
        Select(beam);
        OneAction(() => Type("_DragWallDoorPoint _BeamEnd 4,4"));
        Assert.That(Known(beam).MemberEnds, Is.EqualTo(new double[][] { [0, 5, 3], [4, 5, 4] }).Within(1e-9));
    }

    /// <summary>Rhino moves ordinary points with the same command, and every corner must be where those are.</summary>
    [TestCase("_Move 0,0 10,3,2", TestName = "MovingColumnsAndBeams")]
    [TestCase("_Rotate 0,0 37", TestName = "RotatingColumnsAndBeams")]
    [TestCase("_Mirror _Copy=_No 0,5 7,6", TestName = "MirroringColumnsAndBeams")]
    public void Moved(string command)
    {
        Edit(Edits.AddStyle(new ProfileStyle("beam", "Angle", new Profile("angle", 0.1, 0.2, 0.01, 0.01, 0.01), "steel", null), ObjectKind.Beam));
        Guid[] all = [Column(1, 2, "_Alignment=Top_left"), Beam("0,0,3", "4,1,5", "_Rotation=20"), Beam("0,0,3", "0,4,3", "_Style=Angle")];
        double[] volumes = [.. all.Select(Volume)];
        Point3d[] corners = OnRhino.Get(() => all.SelectMany(Corners3d).ToArray());
        Select(all);
        OneAction(() => Type(command));
        Assert.That(all.Select(Volume), Is.EqualTo(volumes).Within(1e-6));
        Point3d[] now = OnRhino.Get(() => all.SelectMany(Corners3d).ToArray());
        Guid[] plain = OnRhino.Get(() => corners.Select(c => Doc.Objects.AddPoint(c)).ToArray());
        Select(plain);
        Type(command);
        Point3d[] expected = OnRhino.Get(() => plain.Select(p => ((Rhino.Geometry.Point)Doc.Objects.FindId(p).Geometry).Location).ToArray());
        Assert.That(now, Has.Length.EqualTo(expected.Length));
        Assert.That(expected.Select(e => now.Min(n => n.DistanceTo(e))), Is.All.LessThan(1e-6));
    }

    private static Point3d[] Corners3d(Guid id)
    {
        InstanceObject block = (InstanceObject)Doc.Objects.FindId(id);
        Brep solid = ((Brep)block.InstanceDefinition.GetObjects()[0].Geometry).DuplicateBrep();
        solid.Transform(block.InstanceXform);
        return [.. solid.Vertices.Select(v => v.Location)];
    }

    [Test]
    public void TiltingIsPutBackAndExplodingLeavesSolids()
    {
        Guid[] all = [Column(0, 0), Beam("0,0,3", "4,0,3")];
        string before = State();
        Select(all);
        Type("_Rotate3D 0,0,0 1,0,0 30");
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(History, Does.Contain("stay upright"));
        Select(all);
        OneAction(() => Type("_Copy 0,0 10,3 _Enter"));
        Select(all);
        OneAction(() => Type("_Explode"));
        Assert.That((Ids(ObjectKind.Column).Length, Ids(ObjectKind.Beam).Length), Is.EqualTo((1, 1)));
        Assert.That(OnRhino.Get(() => Doc.Objects.GetObjectList(ObjectType.Brep).Count()), Is.EqualTo(2));
    }

    [Test]
    public void ThePanelChangesThemAndShowsTheirSizes()
    {
        Guid[] columns = [Column(0, 0), Column(5, 0)], beams = [Beam("0,0,3", "4,0,3")];
        string Shown(Guid[] ids, string key) => PanelTests.Shown(Record(ids[0]).Kind, ids, key);
        void Set(Guid[] ids, string key, string typed) => OneAction(() => PanelTests.Change(Record(ids[0]).Kind, ids, key, typed));
        Assert.That(Shown(columns, "width"), Does.StartWith("(Automatic (0.3"));
        Assert.That(Shown(columns, "height"), Does.StartWith("(Automatic (3"));
        Assert.That(Shown(columns, "volume"), Is.EqualTo("0.27 m³"));
        Assert.That(Shown(beams, "volume"), Is.EqualTo("0.5 m³"));
        Assert.That(Shown(beams, "length"), Does.StartWith("4"));
        Set(columns, "width", "0.5");
        Set([columns[0]], "height", "2500 mm");
        AssertVolume(columns[0], 0.5 * 0.3 * 2.5);
        AssertVolume(columns[1], 0.5 * 0.3 * 3);
        Assert.That(Shown(columns, "volume"), Is.EqualTo("(Varies)"));
        Set(columns, "rotation", "90°");
        Assert.That(Shown(columns, "rotation"), Is.EqualTo("90°"));
        AssertBox(columns[1], new(4.85, -0.25, 0), new(5.15, 0.25, 3));
        Set(columns, "alignment", "Bottom left");
        Set(columns, "mirrored", "Yes");
        Set(columns, "load_bearing", "No");
        Set(columns, "horizontal_offset", "0.1");
        Set(columns, "link_to_level", "No");
        Set(beams, "style", "IPE 270");
        Assert.That(Volume(beams[0]), Is.EqualTo(4 * 0.00459).Within(4 * 0.0002), "an IPE 270 has 45.9 cm² with its round corners");
        Set(beams, "vertical_offset", "0.2");
        Set(beams, "elevation", "2");
        Assert.That(Box(beams[0]).Max.Z, Is.EqualTo(2.2).Within(1e-6));
        OnRhino.Do(() =>
        {
            SettingsPage page = new(ObjectKind.Beam);
            page.Show(Doc, beams);
            Assert.That(new[] { "length", "volume" }.Select(k => ((TextBox)page.Settings.Control(k)).ReadOnly), Is.All.True);
            Assert.That(SettingField.Of(ObjectKind.Beam).Select(f => f.Key), Does.Not.Contain("height"));
        });
    }

    [Test]
    public void ItWorksWithThePanelOpen()
    {
        OneAction(() => Type("_Column 0,0 1,0 _Enter"));
        OneAction(() => Type("_Beam 0,0,3 4,0,3 _Enter"));
        Assert.That(OnRhino.Get(() => Application.Instance.Windows.OfType<SettingsForm>().Count(f => f.Visible)), Is.Zero);
        Assert.That((Ids(ObjectKind.Column).Length, Ids(ObjectKind.Beam).Length), Is.EqualTo((1, 1)));
    }

    [Test]
    public void StylesOfColumnsAreMadeAndChangedInTheirWindow()
    {
        Guid column = Column(0, 0);
        OneAction(() => InWindow(ObjectKind.Column, (w, _) =>
        {
            Assert.That(w.Title, Is.EqualTo("Column styles"));
            Assert.That(w.ShownSizes.Select(s => s.Label), Is.EqualTo(new[] { "Width", "Depth", "Height" }));
            w.Type("width", "0.4");
            w.Type("height", "3500 mm");
            w.New();
            w.ChooseKind("circ_hollow");
            Assert.That(w.ShownSizes.Count(), Is.EqualTo(3), "only the sizes that a round tube has");
            w.ChooseMaterial("steel");
        }));
        AssertVolume(column, 0.4 * 0.3 * 3.5);
        string added = StyleNames(ObjectKind.Column).Single(n => n != ColumnStyle);
        OneAction(() => Change(column, "style", added));
        Assert.That(Volume(column), Is.GreaterThan(0.001).And.LessThan(0.2), "a tube");
    }

    [Test]
    public void AnImpossibleSizeOfABeamStyleIsRefusedWithAMessage()
    {
        Guid beam = Beam("0,0,3", "4,0,3");
        string before = State();
        InWindow(ObjectKind.Beam, (w, draft) =>
        {
            Assert.That(w.Title, Is.EqualTo("Beam styles"));
            w.Select("IPE 270");
            double flange = w.Chosen!.Profile.FlangeThickness;
            // Flanges that are thicker than half the profile.
            w.Type("flange_thickness", "0.2");
            Assert.That(draft.Error, Is.Not.Null.And.Not.Empty);
            Assert.That(w.Chosen!.Profile.FlangeThickness, Is.EqualTo(flange));
            w.Type("width", "wide");
            Assert.That(draft.Error, Is.Not.Null.And.Not.Empty);
            w.Select(BeamStyle);
            w.Delete();
            Assert.That(draft.Error, Is.Not.Null.And.Not.Empty, "a beam has this style");
            Assert.That(draft.Edits, Is.Empty);
        });
        Assert.That(State(), Is.EqualTo(before));
        AssertVolume(beam, 0.5);
        Type("_-BeamStyles");
        Assert.That(History, Does.Contain("IPE 270"));
    }
}
