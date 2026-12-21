using CurvaLite.Model;
using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>The window of the opening styles: new, duplicate, rename, delete, several sizes, and what a style goes into.</summary>
public sealed class OpeningStyleWindowTests : MembersTest
{
    private static OpeningStyle[] Styles() => OnRhino.Get(() => StyleStore.AllOf(Doc, ObjectKind.Opening).Cast<OpeningStyle>().ToArray());

    [Test]
    public void TheWindowMakesDuplicatesRenamesAndDeletesStylesInOneStep()
    {
        InWindow(ObjectKind.Opening, draft => new OpeningsDialog(Doc, draft), (w, _) =>
        {
            w.Select("Standard");
            w.Duplicate();
            Assert.That(w.Chosen!.Name, Is.EqualTo("Standard copy"));
            w.Select("Standard copy", "Niche");
            w.Rename();
            w.New();
            Assert.That(w.Chosen!.Name, Is.EqualTo("New style"));
            w.Delete();
        });
        Assert.That(Styles().Select(s => s.Name), Is.EqualTo(new[] { "Standard", "Niche" }));
        AssertRight();
    }

    [Test]
    public void ASizeIsAddedRenamedChangedAndDeletedAndTheLastOneStays()
    {
        InWindow(ObjectKind.Opening, draft => new OpeningsDialog(Doc, draft), (w, _) =>
        {
            w.Select("Standard");
            w.AddSize();
            w.Type("size_name", "Wide");
            w.Type("size_width", "1.5");
            w.Type("size_height", "0.6");
            w.AddSize();
            w.DeleteSize();
            w.SelectSize(0);
            w.DeleteSize();
            w.DeleteSize();
        });
        NamedSize[] sizes = Styles()[0].Sizes;
        Assert.That(sizes.Select(s => (s.Name, s.Width, s.Height)), Is.EqualTo(new[] { ("Wide", 1.5, 0.6) }), "the last size stays");
        AssertRight();
    }

    [Test]
    public void AStyleThatGoesIntoSlabsAndCurtainWallsSaysSo()
    {
        InWindow(ObjectKind.Opening, draft => new OpeningsDialog(Doc, draft), (w, _) =>
        {
            w.Select("Standard");
            w.Type("slabs", "Yes");
            w.Type("walls", "No");
        });
        GoesInto goes = Styles()[0].GoesInto;
        Assert.That((goes.Walls, goes.Slabs), Is.EqualTo((false, true)));
        AssertRight();
    }

    [Test]
    public void AStyleInUseCannotBeDeleted()
    {
        Wall(0, 0, 4, 0);
        Opening(2, 0);
        InWindow(ObjectKind.Opening, draft => new OpeningsDialog(Doc, draft), (w, _) =>
        {
            w.Select("Standard");
            w.Delete();
            Assert.That(w.Message, Is.Not.Empty);
        });
        Assert.That(Styles().Select(s => s.Name), Is.EqualTo(new[] { "Standard" }));
    }

    [TestCase("circle", 1.483)]
    [TestCase("round_arch", 1.687)]
    [TestCase("quarter_arc", 1.483)]
    [TestCase("pointed_arch", 1.414)]
    [TestCase("rectangle", 1.89)]
    public void AReadyShapeGivesTheHoleItsOutlineAndTheAreaAtItsSize(string shape, double area)
    {
        Wall(0, 0, 4, 0);
        InWindow(ObjectKind.Opening, draft => new OpeningsDialog(Doc, draft), (w, _) =>
        {
            w.Select("Standard");
            w.Type("shape", shape);
        });
        Guid[] opening = [Opening(2, 0)];
        Assert.That(double.Parse(PanelTests.Shown(ObjectKind.Opening, opening, "area").Split(' ')[0]), Is.EqualTo(area).Within(0.03), shape);
        AssertRight();
    }

    [Test]
    public void ASizeOfTheStyleIsChosenInTheProfileAndATypedWidthMakesItOther()
    {
        Wall(0, 0, 4, 0);
        InWindow(ObjectKind.Opening, draft => new OpeningsDialog(Doc, draft), (w, _) =>
        {
            w.Select("Standard");
            w.AddSize();
            w.Type("size_name", "Wide");
            w.Type("size_width", "1.5");
            w.Type("size_height", "0.6");
        });
        Guid[] opening = [Opening(2, 0)];
        PanelTests.Change(ObjectKind.Opening, opening, "profile", "Wide");
        Assert.That((PanelTests.Shown(ObjectKind.Opening, opening, "width"), PanelTests.Shown(ObjectKind.Opening, opening, "height")), Is.EqualTo(("1.500 m", "0.600 m")));
        Assert.That(PanelTests.Shown(ObjectKind.Opening, opening, "profile"), Is.EqualTo("Wide"));
        PanelTests.Change(ObjectKind.Opening, opening, "width", "1.2");
        Assert.That(PanelTests.Shown(ObjectKind.Opening, opening, "profile"), Is.EqualTo("Other"));
        AssertRight();
    }

    /// <summary>
    /// The circle on the floor gave a wall block whose name was not that of the wall made again. This says where the live
    /// wall and the wall read from the file differ, so that the cause is found: OPO, or what the name is made of.
    /// </summary>
    [Test]
    public void ACircleOnTheFloorIsTheSameWallWhetherItIsLiveOrReadFromTheFile()
    {
        Guid first = Wall(0, 0, 4, 0);
        string plainName = OnRhino.Get(() => ((Rhino.DocObjects.InstanceObject)Doc.Objects.FindId(first)).InstanceDefinition.Name);
        double plainVolume = Volume(first);
        InWindow(ObjectKind.Opening, draft => new OpeningsDialog(Doc, draft), (w, _) =>
        {
            w.Select("Standard");
            w.Type("shape", "circle");
        });
        Type($"_-Opening {OpeningSize} 2,0 _Enter");
        Guid wall = Ids(ObjectKind.Wall).Single();
        (string live, string read, string block, string names) = OnRhino.Get(() =>
        {
            using DocumentModel fresh = new(Doc);
            CurvaLite.Core.ChangedWall a = Models.For(Doc).Core.Shapes([wall]).Walls.Single(), b = fresh.Core.Shapes([wall]).Walls.Single();
            Definitions definitions = new(Doc);
            int layer = ((Rhino.DocObjects.InstanceObject)Doc.Objects.FindId(wall)).Attributes.LayerIndex;
            string names = $"live {definitions.Name(BlockWriter.ShapeOf(a), layer)} read {definitions.Name(BlockWriter.ShapeOf(b), layer)}";
            return (System.Text.Json.JsonSerializer.Serialize(a), System.Text.Json.JsonSerializer.Serialize(b),
                ((Rhino.DocObjects.InstanceObject)Doc.Objects.FindId(wall)).InstanceDefinition.Name, names);
        });
        string[] both = names.Substring(5).Split(" read ");
        Assert.That(both[0] == both[1] && both[0] == block && block != plainName, Is.True, $"the block is named {block}; {names}; the plain wall was {plainName}; volume before {plainVolume} after {Volume(wall)}");
        int at = Enumerable.Range(0, Math.Min(live.Length, read.Length)).FirstOrDefault(i => live[i] != read[i], -1);
        Assert.That(live == read, Is.True, $"block {block}; {names}; first difference at {at}: live «{(at < 0 ? "" : live.Substring(Math.Max(0, at - 60), Math.Min(160, live.Length - Math.Max(0, at - 60))))}» read «{(at < 0 ? "" : read.Substring(Math.Max(0, at - 60), Math.Min(160, read.Length - Math.Max(0, at - 60))))}»");
    }

    /// <summary>A hole that touches the edge of its wall in one point is cut a tenth of a millimetre further in, so that Rhino can make the wall.</summary>
    [TestCase("floor")]
    [TestCase("top")]
    [TestCase("end")]
    public void ACircleThatTouchesTheEdgeOfItsWallInOnePointStillCutsIt(string where)
    {
        Guid wall = Wall(0, 0, 4, 0);
        InWindow(ObjectKind.Opening, draft => new OpeningsDialog(Doc, draft), (w, _) =>
        {
            w.Select("Standard");
            w.Type("shape", "circle");
        });
        double top = Box(wall).Max.Z, volume = Volume(wall);
        (string elevation, string x) = where switch { "floor" => ("0", "2"), "top" => (Text(top - 2.1), "2"), _ => ("0.5", "0.45") };
        Guid opening = Make($"_-Opening {OpeningSize} _Elevation=\"{elevation} m\" {x},0 _Enter", ObjectKind.Opening);
        Assert.That(Volume(wall), Is.LessThan(volume - 0.3), "the wall has the hole");
        Assert.That(History, Does.Not.Contain("could not"), History);
        Assert.That(Setting(opening, "elevation")!.GetValue<double>(), Is.EqualTo(double.Parse(elevation, System.Globalization.CultureInfo.InvariantCulture)).Within(1e-9), "what was typed stays");
    }
}
