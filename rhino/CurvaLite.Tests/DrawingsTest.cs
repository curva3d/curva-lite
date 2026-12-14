using System.Text.Json.Nodes;
using CurvaLite.Drawings;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>A test with plan and section drawings.</summary>
public abstract class DrawingsTest : SectionsTest
{
    private protected static Guid[] Drawings() => OnRhino.Get(() => DrawingMaker.All(Doc).Select(d => d.Block.Id).ToArray());

    private protected Guid Draw(string macro)
    {
        Guid[] before = Drawings();
        Type(macro);
        Guid[] made = [.. Drawings().Except(before)];
        Assert.That(made, Has.Length.EqualTo(1), $"{macro}\n{History}");
        AssertRight();
        return made[0];
    }

    /// <summary>A plan of an area, placed at a point of the construction plane.</summary>
    private protected Guid Plan(double x1, double y1, double x2, double y2, double atX, double atY, string options = "") =>
        Draw($"_-PlanDrawing {options} {Text(x1)},{Text(y1)} {Text(x2)},{Text(y2)} {Text(atX)},{Text(atY)}");

    private protected Guid SectionOf(string reference, double atX, double atY) =>
        Draw($"_-SectionDrawing {reference} {Text(atX)},{Text(atY)}");

    private protected static PlacedDrawing Placed(Guid id) => PlacedDrawing.Find(Doc, id)!;

    private protected static JsonNode? DrawingSetting(Guid id, string key) => OnRhino.Get(() => Placed(id).Record.Settings()[key]);

    /// <summary>The geometry of one kind, as it lies in the drawing.</summary>
    private protected static GeometryBase[] Parts(Guid id, PartKind kind) => OnRhino.Get(() => Placed(id).Block.InstanceDefinition
        .GetObjects().Where(p => p.Attributes.Name == kind.ToString()).Select(p => p.Geometry.Duplicate()).ToArray());

    /// <summary>Whether a line of this kind goes through a point of the drawing.</summary>
    private protected static bool HasLine(Guid id, PartKind kind, double x, double y) =>
        Parts(id, kind).OfType<Curve>().Any(c => c.ClosestPoint(new Point3d(x, y, 0), out _, 0.002));

    /// <summary>Whether a point of the drawing is filled.</summary>
    private protected static bool IsFilled(Guid id, double x, double y) => Parts(id, PartKind.Fill).OfType<Hatch>().Any(h =>
        h.Get3dCurves(true).Any(c => c.Contains(new Point3d(x, y, 0), Plane.WorldXY, 0.001) == PointContainment.Inside)
        && !h.Get3dCurves(false).Any(c => c.Contains(new Point3d(x, y, 0), Plane.WorldXY, 0.001) == PointContainment.Inside));

    /// <summary>Where the lines and fills reach, in the drawing.</summary>
    private protected static BoundingBox Reach(Guid id) => Enum.GetValues<PartKind>().Where(k => k is not (PartKind.Title or PartKind.Boundary))
        .SelectMany(k => Parts(id, k)).Select(p => p.GetBoundingBox(true)).Aggregate(BoundingBox.Empty, BoundingBox.Union);

    /// <summary>What the properties say about a drawing.</summary>
    private protected static string Note(Guid id)
    {
        string said = "";
        InPage(id, p => said = p.Note);
        return said;
    }

    private protected static void InPage(Guid id, Action<DrawingPage> use) => OnRhino.Do(() =>
    {
        DrawingPage page = new(Placed(id).Record.IsPlan);
        page.Show(Doc, [id]);
        use(page);
    });

    /// <summary>Change a setting in the properties.</summary>
    private protected static void Set(Guid id, string key, string value) => InPage(id, p =>
    {
        switch (p.Settings.Control(key))
        {
            case Eto.Forms.TextBox box:
                box.Text = value;
                SettingField field = SettingField.PlanFields.Concat(SettingField.SectionDrawingFields).First(f => f.Key == key);
                p.Settings.Commit(field, box);
                break;
            case Eto.Forms.CheckBox check:
                check.Checked = value == "Yes";
                break;
            case Eto.Forms.DropDown list:
                int index = list.Items.ToList().FindIndex(i => i.Text == value);
                Assert.That(index, Is.Not.Negative, $"{value} in {string.Join(", ", list.Items.Select(i => i.Text))}");
                list.SelectedIndex = index;
                break;
        }
    });

    private protected static Guid GroundFloor => OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Levels[0].Id);

    /// <summary>Add a level above the others.</summary>
    private protected static Guid AddLevel(double elevation)
    {
        Guid id = Guid.NewGuid();
        OnRhino.Do(() =>
        {
            LevelStore.Edit(Doc, Core.LevelEdits.AddLevel(id, LevelStore.Of(Doc).List.Buildings[0].Id));
            LevelStore.Edit(Doc, Core.LevelEdits.ChangeLevel(id, "elevation", elevation));
        });
        return id;
    }

    private protected static string LevelName(Guid id) =>
        OnRhino.Get(() => LevelStore.Of(Doc).List.Buildings[0].Levels.First(l => l.Id == id).Name);

    /// <summary>Print the Top view in black and white, with the line weights on paper.</summary>
    private protected static System.Drawing.Bitmap Print(BoundingBox box, int width, int height, double dpi) => OnRhino.Get(() =>
    {
        Rhino.Display.RhinoView view = View("Top");
        Doc.Views.ActiveView = view;
        view.Maximized = true;
        view.ActiveViewport.ZoomBoundingBox(box);
        view.ActiveViewport.ConstructionGridVisible = view.ActiveViewport.ConstructionAxesVisible = false;
        Rhino.Display.ViewCaptureSettings settings = new(view, new System.Drawing.Size(width, height), dpi)
        {
            OutputColor = Rhino.Display.ViewCaptureSettings.ColorMode.PrintColor,
            RasterMode = true,
            DrawGrid = false,
            DrawAxis = false,
            ViewArea = Rhino.Display.ViewCaptureSettings.ViewAreaMapping.Window,
        };
        settings.SetWindowRect(box.Min, box.Max);
        return Rhino.Display.ViewCapture.CaptureToBitmap(settings);
    });

    private protected static void SavePicture(string name, BoundingBox box, int width = 1800, int height = 1200)
    {
        if (System.Environment.GetEnvironmentVariable("CURVALITE_TEST_PICTURES") is { Length: > 0 } folder)
        {
            using System.Drawing.Bitmap picture = Print(box, width, height, 150);
            picture.Save(Path.Combine(folder, name));
        }
    }
}
