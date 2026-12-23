using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Stairs, as docs/behaviour/12-stairs.md says: drawing and changing them.</summary>
public sealed class StairTests : StairsTest
{
    [Test]
    public void OneFlightHasTheFewestComfortableStepsOnItsOwnLayer()
    {
        Guid stair = default;
        OneAction(() => stair = OneFlight());
        Assert.That((Facts(stair).Steps, Facts(stair).Riser, Facts(stair).Note), Is.EqualTo((15, Riser, (string?)null)));
        for (int step = 1; step < 15; step++)
        {
            foreach (double y in new[] { -0.49, 0, 0.49 })
            {
                Assert.That(TopAt(stair, (step - 0.99) * Tread, y), Is.EqualTo(step * Riser).Within(1e-4), $"the front of step {step}");
                Assert.That(TopAt(stair, (step - 0.01) * Tread, y), Is.EqualTo(step * Riser).Within(1e-4), $"the back of step {step}");
            }
        }
        Assert.That((TopAt(stair, -0.01, 0), TopAt(stair, (14 * Tread) + 0.01, 0), TopAt(stair, 1, 0.51)), Is.EqualTo(((double?)null, (double?)null, (double?)null)));
        Assert.That(Volume(stair), Is.EqualTo(Known(stair).Sizes!.Volume).Within(1e-6));
        Assert.That(OnRhino.Get(() => Doc.Layers[Doc.Objects.FindId(stair).Attributes.LayerIndex].FullPath), Is.EqualTo("Stairs"));
    }

    [Test]
    public void ClicksSayWhereTheFlightsStopAndTurn()
    {
        Guid two = default, three = default;
        OneAction(() => two = TwoFlights());
        Assert.That(Points(two), Is.EqualTo(new[] { (0, 0), (Corner, 0), (Corner, Math.Round(0.5 + (4 * Tread), 4)) }));
        Assert.That(TopAt(two, 8.5 * Tread, 0), Is.EqualTo(9 * Riser).Within(1e-4));
        Assert.That(new[] { -0.49, 0.49 }.Select(y => TopAt(two, Corner + 0.49, y)), Is.All.EqualTo(10 * Riser).Within(1e-4), "the landing");
        Assert.That(TopAt(two, Corner, 0.5 + (3.5 * Tread)), Is.EqualTo(14 * Riser).Within(1e-4));
        Assert.That(Volume(two), Is.EqualTo(Known(two).Sizes!.Volume).Within(1e-6));
        Select(two);
        Type("_Move 0,0 20,0");
        OneAction(() => three = ThreeFlights());
        Assert.That(Points(three), Has.Length.EqualTo(4));
        Assert.That(TopAt(three, 2.4, 2), Is.EqualTo(13 * Riser).Within(1e-4), "the second landing");
        Assert.That(Volume(three), Is.EqualTo(Known(three).Sizes!.Volume).Within(1e-6));
    }

    [Test]
    public void EnterFinishesWithTheStepsThatAreLeft()
    {
        Guid stair = Stair("0,0 2.5,0 2.5,1");
        Assert.That(Facts(stair).Steps, Is.EqualTo(15));
        Assert.That(Points(stair), Has.Length.EqualTo(3));
        Guid straight = Stair("10,0 11,0");
        Assert.That(Points(straight), Is.EqualTo(new[] { (10, 0), (Math.Round(10 + (14 * Tread), 4), 0) }));
    }

    [Test]
    public void EscMakesNothingAndAnImpossibleTurnIsAskedAgain()
    {
        string before = State();
        Type($"_-Stair {Calculated} 0,0 2.5,0 !");
        Assert.That(State(), Is.EqualTo(before));
        // Back over the first flight, and then a turn that can be made.
        Guid stair = Make($"_-Stair {Calculated} 0,0 2.5,0 0,0.1 2.5,9 _Enter", ObjectKind.Stair);
        Assert.That(Points(stair), Has.Length.EqualTo(3));
    }

    [Test]
    public void ItGoesUpToTheNextLevel()
    {
        AddLevel(2.8);
        Guid low = OneFlight(), raised = Make($"_-Stair {Calculated} _Elevation=0.4 0,3 9,3 _Enter", ObjectKind.Stair), own = Make($"_-Stair {Calculated} _Height=2.5 0,6 9,6 _Enter", ObjectKind.Stair);
        Assert.That(new[] { low, raised, own }.Select(s => Number(s, "height")), Is.EqualTo(new[] { 2.8, 2.4, 2.5 }).Within(1e-9));
        Assert.That(Facts(low).Steps, Is.EqualTo(15));
        OnRhino.Do(() =>
        {
            Doc.Views.ActiveView = View("Top");
            View("Top").ActiveViewport.SetConstructionPlane(new Plane(new Point3d(0, 0, 2.8), Vector3d.ZAxis));
        });
        Guid upper = Make($"_-Stair {Calculated} 0,9 9,9 _Enter", ObjectKind.Stair);
        Assert.That((Number(upper, "height"), Number(upper, "elevation")), Is.EqualTo((3.0, 2.8)));
    }

    /// <summary>Where the middle of the first flight is, for points at y = 0.</summary>
    [TestCase("Left", -0.5)]
    [TestCase("Centre", 0)]
    [TestCase("Right", 0.5)]
    public void TheAlignmentSaysWhichSideLiesOnThePoints(string alignment, double middle)
    {
        Guid stair = OneFlight($"_Alignment={alignment}");
        AssertBox(stair, new(0, middle - 0.5, 0), new(14 * Tread, middle + 0.5, 14 * Riser));
        Assert.That(Points(stair)[0], Is.EqualTo((0.0, 0.0)));
    }

    [Test]
    public void EachPointTurnsItsOwnFlight()
    {
        Guid stair = TwoFlights();
        Activate("Top");
        double volume = Volume(stair);
        static double Way((double X, double Y) from, (double X, double Y) to) => Math.Atan2(to.Y - from.Y, to.X - from.X) * 180 / Math.PI;
        (double X, double Y)[] before = Points(stair);
        Select(stair);
        Assert.That(OnRhino.Get(() => Handles.Shown(Doc).Select(h => h.Name).ToArray()), Is.EqualTo(new[] { "StairStart", "StairTurn1", "StairEnd" }));
        OneAction(() => Type("_MoveObjectPoint _StairEnd 3.5,3"));
        (double X, double Y)[] end = Points(stair);
        Assert.That(TopAt(stair, 8.99 * Tread, 0.49), Is.EqualTo(9 * Riser).Within(1e-4), "the first flight stays");
        Assert.That(end[0], Is.EqualTo(before[0]));
        Assert.That(Way(end[1], end[2]), Is.EqualTo(Way(end[1], (3.5, 3))).Within(0.01));
        Select(stair);
        OneAction(() => Type("_MoveObjectPoint _StairTurn1 3,-0.6"));
        (double X, double Y)[] turn = Points(stair);
        Assert.That((turn[0], Way(turn[0], turn[1])), Is.EqualTo(((0.0, 0.0), Way((0, 0), (3, -0.6)))).Using<double>((a, b) => Math.Abs(a - b) < 0.01 ? 0 : 1));
        Select(stair);
        OneAction(() => Type("_MoveObjectPoint _StairStart 0,1"));
        (double X, double Y)[] start = Points(stair);
        Assert.That(start[1].X, Is.EqualTo(turn[1].X).Within(1e-3), "the turn stays");
        Assert.That(start[1].Y, Is.EqualTo(turn[1].Y).Within(1e-3));
        Assert.That(Way(start[0], start[1]), Is.EqualTo(Way((0, 1), turn[1])).Within(0.02));
        Assert.That((Facts(stair).Steps, Facts(stair).Riser), Is.EqualTo((15, Riser)), "no step changed");
        Assert.That(Volume(stair), Is.EqualTo(Known(stair).Sizes!.Volume).Within(1e-6));
        Assert.That(Volume(stair), Is.EqualTo(volume).Within(volume * 0.2), "only the landing has another shape");
    }

    [Test]
    public void ThePanelChangesThemAndShowsWhatFollows()
    {
        Guid[] stairs = [TwoFlights(), Make($"_-Stair {Calculated} 10,0 19,0 _Enter", ObjectKind.Stair)];
        string Shown(string key, params Guid[] of) => PanelTests.Shown(ObjectKind.Stair, of.Length > 0 ? of : stairs, key);
        void Set(string key, string typed) => OneAction(() => PanelTests.Change(ObjectKind.Stair, stairs, key, typed));
        Assert.That(new[] { "height", "steps", "riser", "note", "tread" }.Select(k => Shown(k)),
            Is.EqualTo(new[] { "3.000 m", "(Automatic (15))", "0.200 m", "(hidden)", "0.280 m" }));
        Set("steps", "12");
        Assert.That(new[] { "steps", "riser" }.Select(k => Shown(k)), Is.EqualTo(new[] { "12", "0.250 m" }));
        Assert.That(Shown("note"), Is.EqualTo("Two risers and one tread are 780 mm together. In a comfortable stair that is 540 to 700 mm."));
        Set("steps", "Automatic");
        Assert.That(Shown("note"), Is.EqualTo("(hidden)"));
        Set("height", "3400 mm");
        Assert.That(new[] { "steps", "riser" }.Select(k => Shown(k)), Is.EqualTo(new[] { "(Automatic (15))", "0.227 m" }));
        Set("tread", "0.3");
        Assert.That(Points(stairs[1])[1].X, Is.EqualTo(10 + (14 * 0.3)).Within(1e-4));
        Set("width", "1.4");
        Assert.That(Box(stairs[1]).Max.Y, Is.EqualTo(0.7).Within(1e-5));
        Set("alignment", "Left");
        Assert.That(Box(stairs[1]).Max.Y, Is.EqualTo(0).Within(1e-5));
        Set("elevation", "0.5");
        Assert.That(Box(stairs[1]).Min.Z, Is.EqualTo(0.5).Within(1e-5));
        Set("link_to_level", "No");
        Set("name", "Main stair");
        Set("description", "To the first floor");
        Set("tag", "S1");
        Assert.That(Shown("volume", stairs[1]), Does.EndWith(" m³"));
        OnRhino.Do(() =>
        {
            SettingsPage page = new(ObjectKind.Stair);
            page.Show(Doc, stairs);
            Assert.That(new[] { "riser", "volume" }.Select(k => page.Settings.Control(k)), Is.All.InstanceOf<Label>(), "they cannot be typed");
        });
    }

    [TestCase("width", "0.3")]
    [TestCase("steps", "5")]
    [TestCase("steps", "70")]
    [TestCase("steps", "many")]
    [TestCase("tread", "0")]
    [TestCase("height", "Automatic")]
    public void WhatCannotBeMadeIsRefused(string key, string typed)
    {
        Guid stair = TwoFlights();
        string before = State();
        PanelTests.Change(ObjectKind.Stair, [stair], key, typed);
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(PanelTests.Shown(ObjectKind.Stair, [stair], "steps"), Is.EqualTo("(Automatic (15))"));
    }

    /// <summary>Rhino moves ordinary points with the same command, and every corner must be where those are.</summary>
    [TestCase("_Move 0,0 10,3,2", TestName = "MovingStairs")]
    [TestCase("_Rotate 0,0 37", TestName = "RotatingStairs")]
    [TestCase("_Mirror _Copy=_No 0,5 7,6", TestName = "MirroringStairs")]
    public void Moved(string command)
    {
        Guid[] all = [TwoFlights("_Alignment=Left"), ThreeFlights()];
        AssertMovesLikePoints(command, all);
    }

    [Test]
    public void CopiesAreTheSameStairAndCanBeEditedApart()
    {
        Guid stair = TwoFlights();
        Select(stair);
        OneAction(() => Type("_Copy 0,0 10,3 _Enter"));
        Guid copy = Ids(ObjectKind.Stair).Single(s => s != stair);
        Assert.That(Volume(copy), Is.EqualTo(Volume(stair)).Within(1e-9));
        Assert.That(Points(copy)[0], Is.EqualTo((10.0, 3.0)));
        OneAction(() => PanelTests.Change(ObjectKind.Stair, [copy], "width", "1.2"));
        Assert.That((Number(stair, "width"), Number(copy, "width")), Is.EqualTo((1.0, 1.2)));
        Select(copy);
        OneAction(() => Type("_Mirror _Copy=_Yes 0,9 1,9"));
        Assert.That(Ids(ObjectKind.Stair), Has.Length.EqualTo(3));
        Select(Ids(ObjectKind.Stair));
        OneAction(() => Type("_Delete"));
    }

    [Test]
    public void TiltingIsPutBackAndExplodingLeavesSolids()
    {
        Guid stair = TwoFlights();
        string before = State();
        Select(stair);
        Type("_Rotate3D 0,0,0 1,0,0 30");
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        int parts = OnRhino.Get(() => ((InstanceObject)Doc.Objects.FindId(stair)).InstanceDefinition.ObjectCount);
        Assert.That(parts, Is.EqualTo(1), "flights and landings are one solid");
        Select(stair);
        OneAction(() => Type("_Explode"));
        Assert.That(OnRhino.Get(() => Doc.Objects.GetObjectList(ObjectType.Brep).Count()), Is.EqualTo(parts));
    }

    [Test]
    public void ThePreviewShowsTheWholeStair()
    {
        OnRhino.Do(() =>
        {
            using PreviewConduit conduit = new(Doc);
            System.Text.Json.Nodes.JsonObject settings = SettingField.Starting(ObjectKind.Stair);
            (settings["tread"], settings["steps"]) = (Tread, null);
            conduit.Show(Edits.AddStair(
                Guid.NewGuid(), [0, 0, 0], [[2.5, 0]], [2.5, 3], LevelStore.Of(Doc).List, settings));
            double[][] points = [.. conduit.Last!.Objects.Single().Lines.SelectMany(l => l)];
            Assert.That((points.Max(p => p[0]), points.Max(p => p[1]), points.Max(p => p[2])),
                Is.EqualTo((Corner + 0.5, 0.5 + (4 * Tread), 14 * Riser)).Using<double>((a, b) => Math.Abs(a - b) < 1e-6 ? 0 : 1));
        });
        Assert.That(Ids(ObjectKind.Stair), Is.Empty);
    }

    [Test]
    public void ASpiralStairIsItsCentreAndTheDirectionOfItsFirstStep()
    {
        OneAction(() => Type($"_Stair _Spiral 0,0 1,0"));
        Assert.That(Ids(ObjectKind.Stair), Has.Length.EqualTo(1));
    }

    [Test]
    public void ItWorksWithThePanelOpen()
    {
        OneAction(() => Type($"_Stair {Calculated} 0,0 2.5,0 2.5,9 _Enter"));
        Assert.That(OnRhino.Get(() => Application.Instance.Windows.OfType<SettingsForm>().Count(f => f.Visible)), Is.Zero);
        Assert.That(Ids(ObjectKind.Stair), Has.Length.EqualTo(1));
    }
}
