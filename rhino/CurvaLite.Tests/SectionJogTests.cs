using System.Text.Json.Nodes;
using CurvaLite.UI;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>Section lines with jogs and styles, in Rhino.</summary>
public sealed class SectionJogTests : SectionsTest
{
    private Guid Jogged() => Make("_-SectionLine 0,0 4,0 6,2 _Enter 2,3 _Enter", ObjectKind.Section);

    private static int Jogs(Guid id) => OnRhino.Get(() => Models.Find(Doc)!.Get(id)!.SectionHandles!.Jogs.Length);

    private static string StyleOf(Guid id) =>
        JsonNode.Parse(OnRhino.Get(() => Models.Find(Doc)!.Get(id)!.Record.Text))!["style"]!["name"]!.GetValue<string>();

    private static void InStyles(StylesOf of, Action<DrawingStylesWindow> use) => OnRhino.Do(() =>
    {
        using DrawingStylesWindow window = new(Doc, of);
        use(window);
        window.Write();
    });

    [Test]
    public void MorePointsMakeJogsThatCanBeAddedAndRemoved()
    {
        Guid id = Jogged();
        Assert.That(Jogs(id), Is.EqualTo(1), History);
        Select(id);
        OneAction(() => Type("_SectionAddJog 5,1.5 _Enter"));
        Assert.That(Jogs(id), Is.EqualTo(2), History);
        Select(id);
        OneAction(() => Type("_SectionRemoveJog 4,0 _Enter"));
        Assert.That(Jogs(id), Is.EqualTo(1), History);
        AssertRight();
    }

    [Test]
    public void AJogCanBeDraggedAndANewLineStartsWithTheFirstStyle()
    {
        Guid id = Jogged();
        Select(id);
        OneAction(() => Type("_MoveObjectPoint _Jog1 4,1"));
        Assert.That(OnRhino.Get(() => Models.Find(Doc)!.Get(id)!.SectionHandles!.Jogs[0][1]), Is.EqualTo(1).Within(1e-9));
        Assert.That(StyleOf(id), Is.EqualTo("Default"));
    }

    [Test]
    public void StylesAreMadeChangedAndUsedByNewLines()
    {
        InStyles(StylesOf.Section, w =>
        {
            w.New();
            w.Type("arrow", "circle");
            w.Type("arrow_size", "0.8");
            w.Type("end_text", "%<referenceText>% / A-201");
            Assert.That(w.Message, Is.Empty);
            Assert.That(w.IsEnabled("filled"), Is.True);
            w.Type("arrow", "line");
            Assert.That(w.IsEnabled("filled"), Is.False);
        });
        Assert.That(OnRhino.Get(() => StyleLists.Names(Doc, StylesOf.Section)), Is.EqualTo(new[] { "Default", "New style" }));
        Guid id = Make("_-SectionLine _Style New_style 0,0 4,0 _Enter 2,3 _Enter", ObjectKind.Section);
        Assert.That(StyleOf(id), Is.EqualTo("New style"), History);
    }

    [Test]
    public void ABlockArrowFollowsItsBlockWhenTheBlockChanges()
    {
        InStyles(StylesOf.Section, w =>
        {
            w.New();
            w.Type("arrow", "block");
            w.Type("block", "Arrow");
        });
        OnRhino.Do(() => Doc.InstanceDefinitions.Add("Arrow", "", Rhino.Geometry.Point3d.Origin,
            [new Rhino.Geometry.Circle(Rhino.Geometry.Plane.WorldXY, 0.2).ToNurbsCurve()]));
        Guid line = Make("_-SectionLine _Style New_style 0,2 4,2 _Enter 2,5 _Enter", ObjectKind.Section);
        string Name() => OnRhino.Get(() => ((Rhino.DocObjects.InstanceObject)Doc.Objects.FindId(line)).InstanceDefinition.Name);
        string before = Name();
        OnRhino.Do(() => Doc.InstanceDefinitions.ModifyGeometry(Doc.InstanceDefinitions.Find("Arrow").Index,
            [new Rhino.Geometry.Circle(Rhino.Geometry.Plane.WorldXY, 0.4).ToNurbsCurve()]));
        OnRhino.WaitUntilIdle();
        Assert.That(Name(), Is.Not.EqualTo(before), "the arrow is made again with the block");
        AssertRight();
    }

    [Test]
    public void ATriangleStandsWhereTheBlockIsGone()
    {
        InStyles(StylesOf.Section, w =>
        {
            w.New();
            w.Type("arrow", "block");
            w.Type("block", "NoSuchBlock");
        });
        Guid without = Make("_-SectionLine _Style New_style 0,0 4,0 _Enter 2,3 _Enter", ObjectKind.Section);
        Assert.That(PartsOf(without).OfType<Rhino.Geometry.InstanceReferenceGeometry>(), Is.Empty);
        Assert.That(PartsOf(without).OfType<Rhino.Geometry.PolylineCurve>().Count(c => c.PointCount == 4 && c.IsClosed), Is.EqualTo(2), "a triangle at each end");
    }

    [Test]
    public void ABlockArrowStandsAtTheEndsOfTheLine()
    {
        InStyles(StylesOf.Section, w =>
        {
            w.New();
            w.Type("arrow", "block");
            w.Type("block", "Arrow");
        });
        OnRhino.Do(() => Doc.InstanceDefinitions.Add("Arrow", "", Rhino.Geometry.Point3d.Origin,
            [new Rhino.Geometry.Circle(Rhino.Geometry.Plane.WorldXY, 0.2).ToNurbsCurve()]));
        Guid with = Make("_-SectionLine _Style New_style  0,2 4,2 _Enter 2,5 _Enter", ObjectKind.Section);
        Assert.That(PartsOf(with).OfType<Rhino.Geometry.InstanceReferenceGeometry>().Count(), Is.EqualTo(2), History);
        Assert.That(PartsOf(with).OfType<Rhino.Geometry.PolylineCurve>().Count(c => c.PointCount == 4 && c.IsClosed), Is.Zero);
        AssertRight();
    }

    [Test]
    public void SameStyleSelectsTheSectionLinesOfThatStyleOnly()
    {
        InStyles(StylesOf.Section, w => w.New());
        Guid first = Make("_-SectionLine 0,0 4,0 _Enter 2,3 _Enter", ObjectKind.Section);
        Guid other = Make("_-SectionLine _Style New_style 0,2 4,2 _Enter 2,5 _Enter", ObjectKind.Section);
        Guid third = Make("_-SectionLine 0,6 4,6 _Enter 2,9 _Enter", ObjectKind.Section);
        Select(first);
        Type("_-SelSameStyle");
        Assert.That(History, Does.Contain("2 objects selected."));
        Assert.That(OnRhino.Get(() => (Doc.Objects.FindId(third).IsSelected(false) > 0, Doc.Objects.FindId(other).IsSelected(false) > 0)), Is.EqualTo((true, false)));
    }

    [Test]
    public void AStyleThatIsUsedOrIsTheFirstCannotBeDeleted()
    {
        Guid id = Make("_-SectionLine 0,0 4,0 _Enter 2,3 _Enter", ObjectKind.Section);
        InStyles(StylesOf.Section, w =>
        {
            w.Delete();
            Assert.That(w.Message, Does.Contain("cannot be deleted"));
            w.New();
            w.Delete();
            Assert.That(w.Known.Length, Is.EqualTo(1));
        });
        Assert.That(id, Is.Not.EqualTo(Guid.Empty));
    }

    [Test]
    public void TheStyleOfALineCanBeChangedInItsProperties()
    {
        Guid id = Line(0, 0, 4, 0, 2, 3);
        InStyles(StylesOf.Section, w =>
        {
            w.New();
            w.Type("arrow", "ribbon_level");
        });
        Select(id);
        OneAction(() => OnRhino.Do(() =>
        {
            SettingsPage page = new(ObjectKind.Section);
            page.Show(Doc, [id]);
            Eto.Forms.DropDown list = (Eto.Forms.DropDown)page.Settings.Control("style");
            list.SelectedKey = "New style";
        }));
        Assert.That(StyleOf(id), Is.EqualTo("New style"), History);
    }

    [Test]
    public void StylesOfDrawingsAreKeptInTheFile()
    {
        InStyles(StylesOf.Plan, w =>
        {
            w.New();
            w.Type("seen.colour", "#ff0000");
            w.Type("cut.print_width", "0.5");
        });
        InStyles(StylesOf.SectionView, w => w.New());
        Assert.That(OnRhino.Get(() => (StyleLists.Names(Doc, StylesOf.Plan), StyleLists.Names(Doc, StylesOf.SectionView))),
            Is.EqualTo((new[] { "Default", "New style" }, new[] { "Default", "New style" })));
        Assert.That(OnRhino.Get(() => StyleLists.Find(Doc, StylesOf.Plan, "New style")["seen"]!["colour"]!.GetValue<string>()), Is.EqualTo("#ff0000"));
    }
}
