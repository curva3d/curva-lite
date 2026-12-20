using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.Drawings;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Puts a table in the model or on the layout that is active, with its top left corner where the user clicks. It makes a
/// new table, or places the one that the Tables panel chose.
/// </summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a52")]
public sealed class TableCommand : Command
{
    private const string Dynamic = "Dynamic";
    private const string Picked = "Picked";
    private const string Scale = "scale";

    /// <inheritdoc/>
    public override string EnglishName => "Table";

    /// <summary>The table that the panel wants to place, instead of a new one.</summary>
    internal static Guid? Next { get; set; }

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        DocumentModel model = Models.For(doc);
        Guid? existing = Next;
        Next = null;
        RhinoPageView? layout = doc.Views.ActiveView is RhinoPageView { PageIsActive: true } page ? page : null;
        // What the user chose for the last table is offered again, as in VisualARQ.
        JsonObject last = model.Last.For(ObjectKind.Table);
        string[] styles = [.. model.StylesOf(ObjectKind.Table).Styles.Select(s => s.Name)];
        string lastStyle = last["style"]?.GetValue<string>() ?? "";
        JsonObject settings = new()
        {
            ["style"] = styles.Contains(lastStyle) ? lastStyle : styles[0],
            ["dynamic"] = last["dynamic"]?.GetValue<bool>() ?? true,
            ["name"] = "",
            ["description"] = "",
            [Scale] = layout is null ? last[Scale]?.GetValue<double>() ?? 100.0 : 1.0,
        };
        IReadOnlyList<SettingField> fields = [.. SettingField.Of(ObjectKind.Table).Where(f => layout is null || f.Key != Scale)];
        using InsertWindow? window = InsertWindow.Open(doc, ObjectKind.Table, settings, mode == RunMode.Interactive && existing is null, fields);
        Point3d? corner = Corner(model, existing, settings, window, layout is not null);
        if (corner is not { } at)
        {
            return Result.Cancel;
        }
        if (existing is null)
        {
            JsonObject keep = new() { ["style"] = settings["style"]!.DeepClone(), ["dynamic"] = settings["dynamic"]!.DeepClone() };
            if (layout is null)
            {
                keep[Scale] = settings[Scale]!.DeepClone();
            }
            model.Last.Keep(ObjectKind.Table, keep);
        }
        if (existing is null && !settings["dynamic"]!.GetValue<bool>() && settings["objects"] is null)
        {
            // Chosen in the window: the objects are picked before the table is made.
            PickObjects(model, settings);
        }
        Guid table = existing ?? Guid.NewGuid();
        if (existing is null)
        {
            model.Edit(TableEdits.Add(table, ForCore(settings)));
        }
        TableContent content = model.Tables.Content(model.Core, table);
        ActiveSpace space = layout is null ? ActiveSpace.ModelSpace : ActiveSpace.PageSpace;
        Guid made = TableBlocks.Add(doc, content, table, settings[Scale]!.GetValue<double>(), at, space, layout?.MainViewport.Id ?? Guid.Empty);
        doc.Objects.UnselectAll();
        doc.Objects.Select(made);
        doc.Views.Redraw();
        RhinoApp.WriteLine($"{content.Name} placed with {content.Rows.Length} rows.");
        return Result.Success;
    });

    /// <summary>Ask for the style, the objects and the corner, and show the table at the cursor.</summary>
    private static Point3d? Corner(DocumentModel model, Guid? existing, JsonObject settings, InsertWindow? window, bool onLayout)
    {
        RhinoDoc doc = model.Doc;
        using PreviewConduit preview = new(doc);
        string? outlined = null;
        (Line[] Lines, IReadOnlyList<GeometryBase> Letters) table = ([], []);
        // The window can change the settings while the cursor moves.
        void Measure()
        {
            if (settings.ToJsonString() is { } now && now != outlined)
            {
                TableContent content = existing is { } id ? model.Tables.Content(model.Core, id) : model.Core.NewTable(ForCore(settings), []);
                table = TableBlocks.Shown(doc, content, TableBlocks.Millimetre(doc, onLayout, settings[Scale]!.GetValue<double>()));
                outlined = now;
            }
        }
        void Show(PreviewConduit shown, Point3d to)
        {
            Measure();
            Transform place = Transform.Translation((Vector3d)to);
            shown.Show([.. table.Lines.Select(l => new Line(l.From + (Vector3d)to, l.To + (Vector3d)to))],
                table.Letters.Select(l => new PreviewShape(l, null, place)));
        }
        while (true)
        {
            window?.Refresh();
            Measure();
            using PreviewGetPoint get = new("Top left corner of the table", preview, (shown, to, _) => Show(shown, to));
            int style = -1, objects = -1;
            double before = settings[Scale]!.GetValue<double>();
            OptionDouble larger = new(before, 1e-6, 1e6);
            if (existing is null)
            {
                style = get.AddOption("Style", SettingField.AsOption(settings["style"]!.GetValue<string>()));
                bool isDynamic = settings["dynamic"]!.GetValue<bool>();
                objects = get.AddOption("Objects", isDynamic ? Dynamic : Picked);
            }
            if (!onLayout)
            {
                get.AddOptionDouble("Scale", ref larger, "How many times larger than on paper");
            }
            get.AcceptCustomMessage(true);
            GetResult result = get.Get();
            // Only what was typed here: the window may have changed it meanwhile.
            if (larger.CurrentValue != before)
            {
                settings[Scale] = larger.CurrentValue;
            }
            preview.Clear();
            switch (result)
            {
                case GetResult.Point:
                    return get.Point();
                case GetResult.Option when get.OptionIndex() == style:
                    ChooseStyle(model, settings, SettingPrompt.Typed(get));
                    break;
                case GetResult.Option when get.OptionIndex() == objects:
                    ChooseObjects(model, settings, SettingPrompt.Typed(get));
                    break;
                case GetResult.Option or GetResult.CustomMessage:
                    break;
                default:
                    return null;
            }
        }
    }

    /// <summary>The settings without the scale, which belongs to the place and not to the table.</summary>
    private static JsonObject ForCore(JsonObject settings)
    {
        JsonObject table = settings.DeepClone().AsObject();
        table.Remove(Scale);
        return table;
    }

    private static void ChooseStyle(DocumentModel model, JsonObject settings, string? typed)
    {
        string[] names = [.. model.StylesOf(ObjectKind.Table).Styles.Select(s => s.Name)];
        if (typed is null)
        {
            using GetOption ask = new();
            ask.SetCommandPrompt("Table style");
            string[] shown = [.. names.Select(SettingField.AsOption).Where(CommandLineOption.IsValidOptionName)];
            Array.ForEach(shown, n => ask.AddOption(n));
            typed = ask.Get() == GetResult.Option ? ask.Option().EnglishName : null;
        }
        if (typed is not null && names.FirstOrDefault(n => SettingField.Means(typed, n) || SettingField.AsOption(n) == typed) is { } found)
        {
            settings["style"] = found;
        }
        else if (typed is not null)
        {
            RhinoApp.WriteLine($"There is no table style named “{typed}”.");
        }
    }

    /// <summary>
    /// A dynamic table lists every object of the kinds of its style. Otherwise it lists the objects that are selected, or
    /// that the user selects now.
    /// </summary>
    private static void ChooseObjects(DocumentModel model, JsonObject settings, string? typed)
    {
        bool isDynamic = typed is null ? !settings["dynamic"]!.GetValue<bool>() : SettingField.Means(typed, Dynamic);
        settings["dynamic"] = isDynamic;
        if (isDynamic)
        {
            settings.Remove("objects");
            return;
        }
        PickObjects(model, settings);
    }

    /// <summary>The objects that are selected, or that the user selects now, for a table that is not dynamic.</summary>
    private static void PickObjects(DocumentModel model, JsonObject settings)
    {
        Guid[] selected = [.. model.Doc.Objects.GetSelectedObjects(false, false).Select(o => o.Id).Where(id => model.Get(id) is not null)];
        if (selected.Length == 0)
        {
            using GetObject get = new() { GeometryFilter = ObjectType.InstanceReference, SubObjectSelect = false };
            get.SetCommandPrompt("Select the objects of the table");
            get.SetCustomGeometryFilter((item, _, _) => model.Get(item.Id) is not null);
            if (get.GetMultiple(1, 0) == GetResult.Object)
            {
                selected = [.. get.Objects().Select(o => o.ObjectId)];
            }
        }
        settings["objects"] = Edits.Ids(selected);
    }
}
