using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Drawings;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.UI;

namespace CurvaLite.UI;

/// <summary>The page of Rhino's Properties panel for plan or section drawings, or opening elevations. It also says when one is out of date.</summary>
internal sealed class DrawingPage : ObjectPropertiesPage
{
    private readonly string kind;
    private readonly SettingsControl control;
    private readonly Label note = new() { Wrap = WrapMode.Word };
    private readonly DrawingFieldsBox fields = new();
    private readonly FittingPage page;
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
        fields.Changed += ChangeField;
        page = new FittingPage(new TableLayout(new Panel { Content = note, Padding = new Padding(8, 8, 8, 0) }, control, fields));
        control.Folded += page.Fit;
    }

    /// <inheritdoc/>
    public override string EnglishPageTitle => kind switch
    {
        "plan" => "Plan drawing",
        "section" => "Section drawing",
        _ => "Opening elevation",
    };

    /// <inheritdoc/>
    public override object PageControl => page;

    /// <inheritdoc/>
    public override ObjectType SupportedTypes => ObjectType.InstanceReference;

    /// <inheritdoc/>
    public override System.Drawing.Icon PageIcon(System.Drawing.Size sizeInPixels) => Icons.Make("plan-drawing", sizeInPixels);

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

    /// <summary>The boxes of the own fields, for tests.</summary>
    internal DrawingFieldsBox Fields => fields;

    /// <summary>What it says about the drawings.</summary>
    internal string Note => note.Text;

    private Guid[] Selected(ObjectPropertiesPageEventArgs e) =>
        [.. e.Objects.Select(PlacedDrawing.Of).OfType<PlacedDrawing>().Where(d => d.Record.Kind == kind).Select(d => d.Block.Id)];

    private PlacedDrawing[] Drawings() =>
        doc is null ? [] : [.. ids.Select(id => PlacedDrawing.Find(doc, id)).OfType<PlacedDrawing>()];

    private void Change(SettingField field, JsonNode? value)
    {
        if (field.Key == "drawing_style" && value is not null)
        {
            // The style is kept whole in the drawing, so that it comes along to another file.
            value = StyleLists.Find(doc!, kind == "plan" ? StylesOf.Plan : StylesOf.SectionView, value.GetValue<string>());
        }
        PlacedDrawing[] drawings = Drawings();
        if (doc is null || drawings.Length == 0)
        {
            return;
        }
        if (field.Key == "elevation")
        {
            Guard.Run(() => Raise(drawings, value?.GetValue<double>() ?? 0));
            Guard.Run(Refresh);
            return;
        }
        Guard.Run(() => DrawingMaker.Change(doc, drawings, field.Key, value));
        Guard.Run(Refresh);
    }

    /// <summary>A value of an own field: the drawing keeps its own values, and each drawing is made again with them.</summary>
    private void ChangeField(string name, JsonNode? value)
    {
        if (doc is null)
        {
            return;
        }
        foreach (PlacedDrawing drawing in Drawings())
        {
            JsonObject own = (JsonObject?)drawing.Record.Settings()["fields"]?.DeepClone() ?? [];
            _ = own.Remove(name);
            if (value is not null)
            {
                own[name] = value.DeepClone();
            }
            PlacedDrawing one = drawing;
            Guard.Run(() => DrawingMaker.Change(doc, [one], "fields", own));
        }
        Guard.Run(Refresh);
    }

    /// <summary>How high the zero of the drawing lies in the model, in metres.</summary>
    private double ElevationOf(PlacedDrawing drawing) =>
        Math.Round((drawing.Block.InstanceXform * Point3d.Origin).Z / Units.Of(doc!).Scale, 9);

    /// <summary>Move the drawings straight up or down to this height, as one undo step. Nothing else about them changes.</summary>
    private void Raise(PlacedDrawing[] drawings, double metres)
    {
        double up = metres * Units.Of(doc!).Scale;
        uint record = doc!.BeginUndoRecord("Change drawing");
        try
        {
            foreach (PlacedDrawing drawing in drawings)
            {
                double now = (drawing.Block.InstanceXform * Point3d.Origin).Z;
                doc.Objects.Transform(drawing.Block.Id, Transform.Translation(0, 0, up - now), true);
            }
        }
        finally
        {
            doc.EndUndoRecord(record);
        }
        doc.Views.Redraw();
    }

    /// <summary>The settings as the panel shows them: the core leaves out what has its starting value.</summary>
    private static JsonObject Shown(JsonObject settings, double elevation)
    {
        settings["elevation"] = elevation;
        settings["drawing_style"] = settings["drawing_style"]?["name"]?.DeepClone() ?? (JsonNode?)"Default";
        foreach ((string key, JsonNode value) in new (string, JsonNode)[] { ("plan_type", "floor"), ("scale", 1.0), ("auto_update", false), ("show_projection", true) })
        {
            settings[key] ??= value;
        }
        return settings;
    }

    private void Refresh()
    {
        PlacedDrawing[] drawings = Drawings();
        if (doc is null || drawings.Length == 0)
        {
            return;
        }
        control.Show(doc, [.. drawings.Select(d => Shown(d.Record.Settings(), ElevationOf(d)))]);
        fields.Show(doc, kind == "plan" ? "plan drawing" : "section drawing", [.. drawings.Select(d => d.Record.Settings())]);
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
        page.Fit();
    }
}
