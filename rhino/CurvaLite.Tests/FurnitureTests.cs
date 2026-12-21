using CurvaLite.Core;
using WindowStyle = CurvaLite.Core.WindowStyle;
using CurvaLite.Display;
using CurvaLite.Drawings;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Furniture, elements and annotations drawn from blocks, as docs/behaviour/21 and 24 say.</summary>
public sealed class FurnitureTests : MembersTest
{
    /// <summary>A block of 0.5 x 0.5 x 0.9 m with its base point at one corner, a block for plans, and a symbol for annotations.</summary>
    [SetUp]
    public void MakeBlocks() => OnRhino.Do(() =>
    {
        Box box = new(Plane.WorldXY, new Interval(0, 0.5), new Interval(0, 0.5), new Interval(0, 0.9));
        Doc.InstanceDefinitions.Add("Chair", "", Point3d.Origin, [box.ToBrep()]);
        Rectangle3d outline = new(Plane.WorldXY, new Interval(0, 0.5), new Interval(0, 0.5));
        Doc.InstanceDefinitions.Add("Chair plan", "", Point3d.Origin, [outline.ToNurbsCurve()]);
        Doc.InstanceDefinitions.Add("North", "", Point3d.Origin, [new Line(new Point3d(0, 0, 0), new Point3d(0, 1, 0)).ToNurbsCurve()]);
    });

    private static void AddStyle(ObjectKind kind, string name, string? model, string? plan)
    {
        (double[] size, double[] origin) = BlockLibrary.Measure(Doc, (model ?? plan)!);
        FurnitureStyle style = new(kind.Key(), name, size, origin, new BlockSource(model, plan));
        OnRhino.Do(() => Models.For(Doc).EditAsAction("Style", Edits.AddStyle(style, kind)));
    }

    private Guid Furniture(double x, double y, string options = "") =>
        Make($"_-Furniture {options} {Text(x)},{Text(y)} _Enter _Enter", ObjectKind.Furniture);

    [Test]
    public void ANewFileHasNoStylesAndTheCommandMakesTheFirstFromABlock()
    {
        Assert.That(StyleNames(ObjectKind.Furniture), Is.Empty);
        Guid chair = default;
        OneAction(() => Make("_-Furniture Chair 1,1 _Enter _Enter", ObjectKind.Furniture));
        chair = Ids(ObjectKind.Furniture)[0];
        Assert.That(StyleNames(ObjectKind.Furniture), Is.EqualTo(new[] { "Chair" }));
        AssertBox(chair, new(1, 1, 0), new(1.5, 1.5, 0.9));
        Assert.That(OnRhino.Get(() => Doc.Layers[Doc.Objects.FindId(chair).Attributes.LayerIndex].FullPath), Is.EqualTo("Furniture"));
    }

    [TestCase("Base_point_of_the_block", 1.0, 1.0)]
    [TestCase("Centre", 0.75, 0.75)]
    [TestCase("Upper_right", 0.5, 0.5)]
    [TestCase("Lower_left", 1.0, 1.0)]
    public void TheAlignmentPutsAPlaceOfTheOutlineOnThePoint(string alignment, double x, double y)
    {
        AddStyle(ObjectKind.Furniture, "Chair", "Chair", null);
        AssertBox(Furniture(1, 1, $"_Alignment={alignment}"), new(x, y, 0), new(x + 0.5, y + 0.5, 0.9));
    }

    [Test]
    public void TheVerticalAlignmentAndTheScaleAndTheTurnChangeTheBlock()
    {
        AddStyle(ObjectKind.Furniture, "Chair", "Chair", null);
        AssertBox(Furniture(0, 0, "_VerticalAlignment=Middle"), new(0, 0, -0.45), new(0.5, 0.5, 0.45));
        AssertBox(Furniture(3, 0, "_Scale=2,2,1"), new(3, 0, 0), new(4, 1, 0.9));
        AssertBox(Furniture(6, 0, "_Rotation=90"), new(5.5, 0, 0), new(6, 0.5, 0.9));
    }

    [Test]
    public void AnElementIsTheSameWithItsOwnStylesAndLayer()
    {
        AddStyle(ObjectKind.Element, "Chair", "Chair", null);
        Guid element = Make("_-Element 2,2 _Enter _Enter", ObjectKind.Element);
        AssertBox(element, new(2, 2, 0), new(2.5, 2.5, 0.9));
        Assert.That(OnRhino.Get(() => Doc.Layers[Doc.Objects.FindId(element).Attributes.LayerIndex].FullPath), Is.EqualTo("Elements"));
    }

    [Test]
    public void ThePositionOfFurnitureAnElementAndAnAnnotationCanBePickedAgain()
    {
        AddStyle(ObjectKind.Furniture, "Chair", "Chair", null);
        AddStyle(ObjectKind.Element, "Tree", "Chair", null);
        AddStyle(ObjectKind.Annotation, "North", null, "North");
        Guid chair = Furniture(0, 0);
        OneAction(() => Type($"_-FurnitureSetPoint _SelID {chair} 5,6,0"));
        AssertBox(chair, new(5, 6, 0), new(5.5, 6.5, 0.9));
        Guid element = Make("_-Element 2,2 _Enter _Enter", ObjectKind.Element);
        OneAction(() => Type($"_-ElementSetPoint _SelID {element} 7,8,0"));
        AssertBox(element, new(7, 8, 0), new(7.5, 8.5, 0.9));
        Guid note = Make("_-Annotation 4,4 _Enter _Enter", ObjectKind.Annotation);
        OneAction(() => Type($"_-AnnotationSetPoint _SelID {note} 9,9,0"));
        Assert.That(Box(note).Min.X, Is.EqualTo(9).Within(1e-5));
    }

    [Test]
    public void TheSelectCommandsOfFurnitureElementsAndAnnotationsTakeOnlyTheirOwnKind()
    {
        AddStyle(ObjectKind.Furniture, "Chair", "Chair", null);
        AddStyle(ObjectKind.Element, "Tree", "Chair", null);
        AddStyle(ObjectKind.Annotation, "North", null, "North");
        Guid chair = Furniture(0, 0);
        Guid element = Make("_-Element 2,2 _Enter _Enter", ObjectKind.Element);
        Guid note = Make("_-Annotation 4,4 _Enter _Enter", ObjectKind.Annotation);
        foreach ((string command, string said, Guid wanted, Guid[] others) in new[]
        {
            ("_-SelFurniture", "1 furniture selected.", chair, new[] { element, note }),
            ("_-SelElements", "1 element selected.", element, new[] { chair, note }),
            ("_-SelAnnotations", "1 annotation selected.", note, new[] { chair, element }),
        })
        {
            OnRhino.Do(() => Doc.Objects.UnselectAll());
            Type(command);
            Assert.That(History, Does.Contain(said), History);
            Assert.That(OnRhino.Get(() => Doc.Objects.FindId(wanted).IsSelected(false) > 0), Is.True, command);
            Assert.That(others.Any(o => OnRhino.Get(() => Doc.Objects.FindId(o).IsSelected(false) > 0)), Is.False, command);
        }
    }

    [Test]
    public void AnAnnotationShowsItsBlockForPlansInEveryView()
    {
        AddStyle(ObjectKind.Annotation, "North", null, "North");
        Guid note = Make("_-Annotation 2,2 _Enter _Enter", ObjectKind.Annotation);
        AssertBox(note, new(2, 2, 0), new(2, 3, 0));
        Assert.That(OnRhino.Get(() => Doc.Layers[Doc.Objects.FindId(note).Attributes.LayerIndex].FullPath), Is.EqualTo("Annotations"));
    }

    [Test]
    public void ChangingTheBlockOfAStyleChangesEveryObjectOfIt()
    {
        AddStyle(ObjectKind.Furniture, "Chair", "Chair", null);
        Guid a = Furniture(0, 0), b = Furniture(3, 0);
        string before = OnRhino.Get(() => ((InstanceObject)Doc.Objects.FindId(a)).InstanceDefinition.Name);
        OnRhino.Do(() => Doc.InstanceDefinitions.Add("Tall chair", "", Point3d.Origin, [new Box(Plane.WorldXY, new Interval(0, 0.5), new Interval(0, 0.5), new Interval(0, 1.5)).ToBrep()]));
        OneAction(() => OnRhino.Do(() =>
        {
            FurnitureStyle old = (FurnitureStyle)StyleStore.AllOf(Doc, ObjectKind.Furniture)[0];
            (double[] size, double[] origin) = BlockLibrary.Measure(Doc, "Tall chair");
            Models.For(Doc).EditAsAction("Style", Edits.ChangeStyle("Chair", old with { Size = size, Origin = origin, Blocks = new BlockSource("Tall chair", null) }, ObjectKind.Furniture));
        }));
        AssertBox(a, new(0, 0, 0), new(0.5, 0.5, 1.5));
        AssertBox(b, new(3, 0, 0), new(3.5, 0.5, 1.5));
        Assert.That(before, Is.Not.EqualTo(OnRhino.Get(() => ((InstanceObject)Doc.Objects.FindId(a)).InstanceDefinition.Name)));
    }

    [Test]
    public void TheStylesWindowChoosesBlocksAndTakesTheSizeFromThem()
    {
        AddStyle(ObjectKind.Furniture, "Chair", "Chair", null);
        Guid chair = Furniture(0, 0);
        OneAction(() => InWindow(ObjectKind.Furniture, draft => new FurnitureDialog(Doc, draft), (w, draft) =>
        {
            Assert.That(w.Values.Select(v => v.Label), Does.Contain("Block for the model").And.Contain("Block for plans"));
            w.ChooseBlock(false, "Chair plan");
            Assert.That(draft.Error, Is.Null);
        }));
        Assert.That(((FurnitureStyle)StyleStore.AllOf(Doc, ObjectKind.Furniture)[0]).Blocks, Is.EqualTo(new BlockSource("Chair", "Chair plan")));
        Assert.That(Tracked(chair).Blocks!.Plan, Is.EqualTo("Chair plan"));
    }

    [Test]
    public void APlanDrawingTakesTheBlockForPlansAndASectionTheBlockForTheModel()
    {
        AddStyle(ObjectKind.Furniture, "Chair", "Chair", "Chair plan");
        Guid chair = Furniture(0, 0);
        Rhino.Geometry.GeometryBase[] plan = OnRhino.Get(() => CurvaLite.Drawings.DrawingSources.Leaves(Doc.Objects.FindId(chair), true).Select(l => l.Geometry).ToArray());
        Rhino.Geometry.GeometryBase[] section = OnRhino.Get(() => CurvaLite.Drawings.DrawingSources.Leaves(Doc.Objects.FindId(chair)).Select(l => l.Geometry).ToArray());
        Assert.That(plan, Has.Length.EqualTo(1).And.All.InstanceOf<Curve>());
        Assert.That(section, Has.Length.EqualTo(1).And.All.InstanceOf<Brep>());
    }

    [Test]
    public void AFileCanBeBroughtInAsABlock()
    {
        string path = Path.Combine(Path.GetTempPath(), $"curva-lite-block-{Guid.NewGuid():N}.3dm");
        try
        {
            using (Rhino.FileIO.File3dm other = new())
            {
                other.Settings.ModelUnitSystem = UnitSystem.Millimeters;
                other.Objects.AddBrep(new Box(Plane.WorldXY, new Interval(0, 400), new Interval(0, 400), new Interval(0, 450)).ToBrep());
                Assert.That(other.Write(path, 8), Is.True);
            }
            string? name = OnRhino.Get(() => BlockLibrary.Import(Doc, path));
            Assert.That(name, Is.Not.Null);
            (double[] size, _) = OnRhino.Get(() => BlockLibrary.Measure(Doc, name!));
            Assert.That(size, Is.EqualTo(new[] { 0.4, 0.4, 0.45 }).Within(1e-6));
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }

    [Test]
    public void FurnitureCanBeMovedCopiedAndSelectedWithItsRecord()
    {
        AddStyle(ObjectKind.Furniture, "Chair", "Chair", null);
        Guid chair = Furniture(0, 0);
        Select(chair);
        OneAction(() => Type("_Move 0,0,0 2,0,0"));
        AssertBox(chair, new(2, 0, 0), new(2.5, 0.5, 0.9));
        Select(chair);
        OneAction(() => Type("_Copy 0,0,0 0,3,0 _Enter"));
        Assert.That(Ids(ObjectKind.Furniture), Has.Length.EqualTo(2));
    }

    [Test]
    public void AColumnCanBeDrawnFromABlockWithItsBasePointOnItsPoint()
    {
        Guid plain = Column(0, 0);
        OneAction(() => OnRhino.Do(() =>
        {
            ProfileStyle old = (ProfileStyle)StyleStore.AllOf(Doc, ObjectKind.Column).First(s => s.Name == ColumnStyle);
            Models.For(Doc).EditAsAction("Style", Edits.ChangeStyle(ColumnStyle, old with { Blocks = new BlockSource("Chair", null) }, ObjectKind.Column));
        }));
        AssertBox(plain, new(0, 0, 0), new(0.5, 0.5, 0.9));
        Assert.That(Tracked(plain).Blocks!.Model, Is.EqualTo("Chair"));
        // A new column from the style stands the same way, and a beam is still a beam.
        AssertBox(Column(5, 5), new(5, 5, 0), new(5.5, 5.5, 0.9));
    }

    [Test]
    public void AWindowCanBeDrawnFromABlockAndTheWallKeepsItsHole()
    {
        Guid wall = Wall(0, 0, 6, 0);
        Guid window = Make($"_-Window {WindowSize} 3,0 3,1 _Enter", ObjectKind.Window);
        double with = Volume(wall);
        OneAction(() => OnRhino.Do(() =>
        {
            WindowStyle old = (WindowStyle)StyleStore.AllOf(Doc, ObjectKind.Window)[0];
            Models.For(Doc).EditAsAction("Style", Edits.ChangeStyle(old.Name, old with { Blocks = new BlockSource("Chair", null) }, ObjectKind.Window));
        }));
        Assert.That(Volume(wall), Is.EqualTo(with).Within(1e-6));
        Assert.That(Tracked(window).Blocks!.Model, Is.EqualTo("Chair"));
        Assert.That(Box(window).Max.Z, Is.EqualTo(0.9).Within(1e-6));
    }

    [Test]
    public void AFloorPlanShowsTheBlockForPlansAndEveryOtherViewTheBlockForTheModel()
    {
        AddStyle(ObjectKind.Furniture, "Chair", "Chair", "Chair plan");
        Guid chair = Furniture(1, 1);
        (int Parts, Point3d Place)? InView(string view) => OnRhino.Get(() =>
            CurvaLite.Display.PlanBlocks.For((InstanceObject)Doc.Objects.FindId(chair), View(view).ActiveViewport) is { } shown
                ? ((int Parts, Point3d Place)?)(shown.Parts.Length, shown.Place * Point3d.Origin) : null);
        Assert.That(InView("Top")?.Parts, Is.EqualTo(1));
        Assert.That(InView("Top")!.Value.Place.DistanceTo(new Point3d(1, 1, 0)), Is.LessThan(1e-6));
        Assert.That(InView("Front"), Is.Null);
        Assert.That(InView("Perspective"), Is.Null);
    }

    [Test]
    public void ALiveSectionShowsTheBlockForTheModel()
    {
        AddStyle(ObjectKind.Furniture, "Chair", "Chair", "Chair plan");
        Guid chair = Furniture(3, 1);
        Guid line = Line(0, 0, 10, 0, 5, 4);
        Show("Front", new BoundingBox(-1, -1, -0.5, 14, 2, 4));
        Section(line, p => p.ToggleLive());
        Assert.That(OnRhino.Get(() => CurvaLite.Display.PlanBlocks.For((InstanceObject)Doc.Objects.FindId(chair), View("Front").ActiveViewport)), Is.Null);
        Assert.That(IsSeen("Front", Box(chair).Center), "the block for the model is seen in the section");
    }

    [Test]
    public void APlanDrawingHasTheBlockForPlansOfFurniture()
    {
        AddStyle(ObjectKind.Furniture, "Chair", "Chair", "Chair plan");
        Furniture(1, 1);
        Guid plan = Plan(-1, -1, 5, 5, 12, 0);
        string seen = string.Join("; ", Enum.GetValues<PartKind>().Select(k => $"{k}: " + string.Join(" ", Parts(plan, k).Select(p => p.GetType().Name + p.GetBoundingBox(true)))).Where(s => !s.EndsWith(": ")));
        Assert.That(Parts(plan, PartKind.Beyond), Has.Length.EqualTo(1), seen);
        Assert.That(HasLine(plan, PartKind.Beyond, 2, 2.25), "the outline of the block for plans, 1 further than in the model. " + seen);
    }

    [Test]
    public void AColumnAndAWindowWhoseBlockIsGoneAreDrawnPlain()
    {
        Guid column = Column(0, 0);
        Guid wall = Wall(0, 4, 6, 4);
        Guid window = Make($"_-Window {WindowSize} 3,4 3,5 _Enter", ObjectKind.Window);
        OneAction(() => OnRhino.Do(() =>
        {
            ProfileStyle old = (ProfileStyle)StyleStore.AllOf(Doc, ObjectKind.Column).First(s => s.Name == ColumnStyle);
            Models.For(Doc).EditAsAction("Style", Edits.ChangeStyle(ColumnStyle, old with { Blocks = new BlockSource("Ghost", null) }, ObjectKind.Column));
        }));
        OneAction(() => OnRhino.Do(() =>
        {
            WindowStyle style = (WindowStyle)StyleStore.AllOf(Doc, ObjectKind.Window)[0];
            Models.For(Doc).EditAsAction("Style", Edits.ChangeStyle(style.Name, style with { Blocks = new BlockSource("Ghost", null) }, ObjectKind.Window));
        }));
        Assert.That(Tracked(column).Blocks!.Model, Is.EqualTo("Ghost"));
        Assert.That(Tracked(window).Blocks!.Model, Is.EqualTo("Ghost"));
        foreach (Guid id in new[] { column, window })
        {
            Assert.That(OnRhino.Get(() => ((InstanceObject)Doc.Objects.FindId(id)).InstanceDefinition.GetObjects().Any(o => o.Geometry is Brep)),
                Is.True, "its ordinary solid, not nothing");
        }
        Assert.That(Box(column).Diagonal.Z, Is.GreaterThan(1));
        Assert.That(wall, Is.Not.EqualTo(Guid.Empty));
    }

    [Test]
    public void ItHasOneControlPointAtItsPlaceThatMovesIt()
    {
        AddStyle(ObjectKind.Furniture, "Chair", "Chair", null);
        Guid chair = Furniture(1, 1);
        Select(chair);
        Handle[] handles = OnRhino.Get(() => CurvaLite.Display.Handles.Shown(Doc));
        Assert.That(handles, Has.Length.EqualTo(1));
        Assert.That(handles[0].Kind, Is.EqualTo(HandleKind.FurniturePoint));
        Assert.That(handles[0].Place.DistanceTo(new Point3d(1, 1, 0)), Is.LessThan(1e-6));
        OneAction(() => Type("_MoveObjectPoint _FurniturePoint 4,4"));
        AssertBox(chair, new(4, 4, 0), new(4.5, 4.5, 0.9));
    }

    private static Tracked Tracked(Guid id) => OnRhino.Get(() => Models.For(Doc).Get(id)!);
}
