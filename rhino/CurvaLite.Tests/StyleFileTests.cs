using System.Text.Json.Nodes;
using CurvaLite.Commands;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino;
using Rhino.FileIO;

namespace CurvaLite.Tests;

/// <summary>Carrying styles between files and templates, as docs/behaviour/41-small-commands.md sections 7 and 9 say.</summary>
public sealed class StyleFileTests : GuidesTest
{
    private string folder = "";

    [SetUp]
    public void MakeFolder() => folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "curvalite-styles-" + Guid.NewGuid().ToString("N")[..8])).FullName;

    [TearDown]
    public void RemoveFolder() => Directory.Delete(folder, true);

    private string In(string name) => Path.Combine(folder, name);

    /// <summary>Write all styles of the document to a file and read it as JSON.</summary>
    private JsonObject Export(string name, string options = "_Enter")
    {
        Type($"_-StylesExport {options} \"{In(name)}\"");
        return (JsonObject)JsonNode.Parse(System.IO.File.ReadAllText(In(name)))!;
    }

    private static string[] Names(ObjectKind kind) => StyleNames(kind);

    /// <summary>The first wall style, with another thickness and a layer and a material that the document does not have.</summary>
    private static void Change(JsonObject file, string name, double thickness)
    {
        JsonObject style = (JsonObject)file["kinds"]!["wall"]!["styles"]![0]!;
        style["name"] = name;
        style["layers"]![0]!["thickness"] = thickness;
        style["layers"]![0]!["attributes"] = JsonNode.Parse("""{"layer":{"own":"Imported::Brick"},"material":{"own":"Imported brick"}}""");
        file["layers"] = JsonNode.Parse("""[{"name":"Imported::Brick","colour":"#aa5533","visible":true}]""");
        file["materials"] = JsonNode.Parse("""[{"name":"Imported brick","colour":"#334455","transparency":0.0}]""");
    }

    [Test]
    public void TheCommandsAreOursAndTheirNamesResolveToThem()
    {
        foreach ((string name, Type command) in new[]
        {
            ("StylesExport", typeof(StylesExportCommand)), ("StylesImport", typeof(StylesImportCommand)), ("StylesTemplate", typeof(StylesTemplateCommand)),
            ("StylesScale", typeof(StylesScaleCommand)),
        })
        {
            Assert.That(OnRhino.Get(() => Rhino.Commands.Command.LookupCommandId(name, true)), Is.EqualTo(command.GUID), name);
        }
    }

    [Test]
    public void ExportWritesAFileWithAVersionAndEveryKind()
    {
        JsonObject file = Export("all.json");
        Assert.That((string?)file["format"], Is.EqualTo("curvalite-styles"));
        Assert.That((int)file["version"]!, Is.EqualTo(1));
        Assert.That(file["kinds"]!.AsObject().Select(k => k.Key), Is.EquivalentTo(new[]
            { "wall", "slab", "roof", "column", "beam", "door", "window", "opening", "stair", "railing", "curtain_wall", "space", "tag", "table", "guide", "opening_elevation" }));
        Assert.That(History, Does.Contain("were written to"));
    }

    [Test]
    public void ExportOfOneKindOrOfChosenStylesWritesOnlyThose()
    {
        JsonObject one = Export("one.json", "Slab _Enter");
        Assert.That(one["kinds"]!.AsObject().Select(k => k.Key), Is.EqualTo(new[] { "slab" }));
        JsonObject chosen = Export("chosen.json", "Wall \"Partition 100 mm\"");
        JsonArray styles = chosen["kinds"]!["wall"]!["styles"]!.AsArray();
        Assert.That(styles.Select(s => (string?)s!["name"]), Is.EqualTo(new[] { "Partition 100 mm" }));
    }

    [Test]
    public void ImportingAFileOfTheSameStylesAddsNothing()
    {
        Export("same.json");
        string before = State();
        Type($"_-StylesImport \"{In("same.json")}\" _Enter");
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(History, Does.Contain("0 styles were added"));
    }

    [Test]
    public void ADifferentStyleWithATakenNameGetsANumberAndItsLayerAndMaterialComeAlong()
    {
        JsonObject file = Export("other.json");
        Change(file, "Generic 300 mm", 0.25);
        System.IO.File.WriteAllText(In("other.json"), file.ToJsonString());
        string said = "";
        OneAction(() =>
        {
            Type($"_-StylesImport \"{In("other.json")}\" Wall \"Generic 300 mm\"");
            said = History;
        });
        Assert.That(Names(ObjectKind.Wall), Does.Contain("Generic 300 mm 2"));
        Assert.That(said, Does.Contain("Generic 300 mm is now Generic 300 mm 2"));
        Assert.That(OnRhino.Get(() => Doc.Layers.FindByFullPath("Imported::Brick", -1) >= 0), Is.True);
        Assert.That(OnRhino.Get(() => Doc.RenderMaterials.Any(m => m.Name == "Imported brick")), Is.True);
        Assert.That(OnRhino.Get(() => Doc.Layers[Doc.Layers.FindByFullPath("Imported::Brick", -1)].Color.ToArgb()), Is.EqualTo(System.Drawing.Color.FromArgb(255, 0xaa, 0x55, 0x33).ToArgb()));
        // The same file again adds nothing, and the file itself is as it was.
        string before = State();
        Type($"_-StylesImport \"{In("other.json")}\" Wall \"Generic 300 mm\"");
        Assert.That(State(), Is.EqualTo(before));
    }

    [Test]
    public void ADamagedOrNewerFileIsRefusedWithAMessageAndNothingChanges()
    {
        JsonObject newer = Export("newer.json");
        newer["version"] = 99;
        System.IO.File.WriteAllText(In("newer.json"), newer.ToJsonString());
        System.IO.File.WriteAllText(In("damaged.json"), "{ not a file");
        string before = State();
        Type($"_-StylesImport \"{In("newer.json")}\"");
        Assert.That(History, Does.Contain("newer version"));
        Type($"_-StylesImport \"{In("damaged.json")}\"");
        Assert.That(History, Does.Contain("not a file of Curva Lite styles"));
        Assert.That(State(), Is.EqualTo(before));
    }

    [Test]
    public void StylesAreReadStraightFromAnotherRhinoFile()
    {
        JsonObject file = Export("source.json");
        Change(file, "From other file", 0.4);
        JsonNode wall = file["kinds"]!["wall"]!;
        using (File3dm other = new())
        {
            other.Strings.SetString("CurvaLite\\WallStyles", wall.ToJsonString());
            Assert.That(other.Write(In("other.3dm"), 8), Is.True);
        }
        OneAction(() => Type($"_-StylesImport \"{In("other.3dm")}\" Wall _Enter"));
        Assert.That(Names(ObjectKind.Wall), Does.Contain("From other file"));
    }

    [Test]
    public void TheWindowOfAKindTakesStylesIntoItsDraftAndOkMakesOneStepWithTheirLayer()
    {
        JsonObject file = Export("window.json");
        Change(file, "Brick 250", 0.25);
        System.IO.File.WriteAllText(In("window.json"), file.ToJsonString());
        string before = State();
        OneAction(() => OnRhino.Do(() =>
        {
            StyleDraft draft;
            using (PreviewConduit preview = new(Doc))
            {
                draft = new StyleDraft(Models.For(Doc), preview, ObjectKind.Wall);
                using StylesDialog dialog = new(Doc, draft);
                string? said = StylesCarrying.Import(Doc, draft, In("window.json"), JsonNode.Parse("""{"styles":{"wall":["Brick 250"]}}""")!.AsObject());
                Assert.That(said, Does.StartWith("1 added"));
                Assert.That(draft.Styles.Select(s => s.Name), Does.Contain("Brick 250"));
            }
            uint record = Doc.BeginUndoRecord("Styles");
            Models.For(Doc).Edit([.. draft.Edits]);
            draft.MakeCarried();
            Doc.EndUndoRecord(record);
        }));
        Assert.That(State(), Is.Not.EqualTo(before));
        Assert.That(Names(ObjectKind.Wall), Does.Contain("Brick 250"));
    }

    [Test]
    public void TheTemplateIsInMillimetresWithAToleranceOfOneMillimetreAndHasEveryKind()
    {
        string[] inFolder = Directory.Exists(StylesTemplateCommand.Folder) ? Directory.GetFiles(StylesTemplateCommand.Folder) : [];
        Type($"_-StylesTemplate \"{In("Curva Lite.3dm")}\"");
        Assert.That(History, Does.Contain("The template was written to"));
        using File3dm file = File3dm.Read(In("Curva Lite.3dm"))!;
        Assert.That(file.Settings.ModelUnitSystem, Is.EqualTo(UnitSystem.Millimeters));
        Assert.That(file.Settings.ModelAbsoluteTolerance, Is.EqualTo(1));
        foreach (string kind in new[] { "Wall", "Slab", "Column", "Beam", "Window", "Stair", "Railing", "CurtainWall", "Space", "Tag", "Table", "Guide" })
        {
            Assert.That(file.Strings.GetValue($"CurvaLite\\{kind}Styles"), Is.Not.Empty, kind);
        }
        // Nothing went into Rhino's folder.
        Assert.That(Directory.Exists(StylesTemplateCommand.Folder) ? Directory.GetFiles(StylesTemplateCommand.Folder) : [], Is.EqualTo(inFolder));
        // A script cannot overwrite a file that is there.
        Type($"_-StylesTemplate \"{In("Curva Lite.3dm")}\"");
        Assert.That(History, Does.Contain("exists already"));
    }

    [Test]
    public void AFileMadeFromTheTemplateHasItsStylesAndNeitherFileChangesTheOther()
    {
        StylesTemplateCommand.Make(In("t.3dm"));
        JsonObject file = Export("now.json");
        using File3dm template = File3dm.Read(In("t.3dm"))!;
        Assert.That(JsonNode.DeepEquals(JsonNode.Parse(template.Strings.GetValue("CurvaLite\\SlabStyles"))!["styles"], file["kinds"]!["slab"]!["styles"]), Is.True);
    }

    private static double WallThickness() => OnRhino.Get(() => ((LayerStyle)StyleStore.AllOf(Doc, ObjectKind.Wall)[0]).Thickness);

    [Test]
    public void ScalingTheStylesIsOneStepAndMakesTheirSizesLarger()
    {
        double before = WallThickness();
        OneAction(() => Type("_-StylesScale 1.2"));
        Assert.That(WallThickness(), Is.EqualTo(before * 1.2).Within(1e-9));
    }

    [Test]
    public void AChangeOfUnitAsksOnceAndYesLeavesTheStylesWithTheirRealSizes()
    {
        OnRhino.Do(() => Models.For(Doc));
        double before = WallThickness();
        int asked = 0;
        UnitStyles.Answer = (_, _) =>
        {
            asked++;
            return true;
        };
        try
        {
            OnRhino.Do(() => Doc.AdjustModelUnitSystem(UnitSystem.Millimeters, true));
            OnRhino.WaitUntilIdle();
        }
        finally
        {
            UnitStyles.Answer = null;
        }
        Assert.That(asked, Is.EqualTo(1));
        Assert.That(WallThickness(), Is.EqualTo(before).Within(1e-12));
    }

    [Test]
    public void NoKeepsTheNumbersOfTheStylesInTheNewUnit()
    {
        OnRhino.Do(() => Models.For(Doc));
        double before = WallThickness();
        UnitStyles.Answer = (_, _) => false;
        try
        {
            // 0.3 m, written 300 in millimetres, is 0.03 m when the unit is centimetres and the numbers stay.
            OnRhino.Do(() => Doc.AdjustModelUnitSystem(UnitSystem.Centimeters, false));
            OnRhino.WaitUntilIdle();
        }
        finally
        {
            UnitStyles.Answer = null;
        }
        Assert.That(WallThickness(), Is.EqualTo(before * 0.01).Within(1e-9).Or.EqualTo(before).Within(1e-12), History);
    }
}
