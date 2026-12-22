namespace CurvaLite.UI;

/// <summary>A way of making an object that the insert window offers.</summary>
/// <param name="Name">What its button says.</param>
/// <param name="Option">Its option on the command line. The way in which a command starts has none, and is <see cref="First"/>.</param>
/// <param name="Icon">What its button shows.</param>
internal sealed record MakingWay(string Name, string Option, WayIcon Icon)
{
    /// <summary>The way in which a command starts.</summary>
    public const string First = "";

    public const string OnEdge = "3Point", FromCurves = "FromCurves", FromSurface = "FromSurface", FromSurfaces = "FromSurfaces", AtPoint = "Point";

    /// <summary>The ways of making a kind of object. None when there is only one.</summary>
    public static MakingWay[] Of(ObjectKind kind) => kind switch
    {
        ObjectKind.Slab =>
        [
            new("Two corners", First, WayIcon.Corners), new("Three points", OnEdge, WayIcon.ThreePoints),
            new("Curves", FromCurves, WayIcon.ClosedCurves), new("Surfaces", FromSurface, WayIcon.Surfaces),
        ],
        ObjectKind.Roof =>
        [
            new("Two corners", First, WayIcon.Corners), new("Three points", OnEdge, WayIcon.ThreePoints),
            new("Curves", FromCurves, WayIcon.ClosedCurves),
        ],
        ObjectKind.Space =>
        [
            new("Point in a room", First, WayIcon.Room), new("Curves", FromCurves, WayIcon.ClosedCurves), new("Surfaces", FromSurfaces, WayIcon.Surfaces),
        ],
        ObjectKind.Tag => [new("Selected objects", First, WayIcon.Objects), new("One by one", AtPoint, WayIcon.Place)],
        ObjectKind.Door or ObjectKind.Opening or ObjectKind.Window => [new("Points", First, WayIcon.Points), new("Curves", FromCurves, WayIcon.Curves)],
        ObjectKind.Wall or ObjectKind.CurtainWall or ObjectKind.Beam or ObjectKind.Railing or ObjectKind.Guide =>
            [new("Points", First, WayIcon.Points), new("Curves", FromCurves, WayIcon.Curves)],
        _ => [],
    };
}
