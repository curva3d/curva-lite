using CurvaLite.Display;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Pictures of columns and beams, to look at.</summary>
public sealed class MemberPictureTests : PicturesTest
{
    /// <summary>A slab on beams on columns, with one column in a layered wall.</summary>
    private void Frame()
    {
        foreach (double x in new[] { 0.0, 5, 10 })
        {
            Column(x, 0);
            Column(x, 5);
            Beam($"{x},0,3", $"{x},5,3");
        }
        foreach (double y in new[] { 0.0, 5 })
        {
            Beam($"0,{y},3", $"5,{y},3");
            Beam($"5,{y},3", $"10,{y},3");
        }
        Beam("2.5,0,3", "2.5,5,3", "_Style=IPE_270");
        Beam("10,0,3", "12.5,0,4.5");
        Make("_-Wall _Style Outside_wall_350_mm _Height 2.5 0,5 10,5 _Enter _Enter", ObjectKind.Wall);
        Slab(-0.15, -0.125, 10.15, 5.125, "_Elevation 3.29");
    }

    [Test]
    public void AFrameLooksRight()
    {
        _ = Folder;
        AddLevel(3.29);
        Frame();
        BoundingBox all = new(-1, -1, 0, 12, 6, 4.5);
        Show("Perspective", all);
        Save("frame-3d", "Perspective", "Shaded");
        Show("Top", all);
        On("Floor 1", (p, _) => p.ToggleCut());
        Save("floor-plan-view", "Top", "Wireframe");
        Show("Top", new BoundingBox(4, 4.3, 0, 6, 5.5, 1));
        Save("floor-plan-view-column-in-wall", "Top", "Wireframe");
        On("Floor 1", (p, _) => p.ToggleCut());
        Plan(-1, -1, 12, 7, 20, 0);
        SavePicture("plan-drawing.png", new BoundingBox(19.5, -1, 0, 33.5, 8.5, 0), 2100, 1425);
        SavePicture("plan-drawing-detail.png", new BoundingBox(24.5, 5, 0, 27.5, 7, 0), 1500, 1000);
        OnPaper("plan-drawing-on-paper-1-50.png", new BoundingBox(20, 0, 0, 33, 8, 0));
        Line(-1, 2.5, 13, 2.5, 5, 7, "A");
        SectionOf("A", 20, -8);
        SavePicture("section-drawing.png", new BoundingBox(19.5, -9.5, 0, 34.5, -2, 0), 2100, 1050);
    }

    /// <summary>A beam of 5 m above the cut, in views that are 6, 20 and 60 m wide.</summary>
    [Test]
    public void TheLineOfABeamAboveLooksRightAtEveryScale()
    {
        _ = Folder;
        AddLevel(3);
        Wall(0, 0, 5, 0);
        Beam("0,0,2.7", "0,4,2.7");
        Beam("2.5,0,2.7", "2.5,4,2.7");
        Beam("0,4,2.7", "5,4,2.7");
        Activate("Top");
        On("Floor 1", (p, _) => p.ToggleCut());
        foreach (int width in new[] { 6, 20, 60 })
        {
            Show("Top", new BoundingBox(2.5 - (width / 2.0), 2 - (width / 3.2), 0, 2.5 + (width / 2.0), 2 + (width / 3.2), 1));
            Save($"beam-above-view-{width}-m-wide", "Top", "Wireframe");
        }
    }

    /// <summary>A layout with a detail at 1:50, as it prints.</summary>
    private static void OnPaper(string name, BoundingBox box)
    {
        RhinoPageView page = null!;
        OnRhino.Do(() =>
        {
            Doc.PageUnitSystem = Rhino.UnitSystem.Millimeters;
            page = Doc.Views.AddPageView("Plan", 297, 210);
            DetailViewObject detail = page.AddDetailView("Plan", new Point2d(10, 10), new Point2d(287, 200), DefinedViewportProjection.Top);
            detail.Viewport.ZoomBoundingBox(box);
            detail.CommitViewportChanges();
            detail.DetailGeometry.SetScale(1, Rhino.UnitSystem.Meters, 20, Rhino.UnitSystem.Millimeters);
            detail.CommitChanges();
            Doc.Views.ActiveView = page;
            page.SetPageAsActive();
            Doc.Views.Redraw();
        });
        Thread.Sleep(1000);
        OnRhino.Do(() =>
        {
            using System.Drawing.Bitmap picture = ViewCapture.CaptureToBitmap(new ViewCaptureSettings(page, 150)
            {
                OutputColor = ViewCaptureSettings.ColorMode.PrintColor,
                RasterMode = true,
            });
            picture.Save(Path.Combine(Folder, name));
            page.Close();
        });
    }

    [Test]
    public void LayeredWallsThatMeetLookRight()
    {
        _ = Folder;
        Type("_-Wall _Style Outside_wall_350_mm 0,0 3,0 3,-2 _Enter _Enter");
        Type("_-Wall _Style Outside_wall_350_mm 5,0 8,0 _Enter _Enter");
        Type("_-Wall _Style Outside_wall_350_mm 6.5,0 6.5,-2 _Enter _Enter");
        Type("_-Wall _Style Outside_wall_350_mm 10,-1 13,-1 _Enter _Enter");
        Type("_-Wall _Style Outside_wall_350_mm 11.5,0.5 11.5,-2.5 _Enter _Enter");
        AssertRight();
        Plan(-0.5, -3, 13.5, 1, 0, 5);
        SavePicture("layered-walls-corner-tee-crossing.png", new BoundingBox(-0.5, 4.5, 0, 14.5, 10, 0), 2400, 880);
    }

    [Test]
    public void WallsOfTwoHeightsLookRight()
    {
        _ = Folder;
        Type("_-Wall _Style Generic_300_mm _Height 2 0,0 3,0 _Enter _Enter");
        Type("_-Wall _Style Generic_300_mm _Height 3 3,0 3,-2 _Enter _Enter");
        AssertRight();
        Show("Perspective", new BoundingBox(1, -2, 0, 4, 0.5, 3));
        Save("corner-of-two-heights", "Perspective", "Shaded");
    }

    [Test]
    public void ThePanelAndTheWindowLookRight()
    {
        _ = Folder;
        Guid beam = Beam("0,0,3", "4,0,3");
        Form window = null!;
        OnRhino.Do(() =>
        {
            Tracked known = Models.Find(Doc)!.Get(beam)!;
            SettingsForm panel = SettingsForm.Open(Doc, ObjectKind.Beam, known.Record.Settings(), true)!;
            panel.Settings.Show(Doc, [SettingField.WithSizes(ObjectKind.Beam, known.Record.Settings(), known.Sizes, Doc)]);
            window = panel;
        });
        Picture(window, "beam-properties.png");
        OnRhino.Do(() =>
        {
            using PreviewConduit preview = new(Doc);
            ProfilesDialog dialog = new(Doc, new StyleDraft(Models.For(Doc), preview, ObjectKind.Beam));
            dialog.Select("IPE 270");
            Control content = dialog.Content;
            dialog.Content = null;
            window = new Form { Content = content, ClientSize = new Eto.Drawing.Size(760, 520), ShowActivated = false, Title = dialog.Title };
            window.Show();
        });
        Picture(window, "beam-styles.png");
    }
}
