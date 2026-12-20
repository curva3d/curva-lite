using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>The export to IFC, as docs/behaviour/33-export.md says: the first part, with walls, doors and windows.</summary>
public sealed class IfcExportTests : TablesTest
{
    private static string NewPath() => Path.Combine(Path.GetTempPath(), $"curvalite-{Guid.NewGuid():N}.ifc");

    [Test]
    public void TheCommandsAreThere()
    {
        foreach (string name in new[] { "ExportToIFC", "ExportSelectedToIFC", "IfcExportOptions" })
        {
            Assert.That(OnRhino.Get(() => Rhino.Commands.Command.LookupCommandId(name, true)), Is.Not.EqualTo(Guid.Empty), name);
        }
    }

    [Test]
    public void AFileHasTheWallsAndDoorsOfTheModelAndTheModelIsNotChanged()
    {
        Wall(0, 0, 4, 0);
        Door(1, 0);
        int before = OnRhino.Get(() => Doc.Objects.Count);
        string path = NewPath();
        try
        {
            Type($"_-ExportToIFC _Enter \"{path}\"");
            string text = System.IO.File.ReadAllText(path);
            Assert.That(text, Does.StartWith("ISO-10303-21"));
            Assert.That(text, Does.Contain("IFCWALL(").And.Contain("IFCDOOR("), History);
            Assert.That(History, Does.Contain("1 wall, 1 door and 0 windows"));
            Assert.That(OnRhino.Get(() => Doc.Objects.Count), Is.EqualTo(before));
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }

    [Test]
    public void TheOptionsAreKeptWithTheFileAndStopTheAskingWhenTicked()
    {
        Wall(0, 0, 4, 0);
        Type("_-IfcExportOptions _ProjectName Villa _AlwaysUseTheseSettings _Enter");
        Assert.That(OnRhino.Get(() => (CurvaLite.Commands.IfcChoices.Of(Doc).Project, CurvaLite.Commands.IfcChoices.Of(Doc).Always)), Is.EqualTo(("Villa", true)), History);
        string path = NewPath();
        try
        {
            // With the tick the command goes straight to the file.
            Type($"_-ExportToIFC \"{path}\"");
            Assert.That(System.IO.File.ReadAllText(path), Does.Contain("Villa"));
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }

    [Test]
    public void TheWindowOffersTheLevelsAndOnlyTheVersionOfOpo()
    {
        (string Title, int Controls) window = OnRhino.Get(() =>
        {
            using CurvaLite.UI.IfcExportWindow w = new(Doc, CurvaLite.Commands.IfcChoices.Of(Doc));
            return (w.Title, w.Content is Eto.Forms.TableLayout t ? t.Children.Count() : 0);
        });
        Assert.That(window.Title, Is.EqualTo("IFC export options"));
        Assert.That(window.Controls, Is.GreaterThan(4));
    }

    [Test]
    public void OnlyWhatIsSelectedIsWrittenByTheSelectedCommand()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Wall(0, 3, 4, 3);
        Select(wall);
        string path = NewPath();
        try
        {
            Type($"_-ExportSelectedToIFC _Enter \"{path}\"");
            Assert.That(History, Does.Contain("1 wall"));
            Assert.That(System.IO.File.ReadAllText(path).Split("IFCWALL(").Length - 1, Is.EqualTo(1));
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }
}
