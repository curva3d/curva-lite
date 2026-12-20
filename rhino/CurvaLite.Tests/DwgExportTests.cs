using CurvaLite.Drawings;
using CurvaLite.Core;
using System.Runtime.InteropServices;
using CurvaLite.Dwg;
using NUnit.Framework;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>
/// DWG export: one file per layout. Rhino writes only the model space of a document, so the sheet and the flat lines of each detail
/// are in the model space; the file read back puts everything on one level, so these tests look at shapes, not at spaces.
/// </summary>
public sealed class DwgExportTests : DrawingsTest
{
    private string folder = "";

    [SetUp]
    public void MakeFolder() => folder = Path.Combine(Path.GetTempPath(), "curvalite-dwg-" + Guid.NewGuid().ToString("N"));

    [TearDown]
    public void RemoveFolder()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>A sheet of 420 by 297 mm with a 100 mm line on it, and a top detail of a 2 by 1 m box in the model.</summary>
    private RhinoPageView MakeSheet(string name = "Sheet A")
    {
        AddBox(1, 1, 0, 3, 2, 1);
        return OnRhino.Get(() =>
        {
            RhinoPageView page = Doc.Views.AddPageView(name, 420, 297);
            page.AddDetailView("Plan", new Point2d(20, 20), new Point2d(200, 150), DefinedViewportProjection.Top);
            Doc.Objects.AddLine(new Line(0, 0, 0, 100, 0, 0), new ObjectAttributes { Space = ActiveSpace.PageSpace, ViewportId = page.MainViewport.Id });
            return page;
        });
    }

    private string Write(RhinoPageView page, string name)
    {
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, name);
        OnRhino.Do(() => DwgSheets.Write(Doc, page, file, new FileDwgWriteOptions()));
        Assert.That(new FileInfo(file).Length, Is.GreaterThan(1000), "the file has content");
        return file;
    }

    private static RhinoDoc Read(string file) => OnRhino.Get(() =>
    {
        RhinoDoc read = RhinoDoc.CreateHeadless(null);
        Assert.That(FileDwg.Read(file, read, new FileDwgReadOptions()), Is.True, "the file reads back");
        return read;
    });

    /// <summary>Writes the sheet to a file and reads the file back into a headless document.</summary>
    private RhinoDoc WriteAndRead(RhinoPageView page, string name) => Read(Write(page, name));

    private static Curve[] Curves(RhinoDoc read) => OnRhino.Get(() => read.Objects.Where(o => o.Geometry is Curve).Select(o => (Curve)o.Geometry.Duplicate()).ToArray());

    /// <summary>Straight curves of a length, along x or along y.</summary>
    private static Curve[] Straight(Curve[] all, double length, bool alongX) => [.. all.Where(c =>
    {
        BoundingBox b = c.GetBoundingBox(true);
        return alongX ? Math.Abs(b.Max.X - b.Min.X - length) < 1e-3 && b.Max.Y - b.Min.Y < 1e-6 : Math.Abs(b.Max.Y - b.Min.Y - length) < 1e-3 && b.Max.X - b.Min.X < 1e-6;
    })];

    /// <summary>Curves, such as a frame, that are as wide and as high as this.</summary>
    private static Curve[] Boxed(Curve[] all, double width, double height) => [.. all.Where(c => c.GetBoundingBox(true) is { } b
        && Math.Abs(b.Max.X - b.Min.X - width) < 1e-3 && Math.Abs(b.Max.Y - b.Min.Y - height) < 1e-3)];

    [Test]
    public void ALayoutBecomesOneFileOfFlatLinesAtTrueSize()
    {
        RhinoPageView page = MakeSheet();
        using RhinoDoc read = WriteAndRead(page, "sheet.dwg");
        Curve[] all = Curves(read);
        // The box is 2 m by 1 m: its top and bottom edges are 2 m long, its sides 1 m, and they lie flat.
        Assert.That(Straight(all, 2, true).Length, Is.GreaterThanOrEqualTo(2), "true size: 2 m wide");
        Assert.That(Straight(all, 1, false).Length, Is.GreaterThanOrEqualTo(2), "true size: 1 m high");
        Assert.That(all.All(c => c.GetBoundingBox(true) is { } b && Math.Abs(b.Min.Z) < 1e-6 && Math.Abs(b.Max.Z) < 1e-6), Is.True, "flat");
    }

    [Test]
    public void TheSheetIsDrawnAtThePageSizeWithItsOwnLine()
    {
        RhinoPageView page = MakeSheet();
        using RhinoDoc read = WriteAndRead(page, "sheet.dwg");
        Curve[] all = Curves(read);
        // 420 by 297 mm in a model in metres, and the 100 mm line.
        Assert.That(Boxed(all, 0.42, 0.297), Is.Not.Empty, "the frame of the page");
        Assert.That(Straight(all, 0.1, true), Is.Not.Empty, "the line on the sheet is 100 mm");
    }

    [Test]
    public void HiddenLinesAreLeftOut()
    {
        RhinoPageView page = MakeSheet();
        // A box under the top box: from above, its edges lie inside the top box, so they are hidden.
        AddBox(1.5, 1.2, -1, 2.5, 1.8, -0.5);
        using RhinoDoc read = WriteAndRead(page, "hidden.dwg");
        Curve[] all = Curves(read);
        Curve top = Straight(all, 2, true).First();
        Point3d origin = top.GetBoundingBox(true).Min;
        // The top box starts at x 1 and y 1 in the model. Its lower box lies from 0.5 to 1.5 and from 0.2 to 0.8 of it.
        bool hiddenShows = all.Any(c => c.PointAtNormalizedLength(0.5) is { } p && p.X > origin.X + 0.55 && p.X < origin.X + 1.45 && p.Y > origin.Y + 0.25 && p.Y < origin.Y + 0.75);
        Assert.That(hiddenShows, Is.False, "a hidden line is left out");
    }

    [Test]
    public void LinesStopAtTheEdgeOfTheDetail()
    {
        RhinoPageView page = MakeSheet();
        // A line that is far longer than any detail: its flat pieces must stop at the window of the detail.
        OnRhino.Do(() => { Doc.Views.ActiveView = Doc.Views.Find("Perspective", false); Doc.Objects.AddLine(new Point3d(-1e5, 1.5, 0), new Point3d(1e5, 1.5, 0), new ObjectAttributes { Space = ActiveSpace.ModelSpace, ViewportId = Guid.Empty }); });
        using RhinoDoc read = WriteAndRead(page, "edge.dwg");
        double longest = Curves(read).Max(c => c.GetLength());
        Assert.That(longest, Is.LessThan(100), "the line ends at the edge of the detail: " + string.Join(" ; ", Curves(read).OrderByDescending(c => c.GetLength()).Take(3).Select(c => c.GetBoundingBox(true).Min + ".." + c.GetBoundingBox(true).Max + " " + c.GetType().Name)) + " | " + DwgSheets.Report);
    }

    [Test]
    public void LayersKeepTheirNames()
    {
        RhinoPageView page = MakeSheet();
        OnRhino.Do(() => Doc.Layers.Add(new Layer { Name = "Structure", Color = System.Drawing.Color.Red }));
        Guid box = OnRhino.Get(() => Doc.Objects.AddBrep(new Box(new BoundingBox(2.2, 2.05, 0, 2.9, 2.2, 1)).ToBrep(), new ObjectAttributes { Space = ActiveSpace.ModelSpace }));
        OnRhino.Do(() =>
        {
            ObjectAttributes attributes = Doc.Objects.FindId(box).Attributes.Duplicate();
            attributes.LayerIndex = Doc.Layers.FindName("Structure").Index;
            Doc.Objects.ModifyAttributes(box, attributes, true);
        });
        using RhinoDoc read = WriteAndRead(page, "layers.dwg");
        string[] names = OnRhino.Get(() => read.Layers.Select(l => l.Name).ToArray());
        Assert.That(names, Does.Contain("Structure"), "the layer of the object is written");
    }

    [Test]
    public void TheModelIsLeftAsItWas()
    {
        RhinoPageView page = MakeSheet();
        Directory.CreateDirectory(folder);
        (int objects, int layers, int patterns) before = OnRhino.Get(() => (Doc.Objects.Count, Doc.Layers.Count, Doc.HatchPatterns.Count));
        OnRhino.Do(() => Doc.Modified = false);
        OnRhino.Do(() => DwgSheets.Write(Doc, page, Path.Combine(folder, "kept.dwg"), new FileDwgWriteOptions()));
        Assert.That(OnRhino.Get(() => Doc.Objects.Count), Is.EqualTo(before.objects));
        Assert.That(OnRhino.Get(() => Doc.Layers.Count), Is.EqualTo(before.layers));
        Assert.That(OnRhino.Get(() => Doc.HatchPatterns.Count), Is.EqualTo(before.patterns));
        Assert.That(OnRhino.Get(() => Doc.Modified), Is.False, "nothing was changed in the open model");
    }

    [Test]
    public void TheScriptWritesEachLayoutAndKeepsTheFilesThatAreThere()
    {
        MakeSheet();
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, "Sheet A.dwg");
        Type($"_-ExportToDWG _Replace=_No _Enter All \"{folder}\"");
        Assert.That(System.IO.File.Exists(file), Is.True, History);
        DateTime first = System.IO.File.GetLastWriteTimeUtc(file);
        Type($"_-ExportToDWG _Replace=_No _Enter All \"{folder}\"");
        Assert.That(History, Does.Contain("was there already"));
        Assert.That(System.IO.File.GetLastWriteTimeUtc(file), Is.EqualTo(first));
        Type($"_-ExportToDWG _Replace=_Yes _Enter All \"{folder}\"");
        Assert.That(System.IO.File.GetLastWriteTimeUtc(file), Is.GreaterThan(first), "Replace=Yes writes it again");
    }

    [Test]
    public void TheOptionsOfTheScriptChangeTheFile()
    {
        MakeSheet();
        Directory.CreateDirectory(folder);
        Type($"_-ExportToDWG _Version=Acad2000 _LightweightPolylines=_No _FullLayerPath=_No _Colour=Index _Enter All \"{folder}\"");
        string file = Path.Combine(folder, "Sheet A.dwg");
        Assert.That(System.IO.File.ReadAllBytes(file).Take(6).Select(b => (char)b), Is.EqualTo("AC1015".ToCharArray()), "AutoCAD 2000 is AC1015");
        Type($"_-ExportToDWG _Version=Acad2018 _Replace=_Yes _Enter All \"{folder}\"");
        Assert.That(System.IO.File.ReadAllBytes(file).Take(6).Select(b => (char)b), Is.EqualTo("AC1032".ToCharArray()), "AutoCAD 2018 is AC1032");
        // The options stay for the next export.
        Assert.That(DwgSettings.Last.Version, Is.EqualTo(FileDwgWriteOptions.AutocadVersion.Acad2018));
    }

    [Test]
    public void AModelWithoutLayoutsSaysSo()
    {
        Type("_-ExportToDWG");
        Assert.That(History, Does.Contain("no layouts"));
        Assert.That(Directory.Exists(folder), Is.False, "nothing is written");
    }

    [Test]
    public void ADrawingInTheModelGoesWithItsHatches()
    {
        Wall(0, 0, 4, 0);
        Plan(-1, -1, 5, 2, 10, 0);
        RhinoPageView page = OnRhino.Get(() =>
        {
            RhinoPageView p = Doc.Views.AddPageView("Plan sheet", 420, 297);
            DetailViewObject detail = p.AddDetailView("Drawing", new Point2d(20, 20), new Point2d(200, 150), DefinedViewportProjection.Top);
            BoundingBox around = Doc.Objects.FindId(DrawingMaker.All(Doc).Single().Block.Id).Geometry.GetBoundingBox(true);
            around.Inflate(3);
            detail.Viewport.ZoomBoundingBox(around);
            detail.CommitViewportChanges();
            return p;
        });
        using RhinoDoc read = WriteAndRead(page, "hatch.dwg");
        Assert.That(OnRhino.Get(() => read.Objects.Count(o => o.Geometry is Hatch)), Is.GreaterThan(0), "the fill of the cut wall is a hatch: " + Describe(read) + " | " + DwgSheets.Report);
    }

    [Test]
    public void ACutPlaneOfTheDetailGivesTheCutAnOutlineAndAHatch()
    {
        Wall(0, 0, 4, 0);
        RhinoPageView page = MakeSheet("Cut sheet");
        InPanel(p => { });
        On("Floor 1", (p, _) => p.ToggleCut());
        OnRhino.Do(() =>
        {
            DetailViewObject detail = page.GetDetailViews().First();
            LevelPlace level = LevelStore.Of(Doc).Places[0];
            LevelViews.MakeCurrent(Doc, detail.Viewport, level);
            LevelViews.MakePlan(Doc, detail.Viewport, level);
            detail.CommitViewportChanges();
            detail.CommitChanges();
        });
        using RhinoDoc read = WriteAndRead(page, "cut.dwg");
        Assert.That(OnRhino.Get(() => read.Objects.Count(o => o.Geometry is Hatch)), Is.GreaterThan(0), "the cut wall has a hatch");
    }

    [Test]
    public void APerspectiveDetailGivesLinesToo()
    {
        AddBox(1, 1, 0, 3, 2, 1);
        RhinoPageView page = OnRhino.Get(() =>
        {
            RhinoPageView p = Doc.Views.AddPageView("Perspective", 420, 297);
            DetailViewObject detail = p.AddDetailView("View", new Point2d(20, 20), new Point2d(200, 150), DefinedViewportProjection.Perspective);
            detail.Viewport.ZoomExtents();
            detail.CommitViewportChanges();
            return p;
        });
        using RhinoDoc read = WriteAndRead(page, "perspective.dwg");
        Assert.That(Curves(read).Length, Is.GreaterThan(10), "the box shows its edges");
    }

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr key, IntPtr place);

    /// <summary>Escape goes only to this Rhino. The real keyboard is not used.</summary>
    private static void PressEscape()
    {
        IntPtr window = OnRhino.Now(RhinoApp.MainWindowHandle);
        PostMessage(window, 0x100, 0x1b, 0x00010001);
        PostMessage(window, 0x101, 0x1b, unchecked((int)0xC0010001));
    }

    [Test]
    public void EscStopsTheExportAndLeavesNoHalfFile()
    {
        Directory.CreateDirectory(folder);
        OnRhino.Do(() =>
        {
            Layer heavy = new() { Name = "Heavy" };
            int layer = Doc.Layers.Add(heavy);
            for (int i = 0; i < 400; i++)
            {
                Plane at = new(new Point3d(i % 20 * 3, i / 20 * 3, 0.4), new Vector3d(i, 1, 3));
                Doc.Objects.AddBrep(new Torus(at, 1, 0.3).ToRevSurface().ToBrep(), new ObjectAttributes { LayerIndex = layer });
            }
            // The first layout does not show the heavy layer, so it is quick; the second one takes seconds.
            RhinoPageView quick = Doc.Views.AddPageView("A quick", 420, 297);
            DetailViewObject detail = quick.AddDetailView("Plan", new Point2d(20, 20), new Point2d(200, 150), DefinedViewportProjection.Top);
            Doc.Layers[layer].SetPerViewportVisible(detail.Viewport.Id, false);
            Doc.Layers.Modify(Doc.Layers[layer], layer, true);
            RhinoPageView slow = Doc.Views.AddPageView("B slow", 420, 297);
            slow.AddDetailView("Plan", new Point2d(20, 20), new Point2d(200, 150), DefinedViewportProjection.Top);
        });
        using ManualResetEventSlim done = new();
        RhinoApp.InvokeOnUiThread(() =>
        {
            RhinoApp.ClearCommandHistoryWindow();
            RhinoApp.RunScript(Doc.RuntimeSerialNumber, $"_-ExportToDWG _Replace=_No _Enter All \"{folder}\"", true);
            done.Set();
        });
        string first = Path.Combine(folder, "A quick.dwg");
        DateTime until = DateTime.UtcNow.AddSeconds(90);
        while (!System.IO.File.Exists(first) && DateTime.UtcNow < until)
        {
            Thread.Sleep(50);
        }
        Assert.That(System.IO.File.Exists(first), Is.True, "the first file is done");
        Assert.That(done.IsSet, Is.False, "the second layout was ready before Esc");
        PressEscape();
        Assert.That(done.Wait(TimeSpan.FromSeconds(120)), Is.True);
        OnRhino.WaitUntilIdle();
        Assert.That(OnRhino.Get(() => RhinoApp.CommandHistoryWindowText), Does.Contain("Stopped with Esc"));
        Assert.That(Directory.GetFiles(folder).Select(Path.GetFileName), Is.EqualTo(new[] { "A quick.dwg" }), "the first file stays and nothing is left of the second");
    }

    private static string Describe(RhinoDoc read) => OnRhino.Get(() => string.Join(", ", read.Objects.GroupBy(o => o.Geometry.GetType().Name).Select(g => g.Key + "x" + g.Count())));
}
