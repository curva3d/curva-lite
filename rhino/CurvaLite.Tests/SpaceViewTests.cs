using CurvaLite.Drawings;
using NUnit.Framework;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>What floor plans, sections and drawings show of spaces.</summary>
public sealed class SpaceViewTests : SpacesTest
{
    private static double Covered(Guid drawing) => Parts(drawing, PartKind.SpaceHatch).Cast<Hatch>().Sum(h => h.Get3dCurves(true).Sum(Size) - h.Get3dCurves(false).Sum(Size));

    private static double Size(Curve loop) => AreaMassProperties.Compute(loop).Area;

    [Test]
    public void APlanDrawingShowsTheHatchAndTheLabelOfItsLevel()
    {
        Guid upper = AddLevel(3);
        Walls(0, 0, 6, 4);
        Guid space = Space(2, 2, "_Style=Room");
        Space(2, 2, "_Style=Room _Elevation=3");
        Guid plan = Plan(-1, -1, 8, 5, 10, 0);
        Assert.That(Covered(plan), Is.EqualTo(SixByFour).Within(1e-3));
        Assert.That(Label(space), Is.EqualTo(new[] { "New space", "21.09 m²" }), "the label's own text; the plan draws it");
        Assert.That(HasLine(plan, PartKind.SpaceOutline, 3, 1.15));
        Rhino.DocObjects.ObjectAttributes look = OnRhino.Get(() => Placed(plan).Block.InstanceDefinition.GetObjects().First(p => p.Attributes.Name == "SpaceHatch").Attributes);
        Assert.That((look.ObjectColor.ToArgb() & 0xffffff, look.DisplayOrder), Is.EqualTo((0xe6ebf0, -2)));
        Assert.That(Note(plan), Is.EqualTo("Up to date."));
        OneAction(() => PanelTests.Change(CurvaLite.ObjectKind.Space, [space], "name", "Hall"));
        Assert.That(Note(plan), Does.Contain("Out of date"));
        OneAction(() => Type("_UpdateDrawings"));
        Assert.That(Parts(plan, PartKind.SpaceLabel), Has.Length.EqualTo(11));
        OneAction(() => DrawingsTest.Set(plan, "title", "Ground floor"));
        Assert.That(Covered(plan), Is.EqualTo(SixByFour).Within(1e-3));
        Assert.That(OnRhino.Get(() => Placed(plan).Block.InstanceDefinition.GetObjects().First(p => p.Attributes.Name == "SpaceHatch").Attributes.ObjectColor.ToArgb() & 0xffffff), Is.EqualTo(0xe6ebf0));
        DrawingsTest.Set(plan, "view_depth", "No projection");
        Assert.That(Covered(plan), Is.EqualTo(SixByFour).Within(1e-3));
        OnRhino.Do(() => Doc.Objects.Hide(space, true));
        OneAction(() => Type("_UpdateDrawings"));
        Assert.That(Covered(plan), Is.Zero, "a hidden space");
        Assert.That(upper, Is.Not.EqualTo(Guid.Empty));
    }

    [Test]
    public void APlanOfAPartTrimsTheHatchAndLeavesOutALabelOutsideIt()
    {
        Walls(0, 0, 6, 4);
        Space(5, 2, "_Style=Room");
        Guid plan = Plan(-1, -1, 3, 5, 10, 0);
        Assert.That(Covered(plan), Is.EqualTo(2.85 * 3.7).Within(1e-3));
        Assert.That(Parts(plan, PartKind.SpaceLabel), Is.Empty);
    }

    /// <summary>In a floor plan the cut walls lie over the edge of a room, and the outline of what is selected must still show.</summary>
    [Test]
    public void TheOutlineOfASelectedSpaceIsOnTopOfTheCutWalls()
    {
        Walls(0, 0, 6, 4);
        Guid space = Space(2, 2, "_Style=Room");
        Show("Top", new BoundingBox(-1, -1, 0, 7, 5, 3));
        On("Floor 1", (p, _) => p.ToggleCut());
        int Chosen() => OnRhino.Get(() =>
        {
            Rhino.Display.RhinoView view = View("Top");
            System.Drawing.Color colour = Rhino.ApplicationSettings.AppearanceSettings.SelectedObjectColor;
            using System.Drawing.Bitmap picture = view.CaptureToBitmap(view.ActiveViewport.Size, Rhino.Display.DisplayModeDescription.FindByName("Shaded"));
            // Halfway the length of the room, at both long edges.
            return new[] { 0.15, 3.85 }.Count(y =>
            {
                Point2d at = view.ActiveViewport.WorldToClient(new Point3d(1, y, 0));
                return Enumerable.Range(-3, 7).Select(d => picture.GetPixel((int)at.X, (int)at.Y + d))
                    .Any(c => Math.Abs(c.R - colour.R) + Math.Abs(c.G - colour.G) + Math.Abs(c.B - colour.B) < 60);
            });
        });
        Assert.That(Chosen(), Is.Zero);
        Select(space);
        Assert.That(Chosen(), Is.EqualTo(2));
    }

    [Test]
    public void AFloorPlanShowsOnlyTheSpacesOfItsLevelAndTheOutlineWhereTheStyleSays()
    {
        AddLevel(3);
        Walls(0, 0, 6, 4);
        Guid space = Space(1.5, 2, "_Style=Room");
        Space(1.5, 2, "_Style=Room_with_lines _Elevation=3");
        Show("Top", new BoundingBox(-1, -1, 0, 7, 5, 3));
        On("Floor 1", (p, _) => p.ToggleCut());
        Select();
        System.Drawing.Color hatch = Colour("Top", new(5, 1, 0), "Shaded");
        Assert.That((hatch.R, hatch.G, hatch.B), Is.EqualTo((0xe6, 0xeb, 0xf0)));
        Assert.That(OnRhino.Get(() => Ids(CurvaLite.ObjectKind.Space).Select(id => SeenSpace.Shows(Doc.Objects.FindId(id), View("Top").ActiveViewport)).Order().ToArray()),
            Is.EqualTo(new[] { false, true }));
        DrawnOutline(space, "Top", true);
        DrawnOutline(space, "Perspective", false);
        Edit(CurvaLite.Core.Edits.ChangeStyle(Room, StyleNamed(Room) with { OutlineInPlan = false, OutlineElsewhere = true }, CurvaLite.ObjectKind.Space));
        DrawnOutline(space, "Top", false);
        DrawnOutline(space, "Perspective", true);
        Edit(CurvaLite.Core.Edits.ChangeStyle(Room, StyleNamed(Room) with { OutlineInPlan = true }, CurvaLite.ObjectKind.Space));
        Assert.That(PartsOf(space, "Outline"), Has.Length.EqualTo(1), "an ordinary curve when every view shows it");
    }

    private static void DrawnOutline(Guid space, string view, bool isShown) => Assert.That(OnRhino.Get(() =>
        CurvaLite.Display.SpaceOutlines.Shows(Models.Find(Doc)!.Get(space)!.Space!, View(view).ActiveViewport)), Is.EqualTo(isShown), view);

    [Test]
    public void ASectionDoesNotShowSpaces()
    {
        Walls(0, 0, 6, 4);
        Guid space = Space(2, 2);
        Line(3, -1, 3, 5, 7, 0, "A");
        Guid section = SectionOf("A", 10, 0);
        Assert.That(Enum.GetValues<PartKind>().Where(k => k.ToString().StartsWith("Space")).SelectMany(k => Parts(section, k)), Is.Empty);
        PanelTests.Change(CurvaLite.ObjectKind.Space, [space], "name", "Hall");
        Assert.That(Note(section), Is.EqualTo("Up to date."));
        Section(Ids(CurvaLite.ObjectKind.Section)[0], p => p.Set());
        Assert.That(OnRhino.Get(() => SeenSpace.Shows(Doc.Objects.FindId(space), Doc.Views.ActiveView.ActiveViewport)), Is.False);
    }
}
