using Eto.Forms;
using Rhino;
using Rhino.UI;

namespace CurvaLite.UI;

/// <summary>
/// The Curva Lite page of the Document Properties: the layer that new objects of each kind go to. Each row starts with the
/// layer that the kind has today, so nothing changes until the user types another name.
/// </summary>
internal sealed class DocumentLayersPage(RhinoDoc doc) : OptionsDialogPage("Curva Lite")
{
    private readonly Dictionary<ObjectKind, TextBox> boxes = [];
    private TableLayout? layout;

    /// <inheritdoc/>
    public override Control PageControl => layout ??= Build();

    /// <inheritdoc/>
    public override bool OnActivate(bool active)
    {
        if (active)
        {
            foreach ((ObjectKind kind, TextBox box) in boxes)
            {
                box.Text = HomeLayerChoice.NameOf(doc, kind);
            }
        }
        return true;
    }

    /// <inheritdoc/>
    public override bool OnApply()
    {
        HomeLayerChoice.Save(doc, boxes.ToDictionary(p => p.Key, p => p.Value.Text ?? ""));
        return true;
    }

    private TableLayout Build()
    {
        TableLayout table = new() { Padding = 12 };
        table.Rows.Add(new TableRow(new Label { Text = "New objects go to this layer, by kind" }));
        foreach (ObjectKind kind in Enum.GetValues<ObjectKind>().Where(k => k is not (ObjectKind.Table or ObjectKind.OwnProfile)))
        {
            TextBox box = new();
            boxes[kind] = box;
            table.Rows.Add(new TableRow(new Label { Text = kind.Words() }, box));
        }
        table.Rows.Add(new TableRow { ScaleHeight = true });
        return table;
    }
}
