using Rhino;
using Rhino.Display;

namespace CurvaLite.Display;

/// <summary>
/// Keeps a view active. When this plug-in loaded together with Rhino, whatever it does then, Rhino has no active view after a layout
/// closes. Every question for a point then stops at once, and Rhino's own Line waits for ever.
/// </summary>
internal static class ActiveViews
{
    /// <summary>Make a view active when none is: a view of the model if there is one, as Rhino itself does without the plug-in.</summary>
    public static void Keep(RhinoDoc? doc)
    {
        if (doc is null || doc.Views.ActiveView is not null)
        {
            return;
        }
        RhinoView[] views = [.. doc.Views];
        RhinoView[] ofModel = [.. views.Where(v => v is not RhinoPageView)];
        if ((ofModel.FirstOrDefault(v => v.Maximized) ?? ofModel.FirstOrDefault(v => v.ActiveViewport.IsPerspectiveProjection)
            ?? ofModel.FirstOrDefault() ?? views.FirstOrDefault()) is { } view)
        {
            doc.Views.ActiveView = view;
        }
    }
}
