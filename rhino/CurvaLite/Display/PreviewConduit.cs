using System.Drawing;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.UI;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;

namespace CurvaLite.Display;

/// <summary>
/// Draws what a change would do, as lines, instead of the objects it would change. The lines come from the
/// core. Spaces and texts are drawn as they will be.
/// </summary>
internal sealed class PreviewConduit : DisplayConduit, IDisposable
{
    private const int TextHeight = 16;

    private static readonly List<PreviewConduit> Showing = [];

    private readonly RhinoDoc doc;
    private readonly List<(Line[] Lines, bool IsDetail)> drawn = [];
    private readonly List<PreviewShape> shapes = [];
    private readonly HashSet<Guid> hidden = [];
    private MadeObjects? made;
    private BoundingBox box = BoundingBox.Empty;
    private (Point3d From, Point3d To, string Text)? dimension;

    public PreviewConduit(RhinoDoc doc)
    {
        this.doc = doc;
        Showing.Add(this);
        Enabled = true;
    }

    /// <summary>The most objects that show a change of their looks. Making more would let the user wait after each choice.</summary>
    private const int MostWithLooks = 200;

    /// <summary>The objects that are shown with their looks, for tests.</summary>
    internal MadeObjects? Made => made;

    /// <summary>The most objects that show their fills and texts. Of more, as of every space of a large building, the edges are enough.</summary>
    private const int MostWithTexts = 200;

    /// <summary>The fills and texts that are shown, for tests.</summary>
    internal IReadOnlyList<PreviewShape> Shapes => shapes;

    /// <summary>What the last preview shows, for tests.</summary>
    internal Preview? Last { get; private set; }

    /// <summary>Why the last change is not possible, or null.</summary>
    public string? Error { get; private set; }

    /// <summary>Whether a preview is drawn in the place of an object.</summary>
    public static bool Hides(Guid id) => Showing.Exists(p => p.hidden.Contains(id));

    /// <summary>Show a change. Nothing is drawn differently when the change is not possible.</summary>
    /// <param name="measured">The wall to show the length of.</param>
    public void Show(JsonObject edit, Guid? measured = null) => Show([edit], measured);

    /// <summary>Show several changes, made one after the other.</summary>
    /// <param name="measured">The wall to show the length of.</param>
    /// <param name="looks">Whether they change how objects look. Those are then shown as they will be, and not as lines.</param>
    public void Show(IReadOnlyCollection<JsonObject> edits, Guid? measured = null, bool looks = false)
    {
        Clear();
        Units units = Units.Of(doc);
        try
        {
            DocumentModel model = Models.For(doc);
            Last = model.Core.Preview(edits);
            made = looks ? new MadeObjects(doc, new BlockWriter(model).Shown(model.Core.Trial(edits), MostWithLooks)) : null;
        }
        catch (CoreException e)
        {
            Error = e.Message;
            return;
        }
        bool hasTexts = Last.Objects.Count(o => o.HasTexts) <= MostWithTexts;
        if (made is not null)
        {
            hidden.UnionWith(made.Ids);
            box.Union(made.Box);
        }
        foreach (PreviewObject item in Last.Objects.Where(o => !hidden.Contains(o.Id)).ToArray())
        {
            hidden.Add(item.Id);
            Transform place = units.Place(item.Frame);
            Add(item.Lines, place, units, false);
            if (hasTexts && item.HasTexts)
            {
                shapes.AddRange(PreviewShapes.Of(doc, item, units));
                Include(item.Details, place, units);
            }
            else
            {
                Add(item.Details, place, units, true);
            }
            if (item.Id == measured && item.Length is { } length)
            {
                Measure(place * Point3d.Origin, place * new Point3d(length * units.Scale, 0, 0));
            }
        }
        hidden.UnionWith(Last.Removed);
    }

    /// <summary>Show lines that are there already, such as those of a drawing.</summary>
    /// <param name="lines">The lines.</param>
    /// <param name="more">Fills and texts with them.</param>
    public void Show(Line[] lines, IEnumerable<PreviewShape>? more = null)
    {
        Clear();
        shapes.AddRange(more ?? []);
        foreach (Line line in lines)
        {
            box.Union(line.BoundingBox);
        }
        drawn.Add((lines, false));
    }

    /// <summary>Show a live dimension between two points.</summary>
    public void Measure(Point3d from, Point3d to)
    {
        dimension = (from, to, SettingField.ShowLength(from.DistanceTo(to) / Units.Of(doc).Scale, doc));
        box.Union(from);
        box.Union(to);
    }

    public void Clear()
    {
        drawn.Clear();
        shapes.Clear();
        hidden.Clear();
        made?.Dispose();
        made = null;
        dimension = null;
        box = BoundingBox.Empty;
        (Last, Error) = (null, null);
    }

    public void Dispose()
    {
        Enabled = false;
        made?.Dispose();
        made = null;
        Showing.Remove(this);
        doc.Views.Redraw();
    }

    /// <inheritdoc/>
    protected override void CalculateBoundingBox(CalculateBoundingBoxEventArgs e)
    {
        if (IsHere(e) && box.IsValid)
        {
            e.IncludeBoundingBox(box);
        }
    }

    /// <inheritdoc/>
    protected override void PreDrawObject(DrawObjectEventArgs e)
    {
        if (IsHere(e) && e.RhinoObject is { } item && hidden.Contains(item.Id))
        {
            e.DrawObject = false;
        }
    }

    /// <inheritdoc/>
    protected override void PostDrawObjects(DrawEventArgs e)
    {
        if (IsHere(e))
        {
            made?.Draw(e.Display);
        }
    }

    /// <inheritdoc/>
    protected override void DrawForeground(DrawEventArgs e)
    {
        if (!IsHere(e))
        {
            return;
        }
        Color color = Rhino.ApplicationSettings.AppearanceSettings.DefaultObjectColor;
        Color detail = Rhino.ApplicationSettings.AppearanceSettings.FeedbackColor;
        // The fills come first, so that lines and texts are on top.
        shapes.ForEach(s => PreviewShapes.Draw(e.Display, s, color));
        foreach ((Line[] lines, bool isDetail) in drawn)
        {
            e.Display.DrawLines(lines, isDetail ? detail : color, isDetail ? 1 : 2);
        }
        if (dimension is { } d)
        {
            DrawDimension(e, d.From, d.To, d.Text);
        }
    }

    private static void DrawDimension(DrawEventArgs e, Point3d from, Point3d to, string text)
    {
        // Beside the wall on screen, clear of its thickness.
        Point2d a = e.Viewport.WorldToClient(from);
        Point2d b = e.Viewport.WorldToClient(to);
        Vector2d along = b - a;
        if (!along.Unitize())
        {
            return;
        }
        Color color = Rhino.ApplicationSettings.AppearanceSettings.FeedbackColor;
        Vector2d away = new(along.Y, -along.X);
        Vector2d aside = away * 45;
        (PointF p, PointF q) = (Pixel(a + aside), Pixel(b + aside));
        e.Display.Draw2dLine(p, q, color, 1);
        foreach ((Point2d end, PointF line) in new[] { (a, p), (b, q) })
        {
            e.Display.Draw2dLine(Pixel(end + (aside * 0.2)), Pixel(end + (aside * 1.15)), color, 1);
            Vector2d tick = (along + (aside / aside.Length)) * 4;
            e.Display.Draw2dLine(new PointF(line.X - (float)tick.X, line.Y - (float)tick.Y),
                new PointF(line.X + (float)tick.X, line.Y + (float)tick.Y), color, 2);
        }
        // The text stands beside the line, however long it is.
        Rectangle size = e.Display.Measure2dText(text, Point2d.Origin, true, 0, TextHeight, "Arial");
        double half = ((Math.Abs(away.X) * size.Width) + (Math.Abs(away.Y) * TextHeight)) / 2;
        e.Display.Draw2dText(text, color, ((a + b) / 2) + aside + (away * (half + 6)), true, TextHeight, "Arial");
    }

    /// <summary>Let the view reach as far as these lines, which are about the edges of texts.</summary>
    private void Include(double[][][] lines, Transform place, Units units)
    {
        foreach (Point3d[] points in units.Lines(place, lines))
        {
            box.Union(new BoundingBox(points));
        }
    }

    private static PointF Pixel(Point2d p) => new((float)p.X, (float)p.Y);

    private void Add(double[][][] lines, Transform place, Units units, bool isDetail)
    {
        foreach (Point3d[] points in units.Lines(place, lines))
        {
            box.Union(new BoundingBox(points));
            drawn.Add(([.. points.Zip(points.Skip(1), (a, b) => new Line(a, b))], isDetail));
        }
    }

    private bool IsHere(DrawEventArgs e) => e.RhinoDoc?.RuntimeSerialNumber == doc.RuntimeSerialNumber;

    private bool IsHere(CalculateBoundingBoxEventArgs e) => e.RhinoDoc?.RuntimeSerialNumber == doc.RuntimeSerialNumber;
}