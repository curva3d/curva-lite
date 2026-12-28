using System.Text.Json.Nodes;
using CurvaLite.Core;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Roofs, as docs/behaviour/14-roofs.md says: drawing a shed, gable or hip roof over a rectangle.</summary>
public sealed class RoofTests : SlabsTest
{
    private Guid Roof(double x1, double y1, double x2, double y2, string options = "") =>
        Make($"_-Roof {options} {Text(x1)},{Text(y1)} {Text(x2)},{Text(y2)} _Enter", ObjectKind.Roof);

    private static double Rise(double slopeDegrees, double width) => width / 2 * Math.Tan(slopeDegrees * Math.PI / 180);

    [Test]
    public void ANewRoofIsAHipRoofOnItsOwnLayerThatRisesFromTheEaves()
    {
        Guid roof = default;
        OneAction(() => roof = Roof(0, 0, 10, 6));
        Assert.That(Setting(roof, "form")!.GetValue<string>(), Is.EqualTo("hip"));
        Assert.That(Setting(roof, "slope")!.GetValue<double>(), Is.EqualTo(32.66).Within(1e-9));
        BoundingBox box = Box(roof);
        Assert.That((box.Min.X, box.Min.Y, box.Max.X, box.Max.Y), Is.EqualTo((0.0, 0.0, 10.0, 6.0)).Within(1e-5));
        Assert.That(box.Max.Z, Is.EqualTo(Rise(32.66, 6)).Within(1e-4));
        Assert.That(Volume(roof), Is.GreaterThan(0));
        Assert.That(OnRhino.Get(() => Doc.Layers[Doc.Objects.FindId(roof).Attributes.LayerIndex].FullPath), Is.EqualTo("Roofs"));
    }

    /// <summary>As VisualARQ does (description 47): a plain closed solid for each side, linked to nothing.</summary>
    [Test]
    public void ExplodingAHipRoofLeavesAClosedSolidForEachSide()
    {
        Guid roof = Roof(0, 0, 6, 4, "_Slope 30");
        double volume = Volume(roof);
        Select(roof);
        OneAction(() => Type("_Explode"));
        Assert.That(Ids(ObjectKind.Roof), Is.Empty);
        double[] solids = OnRhino.Get(() => Doc.Objects.GetObjectList(ObjectType.Brep | ObjectType.Extrusion)
            .Select(o => Brep.TryConvertBrep(o.Geometry)).Select(b => b.IsSolid ? b.GetVolume() : double.NaN).Order().ToArray());
        Assert.That(solids, Has.Length.EqualTo(4));
        Assert.That(solids.Sum(), Is.EqualTo(volume).Within(1e-4));
        Assert.That((solids[0] - solids[1], solids[2] - solids[3]), Is.EqualTo((0.0, 0.0)).Within(1e-4), "the sides come in pairs");
    }

    [TestCase("shed", 6.0)]
    [TestCase("gable", 3.0)]
    [TestCase("hip", 3.0)]
    public void EachFormRisesAsFarAsOPOCalculatesIt(string form, double run)
    {
        Guid roof = Roof(0, 0, 10, 6, $"_Type _{form} _Slope 30");
        Assert.That(Box(roof).Max.Z, Is.EqualTo(run * Math.Tan(Math.PI / 6)).Within(1e-4), form);
        // Nothing of any layer reaches past the boundary: the solid of each layer lies over the rectangle.
        BoundingBox all = Box(roof);
        Assert.That((all.Min.X, all.Min.Y, all.Max.X, all.Max.Y), Is.EqualTo((0.0, 0.0, 10.0, 6.0)).Within(1e-5), form);
        Assert.That(OnRhino.Get(() => ((Rhino.DocObjects.InstanceObject)Doc.Objects.FindId(roof)).InstanceDefinition.GetObjects().Select(p => p.Geometry.GetBoundingBox(true)).Max(b => b.Max.X)), Is.LessThanOrEqualTo(10 + 1e-5), form);
    }

    [Test]
    public void ThreePointsGiveATurnedRoof()
    {
        Guid roof = default;
        OneAction(() => roof = Make("_-Roof _3Point 0,0 3,4 -4,3 _Enter", ObjectKind.Roof));
        Assert.That((Box(roof).Min.X, Box(roof).Max.X, Box(roof).Max.Y), Is.EqualTo((-4.0, 3.0, 7.0)).Within(1e-5));
    }

    [Test]
    public void AClosedCurveGivesARoofAndAnLGivesAHipRoof()
    {
        Guid square = Square(20, 0, 26, 4);
        Guid bent = Closed(new(0, 0, 1), new(10, 0, 1), new(10, 4, 1), new(4, 4, 1), new(4, 10, 1), new(0, 10, 1));
        OneAction(() => Type($"_-Roof _FromCurves _SelID {square} _SelID {bent} _Enter _Enter"));
        AssertRight();
        Guid[] roofs = Ids(ObjectKind.Roof);
        Assert.That(roofs, Has.Length.EqualTo(2));
        BoundingBox[] boxes = [.. roofs.Select(Box).OrderBy(b => b.Min.X)];
        Assert.That((boxes[0].Max.X, boxes[0].Max.Y), Is.EqualTo((10.0, 10.0)).Within(1e-4));
        Assert.That(boxes[0].Max.Z, Is.EqualTo(1 + Rise(32.66, 4)).Within(1e-4));
        Assert.That((boxes[1].Min.X, boxes[1].Max.X, boxes[1].Max.Y), Is.EqualTo((20.0, 26.0, 4.0)).Within(1e-4));
        Assert.That(Exists(square) && Exists(bent), "the curves stay");
    }

    [Test]
    public void TheSettingsOfTheLastRoofStayForTheNextOne()
    {
        // A script starts from the first settings each time, so the memory of the command is asked directly.
        JsonObject settings = OnRhino.Get(() => CurvaLite.UI.SettingField.Starting(ObjectKind.Roof));
        settings["form"] = "gable";
        settings["slope"] = 20.0;
        JsonObject next = OnRhino.Get(() =>
        {
            Models.For(Doc).Last.Keep(ObjectKind.Roof, settings);
            return Models.For(Doc).Last.For(ObjectKind.Roof);
        });
        Assert.That(next["form"]!.GetValue<string>(), Is.EqualTo("gable"));
        Assert.That(next["slope"]!.GetValue<double>(), Is.EqualTo(20).Within(1e-9));
    }

    [Test]
    public void ARoofThatNeedsAnotherStyleChangesWhenItsStyleChanges()
    {
        Guid roof = Roof(0, 0, 10, 6);
        double before = Volume(roof);
        OneAction(() => OnRhino.Do(() => Models.For(Doc).EditAsAction("Roofs", Edits.SetRoofLayer([roof], 2, 0.4))));
        Assert.That(Volume(roof), Is.GreaterThan(before));
    }

    [Test]
    public void ARoofIsKeptWhenTheFileIsSavedAndOpenedAgain()
    {
        Guid roof = Roof(0, 0, 10, 6, "_Type _gable");
        double volume = Volume(roof);
        string file = Path.Combine(System.Environment.GetEnvironmentVariable("CURVALITE_TEST_FOLDER")!, "roof.3dm");
        Type($"_-Save {file} _Enter");
        NewModel(UnitSystem.Meters);
        OnRhino.Do(() =>
        {
            Doc.Modified = false;
            Assert.That(RhinoDoc.Open(file, out _), Is.Not.Null);
        });
        AssertRight();
        Assert.That(Setting(roof, "form")!.GetValue<string>(), Is.EqualTo("gable"));
        Assert.That(Volume(roof), Is.EqualTo(volume).Within(1e-6));
        Assert.That(Known(roof).SlabCorners![0], Has.Length.EqualTo(4));
    }

    [Test]
    public void ACornerDraggedKeepsARectangle()
    {
        Guid roof = Roof(0, 0, 10, 6);
        OneAction(() => OnRhino.Do(() => Models.For(Doc).EditAsAction("Roof corner", Edits.MoveRoofCorner(roof, 0, 2, [12, 8]))));
        Assert.That((Box(roof).Max.X, Box(roof).Max.Y), Is.EqualTo((12.0, 8.0)).Within(1e-5));
    }

    [Test]
    public void TheArrowOnTheRidgeChangesTheHeight()
    {
        Guid roof = Roof(0, 0, 10, 6, "_Type _Gable _Slope 30");
        double top = Box(roof).Max.Z;
        Select(roof);
        OneAction(() => Type(FormattableString.Invariant($"_MoveObjectPoint _RoofHeight 5,3,{top + 1}")));
        Assert.That(Box(roof).Max.Z, Is.GreaterThan(top + 0.9));
        Assert.That(Setting(roof, "height")!.GetValue<double>(), Is.EqualTo(3 * Math.Tan(Math.PI / 6) + 1).Within(1e-3));
    }

    [Test]
    public void SelRoofsSelectsOnlyRoofs()
    {
        Guid roof = Roof(0, 0, 10, 6);
        Guid slab = Slab(20, 0, 24, 4);
        Select();
        Type("_SelRoofs");
        Assert.That(OnRhino.Get(() => Doc.Objects.GetSelectedObjects(false, false).Select(o => o.Id).ToArray()), Is.EqualTo(new[] { roof }));
        Assert.That(slab, Is.Not.EqualTo(roof));
    }
}
