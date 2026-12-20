using Eto.Forms;
using Rhino;
using Rhino.DocObjects;
using Rhino.UI;

namespace CurvaLite.UI;

/// <summary>
/// The page of Rhino's Properties panel that lets objects go from their guides, so that they stay when a guide moves. It
/// is there for every object that a guide can hold, also for plain Rhino objects.
/// </summary>
internal sealed class GuideFreePage : ObjectPropertiesPage
{
    private readonly CheckBox free = new() { Text = "Let go from guides", ThreeState = true };
    private readonly FittingPage page;
    private RhinoDoc? doc;
    private Guid[] ids = [];
    private bool isShowing;

    public GuideFreePage()
    {
        free.CheckedChanged += (_, _) => Guard.Run(Change);
        // Rhino asks for the control more than once, and a new one each time would leave the one that shows empty.
        page = new FittingPage(new Panel { Content = free, Padding = new Eto.Drawing.Padding(8) });
    }

    /// <inheritdoc/>
    public override string EnglishPageTitle => "Guides";

    /// <inheritdoc/>
    public override object PageControl => page;

    /// <summary>The box, for tests.</summary>
    internal CheckBox Box => free;

    /// <inheritdoc/>
    public override System.Drawing.Icon PageIcon(System.Drawing.Size sizeInPixels) => Icons.Make(ObjectKind.Guide, sizeInPixels);

    /// <inheritdoc/>
    public override bool ShouldDisplay(ObjectPropertiesPageEventArgs e) => Selected(e).Length > 0;

    /// <inheritdoc/>
    public override void UpdatePage(ObjectPropertiesPageEventArgs e)
    {
        (doc, ids) = (e.Document, Selected(e));
        Show([.. e.Objects.Where(o => ids.Contains(o.Id))]);
    }

    /// <summary>Guides, tags and drawings do not stand on guides; everything else can.</summary>
    private static Guid[] Selected(ObjectPropertiesPageEventArgs e) => [.. e.Objects.Where(o => CanFollow(o, e.Document)).Select(o => o.Id)];

    private static bool CanFollow(RhinoObject item, RhinoDoc doc) => Models.Find(doc)?.Get(item.Id) is { } known
        ? known.Kind is not (ObjectKind.Guide or ObjectKind.Tag or ObjectKind.Section or ObjectKind.Space)
        : item is not InstanceObject;

    private void Show(RhinoObject[] items)
    {
        isShowing = true;
        int count = items.Count(GuideMoves.IsFree);
        free.Checked = count == 0 ? false : count == items.Length ? true : null;
        isShowing = false;
    }

    private void Change()
    {
        if (isShowing || doc is null || free.Checked is not { } isFree)
        {
            return;
        }
        uint record = doc.BeginUndoRecord(isFree ? "Let go from guides" : "Follow guides");
        try
        {
            GuideMoves.SetFree(doc, ids, isFree);
        }
        finally
        {
            doc.EndUndoRecord(record);
        }
    }
}
