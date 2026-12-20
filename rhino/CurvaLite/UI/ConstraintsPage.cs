using System.Text.Json.Nodes;
using CurvaLite.Core;
using Eto.Forms;
using Rhino;
using Rhino.DocObjects;
using Rhino.UI;

namespace CurvaLite.UI;

/// <summary>
/// The page <c>Constraints</c> of Rhino's Properties panel, with both links of an object: to its level and to the guides it
/// lies on. Both are on at the start and mean the same way round. Off means the object stays where it is when a level or a
/// guide moves. The page is there for every object that a guide can hold, also for plain Rhino objects, which have no level link.
/// </summary>
internal sealed class ConstraintsPage : ObjectPropertiesPage
{
    private readonly CheckBox toGuides = new() { Text = "Link to guides", ThreeState = true };
    private readonly CheckBox toLevels = new() { Text = "Link to levels", ThreeState = true };
    private readonly FittingPage page;
    private RhinoDoc? doc;
    private Guid[] ids = [];
    private bool isShowing;

    public ConstraintsPage()
    {
        toGuides.CheckedChanged += (_, _) => Guard.Run(ChangeGuides);
        toLevels.CheckedChanged += (_, _) => Guard.Run(ChangeLevels);
        // Rhino asks for the control more than once, and a new one each time would leave the one that shows empty.
        page = new FittingPage(new Panel
        {
            Content = new TableLayout(toLevels, toGuides) { Spacing = new Eto.Drawing.Size(0, 4) },
            Padding = new Eto.Drawing.Padding(8),
        });
    }

    /// <inheritdoc/>
    public override string EnglishPageTitle => "Constraints";

    /// <inheritdoc/>
    public override object PageControl => page;

    /// <summary>The box for the guides, for tests.</summary>
    internal CheckBox Box => toGuides;

    /// <summary>The box for the levels, for tests.</summary>
    internal CheckBox LevelBox => toLevels;

    /// <inheritdoc/>
    public override System.Drawing.Icon PageIcon(System.Drawing.Size sizeInPixels) => Icons.Make(ObjectKind.Guide, sizeInPixels);

    /// <inheritdoc/>
    public override bool ShouldDisplay(ObjectPropertiesPageEventArgs e) => Selected(e).Length > 0;

    /// <inheritdoc/>
    public override void UpdatePage(ObjectPropertiesPageEventArgs e)
    {
        Use(e.Document, Selected(e));
    }

    /// <summary>Show the page for objects of a document.</summary>
    internal void Use(RhinoDoc document, Guid[] these)
    {
        doc = document;
        Show(these);
    }

    /// <summary>Guides, tags and drawings do not stand on guides; everything else can.</summary>
    private static Guid[] Selected(ObjectPropertiesPageEventArgs e) => [.. e.Objects.Where(o => CanFollow(o, e.Document)).Select(o => o.Id)];

    private static bool CanFollow(RhinoObject item, RhinoDoc doc) => Models.Find(doc)?.Get(item.Id) is { } known
        ? known.Kind is not (ObjectKind.Guide or ObjectKind.Tag or ObjectKind.Section or ObjectKind.Space)
        : item is not InstanceObject;

    /// <summary>Show what these objects are linked to.</summary>
    internal void Show(Guid[] these)
    {
        isShowing = true;
        ids = these;
        int free = these.Count(id => doc?.Objects.FindId(id) is { } item && GuideMoves.IsFree(item));
        toGuides.Checked = free == 0 ? true : free == these.Length ? false : null;
        // Plain Rhino objects have no level link.
        bool[] levels = [.. these.Select(LevelLinkOf).OfType<bool>()];
        toLevels.Enabled = levels.Length > 0;
        toLevels.Checked = levels.Length == 0 ? true : levels.All(l => l) ? true : levels.All(l => !l) ? false : null;
        isShowing = false;
    }

    private bool? LevelLinkOf(Guid id) =>
        doc is null ? null : Models.Find(doc)?.Get(id)?.Record.Settings()["link_to_level"]?.GetValue<bool>();

    private void ChangeGuides()
    {
        if (isShowing || doc is null || toGuides.Checked is not { } isLinked)
        {
            return;
        }
        uint record = doc.BeginUndoRecord(isLinked ? "Follow guides" : "Let go from guides");
        try
        {
            GuideMoves.SetFree(doc, ids, !isLinked);
        }
        finally
        {
            doc.EndUndoRecord(record);
        }
    }

    private void ChangeLevels()
    {
        if (isShowing || doc is null || toLevels.Checked is not { } isLinked || Models.Find(doc) is not { } model)
        {
            return;
        }
        // Doors, windows and openings share one edit, as do columns and beams.
        JsonObject[] edits = [.. ids.Select(model.Get).OfType<Tracked>().GroupBy(t => t.Kind switch
            {
                ObjectKind.Opening or ObjectKind.Window => ObjectKind.Door,
                ObjectKind.Beam => ObjectKind.Column,
                _ => t.Kind,
            })
            .Select(g => Edits.Change(g.Key, g.Select(t => t.Record.Id), "link_to_level", JsonValue.Create(isLinked)))];
        if (edits.Length > 0)
        {
            model.EditAsAction(isLinked ? "Link to levels" : "Unlink from levels", edits);
        }
        Show(ids);
    }
}
