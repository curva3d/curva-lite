using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>A test with section lines, the Sections panel and live sections.</summary>
public abstract class SectionsTest : LevelsTest
{
    /// <summary>A section line from one point to another that looks to a third, as far as that is from the line.</summary>
    private protected Guid Line(double x1, double y1, double x2, double y2, double toX, double toY, string reference = "_Enter") => Make(
        $"_-SectionLine {Text(x1)},{Text(y1)} {Text(x2)},{Text(y2)} _Enter {Text(toX)},{Text(toY)} {reference}", ObjectKind.Section);

    private protected static string? Reference(Guid id) => Setting(id, "reference")?.GetValue<string>();

    private protected static double Number(Guid id, string key) => Setting(id, key)!.GetValue<double>();

    private protected static double[] Looks(Guid id) => OnRhino.Get(() => Models.Find(Doc)!.Get(id)!.SectionView!.Looks);

    private protected static void InSections(Action<SectionsPanel> use) => OnRhino.Do(() =>
    {
        using SectionsPanel panel = new();
        panel.Follow(null, EventArgs.Empty);
        use(panel);
    });

    /// <summary>Use the panel with this row selected.</summary>
    private protected static void Section(Guid id, Action<SectionsPanel> use) => InSections(p =>
    {
        p.Select(id);
        Assert.That(p.Chosen?.Id, Is.EqualTo(id));
        use(p);
    });

    private protected static Guid? LiveIn(string view) =>
        OnRhino.Get(() => SectionViews.Live(Doc, View(view).ActiveViewport)?.Record.Id);

    /// <summary>The colour that a view shows at a point.</summary>
    private protected static System.Drawing.Color Colour(string view, Point3d at, string mode = "Wireframe") => OnRhino.Get(() =>
    {
        RhinoView seen = View(view);
        // A line of the grid is no object.
        seen.ActiveViewport.ConstructionGridVisible = seen.ActiveViewport.ConstructionAxesVisible = false;
        Point2d place = seen.ActiveViewport.WorldToClient(at);
        using System.Drawing.Bitmap picture = seen.CaptureToBitmap(seen.ActiveViewport.Size, DisplayModeDescription.FindByName(mode));
        return picture.GetPixel((int)place.X, (int)place.Y);
    });

    /// <summary>Whether a place looks other than the empty corner of the view.</summary>
    private protected static bool IsSeen(string view, Point3d at, string mode = "Shaded")
    {
        Point3d corner = OnRhino.Get(() => View(view).ActiveViewport.ClientToWorld(new Point2d(3, 3)).PointAt(0));
        return Colour(view, at, mode).ToArgb() != Colour(view, corner, mode).ToArgb();
    }

    private protected static Guid AddBox(double x1, double y1, double z1, double x2, double y2, double z2) =>
        OnRhino.Get(() => Doc.Objects.AddBox(new Box(new BoundingBox(x1, y1, z1, x2, y2, z2))));

    private protected static void Show(string view, BoundingBox box) => OnRhino.Do(() =>
    {
        RhinoView seen = View(view);
        Doc.Views.ActiveView = seen;
        seen.Maximized = true;
        seen.ActiveViewport.ZoomBoundingBox(box);
        seen.Redraw();
    });

    /// <summary>Whether these are the filled letters of exactly this text, at this height.</summary>
    private protected static bool AreLetters(IEnumerable<GeometryBase> letters, string text, double height)
    {
        Curve[] found = [.. letters.Cast<Hatch>().SelectMany(h => h.Get3dCurves(true).Concat(h.Get3dCurves(false)))];
        Curve[] expected = OnRhino.Get(() =>
        {
            TextEntity real = new() { PlainText = text, Font = new Font("Arial"), TextHeight = height, DimensionScale = 1 };
            return real.CreateCurves(real.GetDimensionStyle(Doc.DimStyles.Current), false, 1, 0);
        });
        static double Size(Curve[] all) => all.Aggregate(BoundingBox.Empty, (box, c) => BoundingBox.Union(box, c.GetBoundingBox(true))).Diagonal.Length;
        double Length(Curve[] all) => all.Sum(c => c.GetLength(height * 1e-4));
        return found.Length == expected.Length && Math.Abs(Size(found) - Size(expected)) < height / 100
            && Math.Abs(Length(found) - Length(expected)) < Length(expected) / 100;
    }

    /// <summary>Whether a section line along x shows this text once at each end.</summary>
    private protected static bool ShowsAtBothEnds(IEnumerable<GeometryBase> parts, string text, double height, string? endText = null)
    {
        GeometryBase[] all = [.. parts];
        double middle = all.OfType<Curve>().Aggregate(BoundingBox.Empty, (box, c) => BoundingBox.Union(box, c.GetBoundingBox(true))).Center.X;
        ILookup<bool, GeometryBase> ends = all.Where(p => p is not Curve).ToLookup(p => p.GetBoundingBox(true).Center.X < middle);
        return AreLetters(ends[true], text, height) && AreLetters(ends[false], endText ?? (text + "'"), height);
    }

    private protected static GeometryBase[] PartsOf(Guid id) => OnRhino.Get(() =>
        ((InstanceObject)Doc.Objects.FindId(id)).InstanceDefinition.GetObjects().Select(o => o.Geometry.Duplicate()).ToArray());
}
