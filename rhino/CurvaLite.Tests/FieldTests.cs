using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>Own fields, as docs/behaviour/32-own-fields.md says: in the file, in styles and on objects, and where they show.</summary>
public sealed class FieldTests : TagsTest
{
    private const string Rating = "Fire rating";

    private static FieldDefinition TextField(string name, params string[] objects) => new(name, "General", "text", "", objects, []);

    private static FieldAnswer Answer() => OnRhino.Get(() => Models.For(Doc).Core.Fields(null, "", 1));

    /// <summary>Make a wall style that has the field "Fire rating" with the value EI30, and walls of it.</summary>
    private Guid[] RatedWalls(int count = 2)
    {
        InWindow(ObjectKind.Wall, draft => new StylesDialog(Doc, draft), (window, _) =>
        {
            window.New();
            window.Select("New style");
            Assert.That(window.FieldList!.Add(TextField(Rating, "wall")), Is.Null);
            Assert.That(window.FieldList.Type(Rating, "EI30"), Is.Null);
            Assert.That(window.Message, Is.Empty);
        });
        return [.. Enumerable.Range(0, count).Select(i => Make($"_-Wall _Style New_style 0,{(3 * i)} 4,{(3 * i)} _Enter _Enter", ObjectKind.Wall))];
    }

    private static string Shown(Guid id, string name = Rating) => OnRhino.Get(() =>
    {
        FieldsPage page = new();
        page.Show(Doc, [id]);
        return page.Values.GetValueOrDefault(name, "(no field)");
    });

    private static string? TypeValue(Guid[] ids, string text, string name = Rating) => OnRhino.Get(() =>
    {
        FieldsPage page = new();
        page.Show(Doc, ids);
        return page.Type(name, text);
    });

    [Test]
    public void TheFieldsOfTheFileAreMadeFilteredAndRemovedInTheirWindow()
    {
        string asked = "";
        OnRhino.Do(() =>
        {
            using FieldsWindow window = new(Models.For(Doc));
            FieldEditor list = window.Editor;
            list.Ask = text => (asked = text) != "";
            Assert.That(list.Add(TextField("Supplier")), Is.Null);
            Assert.That(list.Add(TextField("Lock", "door")), Is.Null);
            Assert.That(list.Add(TextField("supplier")), Does.Contain("already exists"), "a name is taken ignoring capitals");
            Assert.That(list.Add(TextField("Name")), Does.Contain("already a property"));
            Assert.That(list.Items.Select(i => i.Name), Is.EqualTo(new[] { "Supplier", "Lock" }));
            list.FilterKind("wall");
            Assert.That(list.Items.Select(i => i.Name), Is.EqualTo(new[] { "Supplier" }), "the lock is for doors");
            list.FilterKind("door");
            Assert.That(list.Items, Has.Count.EqualTo(2));
            list.FilterKind("");
            Assert.That(list.Change("Lock", TextField("Lock", "door", "window")), Is.Null);
            Assert.That(Answer().Document.Single(f => f.Name == "Lock").Objects, Is.EqualTo(new[] { "door", "window" }));
        });
        Guid wall = Wall(0, 0, 4, 0);
        Assert.That(TypeValue([wall], "Acme", "Supplier"), Is.Null);
        Assert.That(Shown(wall, "Supplier"), Is.EqualTo("Acme"));
        OnRhino.Do(() =>
        {
            using FieldsWindow window = new(Models.For(Doc));
            window.Editor.Ask = text => (asked = text) != "";
            Assert.That(window.Editor.Remove("Supplier"), Is.Null);
            Assert.That(asked, Does.Contain("1 object has"), "the question says how many lose a value");
            Assert.That(Answer().Document.Select(f => f.Name), Is.EqualTo(new[] { "Lock" }));
        });
        Assert.That(Shown(wall, "Supplier"), Is.EqualTo("(no field)"));
        OneAction(() => Type("_Undo"));
        Assert.That(Shown(wall, "Supplier"), Is.EqualTo("Acme"), "one undo brings the field and its value back");
    }

    [Test]
    public void AStyleHasAValueAndOneObjectCanHaveAnotherOfItsOwn()
    {
        Guid[] walls = RatedWalls();
        Assert.That(Shown(walls[0]), Is.EqualTo("EI30"));
        Assert.That(Shown(walls[1]), Is.EqualTo("EI30"));
        Assert.That(TypeValue([walls[0]], "EI60"), Is.Null);
        Assert.That(Shown(walls[0]), Is.EqualTo("EI60"), "the object's own value goes first");
        Assert.That(Shown(walls[1]), Is.EqualTo("EI30"));
        Assert.That(TypeValue([walls[0]], ""), Is.Null);
        Assert.That(Shown(walls[0]), Is.EqualTo("EI30"), "emptying it gives the style's value back");
    }

    [Test]
    public void SeveralObjectsShowVariesAndTypingChangesAllOfThem()
    {
        Guid[] walls = RatedWalls();
        TypeValue([walls[0]], "EI60");
        OnRhino.Do(() =>
        {
            FieldsPage page = new();
            page.Show(Doc, walls);
            Assert.That(page.Values[Rating], Is.Empty, "different values show as varies");
        });
        Assert.That(TypeValue(walls, "EI90"), Is.Null);
        Assert.That(walls.Select(w => Shown(w)), Is.All.EqualTo("EI90"));
    }

    [Test]
    public void TagsShowTheValueOfTheObjectOrOfItsStyleAndFollowChanges()
    {
        Guid[] walls = RatedWalls();
        Guid tag = Tag(walls[1]);
        SetTag(tag, "text", "%<element.parameters[\"Fire rating\"]>% / %<element.style.parameters[\"Fire rating\"]>%");
        Assert.That(Words(tag), Is.EqualTo(new[] { "EI30 / EI30" }));
        TypeValue([walls[1]], "EI60");
        Assert.That(Words(tag), Is.EqualTo(new[] { "EI60 / EI30" }), "the tag follows at once");
    }

    [Test]
    public void ATypedValueInATableRowBecomesTheObjectsOwnValue()
    {
        Guid[] walls = RatedWalls();
        OnRhino.Do(() => Models.For(Doc).EditAsAction("Typed in a table", TableTyping.Edits(Models.For(Doc), walls, $"parameters[\"{Rating}\"]", "EI120")));
        Assert.That(walls.Select(w => Shown(w)), Is.All.EqualTo("EI120"));
    }

    [Test]
    public void ACopyKeepsTheValuesOfTheObject()
    {
        Guid[] walls = RatedWalls(1);
        TypeValue(walls, "EI60");
        Select(walls);
        OneAction(() => Type("_Copy 0,0 0,5 _Enter"));
        Guid copy = Ids(ObjectKind.Wall).Except(walls).Single();
        Assert.That(Shown(copy), Is.EqualTo("EI60"));
    }

    [Test]
    public void FieldsAreKeptInTheRecordsWithTheNewerVersion()
    {
        Guid[] walls = RatedWalls();
        TypeValue([walls[0]], "EI60");
        Assert.That(Record(walls[0]).Text, Does.Contain("EI60"));
        Assert.That(Record(walls[0]).Text, Does.Contain("\"version\":7"));
        Assert.That(Record(walls[1]).Text, Does.Contain("\"version\":7"), "the style has fields");
    }

    [Test]
    public void TheCommandListsAndMakesFieldsOnTheCommandLine()
    {
        Type("-Fields _Add Colour _Text _Enter _Enter _Enter");
        Assert.That(Answer().Document.Select(f => f.Name), Does.Contain("Colour"));
        Type("-Fields _List _Enter");
        Assert.That(History, Does.Contain("Colour (text, General) on all objects"));
        Type("-Fields _Remove Colour _Enter");
        Assert.That(Answer().Document.Select(f => f.Name), Does.Not.Contain("Colour"));
    }

    [Test]
    public void TheValueCodesOfTextsAndColumnsKnowFields()
    {
        OnRhino.Do(() =>
        {
            Assert.That(ValueCodes.IsKnown("parameters[\"Fire rating\"]"));
            Assert.That(ValueCodes.IsKnown("style.parameters[\"Fire rating\"]"));
            Assert.That(ValueCodes.IsKnown("parameters[]"), Is.False);
            JsonNode unused = new JsonObject();
            Assert.That(unused, Is.Not.Null);
        });
    }

    private static void AddField(FieldDefinition field) => OnRhino.Do(() =>
    {
        using FieldsWindow window = new(Models.For(Doc));
        Assert.That(window.Editor.Add(field), Is.Null);
    });

    [Test]
    public void ASpaceLabelShowsAFieldOfTheFileAndTheOwnValueOfTheSpace()
    {
        AddField(new FieldDefinition("Finish", "General", "text", "", ["space"], []));
        OnRhino.Do(() => Models.For(Doc).EditAsAction("Starting value", [FieldEdits.TypeDocumentValue("Finish", "Oak", 1)]));
        Walls(0, 0, 6, 4);
        Guid space = Space(3, 2, "_Style=Room");
        Edit(Edits.ChangeStyle(Room, StyleNamed(Room) with { Text = "F=%<parameters[\"Finish\"]>%" }, ObjectKind.Space));
        Assert.That(Label(space), Is.EqualTo(new[] { "F=Oak" }), "the value of the file");
        Assert.That(TypeValue([space], "Pine", "Finish"), Is.Null);
        Assert.That(Label(space), Is.EqualTo(new[] { "F=Pine" }), "the own value goes first, and the label follows");
    }

    [Test]
    public void ATagFollowsTheLayerOfItsObjectForAFieldLimitedToLayers()
    {
        OnRhino.Do(() => Doc.Layers.Add("Fire", System.Drawing.Color.Red));
        AddField(new FieldDefinition(Rating, "General", "text", "", ["wall"], ["Fire"]));
        Guid wall = Make("_-Wall 0,0 4,0 _Enter _Enter", ObjectKind.Wall);
        OnRhino.Do(() => Models.For(Doc).EditAsAction("Starting value", [FieldEdits.TypeDocumentValue(Rating, "EI90", 1)]));
        Guid tag = Tag(wall);
        SetTag(tag, "text", "[%<element.parameters[\"Fire rating\"]>%]");
        Assert.That(Words(tag), Is.EqualTo(new[] { "[]" }));
        Select(wall);
        OneAction(() => Type("_-ChangeLayer Fire"));
        Assert.That(Words(tag), Is.EqualTo(new[] { "[EI90]" }));
    }

    [Test]
    public void APlainRhinoObjectHasValuesOfTheFileFieldsThatUndoTakesBack()
    {
        AddField(TextField("Supplier"));
        Guid line = OnRhino.Get(() => Doc.Objects.AddLine(new Rhino.Geometry.Point3d(0, 0, 0), new Rhino.Geometry.Point3d(3, 0, 0)));
        Assert.That(Shown(line, "Supplier"), Is.EqualTo(""));
        Assert.That(TypeValue([line], "Acme", "Supplier"), Is.Null);
        Assert.That(Shown(line, "Supplier"), Is.EqualTo("Acme"));
        Assert.That(OnRhino.Get(() => PlainValues.Read(Doc.Objects.FindId(line)).ToJsonString()), Does.Contain("Acme"));
        Type("_Undo");
        Assert.That(Shown(line, "Supplier"), Is.EqualTo(""));
    }

    [Test]
    public void AnObjectKeepsTheDefinitionsOfItsFieldsToTakeThemToAnotherFile()
    {
        AddField(TextField("Supplier"));
        Guid wall = Make("_-Wall 0,0 4,0 _Enter _Enter", ObjectKind.Wall);
        Assert.That(TypeValue([wall], "Acme", "Supplier"), Is.Null);
        string carried = OnRhino.Get(() => FieldCarry.Source([Doc.Objects.FindId(wall)]).ToJsonString());
        Assert.That(carried, Does.Contain("Supplier").And.Contain("text"));
        Assert.That(FieldEditor.RemoveQuestion("Supplier", 2, 1), Does.Contain("2 objects and 1 style have a value of it"));
        Assert.That(FieldEditor.RemoveQuestion("Supplier", 1, 0), Does.Contain("1 object has"));
    }
}
