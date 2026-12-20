using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using Rhino.DocObjects;
using Rhino.UI;

namespace CurvaLite.UI;

/// <summary>
/// The page Fields of the Properties panel: the own fields that the selected objects have, with a box for each value. Objects
/// that differ show nothing, with "varies" in the box. An empty box gives the value of the style or of the file back.
/// </summary>
internal sealed class FieldsPage : ObjectPropertiesPage
{
    private const string Varies = "varies";

    private readonly Panel body = new();
    private readonly FittingPage page;
    private readonly Dictionary<string, TextBox> boxes = [];
    private RhinoDoc? doc;
    private Guid[] ids = [];

    public FieldsPage() => page = new FittingPage(body);

    /// <inheritdoc/>
    public override string EnglishPageTitle => "Fields";

    /// <inheritdoc/>
    public override object PageControl => page;

    /// <inheritdoc/>
    public override ObjectType SupportedTypes => ObjectType.AnyObject;

    /// <inheritdoc/>
    public override System.Drawing.Icon PageIcon(System.Drawing.Size sizeInPixels) => Icons.Make(ObjectKind.Tag, sizeInPixels);

    /// <inheritdoc/>
    public override bool ShouldDisplay(ObjectPropertiesPageEventArgs e) => Lines(e.Document, Selected(e)).Count > 0;

    /// <inheritdoc/>
    public override void UpdatePage(ObjectPropertiesPageEventArgs e) => Show(e.Document, Selected(e));

    /// <summary>The fields and values on the page, by name, for tests.</summary>
    internal IReadOnlyDictionary<string, string> Values => boxes.ToDictionary(p => p.Key, p => p.Value.Text);

    /// <summary>Show the fields of these objects.</summary>
    internal void Show(RhinoDoc document, Guid[] objects)
    {
        (doc, ids) = (document, objects);
        Rebuild();
    }

    /// <summary>Type a value, as a person does in the box. Answers why not, or null.</summary>
    internal string? Type(string name, string text)
    {
        if (doc is null || Models.Find(doc) is not { } model)
        {
            return "There is no document.";
        }
        Guid[] has = [.. ids.Where(id => Lines(doc, [id]).ContainsKey(name))];
        string? why = FieldValues.Type(model, has.Where(id => model.Get(id) is not null), name, text)
            ?? PlainValues.Type(model, has.Where(id => model.Get(id) is null).Select(id => doc.Objects.FindId(id)).OfType<RhinoObject>(), name, text);
        if (why is not null)
        {
            Rhino.RhinoApp.WriteLine(why);
        }
        Rebuild();
        return why;
    }

    /// <summary>The objects that can have fields: those of Curva Lite and plain Rhino objects, not what Curva Lite makes of them.</summary>
    private static Guid[] Selected(ObjectPropertiesPageEventArgs e) => Models.Find(e.Document) is { } model
        ? [.. e.Objects.Where(o => model.Get(o.Id) is not null || (ObjectRecord.Read(o) is null && !o.IsReference)).Select(o => o.Id)]
        : [];

    /// <summary>The fields of the objects, by name, each with the lines of every object that has it.</summary>
    private static Dictionary<string, List<FieldLine>> Lines(RhinoDoc document, Guid[] objects)
    {
        Dictionary<string, List<FieldLine>> all = [];
        if (Models.Find(document) is not { } model)
        {
            return all;
        }
        foreach (Guid id in objects)
        {
            string layer = model.Block(id) is { } block ? document.Layers.FindIndex(block.Attributes.LayerIndex)?.FullPath ?? "" : "";
            FieldLine[] lines = model.Get(id) is not null
                ? model.Core.Fields(id, layer, model.Units.Scale).Object ?? []
                : document.Objects.FindId(id) is { } plain ? PlainValues.Lines(model, plain) : [];
            foreach (FieldLine line in lines)
            {
                if (!all.TryGetValue(line.Name, out List<FieldLine>? list))
                {
                    all[line.Name] = list = [];
                }
                list.Add(line);
            }
        }
        return all;
    }

    private void Rebuild()
    {
        boxes.Clear();
        if (doc is null)
        {
            return;
        }
        TableLayout table = new() { Spacing = new Size(6, 4), Padding = new Padding(4) };
        foreach (IGrouping<string, List<FieldLine>> category in Lines(doc, ids).Values.GroupBy(l => l[0].Category))
        {
            table.Rows.Add(new TableRow(new Label { Text = category.Key, Font = SystemFonts.Bold() }));
            foreach (List<FieldLine> lines in category)
            {
                string[] shown = [.. lines.Select(l => FieldText.Show(l.Shown)).Distinct()];
                FieldLine first = lines[0];
                TextBox box = new()
                {
                    Text = shown.Length == 1 ? shown[0] : "",
                    PlaceholderText = shown.Length == 1 ? "" : Varies,
                    ToolTip = first.Description,
                };
                string name = first.Name;
                string at = box.Text;
                void Commit()
                {
                    if (box.Text != at)
                    {
                        Type(name, box.Text);
                    }
                }
                box.LostFocus += (_, _) => Commit();
                box.KeyDown += (_, e) =>
                {
                    if (e.Key == Keys.Enter)
                    {
                        Commit();
                        e.Handled = true;
                    }
                };
                boxes[name] = box;
                table.Rows.Add(new TableRow(new Label { Text = name, ToolTip = first.Description }, new TableCell(box, true)));
            }
        }
        table.Rows.Add(new TableRow { ScaleHeight = true });
        page.Show(table);
    }
}
