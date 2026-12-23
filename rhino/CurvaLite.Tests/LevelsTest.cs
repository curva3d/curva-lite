using System.Runtime.InteropServices;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;
using Environment = System.Environment;

namespace CurvaLite.Tests;

/// <summary>A test that works with the Levels panel and with what views show.</summary>
public abstract class LevelsTest : RhinoTest
{
    private protected static void InPanel(Action<LevelsPanel> use) => OnRhino.Do(() =>
    {
        using LevelsPanel panel = new();
        panel.Follow(null, EventArgs.Empty);
        use(panel);
    });

    /// <summary>The list as the panel shows it, one row in a line.</summary>
    private protected static string Shown()
    {
        string shown = "";
        InPanel(p => shown = string.Join("\n", p.Rows.Select(r =>
            string.Join("|", r.Name.Trim(), r.Current, r.Elevation, r.Height, r.CutPlaneHeight))));
        return shown;
    }

    /// <summary>Type in the row with this name.</summary>
    private protected static string Type(string row, Action<LevelRow> type)
    {
        string said = "";
        InPanel(p =>
        {
            type(p.Rows.First(r => r.Name.Trim() == row));
            said = p.Message;
        });
        return said;
    }

    /// <summary>Let every level hide exactly from its floor to the next one, without the offsets that new levels start with.</summary>
    private protected static void WithoutOffsets() => OnRhino.Do(() =>
    {
        foreach (Guid id in LevelStore.Of(Doc).List.Buildings.SelectMany(b => b.Levels).Select(l => l.Id).ToArray())
        {
            LevelStore.Edit(Doc, Core.LevelEdits.ChangeLevel(id, "top_offset", 0));
            LevelStore.Edit(Doc, Core.LevelEdits.ChangeLevel(id, "bottom_offset", 0));
        }
    });

    private protected static void On(string row, Action<LevelsPanel, LevelRow> use) => InPanel(p =>
    {
        LevelRow found = p.Rows.First(r => r.Name.Trim() == row);
        p.Select(found.Id);
        use(p, found);
    });

    [DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr window, IntPtr target, uint flags);

    /// <summary>Save a picture of a window.</summary>
    private protected static void SavePanel(Eto.Forms.Form window, string file)
    {
        float scale = window.LogicalPixelSize;
        using System.Drawing.Bitmap picture = new((int)(window.Width * scale), (int)(window.Height * scale));
        using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(picture))
        {
            IntPtr target = g.GetHdc();
            PrintWindow(window.NativeHandle, target, 2);
            g.ReleaseHdc(target);
        }
        picture.Save(file);
    }

    private static readonly List<string> Renames = [];

    /// <summary>Remember what ran when a view got another name: in long runs Front was sometimes called Perspective.</summary>
    static LevelsTest() => RhinoView.Rename += (_, e) =>
        Renames.Add($"{e.View?.ActiveViewport.Name} at {DateTime.Now:HH:mm:ss.fff} in {TestContext.CurrentContext.Test.Name}:\n{Environment.StackTrace}");

    private protected static RhinoView View(string name) => Doc.Views.FirstOrDefault(v => v.ActiveViewport.Name == name || v.ActiveViewport.Name.StartsWith(name + " - ", StringComparison.Ordinal))
        ?? throw new InvalidOperationException($"There is no view {name} in {Doc.RuntimeSerialNumber}, only: {string.Join(", ", Doc.Views.Select(v => $"{v.ActiveViewport.Name} (parallel {v.ActiveViewport.IsParallelProjection}, looks {v.ActiveViewport.CameraDirection}, maximized {v.Maximized})"))}, after {string.Join(", ", Rhino.Commands.Command.GetMostRecentCommands().TakeLast(4).Select(c => c.DisplayString))}. Renamed: {string.Join("\n", Renames.TakeLast(3))}");

    private protected static void Activate(string view) => OnRhino.Do(() => Doc.Views.ActiveView = View(view));

    private protected static double PlaneOf(string view) => OnRhino.Get(() => View(view).ActiveViewport.ConstructionPlane().OriginZ);

    private protected static double? CutOf(string view) => OnRhino.Get(() => LevelViews.Cut(Doc, View(view).ActiveViewport)?.CutZ);

    private protected static string File(string name) => Path.Combine(Environment.GetEnvironmentVariable("CURVALITE_TEST_FOLDER")!, name);

    private protected static void Open(string file) => OnRhino.Do(() =>
    {
        Doc.Modified = false;
        Assert.That(RhinoDoc.Open(file, out _), Is.Not.Null);
    });

    /// <summary>Whether something dark is drawn at a point: the edge of a box.</summary>
    private protected static bool IsDrawn(string view, Point3d at) => OnRhino.Get(() =>
    {
        RhinoView seen = View(view);
        seen.ActiveViewport.ZoomBoundingBox(new BoundingBox(-1, -1, 0, 4, 2, 3));
        System.Drawing.Size size = seen.ActiveViewport.Size;
        Point2d place = seen.ActiveViewport.WorldToClient(at);
        using System.Drawing.Bitmap picture = seen.CaptureToBitmap(size, DisplayModeDescription.FindByName("Wireframe"));
        IEnumerable<int> near = Enumerable.Range(-3, 7);
        return near.SelectMany(x => near.Select(y => (X: (int)place.X + x, Y: (int)place.Y + y)))
            .Any(p => picture.GetPixel(p.X, p.Y).GetBrightness() < 0.2);
    });
}
