using Rhino;
using Rhino.Display;
using Rhino.Geometry;

namespace CurvaLite.Clashes;

/// <summary>
/// Draws the clash that the user chose: both objects blue, and the problem red. It is drawn only in the document it
/// belongs to, and is cleared when that document changes or closes. Nothing in the model changes.
/// </summary>
internal sealed class ClashDisplay : DisplayConduit
{
    private static readonly DisplayMaterial Blue = new(System.Drawing.Color.FromArgb(0, 102, 255));

    private static readonly DisplayMaterial Red = new(System.Drawing.Color.Red);

    private static Clash? shown;

    private static RhinoDoc? shownIn;

    /// <summary>Show a clash of a document, or clear it with null.</summary>
    public static void Show(RhinoDoc doc, Clash? clash)
    {
        shown = clash;
        shownIn = clash is null ? null : doc;
    }

    /// <summary>The clash that is shown, and the document it is shown in.</summary>
    public static (RhinoDoc? Doc, Clash? Clash) Current => (shownIn, shown);

    /// <summary>Clear the shown clash when it is in this document.</summary>
    public static void Clear(RhinoDoc doc)
    {
        if (shownIn == doc)
        {
            Show(doc, null);
        }
    }

    /// <inheritdoc/>
    protected override void PostDrawObjects(DrawEventArgs e)
    {
        if (shown is not { } clash || shownIn is null || shownIn != RhinoDoc.ActiveDoc)
        {
            return;
        }
        foreach (Brep solid in clash.A.Solids.Concat(clash.B.Solids))
        {
            e.Display.DrawBrepShaded(solid, Blue);
        }
        foreach (Brep part in clash.Overlap)
        {
            e.Display.DrawBrepShaded(part, Red);
        }
        if (!clash.Hard && !clash.Unchecked)
        {
            e.Display.DrawLine(clash.Gap, System.Drawing.Color.Red, 3);
        }
    }

    /// <summary>The shapes must count in the box of the view, or Rhino clips them.</summary>
    protected override void CalculateBoundingBox(CalculateBoundingBoxEventArgs e)
    {
        if (shown is not { } clash || shownIn != RhinoDoc.ActiveDoc)
        {
            return;
        }
        foreach (Brep solid in clash.A.Solids.Concat(clash.B.Solids).Concat(clash.Overlap))
        {
            e.IncludeBoundingBox(solid.GetBoundingBox(true));
        }
        if (!clash.Hard && !clash.Unchecked)
        {
            e.IncludeBoundingBox(new BoundingBox(clash.Gap.From, clash.Gap.To));
        }
    }
}
