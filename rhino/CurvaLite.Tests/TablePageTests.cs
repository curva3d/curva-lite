using CurvaLite.Core;
using CurvaLite.Drawings;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The page of a placed table in the Properties panel.</summary>
public sealed class TablePageTests : TablesTest
{
    private static Guid PlaceOne()
    {
        InPanel(p => p.New());
        PlacedTable[] before = Placed();
        OnRhino.Do(() =>
        {
            Table table = Models.For(Doc).Tables.All.Single();
            TableBlocks.Add(Doc, Models.For(Doc).Tables.Content(Models.For(Doc).Core, table.Id), table.Id, 100, new Point3d(0, 10, 0),
                Rhino.DocObjects.ActiveSpace.ModelSpace, Guid.Empty);
        });
        return Placed().Single(p => before.All(b => b.Block.Id != p.Block.Id)).Block.Id;
    }

    private static void OnPage(Guid block, Action<TablePage> use) => OnRhino.Do(() =>
    {
        TablePage page = new();
        page.Use(Doc, block);
        use(page);
    });

    [Test]
    public void ThePageChangesTheTableInOneStepAndTheDrawingFollowsAtOnce()
    {
        ThreeDoors();
        Guid block = PlaceOne();
        OnPage(block, p =>
        {
            Assert.That(p.Controls.Name.Text, Is.EqualTo("Table 1"));
            Assert.That(p.Controls.Style.SelectedKey, Is.EqualTo("Doors"));
            Assert.That(p.Controls.Dynamic.Checked, Is.True);
        });
        int letters = Letters(Placed().Single()).Length;
        OneAction(() => OnPage(block, p => p.Rename("Doors of the plan")));
        Assert.That(Tables().Single().Settings.Name, Is.EqualTo("Doors of the plan"), "the table of the Tables panel is the same");
        OneAction(() => OnPage(block, p => p.Controls.Style.SelectedKey = "Windows"));
        Assert.That(Tables().Single().Settings.Style, Is.EqualTo("Windows"));
        Assert.That(Letters(Placed().Single()).Length, Is.Not.EqualTo(letters), "the drawing shows the new contents at once");
        OnPage(block, p => Assert.That(p.Controls.Style.SelectedKey, Is.EqualTo("Windows")));
    }

    [Test]
    public void ThePageHasADescriptionThatIsSavedAndLeftOutWhenItIsEmpty()
    {
        ThreeDoors();
        Guid block = PlaceOne();
        OneAction(() => OnPage(block, p => p.Describe("The doors of level 1")));
        Assert.That(Tables().Single().Settings.Description, Is.EqualTo("The doors of level 1"));
        OnPage(block, p => Assert.That(p.Controls.Name.Text, Is.EqualTo("Table 1")));
        OneAction(() => OnPage(block, p => p.Describe("")));
        Assert.That(Tables().Single().Settings.Description, Is.Empty);
    }

    [Test]
    public void ATableThatIsNotDynamicKeepsTheObjectsItHas()
    {
        (_, Guid[] doors) = ThreeDoors();
        Guid block = PlaceOne();
        OneAction(() => OnPage(block, p => p.Controls.Dynamic.Checked = false));
        Assert.That(Tables().Single().Settings, Has.Property("Dynamic").False);
        Assert.That(Tables().Single().Settings.Objects, Is.EquivalentTo(doors));
        Wall(0, 5, 8, 5);
        Door(3, 5);
        InPanel(p => Assert.That(p.Showing!.Rows.Sum(r => r.Ids.Length), Is.EqualTo(3)));
    }

    [Test]
    public void TheChoicesOfTheLastTableDoNotStayForTheNextOne()
    {
        ThreeDoors();
        string first = OnRhino.Get(() => Models.For(Doc).StylesOf(ObjectKind.Table).Styles[0].Name);
        Type("_-Table _Style=Windows _Scale=50 20,0,0");
        Type("_-Table 30,0,0");
        PlacedTable[] placed = Placed();
        Assert.That(placed.Select(p => p.Scale), Is.EquivalentTo(new[] { 50.0, 100.0 }));
        Assert.That(Tables().Select(t => t.Settings.Style), Is.EquivalentTo(new[] { "Windows", first }));
        Assert.That(Tables().Select(t => t.Settings.Dynamic), Is.EqualTo(new[] { true, true }));
    }

    [Test]
    public void ThePageIsOnlyForOnePlacedTable()
    {
        ThreeDoors();
        Guid block = PlaceOne();
        OnRhino.Do(() =>
        {
            TablePage page = new();
            Assert.That(page.EnglishPageTitle, Is.EqualTo("Table"));
            Assert.That(page.PageControl, Is.SameAs(page.PageControl));
        });
        Assert.That(Exists(block));
    }
}
