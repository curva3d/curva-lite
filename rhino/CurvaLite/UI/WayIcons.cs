using Eto.Drawing;

namespace CurvaLite.UI;

/// <summary>What the button of a way of making shows.</summary>
internal enum WayIcon
{
    Corners,
    ThreePoints,
    Points,
    Curves,
    ClosedCurves,
    Surfaces,
    Room,
    Objects,
    Place,
}

/// <summary>The icons of the ways of making: what the user gives is orange, what is made of it is blue.</summary>
internal static class WayIcons
{
    /// <summary>They are drawn four times as large as they show, so that they are sharp on any screen.</summary>
    private const int Size = 20, Sharp = 4;

    public static Image Of(WayIcon icon)
    {
        using System.Drawing.Bitmap picture = Icons.Picture(FileOf(icon), new(Size * Sharp, Size * Sharp), Rhino.Runtime.HostUtils.RunningInDarkMode);
        return new Icon(Sharp, new Bitmap(Icons.Png(picture)));
    }

    public static string FileOf(WayIcon icon) => icon switch
    {
        WayIcon.Corners => "way-corners",
        WayIcon.ThreePoints => "way-three-points",
        WayIcon.Points => "way-points",
        WayIcon.Curves => "way-curves",
        WayIcon.ClosedCurves => "way-closed-curves",
        WayIcon.Surfaces => "way-surfaces",
        WayIcon.Room => "way-room",
        WayIcon.Objects => "way-objects",
        _ => "way-place",
    };
}
