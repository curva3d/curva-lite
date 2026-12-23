using CurvaLite.Display;
using CurvaLite.Drawings;
using NUnit.Framework;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The filled faces where a floor plan or a live section cuts objects: their lines, and clicks on them.</summary>
public sealed class CutFaceTests : GuidesTest
{
    private static readonly string[] Shading = ["Shaded", "Rendered", "Ghosted", "Technical", "Arctic"];
    private static readonly string[] Modes = ["Wireframe", .. Shading];

    private static string ActiveName() => OnRhino.Get(() => Doc.Views.ActiveView.ActiveViewport.Name);

    private static string Click(string view, Point3d at)
    {
        RhinoView seen = OnRhino.Get(() =>
        {
            Doc.Objects.UnselectAll();
            return View(view);
        });
        System.Drawing.Point place = MouseMessages.Pixel(seen, at);
        MouseMessages.Drag(seen, place, place);
        return OnRhino.Get(() => string.Join("+", Doc.Objects.GetSelectedObjects(false, false).Select(o => Models.Find(Doc)?.Get(o.Id)?.Kind.ToString() ?? "other")));
    }

    /// <summary>A line between two layers is as high as the wall where nothing else is cut.</summary>
    [Test]
    public void TheLinesBetweenLayersAreAsHighAsTheWall([Values(1, 2, 3)] double x, [Values(1, -1)] int way,
        [Values(UnitSystem.Meters, UnitSystem.Millimeters)] UnitSystem unit)
    {
        double one = InUnit(unit);
        Guid wall = Make($"_-Wall _Style Outside_wall_350_mm 0,0 {Text(4 * one)},0 _Enter _Enter", ObjectKind.Wall);
        Limit limit = new(new Point3d(x * one, 0, 0), new Vector3d(way, 0, 0), false);
        (string[] lines, string edges) = OnRhino.Get(() =>
        {
            CutFace face = CutFaces.Of([Doc.Objects.FindId(wall)], limit).Single().Face;
            return (face.Layers.Select(l => $"{Height(l.FromZ)} {Height(l.ToZ)}").ToArray(),
                string.Join("; ", face.Outlines.Select(o => string.Join(" ", o.Select(p => $"{p.Y / one:R},{p.Z / one:R}")))));
        });
        Assert.That(lines, Is.EqualTo(new[] { "0 2.7", "0 2.7", "0 2.7" }), edges);
        // Adding zero turns a minus zero into zero.
        double Height(double z) => Math.Round(z / one, 4) + 0.0;
    }

    /// <summary>A new model in a unit.</summary>
    /// <returns>How long a metre is in it.</returns>
    private static double InUnit(UnitSystem unit)
    {
        NewModel(unit);
        return RhinoMath.UnitScale(UnitSystem.Meters, unit);
    }

    private static void Draw(string view, string mode) => OnRhino.Do(() =>
    {
        View(view).ActiveViewport.DisplayMode = DisplayModeDescription.FindByName(mode);
        View(view).Redraw();
    });

    /// <summary>What can be seen at each of these places is what a click takes, though a slab lies under all of them.</summary>
    [TestCaseSource(nameof(Shading))]
    public void AClickOnACutFaceTakesWhatIsCut(string mode)
    {
        Slab(-1, -2, 12, 6);
        Wall(0, 4, 4, 4);
        Column(7, 4);
        Guid stair = Make("_-Stair 0,0 9,0 _Enter", ObjectKind.Stair);
        Show("Top", new BoundingBox(-1, -2, 0, 12, 6, 3));
        On("Floor 1", (p, _) => p.ToggleCut());
        Draw("Top", mode);
        double middle = Box(stair).Center.Y;
        string[] found = [Click("Top", new Point3d(2.2, 4.04, 0)), Click("Top", new Point3d(7.04, 4.04, 0)),
            Click("Top", new Point3d(0.7, middle + 0.1, 0))];
        Assert.That(found, Is.EqualTo(new[] { "Wall", "Column", "Stair" }));
    }

    [TestCaseSource(nameof(Shading))]
    public void AClickOnACutFaceTakesItWithoutASlabToo(string mode)
    {
        Wall(0, 4, 4, 4);
        Column(7, 4);
        Show("Top", new BoundingBox(-1, -2, 0, 12, 6, 3));
        On("Floor 1", (p, _) => p.ToggleCut());
        Draw("Top", mode);
        Assert.That(new[] { Click("Top", new Point3d(2.2, 4.04, 0)), Click("Top", new Point3d(7.04, 4.04, 0)) }, Is.EqualTo(new[] { "Wall", "Column" }));
    }

    /// <summary>The lines between the layers were there at some places along a wall and not at others.</summary>
    [Test]
    public void ALiveSectionShowsTheLayersOfAWallWhereverItIsCut([Values(1, 2, 3)] double x, [Values(1, -1)] int way,
        [Values(UnitSystem.Meters, UnitSystem.Millimeters)] UnitSystem unit, [Values] bool isNear)
    {
        double one = InUnit(unit);
        Make($"_-Wall _Style Outside_wall_350_mm 0,0 {Text(4 * one)},0 _Enter _Enter", ObjectKind.Wall);
        Section(Line(x * one, -2 * one, x * one, 2 * one, (x + (3 * way)) * one, 0), p => p.Set());
        string view = ActiveName();
        if (isNear)
        {
            OnRhino.Do(() => View(view).ActiveViewport.ZoomBoundingBox(new BoundingBox(x * one, -0.4 * one, -0.1 * one, x * one, 0.4 * one, 2.8 * one)));
        }
        double[] between = OnRhino.Get(() => Models.Find(Doc)!.Core.WallLayers([x, 0, 0], [way, 0]).SelectMany(w => w.Lines).Select(l => l[0][1]).ToArray());
        Assert.That(between, Has.Length.EqualTo(3));
        foreach (string mode in Modes)
        {
            bool[] seen = OnRhino.Get(() =>
            {
                RhinoViewport port = View(view).ActiveViewport;
                port.ConstructionGridVisible = port.ConstructionAxesVisible = false;
                using System.Drawing.Bitmap picture = View(view).CaptureToBitmap(port.Size, DisplayModeDescription.FindByName(mode));
                float At(double y, double z, int aside)
                {
                    Point2d pixel = port.WorldToClient(new Point3d(x, y, z) * one);
                    return picture.GetPixel((int)pixel.X + aside, (int)pixel.Y).GetBrightness();
                }
                float fill = At(0.02, 1.5, 0);
                return new[] { 0.4, 1.6, 2.4 }.SelectMany(z => between.Select(y => Enumerable.Range(-2, 5).Any(i => fill - At(y, z, i) > 0.1))).ToArray();
            });
            Assert.That(seen, Is.All.True, $"{mode}: {string.Join(" ", seen)}");
        }
    }

    /// <summary>A slab that ends in the middle of the walls: its edge is under them, so it is not drawn through what is cut.</summary>
    [Test]
    public void APlanDrawingShowsNoEdgesInWhatIsCut([Values(UnitSystem.Meters, UnitSystem.Millimeters)] UnitSystem unit,
        [Values("", "_Style Outside_wall_350_mm")] string style, [Values(4, 5, 6)] double wide, [Values(3, 4)] double deep, [Values(0, 2)] double from)
    {
        double one = InUnit(unit);
        string At(double x, double y) => $"{Text(x * one)},{Text(y * one)}";
        Type($"_-Wall {style} {At(from, from)} {At(from + wide, from)} {At(from + wide, from + deep)} {At(from, from + deep)} {At(from, from)} _Enter _Enter");
        Slab(from * one, from * one, (from + wide) * one, (from + deep) * one);
        Guid plan = Plan((from - 1) * one, (from - 1) * one, (from + wide + 1) * one, (from + deep + 1) * one, 14 * one, 0);
        // Everything that is seen further away and runs through the middle of a wall. The walls are 1 m further in the drawing.
        string[] wrong = [.. Parts(plan, PartKind.Beyond).OfType<Curve>().SelectMany(c => Enumerable.Range(0, 101).Select(i => c.PointAtNormalizedLength(i / 100.0) / one))
            .Where(InWall).Select(p => $"{p}").Distinct().Take(5)];
        Assert.That(wrong, Is.Empty);
        bool InWall(Point3d p) => new[] { p.X - 1, p.X - 1 - wide }.Any(d => Math.Abs(d) < 0.1) || new[] { p.Y - 1, p.Y - 1 - deep }.Any(d => Math.Abs(d) < 0.1);
    }

    /// <summary>The far limit cuts a wall too, but from behind, which nobody can see.</summary>
    [Test]
    public void ALiveSectionFillsNothingAtItsFarLimit()
    {
        Wall(5, 2, 5, 6);
        Guid cut = AddBox(1, -0.5, 0, 2, 0.5, 2);
        Section(Line(0, 0, 10, 0, 5, 4), p => p.Set());
        string view = ActiveName();
        OnRhino.Do(() => View(view).ActiveViewport.ZoomBoundingBox(new BoundingBox(0, 0, -0.1, 7, 0, 2.8)));
        Assert.That(IsSeen(view, new Point3d(1.52, 0, 1.17), "Wireframe"), Is.True, "what it cuts is filled");
        Assert.That(IsSeen(view, new Point3d(5.06, 0, 1.17), "Wireframe"), Is.False, "the wall at the far limit");
        Assert.That(Exists(cut), Is.True);
    }
}
