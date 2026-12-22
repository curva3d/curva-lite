using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.Drawings;
using CurvaLite.UI;
using Eto.Forms;
using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>What plans, live sections and drawings show of roofs, and pictures of roofs, their panel and their styles.</summary>
public sealed class RoofViewTests : SpacesTest
{
    private Guid Roof(double x1, double y1, double x2, double y2, string options = "") =>
        Make($"_-Roof {options} {Text(x1)},{Text(y1)} {Text(x2)},{Text(y2)} _Enter", ObjectKind.Roof);

    private static StylesWindow WindowOf(ObjectKind kind, StyleDraft draft) => kind switch
    {
        ObjectKind.Door => new DoorsDialog(Doc, draft),
        ObjectKind.Railing => new RailingsDialog(Doc, draft),
        _ => new StylesDialog(Doc, draft),
    };

    [Test]
    public void ARoofAboveTheCutShowsItsOutlineInAPlanUntilItIsProjection()
    {
        Guid roof = Roof(0, 0, 4, 3, "_Elevation 2.8");
        Guid plan = Plan(-1, -1, 5, 5, 10, 0);
        Assert.That(HasLine(plan, PartKind.OutlineAbove, 3, 1));
        PanelTests.Change(ObjectKind.Roof, [roof], "plan_visibility", "Projection");
        Assert.That(Note(plan), Does.Contain("Out of date"));
    }

    [Test]
    public void TheRidgeAndTheHipsOfARoofAreDrawnInAPlanThatLooksDownOnIt()
    {
        Roof(0, 0, 10, 6, "_Slope 10");
        Guid plan = Plan(-1, -1, 11, 7, 14, 0);
        // The ridge of this hip roof runs from 3,3 to 7,3, and the hips from the corners to its ends. The drawing
        // starts at -1,-1, so a point of it is 1 more in both directions.
        Assert.That(HasLine(plan, PartKind.Beyond, 6, 4), "the ridge");
        Assert.That(HasLine(plan, PartKind.Beyond, 2.5, 2.5), "a hip");
        Assert.That(HasLine(plan, PartKind.Beyond, 9.5, 5.5), "another hip");
    }

    [Test]
    public void TheSectionStyleOfOneRoofIsItsOwnAndStaysWhenItChanges()
    {
        Guid roof = Roof(0, 0, 10, 6, "_Type _Gable");
        OnRhino.Do(() =>
        {
            // As the Properties panel of Rhino does it.
            using SectionStyle style = new() { HatchIndex = Doc.HatchPatterns.CurrentHatchPatternIndex, HatchScale = 7 };
            ObjectAttributes attributes = Doc.Objects.FindId(roof).Attributes.Duplicate();
            attributes.SectionAttributesSource = ObjectSectionAttributesSource.FromObject;
            attributes.SetCustomSectionStyle(style);
            Doc.Objects.ModifyAttributes(roof, attributes, true);
        });
        PanelTests.Change(ObjectKind.Roof, [roof], "elevation", "1");
        OnRhino.Do(() =>
        {
            RhinoObject item = Doc.Objects.FindId(roof);
            RhinoObject part = ((InstanceObject)item).InstanceDefinition.GetObjects()[0];
            Assert.That(CutLook.Of(part, item)!.Scale, Is.EqualTo(7));
        });
    }

    [Test]
    public void ALiveSectionCutsARoofIntoOneFace()
    {
        Guid roof = Roof(0, 0, 10, 6, "_Type _Gable");
        Guid line = Line(-1, 3, 11, 3, 5, 5);
        OnRhino.Do(() =>
        {
            SectionViews.Set(Doc, View("Front").ActiveViewport, Models.Find(Doc)!.Get(line)!);
            Limit limit = SeenSpace.In(Doc, View("Front").ActiveViewport)!.SelectMany(p => p.Limits).First(l => Math.Abs(l.Keeps.Y) > 0.9
                && Math.Abs(l.Point.Y - 3) < 0.01);
            CutFace face = CutFaces.Of([Doc.Objects.FindId(roof)], limit).Single().Face;
            Assert.That(face.Outlines, Has.Length.EqualTo(1));
            Assert.That(face.Layers, Is.Not.Empty);
        });
    }

    [Test]
    public void ASectionAcrossTheRidgeDrawsTheLinesBetweenTheLayersAlongTheSlopes()
    {
        Guid roof = Roof(0, 0, 10, 6, "_Type _Gable");
        // The ridge runs along x, so a section along y at x = 5 goes across it and looks to the left, as the Right view does.
        Guid line = Line(5, -1, 5, 7, 3, 3);
        OnRhino.Do(() =>
        {
            SectionViews.Set(Doc, View("Right").ActiveViewport, Models.Find(Doc)!.Get(line)!);
            Limit limit = SeenSpace.In(Doc, View("Right").ActiveViewport)!.SelectMany(p => p.Limits).First(l => Math.Abs(l.Keeps.X) > 0.9
                && Math.Abs(l.Point.X - 5) < 0.01);
            CutFace face = CutFaces.Of([Doc.Objects.FindId(roof)], limit).Single().Face;
            Assert.That(face.Layers, Has.Length.GreaterThanOrEqualTo(2), "a line for each slope");
            Assert.That(face.Layers.All(l => Math.Abs(l.From.Z - l.To.Z) > 0.5), Is.True, "they climb with the slopes: " + string.Join(" ", face.Layers.Select(l => $"({l.From.X:0.###},{l.From.Y:0.###},{l.From.Z:0.###})-({l.To.X:0.###},{l.To.Y:0.###},{l.To.Z:0.###})")));
        });
    }

    [Test]
    public void APlanCutsASlopingRoofAtTheCutHeightOfItsLevel()
    {
        Roof(0, 0, 10, 6, "_Type _Gable _Slope 45");
        Guid plan = Plan(-1, -1, 11, 7, 14, 0);
        BoundingBox fills = Parts(plan, PartKind.Fill).Select(p => p.GetBoundingBox(true)).Aggregate(BoundingBox.Empty, BoundingBox.Union);
        Assert.That(fills.IsValid, Is.True, "something is cut");
        // The eaves are at the lowest and the ridge is above the cut, so the cut is a band on each slope.
        Assert.That(fills.Min.Y, Is.InRange(0.0, 2.5));
        Assert.That(fills.Max.Y, Is.InRange(3.5, 6.0));
        Assert.That(IsFilled(plan, 5, 3), Is.False, "the ridge is above the cut");
    }

    [Test]
    public void PicturesOfARoofItsPanelAndItsStyles()
    {
        _ = Folder;
        Guid roof = Roof(0, 0, 10, 6);
        Roof(12, 0, 22, 6, "_Type _Gable");
        Roof(24, 0, 34, 6, "_Type _Shed _Slope 15");
        BoundingBox all = Ids(ObjectKind.Roof).Select(Box).Aggregate(BoundingBox.Union);
        all.Inflate(0.5);
        Show("Perspective", all);
        Save("roofs-3d", "Perspective", "Shaded");
        Show("Top", all);
        Save("roofs-top", "Top", "Wireframe");
        Form window = null!;
        OnRhino.Do(() =>
        {
            Tracked known = Models.Find(Doc)!.Get(roof)!;
            SettingsPage page = new(ObjectKind.Roof);
            page.Show(Doc, [roof]);
            window = new Form { Title = "Roof", Content = (Control)page.PageControl, ClientSize = new Eto.Drawing.Size(360, 700), ShowActivated = false };
            window.Show();
            Assert.That(known.Kind, Is.EqualTo(ObjectKind.Roof));
        });
        Picture(window, "roof-panel.png");
        // The styles window of each kind with layers, so that the roof's can be compared with the others.
        foreach (ObjectKind kind in new[] { ObjectKind.Roof, ObjectKind.Slab, ObjectKind.Wall, ObjectKind.Door, ObjectKind.Railing })
        {
            OnRhino.Do(() =>
            {
                using PreviewConduit preview = new(Doc);
                StylesWindow dialog = WindowOf(kind, new StyleDraft(Models.For(Doc), preview, kind));
                Control content = dialog.Content;
                dialog.Content = null;
                window = new Form { Content = content, ClientSize = new Eto.Drawing.Size(800, 640), ShowActivated = false, Title = dialog.Title };
                window.Show();
                Assert.That(dialog.Picture.Drawn.Sum(d => d.Lines.Length), Is.GreaterThan(0), kind.ToString());
            });
            Picture(window, $"styles-{kind.ToString().ToLowerInvariant()}.png");
        }
    }
}
