using CurvaLite.Core;
using CurvaLite.UI;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>A test with railings.</summary>
public abstract class RailingsTest : PicturesTest
{
    protected const string BalusterStyle = "Balusters", BarStyle = "Horizontal bars";

    /// <summary>Three metres along x and two along y: six posts, and 26 and 18 balusters.</summary>
    protected const string Corner = "0,0 3,0 3,2";

    /// <summary>A railing through these clicks, each written as x,y or x,y,z. The command asks for the next start after each railing, so the second Enter ends it.</summary>
    private protected Guid Railing(string clicks, string options = "") =>
        Make($"_-Railing {options} {clicks} _Enter _Enter", ObjectKind.Railing);

    private protected Guid Bars(string clicks) => Railing(clicks, "_Style=Horizontal_bars");

    /// <summary>The boxes around the parts with this name, in the model.</summary>
    private protected static BoundingBox[] PartsOf(Guid railing, string name) => OnRhino.Get(() =>
    {
        InstanceObject block = (InstanceObject)Doc.Objects.FindId(railing);
        return block.InstanceDefinition.GetObjects().Where(p => p.Attributes.Name == name)
            .Select(p => p.Geometry.GetBoundingBox(block.InstanceXform)).ToArray();
    });

    private protected static BoundingBox[] Posts(Guid railing) => PartsOf(railing, "Posts");

    private protected static BoundingBox[] Infill(Guid railing) => PartsOf(railing, "Infill");

    private protected static BoundingBox[] Rail(Guid railing) => PartsOf(railing, "Top rail");

    /// <summary>The middle of each box in plan, rounded.</summary>
    private protected static (double X, double Y)[] Middles(BoundingBox[] boxes) =>
        [.. boxes.Select(b => (Math.Round(b.Center.X, 4) + 0.0, Math.Round(b.Center.Y, 4) + 0.0))];

    /// <summary>The points of the path of a railing, rounded.</summary>
    private protected static (double X, double Y, double Z)[] Path(Guid railing) =>
        [.. Known(railing).PathPoints!.Select(p => (Math.Round(p[0], 4), Math.Round(p[1], 4), Math.Round(p[2], 4)))];

    private protected static void InWindow(Action<RailingsDialog, StyleDraft> use) =>
        InWindow(ObjectKind.Railing, draft => new RailingsDialog(Doc, draft), use);

    private protected static RailingStyle StyleNamed(string name) =>
        OnRhino.Get(() => (RailingStyle)StyleStore.AllOf(Doc, ObjectKind.Railing).Single(s => s.Name == name));
}
