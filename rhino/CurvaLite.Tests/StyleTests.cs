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

    private static WallStyle Three(string name) =>
        new(name, 2.7, [new("Left", 0.01, "finish"), new("Middle", 0.1, "core"), new("Right", 0.02, "finish")]);

    private static string[] Names() => OnRhino.Get(() => StyleStore.Of(Doc).Select(s => s.Name).ToArray());

    private static void Edit(params JsonObject[] edits) =>
        OnRhino.Do(() => Models.For(Doc).EditAsAction("Styles", edits));

    private Guid Wall(string style, double x1, double y1, double x2, double y2) => Make(
        $"_-Wall _Style {style.Replace(' ', '_')} {Text(x1)},{Text(y1)} {Text(x2)},{Text(y2)} _Enter _Enter", ObjectKind.Wall);

    private static Curve[] Lines(Guid wall) => OnRhino.Get(() => ((InstanceObject)Doc.Objects.FindId(wall)).InstanceDefinition
        .GetObjects().Select(o => o.Geometry).OfType<Curve>().ToArray());

    /// <summary>Use the window as the command does, without showing it.</summary>
    private void InWindow(Action<WallStylesDialog> use) => OnRhino.Do(() =>
    {
        DocumentModel model = Models.For(Doc);
        StyleDraft draft;
        using (PreviewConduit preview = new(Doc))
        {
            draft = new StyleDraft(model, preview);
            using WallStylesDialog dialog = new(Doc, draft);
            use(dialog);
        }
        model.EditAsAction("WallStyles", [.. draft.Edits]);
    });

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
        WallStyle thin = OnRhino.Get(() => StyleStore.Of(Doc)[1]);
        Assert.That(thin.Layers, Is.EqualTo(new StyleLayer[]
        {
            new("Studs", 0.07, "core"), new("Board", 0.0125, "finish"), new("Blocks", 0.01, "core"),
        }));
        AssertVolume(wall, 4 * 0.0925 * 2.7);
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
                if (Eto.Forms.Application.Instance.Windows.OfType<WallStylesDialog>().FirstOrDefault(w => w.Visible) is { } window)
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
        Edit(Edits.AddStyle(new WallStyle("A", 2.7, [new("Core", 0.2, "core")])));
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