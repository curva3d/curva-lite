using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Section lines as objects: drawing, changing, copying, saving and units.</summary>
public sealed class SectionTests : SectionsTest
{
    [Test]
    public void DrawingOneIsOneStepAndItIsOnItsOwnLayer()
    {
        OneAction(() => Type("_-SectionLine 0,0 4,0 2,3 _Enter"));
        Guid id = Ids(ObjectKind.Section).Single();
        Assert.That((Reference(id), Number(id, "depth")), Is.EqualTo(("S1", 3.0)), History);
        Assert.That(Looks(id), Is.EqualTo(new[] { 0.0, 1.0 }));
        Assert.That(OnRhino.Get(() => Doc.Layers[Doc.Objects.FindId(id).Attributes.LayerIndex].Name), Is.EqualTo("Sections"));
        Assert.That(OnRhino.Get(() => ((InstanceObject)Doc.Objects.FindId(id)).InstanceDefinition.GetObjects()
            .Select(o => o.Geometry).OfType<TextEntity>().Select(t => t.PlainText).ToArray()), Is.EqualTo(new[] { "S1", "S1" }));
        Assert.That(Reference(Line(0, 5, 4, 5, 2, 3, "North")), Is.EqualTo("North"));
        Assert.That(Reference(Line(0, 5, 4, 5, 2, 3)), Is.EqualTo("S2"));
    }

    [Test]
    public void ItIsDrawnAtTheHeightOfTheConstructionPlane()
    {
        Activate("Top");
        OnRhino.Do(() => Doc.Views.ActiveView.ActiveViewport.SetConstructionPlane(new Plane(new Point3d(0, 0, 3), Vector3d.ZAxis)));
        Guid id = Line(0, 0, 4, 0, 2, 3);
        Assert.That(Number(id, "elevation"), Is.EqualTo(3));
        Assert.That((Box(id).Min.Z, Box(id).Max.Z), Is.EqualTo((3.0, 3.0)));
    }

    [Test]
    public void CommandsThatStopLeaveNothing()
    {
        string before = State();
        Type("_-SectionLine 0,0 0,0 !");
        Type("_-SectionLine 0,0 4,0 !");
        Type("_-SectionLine 0,0 4,0 2,3 !");
        Assert.That(State(), Is.EqualTo(before));
    }

    [Test]
    public void RhinosCommandsWorkAndACopyGetsTheNextReference()
    {
        Guid id = Line(0, 0, 4, 0, 2, 3);
        Select(id);
        OneAction(() => Type("_Move 0,0 1,2"));
        OneAction(() => Type("_Rotate 1,2 90"));
        Assert.That(Looks(id)[0], Is.EqualTo(-1).Within(1e-9));
        Select(id);
        OneAction(() => Type("_Copy 0,0 10,0 _Enter"));
        Assert.That(Ids(ObjectKind.Section).Select(Reference).Order(), Is.EqualTo(new[] { "S1", "S2" }));
        Select(id);
        OneAction(() => Type("_Mirror _Copy=_Yes 0,0 0,5"));
        Guid mirrored = Ids(ObjectKind.Section).Single(i => Reference(i) == "S3");
        Assert.That(Looks(mirrored)[0], Is.EqualTo(1).Within(1e-9));
        Select(id);
        OneAction(() => Type("_Delete"));
        Assert.That(Ids(ObjectKind.Section), Has.Length.EqualTo(2));
    }

    [Test]
    public void ItStaysLevel()
    {
        Guid id = Line(0, 0, 4, 0, 2, 3);
        string before = State();
        Select(id);
        Type("_Rotate3D 0,0,0 1,0,0 30");
        Assert.That(History, Does.Contain("stay upright"));
        Assert.That(State(), Is.EqualTo(before));
        AssertRight();
    }

    [Test]
    public void ReverseSectionTurnsItAround()
    {
        Guid id = Line(0, 0, 4, 0, 2, 3), other = Line(0, 5, 4, 5, 2, 3);
        Select(id, other);
        OneAction(() => Type("_ReverseSection"));
        Assert.That((Looks(id)[1], Looks(other)[1]), Is.EqualTo((-1.0, 1.0)));
        Assert.That(Number(id, "depth"), Is.EqualTo(3));
    }

    [TestCase("SectionStart", "-1,0", TestName = "ItsStartCanBeDragged")]
    [TestCase("SectionEnd", "5,2", TestName = "ItsEndCanBeDragged")]
    [TestCase("SectionDepth", "2,-2", TestName = "ItsDepthCanBeDraggedToTheOtherSide")]
    [TestCase("SectionTurn", "", TestName = "ItsArrowTurnsItAround")]
    public void Dragged(string point, string to)
    {
        Guid id = Line(0, 0, 4, 0, 2, 3);
        Select(id);
        OneAction(() => Type($"_DragWallDoorPoint _{point} {to}"));
        Core.SectionHandles line = OnRhino.Get(() => Models.Find(Doc)!.Get(id)!.SectionHandles!);
        Assert.That((line.Start[0], line.End[1]), Is.EqualTo((point == "SectionStart" ? -1.0 : 0, point == "SectionEnd" ? 2.0 : 0)));
        bool turned = point is "SectionDepth" or "SectionTurn";
        Assert.That((Number(id, "depth"), Looks(id)[1] < 0), Is.EqualTo((point == "SectionDepth" ? 2.0 : 3, turned)));
    }

    [Test]
    public void ItsSettingsAreInTheProperties()
    {
        Guid id = Line(0, 0, 4, 0, 2, 3);
        foreach ((string key, string typed) in new[] { ("reference", "A"), ("name", "Long"), ("description", "Stair"), ("elevation", "1"), ("depth", "2500 mm") })
        {
            OneAction(() => OnRhino.Do(() =>
            {
                UI.SettingsPage page = new(ObjectKind.Section);
                page.Show(Doc, [id]);
                Eto.Forms.TextBox box = (Eto.Forms.TextBox)page.Settings.Control(key);
                box.Text = typed;
                page.Settings.Commit(UI.SettingField.Of(ObjectKind.Section).Single(f => f.Key == key), box);
            }));
        }
        Assert.That((Reference(id), Number(id, "depth"), Box(id).Min.Z), Is.EqualTo(("A", 2.5, 1.0)));
    }

    [Test]
    public void ItIsSavedAndItsViewKeepsTheSection()
    {
        Wall(0, 1, 4, 1);
        Guid id = Line(0, 0, 4, 0, 2, 3);
        Activate("Front");
        Section(id, p => p.ToggleLive());
        string file = File("section.3dm"), before = State();
        Type($"_-Save {file} _Enter");
        NewModel(UnitSystem.Meters);
        Open(file);
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False);
        Assert.That((LiveIn("Front"), LiveIn("Top")), Is.EqualTo(((Guid?)id, (Guid?)null)));
    }

    [Test]
    public void WithoutCurvaLiteItIsAnOrdinaryBlock()
    {
        Guid id = Line(0, 0, 4, 0, 2, 3);
        string file = File("section-plain.3dm");
        Type($"_-Save {file} _Enter");
        using File3dm plain = File3dm.Read(file);
        InstanceReferenceGeometry block = (InstanceReferenceGeometry)plain.Objects.FindId(id).Geometry;
        GeometryBase[] parts = [.. plain.AllInstanceDefinitions.FindId(block.ParentIdefId).GetObjectIds().Select(p => plain.Objects.FindId(p).Geometry)];
        Assert.That(parts.OfType<TextEntity>().Select(t => (t.PlainText, t.TextHeight)), Is.EqualTo(new[] { ("S1", 0.25), ("S1", 0.25) }));
        Assert.That(parts.OfType<Curve>().Count(), Is.EqualTo(5));
        Assert.That(plain.Objects.Count(o => o.Geometry is ClippingPlaneSurface), Is.Zero);
    }

    [TestCase(UnitSystem.Meters, 1, TestName = "ASectionLineCanBeImported")]
    [TestCase(UnitSystem.Millimeters, 1000, TestName = "ASectionLineInAnotherUnitCanBeImported")]
    public void Imported(UnitSystem unit, double scale)
    {
        Guid id = Line(0, 0, 4, 0, 2, 3);
        string file = File($"section-import{scale}.3dm");
        Select(id);
        Type($"_-Export {file} _Enter");
        NewModel(unit);
        Type($"_-Import {file} _Enter");
        AssertRight();
        Assert.That((Reference(id), Box(id).Max.X / scale), Is.EqualTo(("S1", 4.1)).Using<double>((a, b) => Math.Abs(a - b) < 0.3));
        // The same again: a copy, with a reference of its own.
        OneAction(() => Type($"_-Import {file} _Enter"));
        Assert.That(Ids(ObjectKind.Section).Select(Reference).Order(), Is.EqualTo(new[] { "S1", "S2" }));
    }

    [TestCase(true, 4000, 3)]
    [TestCase(false, 4, 0.003)]
    public void AnotherUnit(bool scale, double length, double depth)
    {
        Guid id = Line(0, 0, 4, 0, 2, 3);
        double Text() => OnRhino.Get(() => ((InstanceObject)Doc.Objects.FindId(id)).InstanceDefinition.GetObjects()
            .Select(o => o.Geometry).OfType<TextEntity>().First().TextHeight);
        double before = Text();
        OnRhino.Do(() => Doc.AdjustModelUnitSystem(UnitSystem.Millimeters, scale));
        OnRhino.WaitUntilIdle();
        AssertRight();
        // The text on the block can be from before, as with walls. What counts is the depth in the model.
        Assert.That(OnRhino.Get(() => Models.Find(Doc)!.Get(id)!.Record.Settings()["depth"]!.GetValue<double>()), Is.EqualTo(depth).Within(1e-9));
        Assert.That(Box(id).Diagonal.X, Is.EqualTo(length).Within(length * 0.2));
        Assert.That(Text(), Is.EqualTo(before * length / 4).Within(1e-6 * length));
        Select(id);
        OneAction(() => Type("_Move 0,0 1,0"));
    }

    [Test]
    public void ExplodingLeavesLinesAndTexts()
    {
        Select(Line(0, 0, 4, 0, 2, 3));
        OneAction(() => Type("_Explode"));
        Assert.That(Ids(ObjectKind.Section), Is.Empty);
        Assert.That(OnRhino.Get(() => Doc.Objects.Count(o => o.Geometry is TextEntity)), Is.EqualTo(2));
    }
}
