using System.Text.Json.Nodes;
using CurvaLite.Core;
using Eto.Forms;
using Rhino;
using Rhino.DocObjects;
using Rhino.UI;

namespace CurvaLite.UI;

/// <summary>The page of Rhino's Properties panel for one kind of object. It changes all selected ones together.</summary>
internal sealed class SettingsPage : ObjectPropertiesPage
{
    private readonly ObjectKind kind;
    private readonly SettingsControl control;
    private readonly FittingPage page;

    /// <summary>The layers of slabs and the part of the page that they are in. Null for other objects.</summary>
    private readonly SlabLayers? layers;
    private readonly Fold? layersPart;

    /// <summary>The parameters of a Grasshopper style, for columns, beams, doors and windows. They share the part of the page that slabs use for layers.</summary>
    private readonly Gh.GhValuesPanel? ghValues;

    private RhinoDoc? doc;
    private Guid[] ids = [];

    public SettingsPage(ObjectKind kind)
    {
        this.kind = kind;
        if (kind is ObjectKind.Slab or ObjectKind.Wall or ObjectKind.Roof)
        {
            layers = new SlabLayers();
            layers.Changed += (layer, thickness) => Change("thickness of a layer", _ => kind switch
            {
                ObjectKind.Wall => ToolEdits.SetWallLayer(ids, layer, thickness),
                ObjectKind.Roof => Edits.SetRoofLayer(ids, layer, thickness),
                _ => Edits.SetSlabLayer(ids, layer, thickness),
            });
            Control content = layers;
            if (kind == ObjectKind.Wall)
            {
                // A wall has layers, and the parameters of its style when that is from Grasshopper.
                ghValues = new Gh.GhValuesPanel();
                ghValues.Changed += (name, value) => Change("Grasshopper value", _ => Edits.SetWallValues(ids, new JsonObject { [name] = value }));
                content = new StackLayout { HorizontalContentAlignment = HorizontalAlignment.Stretch, Spacing = 6, Items = { layers, ghValues } };
            }
            layersPart = new Fold("Layers", content);
        }
        else if (Gh.GhStyleDialogs.Supports(kind))
        {
            ghValues = new Gh.GhValuesPanel();
            ghValues.Changed += (name, value) => Change("Grasshopper value", _ => Gh.GhStyleDialogs.IsFromBlocks(kind)
                ? Edits.SetFurnitureValues(ids, new JsonObject { [name] = value })
                : kind == ObjectKind.CurtainWall
                ? Edits.SetCurtainWallValues(ids, new JsonObject { [name] = value })
                : kind == ObjectKind.Railing
                ? Edits.SetRailingValues(ids, new JsonObject { [name] = value })
                : Gh.GhStyleDialogs.IsHosted(kind)
                ? Edits.SetDoorValues(ids, new JsonObject { [name] = value })
                : Edits.SetMemberValues(ids, new JsonObject { [name] = value }));
            layersPart = new Fold("Grasshopper", ghValues);
        }
        control = new SettingsControl(SettingField.OfDrawn(kind), layersPart);
        control.Changed += Change;
        // A kind without commands for places has no button for them.
        List<Control> buttons = [.. new Control?[] { MoreMenu.Button(kind, () => doc), LocationMenu.Button(kind, () => doc) }.OfType<Control>()];
        if (SettingField.OfDrawn(kind).Any(f => f.Key == "style"))
        {
            buttons.Insert(0, ButtonRow.Button("Style…", () => MoreMenu.Run(doc, "_StyleProperties"), "Open the style of the selected object"));
        }
        page = new FittingPage(new TableLayout(control, new Panel { Padding = new Eto.Drawing.Padding(8, 0, 8, 8), Content = ButtonRow.Flow([.. buttons]) }));
        control.Folded += page.Fit;
    }

    /// <inheritdoc/>
    public override string EnglishPageTitle => kind.Words();

    /// <inheritdoc/>
    public override object PageControl => page;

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

    /// <summary>The layers of slabs, for tests.</summary>
    internal SlabLayers? Layers => layers;

    /// <summary>The parameters of a Grasshopper style, for tests.</summary>
    internal Gh.GhValuesPanel? GhValues => ghValues;

    /// <summary>Whether the layers are shown, for tests.</summary>
    internal bool HasLayers => layersPart is { Visible: true };

    private Guid[] Selected(ObjectPropertiesPageEventArgs e) => Models.Find(e.Document) is { } model
        ? [.. e.Objects.Select(o => o.Id).Where(id => model.Get(id)?.Kind == kind)]
        : [];

    private void Change(SettingField field, JsonNode? value) => Change(field.Label, model =>
    {
        if (kind == ObjectKind.Column && field.Key == "insertion_point" && value is JsonArray place)
        {
            double[] to = [.. place.Select(v => v!.GetValue<double>())];
            return ids.Select(id => Edits.MoveMemberEnd(id, "start", to)).ToArray();
        }
        if (kind == ObjectKind.Section && field.Key == "style")
        {
            // A section line keeps its style whole, so that it comes along to another file.
            return new JsonObject[] { SectionEdits.SetStyle(ids, StyleLists.Find(model.Doc, StylesOf.Section, value?.GetValue<string>())) };
        }
        bool isBackToLevel = kind == ObjectKind.Space && field.Key == "height" && value is null;
        return new JsonObject[] { isBackToLevel ? SpaceEdits.AutomaticHeight(ids, LevelStore.Of(model.Doc).List) : Edits.Change(kind, ids, field.Key, value) };
    });

    /// <summary>Change the objects in one undo step, or say why it is not possible, and show what they are then.</summary>
    private void Change(string what, Func<DocumentModel, JsonObject> edit) => Change(what, model => [edit(model)]);

    private void Change(string what, Func<DocumentModel, JsonObject[]> edit)
    {
        if (Models.Find(doc) is not { } model)
        {
            return;
        }
        Guard.Run(() => model.EditAsAction($"Change {what}", edit(model)));
        Guard.Run(Refresh);
    }

    /// <summary>The settings of an object with what is only shown. A column also shows its insertion point.</summary>
    private JsonObject Shown(Tracked t, RhinoDoc document)
    {
        JsonObject settings = SettingField.WithSizes(kind, t.Record.Settings(), t.Sizes, document);
        if (kind == ObjectKind.Column && t.MemberEnds is [double[] at, ..])
        {
            settings["insertion_point"] = Edits.Numbers(at);
        }
        return settings;
    }

    /// <summary>A section line has its style in its record and not in its settings.</summary>
    private JsonObject WithStyle(JsonObject settings, Tracked item)
    {
        if (kind == ObjectKind.Section && JsonNode.Parse(item.Record.Text)?["style"]?["name"] is { } name)
        {
            settings["style"] = name.DeepClone();
        }
        return settings;
    }

    private void Refresh()
    {
        if (doc is not null && Models.Find(doc) is { } model)
        {
            Tracked[] shown = [.. ids.Select(model.Get).OfType<Tracked>()];
            double[] scales = [.. shown.Select(t => t.Record.Scale()).Distinct()];
            control.Show(doc, [.. shown.Select(t => WithStyle(Shown(t, model.Doc), t))], scales.Length == 1 ? scales[0] : null);
            if (layersPart is not null)
            {
                bool hasLayers = layers?.Show(doc, [.. shown.Select(t => t.SlabLayers)]) ?? false;
                bool hasValues = ghValues?.Show(doc, shown) ?? false;
                if (layers is not null && ghValues is not null)
                {
                    (layers.Visible, ghValues.Visible) = (hasLayers, hasValues);
                }
                layersPart.Visible = hasLayers || hasValues;
            }
            page.Fit();
        }
    }
}