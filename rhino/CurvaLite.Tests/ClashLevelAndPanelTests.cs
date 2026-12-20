using CurvaLite.Clashes;
using NUnit.Framework;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>The level's name in the clash filter, and the colours of a shown clash after the panel closes.</summary>
public sealed class ClashLevelAndPanelTests : DrawingsTest
{
    [Test]
    public void TheClashObjectsAndTheLevelFilterUseTheNameOfTheLevel()
    {
        string name = LevelName(GroundFloor);
        Dictionary<string, string> levels = OnRhino.Get(() => ClashObjectCache.Levels(Doc));
        Assert.That(levels.GetValueOrDefault(GroundFloor.ToString()), Is.EqualTo(name), "a stored level id gives the level name");
        Guid wall = Wall(0, 0, 4, 0);
        ClashObject item = OnRhino.Get(() => ClashObjects.Gather(Doc)).Single(o => o.Id == wall);
        Assert.That(item.Level, Is.Empty, "a wall with no level stored has no name, not an id");
        Assert.That(ClashObjects.Passes(item, new ClashSet { Levels = [name] }), Is.False);
        Assert.That(ClashObjects.Passes(item, new ClashSet()), Is.True, "no level filter keeps it");
    }

    [Test]
    public void ClosingThePanelClearsTheShownClash()
    {
        Box3(0, 0, 0, 1, 1, 1);
        Box3(0.5, 0, 0, 1.5, 1, 1);
        Clash found = OnRhino.Get(() =>
        {
            List<ClashObject> solids = [.. ClashObjects.Gather(Doc)];
            return ClashFinder.Run(new ClashTest { Hard = true }, solids, solids, Doc.ModelAbsoluteTolerance, CancellationToken.None).Single();
        });
        OnRhino.Do(() => ClashActions.Show(Doc, found));
        Assert.That(OnRhino.Get(() => ClashDisplay.Current.Clash), Is.Not.Null);
        OnRhino.Do(() =>
        {
            ClashesPanel panel = new();
            panel.Dispose();
        });
        Assert.That(OnRhino.Get(() => ClashDisplay.Current.Clash), Is.Null, "the panel clears the colours when it closes");
    }

    private static Guid Box3(double x1, double y1, double z1, double x2, double y2, double z2) => OnRhino.Get(() =>
        Doc.Objects.AddBrep(Brep.CreateFromBox(new BoundingBox(x1, y1, z1, x2, y2, z2))));
}
