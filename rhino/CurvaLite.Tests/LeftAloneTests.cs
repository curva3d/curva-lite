using System.Reflection;
using CurvaLite.Commands;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>
/// A file of 0.1.5 with a Grasshopper style, opened as a user does. Curva Lite leaves it wholly alone: its objects and texts
/// stay as they were, its commands say why they do nothing, and what Rhino saves still has the style.
/// </summary>
public sealed class LeftAloneTests : RhinoTest
{
    private const string Why = "taken out of Curva Lite", Used = "grasshopper-wall-015.3dm", Unused = "grasshopper-style-unused-015.3dm";

    private static string Folder => System.Environment.GetEnvironmentVariable("CURVALITE_TEST_FOLDER")!;

    private static string Copy(string name, [System.Runtime.CompilerServices.CallerFilePath] string here = "")
    {
        string copy = Path.Combine(Folder, "alone-" + name);
        System.IO.File.Copy(Path.Combine(Path.GetDirectoryName(here)!, "Fixtures", name), copy, overwrite: true);
        return copy;
    }

    /// <summary>All that a file on disk holds of Curva Lite: its texts, and those on its objects.</summary>
    private static string[] Ours(string path)
    {
        using File3dm file = File3dm.Read(path);
        IEnumerable<string> texts = Enumerable.Range(0, file.Strings.Count).Select(i => $"{file.Strings.GetKey(i)} = {file.Strings.GetValue(i)}");
        IEnumerable<string> records = file.Objects.SelectMany(o => o.Attributes.GetUserStrings() is { } own
            ? own.AllKeys.Select(k => $"{o.Id} {k} = {own[k]}") : []);
        return [.. texts.Concat(records).Where(t => t.Contains("CurvaLite", StringComparison.Ordinal)).Order(StringComparer.Ordinal)];
    }

    private static string[] Solids() => OnRhino.Get(() => Blocks()
        .Select(b => $"{b.Id} {b.InstanceDefinition.Id} {b.Geometry.GetBoundingBox(true)}").Order(StringComparer.Ordinal).ToArray());

    private static List<string> Open(string path)
    {
        // Rhino does not read a file again that it has open.
        NewModel(UnitSystem.Meters);
        List<string> told = [];
        Models.Tell = told.Add;
        OnRhino.Do(() =>
        {
            Doc.Modified = false;
            Assert.That(RhinoDoc.Open(path, out _), Is.Not.Null);
        });
        OnRhino.WaitUntilIdle();
        return told;
    }

    private void Save(string path) => Type($"_-SaveAs \"{path}\" _Enter");

    [TestCase(Used)]
    [TestCase(Unused)]
    public void OpeningChangesNothingAndTellsTheUserOnce(string name)
    {
        string copy = Copy(name);
        string[] before = Ours(copy);
        List<string> told = Open(copy);
        Assert.That(told, Has.Count.EqualTo(1));
        Assert.That(told[0], Does.Contain(Why));
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False, "Rhino does not ask to save it");
        Assert.That(OnRhino.Get(() => Models.Find(Doc)), Is.Null);
        string saved = Path.Combine(Folder, "alone-saved-" + name);
        Save(saved);
        Assert.That(Ours(saved), Is.EqualTo(before));
    }

    [TestCase(Used)]
    [TestCase(Unused)]
    public void OurCommandsRefuseAndRhinosOwnWork(string name)
    {
        string copy = Copy(name);
        string[] before = Ours(copy);
        Assert.That(string.Join("\n", before), Does.Contain(RemovedStyles.Key));
        Open(copy);
        string[] solids = Solids();
        foreach (string macro in new[]
        {
            "_-Wall 0,0 4000,0 _Enter _Enter", "_-Door 1000,0 1000,1000 _Enter", "_-FloorSlab 0,0 4000,4000 _Enter", "_-WallStyles _Enter",
            "_-Levels _Enter", "_-StylesExport _Enter", "_ObjectProperties", "_-Roof 0,0 4000,4000 _Enter",
        })
        {
            Type(macro);
            Assert.That(History, Does.Contain(Why), macro);
            OnRhino.StopCommand();
        }
        Assert.That(Solids(), Is.EqualTo(solids), "nothing was made or drawn again");
        Guid moved = OnRhino.Get(() => Blocks().First().Id);
        BoundingBox place = Box(moved);
        Select(moved);
        Type("_-Move 0,0,0 500,0,0");
        Assert.That(Box(moved).Min.X, Is.EqualTo(place.Min.X + 500).Within(1e-6), "Rhino moves a block");
        Type("_Undo");
        Assert.That(Solids(), Is.EqualTo(solids), "undo");
        Select(moved);
        Type("_-Move 0,0,0 500,0,0");
        Type("_Line 0,0,0 1000,0,0");
        string saved = Path.Combine(Folder, "alone-changed-" + name);
        Save(saved);
        Assert.That(Ours(saved), Is.EqualTo(before), "the file keeps all that 0.1.5 needs");
        Assert.That(Open(saved), Has.Count.EqualTo(1), "it is refused again");
    }

    [TestCase(Used, true)]
    [TestCase(Used, false)]
    [TestCase(Unused, true)]
    [TestCase(Unused, false)]
    public void AModelThatSuchAFileIsImportedIntoStaysReadable(string name, bool hasWall)
    {
        string copy = Copy(name);
        Guid? wall = hasWall ? Wall(-30, -30, -26, -30) : null;
        Type($"_-Import \"{copy}\" _Enter");
        OnRhino.WaitUntilIdle();
        Assert.That(OnRhino.Get(() => StyleStore.HasRemoved(Doc)), Is.False, "the styles stay out");
        Assert.That(OnRhino.Get(() => Blocks().Select(ObjectRecord.Read).OfType<ObjectRecord>().Any(RemovedStyles.IsIn)), Is.False);
        Assert.That(History.Contains("they are ordinary blocks", StringComparison.Ordinal), Is.EqualTo(name == Used), History);
        AssertStillReads(name, wall);
    }

    [TestCase("_Block")]
    [TestCase("_Objects")]
    public void AModelThatSuchAFileIsInsertedIntoStaysReadable(string asWhat)
    {
        string copy = Copy(Used);
        Guid wall = Wall(-30, -30, -26, -30);
        Type($"_-Insert _File=_Yes \"{copy}\" {asWhat} _Enter 0,0,0 _Enter _Enter _Enter");
        OnRhino.StopCommand();
        OnRhino.WaitUntilIdle();
        AssertStillReads("insert-" + asWhat, wall);
    }

    private void AssertStillReads(string name, Guid? wall)
    {
        string saved = Path.Combine(Folder, $"alone-into-{wall is not null}-{name}.3dm");
        Save(saved);
        Assert.That(Open(saved), Is.Empty, "the model opens as any other");
        if (wall is { } id)
        {
            Assert.That(Volume(id), Is.EqualTo(FourMetreWall).Within(1e-6));
        }
        Make("_-Wall -30,-40 -26,-40 _Enter _Enter", ObjectKind.Wall);
    }

    [Test]
    public void EveryCommandOfOursRefusesSuchAFile()
    {
        Type[] commands = [.. typeof(ModelCommand).Assembly.GetTypes().Where(t => !t.IsAbstract && t.IsSubclassOf(typeof(Rhino.Commands.Command)))];
        Assert.That(commands, Has.Length.GreaterThan(100));
        Assert.That(commands.Where(t => !t.IsSubclassOf(typeof(ModelCommand))), Is.Empty);
        PropertyInfo anywhere = typeof(ModelCommand).GetProperty("WorksInAnyFile", BindingFlags.Instance | BindingFlags.NonPublic)!;
        IEnumerable<string> free = commands.Where(t => t.GetProperty(anywhere.Name, BindingFlags.Instance | BindingFlags.NonPublic)!.DeclaringType != typeof(ModelCommand))
            .Select(t => t.Name).Order(StringComparer.Ordinal);
        Assert.That(free, Is.EqualTo(new[] { nameof(CurvaLiteAboutCommand), nameof(CurvaLiteHelpCommand), nameof(CurvaLiteToolbarCommand) }));
    }
}
