using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.Drawings;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>Plan visibility, as docs/behaviour/31 says: hidden, projection, or projection with overhead.</summary>
public sealed class PlanVisibilityTests : SpacesTest
{
    [Test]
    public void AHiddenWallIsInNoFloorPlanAndInNoPlanDrawing()
    {
        Guid wall = Wall(0, 0, 4, 0);
        Wall(0, 3, 4, 3);
        Guid plan = Plan(-1, -1, 5, 5, 10, 0);
        Assert.That(IsFilled(plan, 3, 1));
        Show("Top", new BoundingBox(-1, -1, 0, 5, 5, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        Select();
        bool Shows() => OnRhino.Get(() => SeenSpace.Shows(Doc.Objects.FindId(wall), View("Top").ActiveViewport));
        Assert.That(Shows());
        OneAction(() => PanelTests.Change(ObjectKind.Wall, [wall], "plan_visibility", "Hidden"));
        Assert.That(Shows(), Is.False);
        Assert.That(IsSeen("Top", new Point3d(2, 0.15, 1.4), "Wireframe"), Is.False);
        Assert.That(Note(plan), Does.Contain("Out of date"));
        On("Floor 1", (p, _) => p.ToggleCut());
        Assert.That(Shows(), "without the cut it is there");
        Guid next = Plan(-1, -1, 5, 5, 20, 0);
        Assert.That((IsFilled(next, 3, 1), IsFilled(next, 3, 4)), Is.EqualTo((false, true)));
    }

    [TestCase(ObjectKind.CurtainWall, "_-CurtainWall 0,0 4,0 _Enter _Enter")]
    [TestCase(ObjectKind.Railing, "_-Railing 0,0 4,0 _Enter _Enter")]
    [TestCase(ObjectKind.Stair, "_-Stair 0,0 5,0 _Enter _Enter")]
    public void AHiddenCurtainWallRailingOrStairIsNotSeenWhereTheFloorPlanCuts(object of, string macro)
    {
        ObjectKind kind = (ObjectKind)of;
        Guid id = Make(macro, kind);
        Show("Top", new BoundingBox(-1, -1, 0, 6, 2, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        Select();
        bool Shows() => OnRhino.Get(() => SeenSpace.Shows(Doc.Objects.FindId(id), View("Top").ActiveViewport));
        Assert.That(Shows());
        OneAction(() => PanelTests.Change(kind, [id], "plan_visibility", "Hidden"));
        Assert.That(Shows(), Is.False);
        On("Floor 1", (p, _) => p.ToggleCut());
        Assert.That(Shows(), "without the cut it is there");
    }

    [Test]
    public void ASlabAboveTheCutShowsItsOutline()
    {
        Guid slab = Slab(0, 0, 4, 3);
        Set(slab, "elevation", 2.8);
        Guid plan = Plan(-1, -1, 5, 5, 10, 0);
        Assert.That(HasLine(plan, PartKind.OutlineAbove, 3, 1));
        Assert.That(Parts(plan, PartKind.OutlineAbove).OfType<Curve>().Sum(c => c.GetLength()), Is.EqualTo(14).Within(1e-6));
        Show("Top", new BoundingBox(-0.2, -0.2, 0, 0.8, 0.2, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        Select();
        // It is dashed, so one of a few places next to each other has a dash.
        bool HasDash() => Enumerable.Range(0, 10).Any(i => IsSeen("Top", new Point3d(0.3 + (i * 0.01), 0, 2.8), "Wireframe"));
        Assert.That(HasDash());
        PanelTests.Change(ObjectKind.Slab, [slab], "plan_visibility", "Projection");
        Assert.That(HasDash(), Is.False);
        Assert.That(Note(plan), Does.Contain("Out of date"));
    }

    [Test]
    public void AWallAboveTheCutShowsItsOutlineAndChangingItsPlanVisibilityOutdatesThePlan()
    {
        Guid wall = Wall(0, 0, 4, 0);
        PanelTests.Change(ObjectKind.Wall, [wall], "elevation", "2.8");
        PanelTests.Change(ObjectKind.Wall, [wall], "plan_visibility", "Projection with overhead");
        Guid plan = Plan(-1, -1, 5, 5, 10, 0);
        Assert.That(Parts(plan, PartKind.OutlineAbove).OfType<Curve>().Sum(c => c.GetLength()), Is.EqualTo(8.6).Within(1e-6), "the outline of 4 by 0.3 m");
        Assert.That(Parts(plan, PartKind.Fill), Is.Empty, "it is not cut");
        PanelTests.Change(ObjectKind.Wall, [wall], "plan_visibility", "Projection");
        Assert.That(Note(plan), Does.Contain("Out of date"));
    }

    [Test]
    public void TheFileHasOneLookForWhatIsAbove()
    {
        Guid beam = Beam("0,0,2.8", "4,0,2.8");
        OnRhino.Do(() =>
        {
            DocumentLayersPage page = new(Doc);
            _ = page.PageControl;
            page.Overhead.HasColour.Checked = true;
            page.Overhead.Colour.Value = Eto.Drawing.Colors.Red;
            page.Overhead.PrintWidth.Value = 0.35;
            page.Overhead.LineType.SelectedIndex = page.Overhead.LineType.DataStore.Cast<string>().ToList().IndexOf("Continuous");
            page.OnApply();
        });
        Guid plan = Plan(-1, -1, 5, 1, 10, 0);
        (int colour, double width, string line) = OnRhino.Get(() =>
        {
            Rhino.DocObjects.ObjectAttributes look = Placed(plan).Block.InstanceDefinition.GetObjects().Single(o => o.Attributes.Name == "Above").Attributes;
            return (look.ObjectColor.ToArgb(), look.PlotWeight, Doc.Linetypes[look.LinetypeIndex].Name);
        });
        Assert.That((colour, width, line), Is.EqualTo((System.Drawing.Color.FromArgb(255, 0, 0).ToArgb(), 0.35, "Continuous")));
        Show("Top", new BoundingBox(-0.2, -0.2, 0, 0.8, 0.2, 1));
        On("Floor 1", (p, _) => p.ToggleCut());
        Select();
        Assert.That(Enumerable.Range(0, 10).All(i => IsSeen("Top", new Point3d(0.3 + (i * 0.01), 0, 2.8), "Wireframe")), "no gaps");
        Assert.That(OnRhino.Get(() => Doc.Objects.FindId(beam).IsValid));
        // The page without changes takes it away again.
        OnRhino.Do(() => new OverheadLook().Save(Doc));
        Assert.That(OnRhino.Get(() => new DocumentText(Doc, "Overhead").Value), Is.Null);
    }

    [Test]
    public void DoorsHaveItInThePropertiesAndNotInTheInsertWindow() => OnRhino.Do(() =>
    {
        foreach (ObjectKind kind in new[] { ObjectKind.Door, ObjectKind.Window, ObjectKind.Opening })
        {
            Assert.That(SettingField.OfNew(kind).Select(f => f.Key), Does.Not.Contain("plan_visibility"));
            Assert.That(SettingField.OfDrawn(kind).Select(f => f.Key), Does.Contain("plan_visibility"));
        }
        Assert.That(SettingField.OfNew(ObjectKind.Beam).Select(f => f.Key), Does.Contain("plan_visibility"));
        Assert.That(SettingField.Starting(ObjectKind.Beam)["plan_visibility"]!.GetValue<string>(), Is.EqualTo("overhead"));
        Assert.That(SettingField.Starting(ObjectKind.Column)["plan_visibility"]!.GetValue<string>(), Is.EqualTo("projection"));
    });
}
