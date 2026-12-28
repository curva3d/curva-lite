using NUnit.Framework;
using Rhino;

namespace CurvaLite.Tests;

/// <summary>A window with glazing bars on the leaf: it is made, its record says so, and it opens the same after saving.</summary>
internal sealed class WindowBarsTests : WindowsTest
{
    [Test]
    public void APlacedWindowWithBarsOnTheLeafIsMadeAndOpensTheSameAfterSaving()
    {
        OneAction(() => InWindow((w, draft) =>
        {
            w.Select(OneLeaf);
            w.Type("glass_thickness", "24 mm");
            w.Type("bar_rows", "1");
            w.Type("bar_columns", "1");
            w.Type("bar_width", "0.02");
            Assert.That(draft.Error, Is.Null);
        }));
        Wall(-2, 0, 2, 0);
        Guid window = Make($"_-Window _Style=One_leaf {WindowSize} _Elevation=0.9 0,0 0,1 _Enter", ObjectKind.Window);
        Assert.That(Record(window).Text, Does.Contain("\"bars_on_leaf\":true"), "the window is made with the casement that has its bars on the leaf");
        double made = Volume(window);
        Assert.That(made, Is.GreaterThan(0), "the window is a solid");
        string file = System.IO.Path.Combine(Environment.GetEnvironmentVariable("CURVALITE_TEST_FOLDER")!, "bars-window.3dm");
        Type($"_-Save {file} _Enter");
        NewModel(UnitSystem.Meters);
        OnRhino.Do(() =>
        {
            // Rhino asks about a changed model, and then waits.
            Doc.Modified = false;
            Assert.That(RhinoDoc.Open(file, out _), Is.Not.Null);
        });
        Assert.That(Record(window).Text, Does.Contain("\"bars_on_leaf\":true"));
        Assert.That(Volume(window), Is.EqualTo(made).Within(1e-6), "it opens the same after saving");
    }

    /// <summary>The core's styles go through our records on their way to the file, so a value that a record has no place for would be lost.</summary>
    [Test]
    public void AStyleKeepsWhatTheCoreAloneSets()
    {
        System.Text.Json.Nodes.JsonObject window = CurvaLite.Core.Edits.Json(StyleStore.AllOf(Doc, ObjectKind.Window)[0]).AsObject();
        window["bars_on_leaf"] = true;
        Assert.That(CurvaLite.Core.Edits.Json(System.Text.Json.JsonSerializer.Deserialize<CurvaLite.Core.WindowStyle>(window, CurvaLite.Core.CoreSession.Names)!)["bars_on_leaf"]?.GetValue<bool>(), Is.True);
        System.Text.Json.Nodes.JsonObject stair = CurvaLite.Core.Edits.Json(StyleStore.AllOf(Doc, ObjectKind.Stair)[0]).AsObject();
        stair["balanced"] = true;
        Assert.That(CurvaLite.Core.Edits.Json(System.Text.Json.JsonSerializer.Deserialize<CurvaLite.Core.StairStyle>(stair, CurvaLite.Core.CoreSession.Names)!)["balanced"]?.GetValue<bool>(), Is.True);
    }
}
