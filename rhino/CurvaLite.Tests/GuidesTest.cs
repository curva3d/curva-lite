using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>A test with guides.</summary>
public abstract class GuidesTest : TagsTest
{
    private protected Guid Guide(double x1, double y1, double x2, double y2, string options = "") =>
        Make($"_-Guide {options} {Text(x1)},{Text(y1)} {Text(x2)},{Text(y2)} _Enter", ObjectKind.Guide);

    private protected static string GuideLabelOf(Guid guide) => Setting(guide, "name")!.GetValue<string>();

    private protected static JsonObject MoveBy(double x, double y = 0) => new() { ["kind"] = "move", ["by"] = Edits.Numbers(x, y, 0) };

    /// <summary>Move objects with Rhino's own command.</summary>
    private protected void MoveWithRhino(Guid[] ids, double x, double y = 0)
    {
        Select(ids);
        Type($"_Move 0,0,0 {Text(x)},{Text(y)},0");
        Select();
    }

    /// <summary>The middle of a block's box in plan.</summary>
    private protected static Point3d Middle(Guid id)
    {
        Point3d centre = Box(id).Center;
        return new Point3d(centre.X, centre.Y, 0);
    }

    /// <summary>The guides that a view from aside shows, looking that way.</summary>
    private protected static DrawnGuide[] SeenFromAside(double x, double y) =>
        OnRhino.Get(() => Models.For(Doc).Core.SeenGuides([x, y], null));
}
