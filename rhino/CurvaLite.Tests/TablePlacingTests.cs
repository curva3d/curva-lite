using System.Diagnostics;
using System.Text.Json.Nodes;
using CurvaLite.Commands;
using CurvaLite.Core;
using CurvaLite.Drawings;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Tables in the model and on layouts, their files, and how fast the panel is.</summary>
public sealed class TablePlacingTests : TablesTest
{
    private static double Median(double[] times)
    {
        Array.Sort(times);
        return times[times.Length / 2];
    }

    [Test]
    public void WithoutCurvaLiteATableInTheModelIsAnOrdinaryBlock()
    {
        string file = File("plain-table.3dm");
        ThreeDoors();
        Type("_-Table _Style=Doors 20,0,0");
        Guid table = Placed().Single().Block.Id;
        Type($"_-Save {file} _Enter");
        using File3dm plain = File3dm.Read(file);
        InstanceReferenceGeometry block = (InstanceReferenceGeometry)plain.Objects.FindId(table).Geometry;
        File3dmObject[] parts = [.. plain.AllInstanceDefinitions.FindId(block.ParentIdefId).GetObjectIds().Select(i => plain.Objects.FindId(i))];
        Assert.That(parts, Is.Not.Empty);
        Assert.That(parts.Select(p => p.Geometry), Is.All.InstanceOf<GeometryBase>());
    }

    [Test]
    public void ATableInTheModelIsMadeInOneStepAndKeepsWhatItShowedUntilUpdated()
    {
        (_, Guid[] doors) = ThreeDoors();
        OneAction(() => Type("_-Table _Style=Doors 20,0,0"));
        PlacedTable placed = Placed().Single();
        Assert.That(placed.Corner.DistanceTo(new Point3d(20, 0, 0)), Is.LessThan(1e-9));
        Assert.That(placed.Scale, Is.EqualTo(100));
        Assert.That(Tables().Single().Id, Is.EqualTo(placed.Table));
        // 2.5 mm at 1:100 is 0.25 m: the height of a capital.
        Assert.That(Capital(placed, 0.25), Is.EqualTo(0.25).Within(0.02));
        Assert.That(Box(placed.Block.Id).Min.Y, Is.LessThan(-0.5), "the rows go down from the corner");
        int letters = Letters(placed).Length;
        Mark(doors[0], "D1");
        Assert.That(Letters(Placed().Single()), Has.Length.EqualTo(letters), "it does not follow by itself");
        string said = "";
        OneAction(() =>
        {
            Type("_UpdateTables");
            said = History;
        });
        Assert.That(said, Does.Contain("1 table updated."));
        Assert.That(Letters(Placed().Single()).Length, Is.LessThan(letters));
    }

    [Test]
    public void ItsCornerIsItsControlPoint()
    {
        ThreeDoors();
        Type("_-Table 20,0,0");
        PlacedTable placed = Placed().Single();
        Select(placed.Block.Id);
        Assert.That(OnRhino.Get(() => Display.Handles.Shown(Doc).Select(h => h.Name).ToArray()), Is.EqualTo(new[] { "TableCorner" }));
        OneAction(() => Type("_MoveObjectPoint _TableCorner 25,5,0"));
        Assert.That(Placed().Single().Corner.DistanceTo(new Point3d(25, 5, 0)), Is.LessThan(1e-9));
    }

    [Test]
    public void ATableOnALayoutHasLettersOfItsSizeOnPaper()
    {
        ThreeDoors();
        NewDoorTable();
        Guid table = Tables().Single().Id;
        RhinoPageView page = null!;
        OnRhino.Do(() =>
        {
            Doc.PageUnitSystem = Rhino.UnitSystem.Millimeters;
            page = Doc.Views.AddPageView("Tables", 297, 210);
            Doc.Views.ActiveView = page;
            page.SetPageAsActive();
            TableCommand.Next = table;
        });
        Type("_-Table 20,190,0");
        PlacedTable placed = Placed().Single();
        Assert.That(placed.Table, Is.EqualTo(table), "the table of the panel");
        Assert.That(placed.Scale, Is.EqualTo(1));
        Assert.That(OnRhino.Get(() => placed.Block.Attributes.Space), Is.EqualTo(ActiveSpace.PageSpace));
        double capital = Capital(placed, 2.5);
        TestContext.Out.WriteLine($"A capital is {capital:0.00} mm high on paper.");
        Assert.That(capital, Is.EqualTo(2.5).Within(0.2));
        Assert.That(Tables(), Has.Length.EqualTo(1), "no new table");
        Type("_UpdateTables");
        Assert.That(History, Does.Contain("1 table updated."));
        if (System.Environment.GetEnvironmentVariable("CURVALITE_TEST_PICTURES") is { Length: > 0 } folder)
        {
            OnRhino.Do(() =>
            {
                using System.Drawing.Bitmap picture = ViewCapture.CaptureToBitmap(new ViewCaptureSettings(page, 300)
                {
                    OutputColor = ViewCaptureSettings.ColorMode.PrintColor,
                    RasterMode = true,
                });
                picture.Save(Path.Combine(folder, "table-on-layout.png"));
            });
        }
        OnRhino.Do(() => page.Close());
    }

    [Test]
    public void ExportWritesCsvForAPointOrACommaAndExcel()
    {
        ThreeDoors();
        Type("_-Table _Style=Doors 20,0,0");
        Select(Placed().Single().Block.Id);
        string csv = File("doors comma.csv"), excel = File("doors.xlsx");
        Type($"_-TableExport _Lengths=_No _Decimal=_Comma _Enter \"{csv}\"");
        string[] lines = System.IO.File.ReadAllLines(csv);
        Assert.That(System.IO.File.ReadAllBytes(csv).Take(3), Is.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }), "UTF-8 for Excel");
        Assert.That(lines[0].TrimStart('﻿'), Is.EqualTo("Mark,Quantity,Width,Height,Style,"), "one more separator at the end of each line, as VisualARQ writes");
        Assert.That(lines[1], Does.StartWith("D1,2,\"0,7\",2,"), "a decimal comma is quoted in a comma file");
        Assert.That(lines[^1].Split(',')[1], Is.EqualTo("Total: 3"));
        Select(Placed().Single().Block.Id);
        Type($"_-TableExport _Lengths=_Yes _Decimal=_Point _Enter \"{excel}\"");
        Assert.That(System.IO.File.ReadAllBytes(excel).Take(2), Is.EqualTo("PK"u8.ToArray()), "a zip, as every .xlsx");
        Assert.That(History, Does.Contain("was written to"));
    }

    [Test]
    public void TheCsvSeparatorIsAnOptionOfTheCommand()
    {
        ThreeDoors();
        Type("_-Table _Style=Doors 20,0,0");
        Select(Placed().Single().Block.Id);
        string csv = File("doors semicolon.csv");
        Type($"_-TableExport _Separator=_Semicolon _Enter \"{csv}\"");
        string[] lines = System.IO.File.ReadAllLines(csv);
        Assert.That(lines[0].TrimStart('﻿'), Is.EqualTo("Mark;Quantity;Width;Height;Style;"), "the semicolon is the separator that the option chose");
    }

    [Test]
    public void ExportStartsWithNoUnitsAndAPoint()
    {
        ThreeDoors();
        Type("_-Table 20,0,0");
        Select(Placed().Single().Block.Id);
        string csv = File("doors start.csv");
        Type($"_-TableExport _Enter \"{csv}\"");
        string[] lines = System.IO.File.ReadAllLines(csv);
        Assert.That(lines[1], Does.Not.Contain(" m"), "no unit");
        Assert.That(lines[1], Does.Contain("0.7"), "a point");
    }

    [Test]
    public void TablesComeBackWithTheirFile()
    {
        ThreeDoors();
        Type("_-Table 20,0,0");
        InPanel(p => p.Change("name", "Door schedule"));
        string[] before = [];
        InPanel(p => before = [.. p.Showing!.Rows.Select(r => string.Join(",", r.Cells))]);
        string file = File("tables.3dm");
        OnRhino.Do(() => Assert.That(Doc.WriteFile(file, new FileWriteOptions()), Is.True));
        string state = State();
        OnRhino.Do(() =>
        {
            Doc.Modified = false;
            Assert.That(Rhino.RhinoDoc.Open(file, out _), Is.Not.Null);
        });
        AssertRight();
        Assert.That(State(), Is.EqualTo(state));
        InPanel(p =>
        {
            Assert.That(p.Tables.Single().Name, Is.EqualTo("Door schedule"));
            Assert.That(p.Showing!.Rows.Select(r => string.Join(",", r.Cells)), Is.EqualTo(before));
        });
        Assert.That(Placed(), Has.Length.EqualTo(1));
    }

    [Test]
    public void ThePanelShowsATableOf500DoorsQuickly()
    {
        const int Walls = 25, PerWall = 20, Times = 7;
        Guid[] walls = [.. Enumerable.Range(0, Walls).Select(_ => Guid.NewGuid())];
        Guid[] doors = [.. Enumerable.Range(0, Walls * PerWall).Select(_ => Guid.NewGuid())];
        OnRhino.Do(() =>
        {
            JsonObject wall = SettingField.Starting(ObjectKind.Wall), door = SettingField.Starting(ObjectKind.Door);
            Models.For(Doc).EditAsAction("Walls", [.. walls.Select((id, i) => Edits.AddWall(id, [0, i * 4], [41, i * 4], wall))]);
            Models.For(Doc).EditAsAction("Doors", [.. doors.Select((id, i) =>
            {
                JsonObject own = door.DeepClone().AsObject();
                own["tag"] = $"D{i % 7}";
                return Edits.AddDoor(ObjectKind.Door, id, [1 + (i % PerWall * 2), i / PerWall * 4, 0], null, null, own);
            })]);
        });
        Assert.That(Ids(ObjectKind.Door), Has.Length.EqualTo(500));
        NewDoorTable();
        double[] first = [.. Enumerable.Range(0, Times).Select(_ => OnRhino.Get(() =>
        {
            Stopwatch watch = Stopwatch.StartNew();
            using TablesPanel panel = new();
            panel.Follow(null, EventArgs.Empty);
            double took = watch.Elapsed.TotalMilliseconds;
            Assert.That(panel.Showing!.Total![1], Is.EqualTo("Total: 500"));
            return took;
        }))];
        TablesPanel shown = OnRhino.Get(() => new TablesPanel());
        OnRhino.Do(() => shown.Follow(null, EventArgs.Empty));
        double[] again = [.. Enumerable.Range(0, Times).Select(i =>
        {
            PanelTests.Change(ObjectKind.Door, [doors[0]], "tag", $"X{i}");
            return OnRhino.Get(() =>
            {
                Stopwatch watch = Stopwatch.StartNew();
                shown.Follow(null, EventArgs.Empty);
                double took = watch.Elapsed.TotalMilliseconds;
                Assert.That(shown.Showing!.Rows, Has.Length.EqualTo(8));
                return took;
            });
        })];
        OnRhino.Do(shown.Dispose);
        TestContext.Out.WriteLine($"Showing a table of 500 doors in the panel: median {Median(first):0.0} ms, slowest {first.Max():0.0} ms");
        TestContext.Out.WriteLine($"Showing it again after one door changed: median {Median(again):0.0} ms, slowest {again.Max():0.0} ms");
        Assert.That(Median(again), Is.LessThan(500));
    }
}
