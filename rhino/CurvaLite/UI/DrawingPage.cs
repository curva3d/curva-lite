using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Drawings;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using Rhino.DocObjects;
using Rhino.UI;

namespace CurvaLite.UI;

/// <summary>The page of Rhino's Properties panel for plan or section drawings, or opening elevations. It also says when one is out of date.</summary>
internal sealed class DrawingPage : ObjectPropertiesPage
{
    private readonly string kind;
    private readonly SettingsControl control;
    private readonly Label note = new() { Wrap = WrapMode.Word };
    private readonly DynamicLayout layout = new() { Padding = new Padding(0) };
    private RhinoDoc? doc;
    private Guid[] ids = [];

    /// <param name="kind">The kind of drawings, as <see cref="DrawingRecord.Kind"/>.</param>
    public DrawingPage(string kind)
    {
        this.kind = kind;
        control = new SettingsControl(kind switch
        {
            "plan" => SettingField.PlanFields,
            "section" => SettingField.SectionDrawingFields,
            _ => SettingField.ElevationFields,
        });
        control.Changed += Change;
        layout.Add(new Panel { Content = note, Padding = new Padding(8, 8, 8, 0) });
        layout.Add(control, true, true);
    }

    /// <inheritdoc/>
    public override string EnglishPageTitle => kind switch
    {
        "plan" => "Plan drawing",
        "section" => "Section drawing",
        _ => "Opening elevation",
    };

    /// <inheritdoc/>
    public override object PageControl => layout;

    /// <inheritdoc/>
    public override ObjectType SupportedTypes => ObjectType.InstanceReference;

    /// <inheritdoc/>
    public override System.Drawing.Icon PageIcon(System.Drawing.Size sizeInPixels) => Icons.Drawing(sizeInPixels);

    /// <inheritdoc/>
    public override bool ShouldDisplay(ObjectPropertiesPageEventArgs e) => Selected(e).Length > 0;

    /// <inheritdoc/>
    public override void UpdatePage(ObjectPropertiesPageEventArgs e) => Show(e.Document, Selected(e));

    /// <summary>Show these drawings.</summary>
    internal void Show(RhinoDoc document, Guid[] drawings)
    {
        (doc, ids) = (document, drawings);
        Refresh();
    }

    /// <summary>The control, for tests.</summary>
    internal SettingsControl Settings => control;

    /// <summary>What it says about the drawings.</summary>
    internal string Note => note.Text;

    private Guid[] Selected(ObjectPropertiesPageEventArgs e) =>
        [.. e.Objects.Select(PlacedDrawing.Of).OfType<PlacedDrawing>().Where(d => d.Record.Kind == kind).Select(d => d.Block.Id)];

    private PlacedDrawing[] Drawings() =>
        doc is null ? [] : [.. ids.Select(id => PlacedDrawing.Find(doc, id)).OfType<PlacedDrawing>()];

    private void Change(SettingField field, JsonNode? value)
    {
        PlacedDrawing[] drawings = Drawings();
        if (doc is null || drawings.Length == 0)
        {
            return;
        }
        try
        {
            DrawingMaker.Change(doc, drawings, field.Key, value);
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
        }
        Refresh();
    }

    private void Refresh()
    {
        PlacedDrawing[] drawings = Drawings();
        if (doc is null || drawings.Length == 0)
        {
            return;
        }
        control.Show(doc, [.. drawings.Select(d => d.Record.Settings())]);
        string text;
        try
        {
            DrawingObject[] objects = DrawingSources.Of(doc);
            text = string.Join("\n", drawings.Select(d => DrawingMaker.Note(doc, d, objects)).OfType<string>().Distinct());
        }
        catch (CoreException e)
        {
            text = e.Message;
        }
        note.Text = text.Length > 0 ? text : "Up to date.";
    }
}
