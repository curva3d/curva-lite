using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.UI;

namespace CurvaLite.UI;

/// <summary>The page of Rhino's Properties panel for one kind of object. It changes all selected ones together.</summary>
internal sealed class SettingsPage : ObjectPropertiesPage
{
    private readonly ObjectKind kind;
    private readonly SettingsControl control;
    private RhinoDoc? doc;
    private Guid[] ids = [];

    public SettingsPage(ObjectKind kind)
    {
        this.kind = kind;
        control = new SettingsControl(SettingField.OfDrawn(kind));
        control.Changed += Change;
    }

    /// <inheritdoc/>
    public override string EnglishPageTitle => kind.Words();

    /// <inheritdoc/>
    public override object PageControl => control;

    /// <inheritdoc/>
    public override ObjectType SupportedTypes => ObjectType.InstanceReference;

    /// <inheritdoc/>
    public override System.Drawing.Icon PageIcon(System.Drawing.Size sizeInPixels) => Icons.Make(kind, sizeInPixels);

    /// <inheritdoc/>
    public override bool ShouldDisplay(ObjectPropertiesPageEventArgs e) => Selected(e).Length > 0;

    /// <inheritdoc/>
    public override void UpdatePage(ObjectPropertiesPageEventArgs e)
    {
        ids = Selected(e);
        doc = e.Document;
        Refresh();
    }

    /// <summary>Show the settings of these objects.</summary>
    internal void Show(RhinoDoc document, Guid[] objects)
    {
        (doc, ids) = (document, objects);
        Refresh();
    }

    /// <summary>The control, for tests.</summary>
    internal SettingsControl Settings => control;

    private Guid[] Selected(ObjectPropertiesPageEventArgs e) => Models.Find(e.Document) is { } model
        ? [.. e.Objects.Select(o => o.Id).Where(id => model.Get(id)?.Kind == kind)]
        : [];

    private void Change(SettingField field, JsonNode? value)
    {
        if (Models.Find(doc) is not { } model)
        {
            return;
        }
        try
        {
            bool isBackToLevel = kind == ObjectKind.Space && field.Key == "height" && value is null;
            model.EditAsAction($"Change {field.Label}", isBackToLevel
                ? SpaceEdits.AutomaticHeight(ids, LevelStore.Of(model.Doc).List) : Edits.Change(kind, ids, field.Key, value));
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
        }
        Refresh();
    }

    private void Refresh()
    {
        if (doc is not null && Models.Find(doc) is { } model)
        {
            Tracked[] shown = [.. ids.Select(model.Get).OfType<Tracked>()];
            double[] scales = [.. shown.Select(t => t.Record.Scale()).Distinct()];
            control.Show(doc, [.. shown.Select(t => SettingField.WithSizes(kind, t.Record.Settings(), t.Sizes, doc))], scales.Length == 1 ? scales[0] : null);
        }
    }
}