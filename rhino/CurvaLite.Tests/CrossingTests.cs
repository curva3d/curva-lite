using System.Text.Json.Nodes;
using NUnit.Framework;
using Rhino;
using Rhino.DocObjects;
using Rhino.FileIO;

namespace CurvaLite.Tests;

/// <summary>Where walls cross, the wall that was drawn first runs through.</summary>
public sealed class CrossingTests : RhinoTest
{
    private const double CutByAWall = 3.7 * 0.3 * 2.7;

    /// <summary>
    /// Rhino gives out ids at random. When they decided, this many crossings would still all be right in one
    /// of 256 runs.
    /// </summary>
    private const int Often = 8;

    private static string File(string name) =>
        Path.Combine(System.Environment.GetEnvironmentVariable("CURVALITE_TEST_FOLDER")!, name);

    private static void Open(string file)
    {
        OnRhino.Do(() =>
        {
            Doc.Modified = false;
            Assert.That(RhinoDoc.Open(file, out _), Is.Not.Null);
        });
        AssertRight();
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False, "opening must not change the file");
    }

    /// <summary>A level wall and then an upright one across it, with the crossing at this point.</summary>
    private (Guid First, Guid Later) Crossing(double x, double y = 0) => (Wall(x - 2, y, x + 2, y), Wall(x, y - 2, x, y + 2));

    private static void AssertFirst(Guid first, Guid later)
    {
        AssertVolume(first, FourMetreWall);
        AssertVolume(later, CutByAWall);
    }

    /// <summary>The wall whose middle is here, of those that are not in <paramref name="known"/>.</summary>
    private static Guid NewWallAt(double x, double y, bool level, Guid[] known) => Ids(ObjectKind.Wall).Except(known)
        .Single(id => Math.Abs(Box(id).Center.X - x) < 1e-4 && Math.Abs(Box(id).Center.Y - y) < 1e-4
            && Box(id).Diagonal.X > Box(id).Diagonal.Y == level);

    [Test]
    public void TheWallDrawnFirstRunsThrough()
    {
        for (int i = 0; i < Often; i++)
        {
            (Guid first, Guid later) = Crossing(i * 10);
            AssertFirst(first, later);
        }
    }

    [Test]
    public void ItStaysSoAfterSavingOpeningUndoAndEditing()
    {
        (Guid First, Guid Later)[] all = [.. Enumerable.Range(0, Often).Select(i => Crossing(i * 10))];
        string file = File("crossing.3dm");
        Type($"_-Save {file} _Enter");
        string before = State();
        NewModel(UnitSystem.Meters);
        Open(file);
        Assert.That(State(), Is.EqualTo(before));
        foreach ((Guid first, Guid later) in all)
        {
            AssertFirst(first, later);
        }
        (Guid wall, Guid other) = all[0];
        // Away and back again, and then the same with undo.
        Select(wall);
        OneAction(() => Type("_Move 0,0 0,30"));
        AssertVolume(other, FourMetreWall);
        Select(wall);
        OneAction(() => Type("_Move 0,30 0,0"));
        AssertFirst(wall, other);
        Select(wall);
        OneAction(() => Type("_Delete"));
        Type("_Undo");
        AssertRight();
        AssertFirst(wall, other);
        // A wall drawn now is later than all that were in the file.
        Guid last = Wall(-1, -2, -1, 2);
        AssertVolume(wall, FourMetreWall);
        AssertVolume(last, CutByAWall);
    }

    [Test]
    public void ACopyIsLaterThanItsOriginalAndTheWallsThatWereThere()
    {
        Guid upright = Wall(50, -2, 50, 2);
        Guid level = Wall(0, 0, 10, 0);
        double whole = Volume(level);
        for (int i = 1; i <= Often; i++)
        {
            Guid[] known = Ids(ObjectKind.Wall);
            Select(upright);
            OneAction(() => Type($"_Copy 50,0 {i},0 _Enter"));
            AssertVolume(Ids(ObjectKind.Wall).Except(known).Single(), CutByAWall);
            AssertVolume(level, whole);
        }
    }

    [Test]
    public void CopiesOfWallsThatCrossLookLikeTheOriginals()
    {
        (Guid first, Guid later) = Crossing(0);
        for (int i = 1; i <= Often; i++)
        {
            Guid[] known = Ids(ObjectKind.Wall);
            Select(later, first);
            OneAction(() => Type($"_Copy 0,0 {i * 10},0 _Enter"));
            AssertFirst(NewWallAt(i * 10, 0, true, known), NewWallAt(i * 10, 0, false, known));
        }
        AssertFirst(first, later);
    }

    [Test]
    public void ImportedWallsAreLaterAndKeepTheirOwnOrder()
    {
        // Both files count their walls from the first one, so the same numbers are in both.
        string file = File("crossing-import.3dm");
        for (int i = 0; i < Often; i++)
        {
            Wall(i * 10, -2, i * 10, 2);
            Wall((i * 10) - 2, 1, (i * 10) + 2, 1);
        }
        Type($"_-Save {file} _Enter");
        NewModel(UnitSystem.Meters);
        Guid[] here = [.. Enumerable.Range(0, Often).Select(i => Wall((i * 10) - 2, -1, (i * 10) + 2, -1))];
        OneAction(() => Type($"_-Import {file} _Enter"));
        for (int i = 0; i < Often; i++)
        {
            AssertVolume(here[i], FourMetreWall);
            // The upright wall is cut by the one that was here, and cuts the one that came with it.
            AssertVolume(NewWallAt(i * 10, 0, false, here), CutByAWall);
            AssertVolume(NewWallAt(i * 10, 1, true, here), CutByAWall);
        }
    }

    [Test]
    public void AFileFromBeforeTheOrderWasSavedOpensTheSameEveryTime()
    {
        // In such files the lower id runs through. Make one by leaving the order out.
        (Guid first, Guid later) = Crossing(0);
        while (string.CompareOrdinal(first.ToString(), later.ToString()) > 0)
        {
            NewModel(UnitSystem.Meters);
            (first, later) = Crossing(0);
        }
        string made = File("crossing-new.3dm");
        string old = File("crossing-old.3dm");
        Type($"_-Save {made} _Enter");
        using (File3dm plain = File3dm.Read(made))
        {
            foreach (File3dmObject item in plain.Objects.Where(o => o.Attributes.GetUserString("CurvaLiteWall") is not null))
            {
                JsonObject record = JsonNode.Parse(item.Attributes.GetUserString("CurvaLiteWall"))!.AsObject();
                Assert.That(record.Remove("order"), Is.True);
                item.Attributes.SetUserString("CurvaLiteWall", record.ToJsonString());
            }
            Assert.That(plain.Write(old, 8), Is.True);
        }
        for (int i = 0; i < 2; i++)
        {
            NewModel(UnitSystem.Meters);
            Open(old);
            Assert.That(Record(first).Text, Does.Not.Contain("order"));
            AssertFirst(first, later);
        }
        // Away and back gives the same. What is drawn now comes after both.
        Select(later);
        OneAction(() => Type("_Move 0,0 0,30"));
        Select(later);
        OneAction(() => Type("_Move 0,30 0,0"));
        AssertFirst(first, later);
        Guid last = Wall(1, -2, 1, 2);
        AssertVolume(first, FourMetreWall);
        AssertVolume(last, CutByAWall);
    }
}
