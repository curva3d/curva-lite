using System.Text.Json.Nodes;
using CurvaLite.Drawings;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Display;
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

    /// <summary>Give an object a material of its own, as the Properties panel does. Its parts show it, as they come from the object.</summary>
    private protected static void Material(Guid id, string name) => OnRhino.Do(() =>
    {
        Rhino.DocObjects.Material material = new() { Name = name };
        int index = Doc.Materials.Add(material);
        ObjectAttributes attributes = Doc.Objects.FindId(id).Attributes.Duplicate();
        attributes.MaterialSource = ObjectMaterialSource.MaterialFromObject;
        attributes.MaterialIndex = index;
        Doc.Objects.ModifyAttributes(id, attributes, true);
    });

    private protected static PlacedDrawing Placed(Guid id) => PlacedDrawing.Find(Doc, id)!;

    private protected static JsonNode? DrawingSetting(Guid id, string key) => OnRhino.Get(() => Placed(id).Record.Settings()[key]);

    /// <summary>The geometry of one kind, as it lies in the drawing.</summary>
    private protected static GeometryBase[] Parts(Guid id, PartKind kind) => OnRhino.Get(() => Placed(id).Block.InstanceDefinition
        .GetObjects().Where(p => p.Attributes.Name == kind.ToString()).Select(p => p.Geometry.Duplicate()).ToArray());

    /// <summary>Whether a line of this kind goes through a point of the drawing.</summary>
    private protected static bool HasLine(Guid id, PartKind kind, double x, double y) =>
        Parts(id, kind).OfType<Curve>().Any(c => c.ClosestPoint(new Point3d(x, y, 0), out _, 0.002));

    /// <summary>A layout of 297 by 210 mm, as it prints: a detail with a point of the model in its middle.</summary>
    /// <param name="centre">That point.</param>
    /// <param name="scale">50 for 1:50.</param>
    /// <param name="dpi">The dots in an inch.</param>
    /// <param name="prepare">What to do with the view of the detail.</param>
    private protected static System.Drawing.Bitmap Paper(Point3d centre, double scale, double dpi, Action<RhinoViewport>? prepare = null)
    {
        RhinoPageView page = null!;
        RhinoView? before = null;
        OnRhino.Do(() =>
        {
            before = Doc.Views.ActiveView;
            Doc.PageUnitSystem = Rhino.UnitSystem.Millimeters;
            page = Doc.Views.AddPageView("Plan", 297, 210);
            DetailViewObject detail = page.AddDetailView("Plan", new Point2d(10, 10), new Point2d(287, 200), DefinedViewportProjection.Top);
            detail.Viewport.ZoomBoundingBox(new BoundingBox(centre - new Vector3d(1, 1, 0), centre + new Vector3d(1, 1, 0)));
            prepare?.Invoke(detail.Viewport);
            detail.CommitViewportChanges();
            detail.DetailGeometry.SetScale(1, Doc.ModelUnitSystem, 1000 / scale / Units.Of(Doc).Scale, Rhino.UnitSystem.Millimeters);
            detail.CommitChanges();
            Doc.Views.ActiveView = page;
            page.SetPageAsActive();
            Doc.Views.Redraw();
        });
        Thread.Sleep(1000);
        return OnRhino.Get(() =>
        {
            System.Drawing.Bitmap picture = ViewCapture.CaptureToBitmap(new ViewCaptureSettings(page, dpi)
            {
                OutputColor = ViewCaptureSettings.ColorMode.PrintColor,
                RasterMode = true,
            });
            page.Close();
            // Rhino does not always make another view active, and without one every question for a point is cancelled.
            if (before is not null)
            {
                Doc.Views.ActiveView = before;
            }
            return picture;
        });
    }

    /// <summary>Whether the filled letters of one kind are exactly this text.</summary>
    /// <param name="id">The drawing.</param>
    /// <param name="kind">The kind of its parts.</param>
    /// <param name="text">What they should say.</param>
    /// <param name="height">How high they should be.</param>
    /// <param name="near">Only look at the letters in this box.</param>
    private protected static bool Says(Guid id, PartKind kind, string text, double height, BoundingBox? near = null)
    {
        IEnumerable<GeometryBase> letters = Parts(id, kind).Where(h => near?.Contains(h.GetBoundingBox(true).Center) ?? true);
        return AreLetters(letters, text, height);
    }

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
        DrawingPage page = new(Placed(id).Record.Kind);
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
