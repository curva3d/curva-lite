using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;
using Environment = System.Environment;

namespace CurvaLite.Tests;

/// <summary>Wall styles: choosing, changing and sharing them, and the lines between their layers.</summary>
public sealed class StyleTests : RhinoTest
{
    private const string Generic = "Generic 300 mm", Outside = "Outside wall 350 mm", Partition = "Partition 100 mm";

    private static LayerStyle Three(string name) =>
        new(name, 2.7, [new("Left", 0.01, "finish"), new("Middle", 0.1, "core"), new("Right", 0.02, "finish")]);

    private static string[] Names() => OnRhino.Get(() => StyleStore.Of(Doc).Select(s => s.Name).ToArray());

    private static void Edit(params JsonObject[] edits) =>
        OnRhino.Do(() => Models.For(Doc).EditAsAction("Styles", edits));

    private Guid Wall(string style, double x1, double y1, double x2, double y2) => Make(
        $"_-Wall _Style {style.Replace(' ', '_')} {Text(x1)},{Text(y1)} {Text(x2)},{Text(y2)} _Enter _Enter", ObjectKind.Wall);

    private static Curve[] Lines(Guid wall) => OnRhino.Get(() => ((InstanceObject)Doc.Objects.FindId(wall)).InstanceDefinition
        .GetObjects().Select(o => o.Geometry).OfType<Curve>().ToArray());

    /// <summary>Use the window as the command does, without showing it.</summary>
    private void InWindow(Action<StylesDialog> use) => OnRhino.Do(() =>
    {
        DocumentModel model = Models.For(Doc);
        StyleDraft draft;
        using (PreviewConduit preview = new(Doc))
        {
            draft = new StyleDraft(model, preview);
            using StylesDialog dialog = new(Doc, draft);
            use(dialog);
        }
        model.EditAsAction("WallStyles", [.. draft.Edits]);
    });

    [Test]
    public void TheLayerWindowSaysWhichEndOfTheListIsInside() => InWindow(dialog => Assert.That(
        dialog.Children.OfType<Eto.Forms.Label>().Where(l => l.Visible).Select(l => l.Text), Does.Contain("Inside").And.Contain("Outside")));

    [Test]
    public void TheWallCommandHasTheStyles()
    {
        Guid wall = Wall(Outside, 0, 0, 4, 0);
        AssertVolume(wall, 4 * 0.35 * 2.7);
        Assert.That(Lines(wall), Has.Length.EqualTo(3));
        Assert.That(Lines(wall).Select(l => l.PointAtStart.Z), Is.All.EqualTo(2.7).Within(1e-9));
        Guid plain = Wall(0, 5, 4, 5);
        Assert.That(Lines(plain), Is.Empty);
        AssertVolume(plain, FourMetreWall);
    }

    [Test]
    public void ChoosingAStyleInThePanelChangesTheSelectedWallsInOneStep()
    {
        Guid[] walls = [Wall(0, 0, 4, 0), Wall(4, 0, 4, 3)];
        Door(1.5, 0);
        OneAction(() => Edit(Edits.Change(ObjectKind.Wall, walls, "style", Partition)));
        Assert.That(walls.Select(w => Lines(w).Length), Is.All.EqualTo(2));
        AssertVolume(walls[1], 3 * 0.1 * 2.7);
        // The automatic sizes are those of the style.
        OnRhino.Do(() =>
        {
            SettingsPage page = new(ObjectKind.Wall);
            page.Show(Doc, walls);
            Assert.That(((Eto.Forms.TextBox)page.Settings.Control("cleanup_radius")).PlaceholderText, Does.Contain("0.05"));
        });
    }

    [Test]
    public void ChangingAStyleChangesItsWallsInOneStep()
    {
        Guid a = Wall(Partition, 0, 0, 4, 0);
        Guid b = Wall(Partition, 0, 3, 4, 3);
        Guid other = Wall(0, 6, 4, 6);
        OneAction(() => Edit(Edits.ChangeStyle(Partition, Three("Thin"))));
        AssertVolume(a, 4 * 0.13 * 2.7);
        AssertVolume(b, 4 * 0.13 * 2.7);
        AssertVolume(other, FourMetreWall);
        Assert.That(Names(), Is.EqualTo(new[] { Generic, Outside, "Thin" }));
        Type("_Undo");
        AssertRight();
        Assert.That(Names(), Is.EqualTo(new[] { Generic, Outside, Partition }));
    }

    [Test]
    public void AStyleWithoutWallsIsMadeAndUndone()
    {
        OneAction(() => Edit(Edits.AddStyle(Three("A"))));
        Assert.That(Names(), Does.Contain("A"));
        Type("_Undo");
        AssertRight();
        Assert.That(Names(), Does.Not.Contain("A"));
    }

    [Test]
    public void TheListOfEveryStylesWindowHasARightClickMenuWithNewDuplicateRenameAndDelete() => InWindow(w =>
        Assert.That(w.ListMenuItems.Select(i => i.Text), Is.EqualTo(new[] { "New", "Duplicate", "Rename", "Delete" })));

    [Test]
    public void TheWindowMakesRenamesChangesAndDeletesStyles()
    {
        Guid wall = Wall(Partition, 0, 0, 4, 0);
        OneAction(() => InWindow(w =>
        {
            w.Select(Outside);
            w.Duplicate();
            Assert.That(w.Chosen!.Name, Is.EqualTo(Outside + " copy"));
            w.Select(Outside);
            w.Delete();
            w.New();
            Assert.That(w.Chosen!.Name, Is.EqualTo("New style"));
            w.Select(Partition, " Thin ");
            w.Rename();
            w.Rows[0].Thickness = "12.5 mm";
            Assert.That(w.Rows[0].Thickness, Does.StartWith(Text(0.0125)));
            w.MoveLayer(0, 1);
            w.RemoveLayer(2);
            w.AddLayer(-1);
            w.Rows[2].Kind = "Core";
            w.Rows[2].Name = "Blocks";
        }));
        Assert.That(Names(), Is.EqualTo(new[] { Generic, "Thin", Outside + " copy", "New style" }));
        LayerStyle thin = OnRhino.Get(() => StyleStore.Of(Doc)[1]);
        Assert.That(thin.Layers, Is.EqualTo(new StyleLayer[]
        {
            new("Studs", 0.07, "core"), new("Board", 0.0125, "finish"), new("Blocks", 0.01, "core"),
        }));
        AssertVolume(wall, 4 * 0.0925 * 2.7);
    }

    [Test]
    public void ALayerSaysWhereItWrapsAndStopsWrappingAgain()
    {
        Wall(Outside, 0, 0, 4, 0);
        OneAction(() => InWindow(w =>
        {
            w.Select(Outside);
            w.Rows[3].Wrap = "Both";
            Assert.That(w.Rows[3].Wrap, Is.EqualTo("Both"));
        }));
        Assert.That(OnRhino.Get(() => StyleStore.Of(Doc).First(s => s.Name == Outside).Layers[3].Wrap), Is.EqualTo("both"));
        OneAction(() => InWindow(w =>
        {
            w.Select(Outside);
            w.Rows[3].Wrap = "None";
        }));
        Assert.That(OnRhino.Get(() => StyleStore.Of(Doc).First(s => s.Name == Outside).Layers[3].Wrap), Is.Null);
    }


    [Test]
    public void ALayerHasAFunctionForInformationThatStartsAtNoneAndChangesNoShape()
    {
        Guid wall = Wall(Outside, 0, 0, 4, 0);
        double volume = Volume(wall);
        OneAction(() => InWindow(w =>
        {
            w.Select(Outside);
            Assert.That(w.Rows[2].Function, Is.EqualTo("None"));
            w.Rows[2].Function = "Insulation";
            Assert.That(w.Rows[2].Function, Is.EqualTo("Insulation"));
        }));
        Assert.That(OnRhino.Get(() => StyleStore.Of(Doc).First(s => s.Name == Outside).Layers[2].Function), Is.EqualTo("insulation"));
        Assert.That(Volume(wall), Is.EqualTo(volume).Within(1e-9));
        OneAction(() => InWindow(w =>
        {
            w.Select(Outside);
            w.Rows[2].Function = "None";
        }));
        Assert.That(OnRhino.Get(() => StyleStore.Of(Doc).First(s => s.Name == Outside).Layers[2].Function), Is.Null);
    }

    [Test]
    public void WrappingAtTheEndsAndRoundADoorKeepsTheWallTheSameSize()
    {
        Guid wall = Wall(Outside, 0, 0, 4, 0);
        Guid door = Make($"_-Door {DoorSize} 2,3 5,3 2,5 _Enter", ObjectKind.Door);
        Select(door);
        Type("_MoveObjectPoint _BaseCentre 2,0.1");
        double before = Volume(wall);
        Assert.That(before, Is.GreaterThan(0));
        OneAction(() => InWindow(w =>
        {
            w.Select(Outside);
            w.Rows[3].Wrap = "Both";
        }));
        string parts = string.Join("; ", OnRhino.Get(() => ((InstanceObject)Doc.Objects.FindId(wall)).InstanceDefinition.GetObjects().Select(o => o.Name + " " + o.Geometry.GetType().Name + " " + (o.Geometry is Brep b ? VolumeMassProperties.Compute(b)?.Volume.ToString("0.0000") : ""))));
        Assert.That(Volume(wall), Is.EqualTo(before).Within(1e-4), "the layers together fill what the wall filled: " + parts);
        int solids = OnRhino.Get(() => ((InstanceObject)Doc.Objects.FindId(wall)).InstanceDefinition.GetObjects().Count(o => o.Geometry is Brep));
        Assert.That(solids, Is.EqualTo(4), "each layer is a solid");
    }
    [Test]
    public void TheWindowRefusesWhatCannotBe()
    {
        Guid wall = Wall(Partition, 0, 0, 4, 0);
        string before = State();
        InWindow(w =>
        {
            w.Select(Partition);
            w.Delete();
            w.Select(Partition, Generic);
            w.Rename();
            Assert.That(w.Chosen!.Name, Is.EqualTo(Partition));
            w.Select(Generic, "Other");
            w.Rename();
            w.Select(Partition);
            w.Rows[0].Thickness = "nothing";
        });
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        AssertVolume(wall, 4 * 0.1 * 2.7);
    }

    [Test]
    public void TheHeightOfAStyleIsTypedInItsWindowAndItsWallsFollowInOneStep()
    {
        Guid wall = Wall(Partition, 0, 0, 4, 0);
        Assert.That(Box(wall).Max.Z, Is.EqualTo(2.7).Within(1e-5));
        OneAction(() => InWindow(w =>
        {
            w.Select(Partition);
            w.TypeHeight("3.2");
            Assert.That(w.Message, Is.Empty);
            Assert.That(w.Chosen!.Height, Is.EqualTo(3.2).Within(1e-9));
        }));
        AssertRight();
        Assert.That(Box(wall).Max.Z, Is.EqualTo(3.2).Within(1e-5));
        string before = State();
        InWindow(w =>
        {
            w.Select(Partition);
            w.TypeHeight("-1");
            w.TypeHeight("tall");
            Assert.That(w.Chosen!.Height, Is.EqualTo(3.2).Within(1e-9), "a height that cannot be used changes nothing");
        });
        Assert.That(State(), Is.EqualTo(before));
    }

    [Test]
    public void TheWindowSaysWhyTheOnlyLayerOrTheNameCannotGo() => InWindow(w =>
    {
        w.Select(Generic);
        Assert.That(w.Rows, Has.Count.EqualTo(1));
        w.RemoveLayer(0);
        Assert.That(w.Rows, Has.Count.EqualTo(1));
        Assert.That(w.Message, Does.Contain("layer"));
        w.Select(Generic, "");
        w.Rename();
        Assert.That(w.Chosen!.Name, Is.EqualTo(Generic));
        Assert.That(w.Message, Does.Contain("name"));
    });

    [TestCase(true)]
    [TestCase(false)]
    public void TheCommandOpensItsWindowAndOkOrCancelDecides(bool keep)
    {
        Guid wall = Wall(Partition, 0, 0, 4, 0);
        string before = State();
        int opened = 0;
        OnRhino.Do(() =>
        {
            Eto.Forms.UITimer timer = new() { Interval = 0.2 };
            timer.Elapsed += (_, _) =>
            {
                if (Eto.Forms.Application.Instance.Windows.OfType<StylesDialog>().FirstOrDefault(w => w.Visible) is { } window)
                {
                    timer.Stop();
                    opened++;
                    window.Select(Partition);
                    window.RemoveLayer(0);
                    window.Close(keep);
                }
            };
            timer.Start();
        });
        Type("_WallStyles");
        Assert.That(opened, Is.EqualTo(1));
        AssertRight();
        AssertVolume(wall, 4 * (keep ? 0.085 : 0.1) * 2.7);
        if (keep)
        {
            Type("_Undo");
            AssertRight();
        }
        Assert.That(State(), Is.EqualTo(before));
    }

    [Test]
    public void AScriptGetsTheListOfStyles()
    {
        Type("_-WallStyles");
        Assert.That(History, Does.Contain($"{Outside}: 0.35 m"));
    }

    [Test]
    public void ThePreviewShowsTheLayers() => OnRhino.Do(() =>
    {
        using PreviewConduit conduit = new(Doc);
        JsonObject settings = SettingField.Starting(ObjectKind.Wall);
        settings["style"] = Outside;
        conduit.Show(Edits.AddWall(Guid.NewGuid(), [0, 0], [4, 0], settings));
        Assert.That(conduit.Last!.Objects.Single().Details, Has.Length.EqualTo(3));
    });

    private static string File(string name) =>
        Path.Combine(Environment.GetEnvironmentVariable("CURVALITE_TEST_FOLDER")!, name);

    /// <summary>A file with a wall of a style of its own, and a style that no wall has.</summary>
    private Guid SaveStyled(string file)
    {
        Edit(Edits.AddStyle(Three("A")), Edits.AddStyle(Three("Not used")));
        Guid wall = Wall("A", 0, 0, 4, 0);
        Type($"_-Save {file} _Enter");
        return wall;
    }

    [Test]
    public void ASavedFileOpensWithItsStyles()
    {
        string file = File("styles.3dm");
        Guid wall = SaveStyled(file);
        string before = State();
        NewModel(UnitSystem.Meters);
        Assert.That(Names(), Is.EqualTo(new[] { Generic, Outside, Partition }));
        OnRhino.Do(() =>
        {
            Doc.Modified = false;
            RhinoDoc.Open(file, out _);
        });
        AssertRight();
        Assert.That(State(), Is.EqualTo(before));
        Assert.That(Names(), Is.EqualTo(new[] { Generic, Outside, Partition, "A", "Not used" }));
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False, "opening must not change the file");
        // Rhino's file library takes part without any plug-in: the lines are ordinary curves in the block.
        using File3dm plain = File3dm.Read(file);
        InstanceReferenceGeometry block = (InstanceReferenceGeometry)plain.Objects.FindId(wall).Geometry;
        GeometryBase[] parts =
            [.. plain.AllInstanceDefinitions.FindId(block.ParentIdefId).GetObjectIds().Select(i => plain.Objects.FindId(i).Geometry)];
        Assert.That((parts.OfType<Brep>().Count(), parts.OfType<Curve>().Count()), Is.EqualTo((1, 2)));
    }

    [Test]
    public void TheFirstLayerIsOnTheRightOfAWall()
    {
        Guid wall = Wall(Outside, 0, 0, 4, 0);
        // 10 mm of plaster, 200 of blocks, 120 of insulation and 20 of render, about the middle of the wall.
        Assert.That(LayerPlaces(wall), Is.EqualTo(new[] { -0.165, 0.035, 0.155 }).Within(1e-4));
    }

    /// <summary>
    /// Until saved version 5 the first layer was on the left. A file from then, as the package of that version writes it,
    /// with or without a list of its styles: most files have none, as it is saved when a style changes.
    /// </summary>
    [TestCase(true, TestName = "WallsOfAnOlderFileLookAsBefore")]
    [TestCase(false, TestName = "WallsOfAnOlderFileWithoutAListLookAsBefore")]
    public void OlderFile(bool hasList)
    {
        (string old, Guid wall) = SaveAsVersion5(hasList);
        if (!hasList)
        {
            // Without a list the file does not know this one.
            Edit(Edits.DeleteStyle("Unused"));
        }
        // Its walls have a starting style, so without a list it does not get one either.
        string right = hasList ? Shapes() : Shapes().Replace(OnRhino.Get(() => Doc.Strings.GetValue("CurvaLite", "WallStyles")), "", StringComparison.Ordinal);
        double[] places = LayerPlaces(wall);
        Assert.That(places, Is.EqualTo(new[] { -0.165, 0.035, 0.155 }).Within(1e-4), "render on the left");
        for (int time = 0; time < 2; time++)
        {
            NewModel(UnitSystem.Meters);
            OpenFile(old);
            AssertRight();
            Assert.That(LayerPlaces(wall), Is.EqualTo(places).Within(1e-4));
            Assert.That(Shapes(), Is.EqualTo(right));
            Assert.That(Setting(wall, "style")!.GetValue<string>(), Is.EqualTo(Outside), "it keeps its name");
            Assert.That(Names(), Is.EqualTo(hasList ? [Generic, Outside, Partition, "Unused"] : new[] { Generic, Outside, Partition }));
            Assert.That(LayersOf(Outside), Is.EqualTo(new[] { "Plaster", "Blocks", "Insulation", "Render" }));
            Assert.That(OnRhino.Get(() => Doc.Modified), Is.True, "there is something to save");
            Assert.That(Version(wall), Is.EqualTo(6));
            Type("_Undo");
            Assert.That(Shapes(), Is.EqualTo(right), "there is nothing to undo");
        }
        if (hasList)
        {
            Assert.That(LayersOf("Unused"), Is.EqualTo(new[] { "Core", "Tile" }), "a style that no wall has");
        }
        string saved = File($"layers-saved-{hasList}.3dm");
        Type($"_-Save {saved} _Enter");
        NewModel(UnitSystem.Meters);
        OpenFile(saved);
        Assert.That(LayerPlaces(wall), Is.EqualTo(places).Within(1e-4), "they are turned round once");
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False, "once saved, it is up to date");
        Select(wall);
        OneAction(() => Type("_Move 0,0 0,1"));
        Assert.That(LayerPlaces(wall), Is.EqualTo(places.Select(p => p + 1)).Within(1e-4));
    }

    [Test]
    public void WallsOfAnOlderFileComeIntoANewOneAsTheyWere()
    {
        (string old, Guid wall) = SaveAsVersion5(true);
        double[] places = LayerPlaces(wall);
        NewModel(UnitSystem.Meters);
        Guid here = Wall(Outside, 0, 9, 4, 9);
        double[] before = LayerPlaces(here);
        OneAction(() => Type($"_-Import {old} _Enter"));
        Assert.That(LayerPlaces(wall), Is.EqualTo(places).Within(1e-4));
        Assert.That(LayerPlaces(here), Is.EqualTo(before).Within(1e-9));
        Assert.That(Setting(here, "style")!.GetValue<string>(), Is.EqualTo(Outside));
        Assert.That(Setting(wall, "style")!.GetValue<string>(), Is.EqualTo(Outside), "the outside is on the left in both");
        Assert.That(Names(), Does.Not.Contain(Outside + " 2"));
        Assert.That(LayersOf(Outside), Is.EqualTo(new[] { "Plaster", "Blocks", "Insulation", "Render" }));
    }

    /// <summary>A file with a wall of the starting style as it was, and perhaps a list with a style that no wall has.</summary>
    private (string File, Guid Wall) SaveAsVersion5(bool hasList)
    {
        string old = File($"layers-old-{hasList}.3dm"), made = File($"layers-made-{hasList}.3dm");
        Edit(Edits.AddStyle(new LayerStyle("Unused", 2.7, [new("Core", 0.1, "core"), new("Tile", 0.01, "finish")])));
        Guid wall = Wall(Outside, 0, 0, 4, 0);
        Type($"_-Save {made} _Enter");
        using File3dm plain = File3dm.Read(made);
        File3dmObject item = plain.Objects.FindId(wall);
        ObjectAttributes attributes = item.Attributes.Duplicate();
        JsonObject record = JsonNode.Parse(attributes.GetUserString("CurvaLiteWall"))!.AsObject();
        TurnRound(record["style"]!);
        record["version"] = 3;
        attributes.SetUserString("CurvaLiteWall", record.ToJsonString());
        GeometryBase block = item.Geometry.Duplicate();
        Assert.That(plain.Objects.Delete(wall), Is.True);
        Assert.That(plain.Objects.AddInstanceObject((InstanceReferenceGeometry)block, attributes), Is.EqualTo(wall));
        JsonObject list = JsonNode.Parse(plain.Strings.GetValue("CurvaLite", "WallStyles"))!.AsObject();
        list["version"] = 3;
        list["styles"]!.AsArray().ToList().ForEach(s => TurnRound(s!));
        if (hasList)
        {
            plain.Strings.SetString("CurvaLite", "WallStyles", list.ToJsonString());
        }
        else
        {
            plain.Strings.Delete("CurvaLite", "WallStyles");
        }
        Assert.That(plain.Write(old, 8), Is.True);
        return (old, wall);
    }

    private static void OpenFile(string file)
    {
        OnRhino.Do(() =>
        {
            Doc.Modified = false;
            Assert.That(RhinoDoc.Open(file, out _), Is.Not.Null);
        });
        AssertRight();
    }

    private static void TurnRound(JsonNode style) =>
        style["layers"] = new JsonArray([.. style["layers"]!.AsArray().Reverse().Select(l => l!.DeepClone())]);

    private static string[] LayersOf(string style) => OnRhino.Get(() => StyleStore.Of(Doc).Single(s => s.Name == style).Layers.Select(l => l.Name).ToArray());

    private static int Version(Guid wall) => OnRhino.Get(() => ObjectRecord.Read(Doc.Objects.FindId(wall))!.Version());

    /// <summary>The heights in plan of the lines between the layers, as the block in the model has them.</summary>
    private static double[] LayerPlaces(Guid wall) => OnRhino.Get(() =>
    {
        InstanceObject block = (InstanceObject)Doc.Objects.FindId(wall);
        return block.InstanceDefinition.GetObjects().Select(o => o.Geometry).OfType<Curve>()
            .Select(c => Math.Round((block.InstanceXform * c.PointAtStart).Y, 5)).Distinct().Order().ToArray();
    });

    [TestCase(UnitSystem.Meters, TestName = "AnImportBringsItsStyle")]
    [TestCase(UnitSystem.Millimeters, TestName = "AnImportInAnotherUnitBringsItsStyle")]
    public void Imported(UnitSystem unit)
    {
        string file = File($"styled{unit}.3dm");
        Guid wall = SaveStyled(file);
        double scale = RhinoMath.UnitScale(UnitSystem.Meters, unit);
        NewModel(unit);
        OneAction(() => Type($"_-Import {file} _Enter"));
        // Only the style that came with a wall.
        Assert.That(Names(), Is.EqualTo(new[] { Generic, Outside, Partition, "A" }));
        Assert.That(Volume(wall) / Math.Pow(scale, 3), Is.EqualTo(4 * 0.13 * 2.7).Within(1e-5));

        // A file with another style of that name, and changes of its own.
        NewModel(unit);
        Edit(Edits.AddStyle(new LayerStyle("A", 2.7, [new("Core", 0.2, "core")])));
        OneAction(() => Type($"_-Import {file} _Enter"));
        Assert.That(Names(), Is.EqualTo(new[] { Generic, Outside, Partition, "A", "A 2" }));
        Assert.That(Setting(wall, "style")!.GetValue<string>(), Is.EqualTo("A 2"));
        Type("_Undo");
        AssertRight();
        Assert.That(Names(), Is.EqualTo(new[] { Generic, Outside, Partition, "A" }));
    }

    [Test]
    public void AMirroredWallHasItsLayersTheOtherWayRound()
    {
        Guid wall = Wall(Outside, 0, 1, 4, 1);
        Door(1, 1);
        double[] Places(double sign) => [.. OnRhino.Get(() =>
        {
            InstanceObject block = (InstanceObject)Doc.Objects.FindId(wall);
            return block.InstanceDefinition.GetObjects().Select(o => o.Geometry.Duplicate()).OfType<Curve>().Select(c =>
            {
                c.Transform(block.InstanceXform);
                return Math.Round(c.PointAtStart.Y * sign, 4);
            }).Distinct().Order().ToArray();
        })];
        double[] before = Places(1);
        Type("_SelAll");
        OneAction(() => Type("_Mirror _Copy=_No 0,0 4,0"));
        Assert.That(Places(-1), Is.EqualTo(before));
    }

    [Test]
    public void AWallIsStillOneObjectToSelect()
    {
        Guid wall = Wall(Outside, 0, 0, 4, 0);
        Type("_SelCrv");
        Assert.That(OnRhino.Get(() => Doc.Objects.GetSelectedObjects(false, false).Count()), Is.Zero);
        Type("_SelAll");
        Assert.That(OnRhino.Get(() => Doc.Objects.GetSelectedObjects(false, false).Select(o => o.Id).ToArray()), Is.EqualTo(new[] { wall }));
    }
}