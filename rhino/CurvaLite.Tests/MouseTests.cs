using System.Runtime.InteropServices;
using NUnit.Framework;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
using Environment = System.Environment;

namespace CurvaLite.Tests;

/// <summary>
/// Changes that are not commands: with the mouse, and as panels make them. The mouse messages go only to the
/// view of this Rhino; the real mouse is not used.
/// </summary>
public sealed class MouseTests : RhinoTest
{
    private const uint Move = 0x200, Down = 0x201, Up = 0x202;

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr keys, IntPtr place);

    private static void Send(uint message, System.Drawing.Point p, bool isDown) => OnRhino.Do(() => PostMessage(
        Doc.Views.ActiveView.Handle, message, isDown ? 1 : 0, (p.Y << 16) | (p.X & 0xffff)));

    private static void Drag(System.Drawing.Point from, System.Drawing.Point to)
    {
        Send(Move, from, false);
        Send(Down, from, true);
        Thread.Sleep(400);
        for (int i = 1; i <= 5; i++)
        {
            Send(Move, new(from.X + ((to.X - from.X) * i / 5), from.Y + ((to.Y - from.Y) * i / 5)), true);
            Thread.Sleep(60);
        }
        Send(Up, to, false);
        Thread.Sleep(400);
        OnRhino.WaitUntilIdle();
    }

    private static void LookFromTop() => OnRhino.Do(() =>
    {
        RhinoView top = Doc.Views.First(v => v.ActiveViewport.Name == "Top");
        Doc.Views.ActiveView = top;
        top.Maximized = true;
        top.ActiveViewport.ZoomBoundingBox(new BoundingBox(-2, -3, 0, 8, 5, 1));
        Rhino.ApplicationSettings.ModelAidSettings.GridSnap = false;
        Rhino.ApplicationSettings.ModelAidSettings.Osnap = false;
        Rhino.ApplicationSettings.ModelAidSettings.Ortho = false;
    });

    private static System.Drawing.Point Pixel(Point3d p) => OnRhino.Get(() =>
    {
        Point2d c = Doc.Views.ActiveView.ActiveViewport.WorldToClient(p);
        return new System.Drawing.Point((int)Math.Round(c.X), (int)Math.Round(c.Y));
    });

    [Test]
    public void AnEndPointCanBeDraggedWithTheMouse()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Door(1, 0);
        LookFromTop();
        Select(wall);
        TestContext.Out.WriteLine(OnRhino.Get(() => $"view {Doc.Views.ActiveView.ClientRectangle}"));
        OneAction(() => Drag(Pixel(new Point3d(4, 0, 0)), Pixel(new Point3d(5, 2, 0))));
        double[] end = OnRhino.Get(() => Models.Find(Doc)!.Get(wall)!.WallHandles!.End);
        Assert.That(new Point3d(end[0], end[1], 0).DistanceTo(new Point3d(5, 2, 0)), Is.LessThan(0.1));
    }

    [Test]
    public void AMoveWithoutACommandIsOneStep()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Guid other = Wall(4, 0, 4, 3);
        Door(1, 0);
        // The gumball and panels open an undo record of their own, without a command.
        OneAction(() => OnRhino.Do(() =>
        {
            uint record = Doc.BeginUndoRecord("Drag");
            Doc.Objects.Transform(wall, Transform.Translation(0, -1, 0), true);
            Doc.EndUndoRecord(record);
        }));
        Assert.That(Box(other).Min.Y, Is.EqualTo(0).Within(1e-5), "the corner is open");
    }

    [Test]
    public void AnotherLayerFromAPanelIsOneStepAndTakesThePartsAlong()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Door(1, 0);
        int layer = OnRhino.Get(() => Doc.Layers.Add("Other", System.Drawing.Color.Red));
        OneAction(() => OnRhino.Do(() =>
        {
            uint record = Doc.BeginUndoRecord("Layer");
            ObjectAttributes attributes = Doc.Objects.FindId(wall).Attributes.Duplicate();
            attributes.LayerIndex = layer;
            Doc.Objects.ModifyAttributes(wall, attributes, true);
            Doc.EndUndoRecord(record);
        }));
        // And as a command, with a step before and after.
        Select(wall);
        OneAction(() => Type("_-ChangeLayer Default"));
        OneAction(() => Type("_-Wall 4,0 4,3 _Enter _Enter"));
    }

    [Test]
    public void ItLooksRight()
    {
        string? folder = Environment.GetEnvironmentVariable("CURVALITE_TEST_PICTURES");
        if (string.IsNullOrEmpty(folder))
        {
            Assert.Ignore("Pictures are for looking at. Run tools/test-rhino.ps1 -Pictures <folder>.");
        }
        Guid wall = Wall(0, 0, 4, 0);
        Wall(4, 0, 4, 3);
        Guid door = Door(1.5, 0);
        Save(folder!, "perspective", "Perspective", "Shaded");
        Select(wall);
        Save(folder!, "wall-selected", "Top", "Wireframe");
        Save(folder!, "wall-selected-3d", "Perspective", "Shaded");
        Select(door);
        Save(folder!, "door-selected", "Top", "Wireframe");
        Guid opening = Opening(3, 0);
        Save(folder!, "opening", "Perspective", "Shaded");
        Select(opening);
        Save(folder!, "opening-selected", "Perspective", "Shaded");
        Save(folder!, "opening-selected-top", "Top", "Wireframe");
        Select();
        OnRhino.Do(() =>
        {
            using Display.PreviewConduit conduit = new(Doc);
            conduit.Show(Core.Edits.MoveWallEnd(wall, "end", [5, 2, 0]), wall);
            Capture(folder!, "preview", "Top", "Wireframe");
            Capture(folder!, "preview-3d", "Perspective", "Shaded");
        });
    }

    private static void Save(string folder, string name, string view, string mode) =>
        OnRhino.Do(() => Capture(folder, name, view, mode));

    private static void Capture(string folder, string name, string viewName, string mode)
    {
        RhinoView view = Doc.Views.First(v => v.ActiveViewport.Name == viewName);
        view.ActiveViewport.ZoomBoundingBox(new BoundingBox(-1, -1.5, 0, 6, 4, 2));
        using System.Drawing.Bitmap picture = view.CaptureToBitmap(
            new System.Drawing.Size(900, 600), DisplayModeDescription.FindByName(mode));
        picture.Save(Path.Combine(folder, name + ".png"));
    }
}