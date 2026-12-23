using System.Runtime.InteropServices;
using System.Globalization;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Drawings;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>A test with a new, unsaved model in metres, worked on with Rhino's own commands.</summary>
public abstract class RhinoTest
{
    /// <summary>Volume of a 4 m wall without corners or doors, and of one door's opening.</summary>
    protected const double FourMetreWall = 4 * 0.3 * 2.7;

    protected const double DoorOpening = 0.7 * 2 * 0.3;

    /// <summary>The sizes that the tests calculate with, and a leaf that is half open, whatever new objects start with.</summary>
    protected const string DoorSize = "_Width=\"700 mm\" _Aperture=50%", OpeningSize = "_Height=\"2100 mm\"",
        WindowSize = "_Width=_Automatic _Height=_Automatic _Elevation=0";

    private string lastCommandText = "";

    protected static RhinoDoc Doc => RhinoDoc.ActiveDoc;

    [SetUp]
    public void StartWithNewModel()
    {
        TestWindow.Prepare();
        NewModel(UnitSystem.Meters);
    }

    protected static void NewModel(UnitSystem unit)
    {
        OnRhino.StopCommand();
        OnRhino.Do(() =>
        {
            Doc.Modified = false;
            RhinoDoc.Create(null);
        });
        OnRhino.Do(() =>
        {
            Doc.ModelUnitSystem = unit;
            Doc.ModelAbsoluteTolerance = 0.001 * RhinoMath.UnitScale(UnitSystem.Meters, unit);
        });
    }

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr key, IntPtr place);

    /// <summary>Start a command that is given too little to finish, then press Esc at its question. Esc goes only to this Rhino.</summary>
    protected void TypeThenEscape(string macro)
    {
        using ManualResetEventSlim done = new();
        RhinoApp.InvokeOnUiThread(() =>
        {
            RhinoApp.ClearCommandHistoryWindow();
            RhinoApp.RunScript(Doc.RuntimeSerialNumber, macro, true);
            done.Set();
        });
        Thread.Sleep(1500);
        Assert.That(done.IsSet, Is.False, "the command asked for more");
        IntPtr window = OnRhino.Now(RhinoApp.MainWindowHandle);
        PostMessage(window, 0x100, 0x1b, 0x00010001);
        PostMessage(window, 0x101, 0x1b, unchecked((int)0xC0010001));
        Assert.That(done.Wait(TimeSpan.FromSeconds(30)), Is.True, "Esc ended the command");
        OnRhino.WaitUntilIdle();
        History = OnRhino.Get(() => RhinoApp.CommandHistoryWindowText);
    }

    /// <summary>Type something on Rhino's command line.</summary>
    protected void Type(string macro)
    {
        lastCommandText = macro;
        OnRhino.Do(() =>
        {
            RhinoApp.ClearCommandHistoryWindow();
            RhinoApp.RunScript(Doc.RuntimeSerialNumber, macro, true);
        });
        string said = OnRhino.Get(() => RhinoApp.CommandHistoryWindowText);
        Assert.That(said, Does.Not.Contain("had a problem").And.Not.Contain("Unknown command"), macro);
        History = said;
    }

    /// <summary>What Rhino said during the last command.</summary>
    protected string History { get; private set; } = "";

    protected Guid Wall(double x1, double y1, double x2, double y2) =>
        Make($"_-Wall {Text(x1)},{Text(y1)} {Text(x2)},{Text(y2)} _Enter _Enter", ObjectKind.Wall);

    /// <summary>A door at a point near a wall, opening towards a higher y.</summary>
    protected Guid Door(double x, double y) =>
        Make($"_-Door {DoorSize} {Text(x)},{Text(y)} {Text(x)},{Text(y + 1)} _Enter", ObjectKind.Door);

    /// <summary>An opening at a point near a wall.</summary>
    protected Guid Opening(double x, double y) => Make($"_-Opening {OpeningSize} {Text(x)},{Text(y)} _Enter", ObjectKind.Opening);

    private protected Guid Make(string macro, ObjectKind kind)
    {
        Guid[] before = Ids(kind);
        Type(macro);
        Guid[] made = [.. Ids(kind).Except(before)];
        Assert.That(made, Has.Length.EqualTo(1), $"{macro}\n{History}");
        AssertRight();
        return made[0];
    }

    private protected static Guid[] Ids(ObjectKind kind) =>
        OnRhino.Get(() => Blocks().Where(b => ObjectRecord.Read(b)?.Kind == kind).Select(b => b.Id).ToArray());

    protected void Select(params Guid[] ids) => OnRhino.Do(() =>
    {
        Doc.Objects.UnselectAll();
        foreach (Guid id in ids)
        {
            Doc.Objects.Select(id, true, false);
            Assert.That(Doc.Objects.FindId(id).IsSelected(false), Is.GreaterThan(0), "select");
        }
    });

    protected static double Volume(Guid id) => OnRhino.Get(() => Doc.Objects.FindId(id) is not InstanceObject block ? 0
        : block.InstanceDefinition.GetObjects().Sum(o => o.Geometry is Brep brep ? VolumeMassProperties.Compute(brep).Volume : 0));

    protected static BoundingBox Box(Guid id) => OnRhino.Get(() => Doc.Objects.FindId(id).Geometry.GetBoundingBox(true));

    protected static bool Exists(Guid id) => OnRhino.Get(() => Doc.Objects.FindId(id) is { IsDeleted: false });

    private protected static ObjectRecord Record(Guid id) => OnRhino.Get(() => ObjectRecord.Read(Doc.Objects.FindId(id))!);

    protected static JsonNode? Setting(Guid id, string key) => Record(id).Settings()[key];

    protected static Guid? Host(Guid id) => Record(id).Host();

    protected static Guid? CurtainHost(Guid id) => Record(id).CurtainHost();

    protected static void AssertBox(Guid id, Point3d min, Point3d max, double within = 1e-5)
    {
        BoundingBox box = Box(id);
        Assert.That(box.Min.DistanceTo(min), Is.LessThan(within), $"from {box.Min}, not {min}");
        Assert.That(box.Max.DistanceTo(max), Is.LessThan(within), $"to {box.Max}, not {max}");
    }

    protected static void AssertVolume(Guid id, double volume) => Assert.That(Volume(id), Is.EqualTo(volume).Within(1e-5));

    /// <summary>
    /// Do something, and check that one undo takes all of it back and one redo brings all of it again.
    /// </summary>
    protected void OneAction(Action action)
    {
        string before = State();
        action();
        string text = lastCommandText;
        AssertRight();
        string after = State();
        Assert.That(after, Is.Not.EqualTo(before), $"{text} changed nothing\n{History}");
        Type("_Undo");
        AssertRight();
        Assert.That(State(), Is.EqualTo(before), $"after undoing {text}");
        Type("_Redo");
        AssertRight();
        Assert.That(State(), Is.EqualTo(after), $"after redoing {text}");
    }

    /// <summary>Everything in the document that walls and doors are made of.</summary>
    protected static string State() => State(true);

    /// <summary>The same without the records, so only what is seen.</summary>
    protected static string Shapes() => State(false);

    private static string State(bool withRecords) => OnRhino.Get(() =>
    {
        IEnumerable<string> blocks = Blocks().Select(b =>
            $"{b.Id} {b.InstanceDefinition.Name} {Text(b.InstanceXform)} {b.Attributes.LayerIndex} {(withRecords ? ObjectRecord.Read(b)?.Text ?? DrawingRecord.Read(b)?.Text : "")}");
        IEnumerable<string> others = All().Where(o => o is not InstanceObject).Select(o => $"{o.Id} {o.ObjectType}");
        IEnumerable<string> definitions = Doc.InstanceDefinitions.Where(d => !d.IsDeleted).Select(d => d.Name);
        IEnumerable<string> layers = Doc.Layers.Where(l => !l.IsDeleted)
            .Select(l => $"{l.Index} {l.FullPath} {l.Color.ToArgb()} {l.IsVisible} {l.IsLocked}");
        IEnumerable<string> texts = new[] { "WallStyles", "SlabStyles", "ColumnStyles", "BeamStyles", "WindowStyles", "StairStyles", "RailingStyles", "CurtainWallStyles", "SpaceStyles", "TagStyles", "TableStyles", "RoofStyles", "DoorStyles", "OpeningStyles", "GuideStyles", "FurnitureStyles", "ElementStyles", "AnnotationStyles", "Tables", "Levels" }.Select(e => Doc.Strings.GetValue("CurvaLite", e) ?? "");
        return string.Join("\n", blocks.Concat(others).Order().Concat(definitions.Order()).Concat(layers.Order()).Concat(texts));
    });

    /// <summary>
    /// Check what must hold after every action: the blocks, their records and the core say the same, every
    /// solid is good, and no block definition is left over.
    /// </summary>
    protected static void AssertRight() => OnRhino.Do(() =>
    {
        DocumentModel? model = Models.Find(Doc);
        InstanceObject[] blocks = [.. Blocks().Where(b => ObjectRecord.Read(b) is not null)];
        if (model is null)
        {
            Assert.That(blocks, Is.Empty);
            return;
        }
        Assert.That(model.Objects.Keys, Is.EquivalentTo(blocks.Select(b => b.Id)), "objects");
        foreach (InstanceObject block in blocks)
        {
            Tracked known = model.Get(block.Id)!;
            Assert.That(ObjectRecord.ReadUnit(block), Is.Not.Null, "the unit of the record");
            Assert.That(model.Units.SamePlace(block.InstanceXform, model.Units.Place(known.Frame)), Is.True, "place");
            foreach (RhinoObject part in block.InstanceDefinition.GetObjects())
            {
                if (known.Kind == ObjectKind.Opening)
                {
                    Assert.That(part.Geometry, Is.InstanceOf<Curve>().With.Property("IsClosed").True);
                }
                else if (known.Kind is ObjectKind.Section or ObjectKind.Guide)
                {
                    Assert.That(part.Geometry, Is.InstanceOf<Curve>().Or.InstanceOf<Hatch>().Or.InstanceOf<InstanceReferenceGeometry>());
                }
                else if (known.Kind == ObjectKind.Space)
                {
                    Assert.That(part.Geometry, Is.InstanceOf<Curve>().Or.InstanceOf<Hatch>());
                }
                else if (known.Kind == ObjectKind.Tag)
                {
                    Assert.That(part.Geometry, part.Attributes.Name == "Place" ? Is.InstanceOf<Rhino.Geometry.Point>() : Is.InstanceOf<Curve>().Or.InstanceOf<Hatch>());
                }
                else if (known.GhKey is null && known.Kind is ObjectKind.Furniture or ObjectKind.Element or ObjectKind.Annotation)
                {
                    // The block of the file, its marker when it has none, or its outline when the file lost it.
                    Assert.That(part.Geometry, Is.InstanceOf<InstanceReferenceGeometry>().Or.InstanceOf<Rhino.Geometry.Point>().Or.InstanceOf<Curve>());
                }
                else if (known.Kind == ObjectKind.Wall && part.Attributes.Name == "Layer")
                {
                    Assert.That(part.Geometry, Is.InstanceOf<Curve>().With.Property("IsClosed").False);
                }
                else if (known.Kind == ObjectKind.Wall && part.Attributes.Name == "Line")
                {
                    // Only a wall inside another has no solid, and then its line is all it has.
                    Assert.That(block.InstanceDefinition.GetObjects(), Has.Length.EqualTo(1), "only a line");
                    BoundingBox line = block.Geometry.GetBoundingBox(true);
                    Assert.That(blocks.Any(b => b.Id != block.Id && model.Get(b.Id)!.Kind == ObjectKind.Wall
                        && b.Geometry.GetBoundingBox(true).Contains(line)), Is.True, "inside another wall");
                }
                else if (known.Kind == ObjectKind.Roof && part.Attributes.Name == "Layer")
                {
                    Assert.That(part.Geometry, Is.InstanceOf<Curve>());
                }
                else if (known.Kind == ObjectKind.Slab && part.Attributes.Name == "Layer")
                {
                    Assert.That(part.Geometry, Is.InstanceOf<Curve>().With.Property("IsClosed").True);
                }
                else if (known.GhKey is not null)
                {
                    // What a Grasshopper definition made: solids, meshes and curves.
                    Assert.That(part.Geometry, Is.InstanceOf<Brep>().Or.InstanceOf<Mesh>().Or.InstanceOf<Curve>());
                }
                else
                {
                    Assert.That(part.Geometry, Is.InstanceOf<Brep>().With.Property("IsSolid").True.Or.InstanceOf<InstanceReferenceGeometry>(), () => $"{known.Kind} {part.Attributes.Name}, after:\n{RhinoApp.CommandHistoryWindowText}");
                }
                int own = LayerInStyle(known, part.Attributes.Name);
                Assert.That(part.Attributes.LayerIndex, Is.EqualTo(own < 0 ? block.Attributes.LayerIndex : own), "layer of the parts");
                Assert.That(known.Layer, Is.EqualTo(block.Attributes.LayerIndex), "the layer of the block, from its parts");
            }
        }
        AssertSameAsNew(model, blocks);
        string[] used = [.. blocks.Concat(Blocks().Where(b => DrawingRecord.Read(b) is not null || PlacedTable.Of(b) is not null)).Select(b => b.InstanceDefinition.Name).Distinct()];
        string[] kept = [.. Doc.InstanceDefinitions.Where(Definitions.IsOurs).Select(d => d.Name)];
        Assert.That(kept, Is.EquivalentTo(used), "block definitions");
    });

    /// <summary>The layer that the style of an object gives to one of its parts, or -1 when it is the one of the object.</summary>
    private static int LayerInStyle(Tracked known, string part)
    {
        string? name = known.Record.Settings()["style"]?.GetValue<string>();
        // Doors have no styles yet, so there is no list of them.
        if (name is null || known.Kind is ObjectKind.Door or ObjectKind.Opening || StyleStore.AllOf(Doc, known.Kind).SingleOrDefault(s => s.Name == name) is not { } style)
        {
            return -1;
        }
        Choice? Of(string attribute) => style.Looks(part).GetValueOrDefault(attribute) is { From: not "by_parent" } own ? own : style.Looks("").GetValueOrDefault(attribute);
        string? path = Of("visible")?.From == "hidden" ? PartLooks.HiddenLayer : Of("layer")?.Text;
        return path is null ? -1 : Doc.Layers.FindByFullPath(path, -2);
    }

    /// <summary>The blocks are exactly those that a core with only the saved records would make.</summary>
    private static void AssertSameAsNew(DocumentModel model, InstanceObject[] blocks)
    {
        // A second model of this document reads it as when the file is opened.
        using DocumentModel read = new(Doc);
        Assert.That(read.Changes.Any, Is.False, "the blocks are not where their records say");
        static string[] Styles(DocumentModel m) => [.. m.AllStyles.Select(s => CurvaLite.Core.Edits.Json(s.Styles.Cast<object>().ToArray()).ToJsonString())];
        Assert.That(Styles(read), Is.EqualTo(Styles(model)), "the styles");
        foreach (InstanceObject block in blocks)
        {
            Assert.That(read.Get(block.Id)!.Record, Is.EqualTo(model.Get(block.Id)!.Record), "the saved record");
        }
        CurvaLite.Core.Changes all = read.Core.Shapes(blocks.Select(b => b.Id));
        CurvaLite.Core.Changes now = model.Core.Shapes(blocks.Select(b => b.Id));
        Dictionary<Guid, string> solids = all.Walls.ToDictionary(w => w.Record.GetProperty("id").GetGuid(), w => w.Solid.GetRawText());
        Definitions definitions = new(Doc);
        foreach (CurvaLite.Core.ChangedWall wall in now.Walls)
        {
            if (wall.Grasshopper is not null)
            {
                continue;
            }
            Guid id = wall.Record.GetProperty("id").GetGuid();
            Assert.That(wall.Solid.GetRawText(), Is.EqualTo(solids[id]), "the core's solid");
            InstanceObject block = blocks.First(b => b.Id == id);
            string name = definitions.Name(BlockWriter.ShapeOf(wall), block.Attributes.LayerIndex);
            Assert.That(block.InstanceDefinition.Name, Is.EqualTo(name), "shape");
        }
        foreach (CurvaLite.Core.ChangedDoor door in all.Doors)
        {
            if (door.Grasshopper is not null)
            {
                // As for columns and beams below.
                continue;
            }
            InstanceObject block = blocks.First(b => b.Id == door.Record.GetProperty("id").GetGuid());
            string name = definitions.Name(BlockWriter.ShapeOf(door), block.Attributes.LayerIndex);
            Assert.That(block.InstanceDefinition.Name, Is.EqualTo(name), "door");
        }
        foreach (CurvaLite.Core.ChangedSlab slab in all.Slabs)
        {
            InstanceObject block = blocks.First(b => b.Id == slab.Record.GetProperty("id").GetGuid());
            string name = definitions.Name(BlockWriter.ShapeOf(slab), block.Attributes.LayerIndex);
            Assert.That(block.InstanceDefinition.Name, Is.EqualTo(name), "slab");
        }
        foreach (CurvaLite.Core.ChangedMember member in all.Members)
        {
            if (member.Grasshopper is not null)
            {
                // Its name holds the key of the run; the tests of Grasshopper styles look at that.
                continue;
            }
            InstanceObject block = blocks.First(b => b.Id == member.Record.GetProperty("id").GetGuid());
            string name = definitions.Name(BlockWriter.ShapeOf(member), block.Attributes.LayerIndex);
            Assert.That(block.InstanceDefinition.Name, Is.EqualTo(name), "column or beam");
        }
        foreach (CurvaLite.Core.ChangedStair stair in all.Stairs)
        {
            InstanceObject block = blocks.First(b => b.Id == stair.Record.GetProperty("id").GetGuid());
            string name = definitions.Name(BlockWriter.ShapeOf(stair), block.Attributes.LayerIndex);
            Assert.That(block.InstanceDefinition.Name, Is.EqualTo(name), "stair");
        }
        foreach (CurvaLite.Core.ChangedRailing railing in all.Railings)
        {
            if (railing.Grasshopper is not null)
            {
                continue;
            }
            InstanceObject block = blocks.First(b => b.Id == railing.Record.GetProperty("id").GetGuid());
            string name = definitions.Name(BlockWriter.ShapeOf(railing), block.Attributes.LayerIndex);
            Assert.That(block.InstanceDefinition.Name, Is.EqualTo(name), "railing");
        }
        foreach (CurvaLite.Core.ChangedCurtainWall wall in all.CurtainWalls)
        {
            if (wall.Grasshopper is not null)
            {
                continue;
            }
            InstanceObject block = blocks.First(b => b.Id == wall.Record.GetProperty("id").GetGuid());
            string name = definitions.Name(BlockWriter.ShapeOf(wall), block.Attributes.LayerIndex);
            Assert.That(block.InstanceDefinition.Name, Is.EqualTo(name), "curtain wall");
        }
        foreach (CurvaLite.Core.ChangedSpace space in all.Spaces)
        {
            InstanceObject block = blocks.First(b => b.Id == space.Record.GetProperty("id").GetGuid());
            string name = definitions.Name(BlockWriter.ShapeOf(space), block.Attributes.LayerIndex);
            Assert.That(block.InstanceDefinition.Name, Is.EqualTo(name), "space");
        }
        foreach (CurvaLite.Core.ChangedTag tag in all.Tags)
        {
            InstanceObject block = blocks.First(b => b.Id == tag.Record.GetProperty("id").GetGuid());
            string name = definitions.Name(BlockWriter.ShapeOf(tag), block.Attributes.LayerIndex);
            Assert.That(block.InstanceDefinition.Name, Is.EqualTo(name), "tag");
        }
        foreach (CurvaLite.Core.ChangedSection line in all.Sections)
        {
            InstanceObject block = blocks.First(b => b.Id == line.Record.GetProperty("id").GetGuid());
            Shape shape = new(ObjectKind.Section, [], line.Handles.Length / line.Scale, line.Scale) { Lines = line.Lines, Texts = line.Texts, Blocks = line.Blocks };
            Assert.That(block.InstanceDefinition.Name, Is.EqualTo(definitions.Name(shape, block.Attributes.LayerIndex)), "section line");
        }
    }

    private static IEnumerable<RhinoObject> All() => Doc.Objects.GetObjectList(new ObjectEnumeratorSettings
    {
        HiddenObjects = true,
        LockedObjects = true,
    });

    private static IEnumerable<InstanceObject> Blocks() => All().OfType<InstanceObject>();

    protected static string Text(double v) => v.ToString("R", CultureInfo.InvariantCulture);

    private static string Text(Transform t) =>
        string.Join(" ", t.ToFloatArray(true).Select(v => Math.Round(v, 5).ToString("0.#####", CultureInfo.InvariantCulture)));
}