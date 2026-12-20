using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Draws a grid of guides between two corners: rows and columns at equal distances. Their labels count on from the first
/// of each in the direction from the first corner to the other. Afterwards each guide is on its own. Rows, columns and the
/// first labels can be set at either corner, as in VisualARQ.
/// </summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a59")]
public sealed class GuideGridCommand : Command
{
    /// <summary>The most rows or columns, as in the core.</summary>
    private const int Most = 500;

    /// <summary>The start of a grid: 4 rows, 6 columns, letters for the columns and numbers for the rows, as tried in VisualARQ 3.2.</summary>
    private int rows = 4, columns = 6;
    private string firstRow = "1", firstColumn = "A";

    /// <summary>Rhino makes one of each command.</summary>
    public GuideGridCommand() => Instance = this;

    /// <summary>The command, as Rhino has it.</summary>
    public static GuideGridCommand Instance { get; private set; } = null!;

    /// <inheritdoc/>
    public override string EnglishName => "GuideGrid";

    /// <summary>Back to what a grid starts with, as when Rhino starts.</summary>
    internal void ResetOptions() => (rows, columns, firstRow, firstColumn) = (4, 6, "1", "A");

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        using ObjectPrompt ask = new(doc, ObjectKind.Guide, mode, [.. SettingField.Of(ObjectKind.Guide).Where(f => f.Key != "name")]);
        (DocumentModel model, PreviewConduit preview) = (ask.Model, ask.Preview);
        if (AskCorner(doc, preview, ask) is not { } first)
        {
            return Result.Cancel;
        }
        Guid[] ids = [];
        LevelList levels = LevelStore.Of(doc).List;
        JsonObject To(Point3d corner)
        {
            // The ids follow the number of guides, which the options can change at either corner.
            if (ids.Length != rows + columns)
            {
                ids = [.. Enumerable.Range(0, rows + columns).Select(_ => Guid.NewGuid())];
            }
            JsonObject settings = GuideCommand.Placed(ask.Settings, first.Level, model.Units);
            settings.Remove("name");
            return GuideEdits.Grid(
                ids, model.Units.Metres(first.At), model.Units.Metres(corner), rows, columns, firstRow, firstColumn, levels, settings);
        }
        while (true)
        {
            using PreviewGetPoint get = new("Other corner", preview, (p, to, _) => p.Show(To(to)));
            get.SetBasePoint(first.At, true);
            GetResult result = AskOptions(get, ask, out bool changed);
            if (changed)
            {
                preview.Clear();
                continue;
            }
            if (result != GetResult.Point)
            {
                return Result.Cancel;
            }
            preview.Clear();
            model.Edit(To(get.Point()));
            doc.Views.Redraw();
            return Result.Success;
        }
    });

    /// <summary>The first corner and the height of its construction plane. The numbers and labels can be changed meanwhile.</summary>
    private (Point3d At, double Level)? AskCorner(RhinoDoc doc, PreviewConduit preview, ObjectPrompt ask)
    {
        while (true)
        {
            using PreviewGetPoint get = new("First corner", preview, null);
            GetResult result = AskOptions(get, ask, out bool changed);
            if (changed)
            {
                continue;
            }
            switch (result)
            {
                case GetResult.Point when rows + columns > 0:
                    return (get.Point(), get.PlaneHeight(doc));
                case GetResult.Point:
                    RhinoApp.WriteLine("A grid needs at least one row or column.");
                    continue;
                default:
                    return null;
            }
        }
    }

    /// <summary>
    /// Asks for a point with the options of the grid on the command line. An option that is set is kept, and
    /// <paramref name="changed"/> says that the question must be asked again.
    /// </summary>
    private GetResult AskOptions(PreviewGetPoint get, ObjectPrompt ask, out bool changed)
    {
        changed = false;
        OptionInteger rowCount = new(rows, 0, Most), columnCount = new(columns, 0, Most);
        get.AddOptionInteger("Rows", ref rowCount);
        get.AddOptionInteger("Columns", ref columnCount);
        int rowLabel = get.AddOption("FirstRow", SettingField.AsOption(firstRow));
        int columnLabel = get.AddOption("FirstColumn", SettingField.AsOption(firstColumn));
        Dictionary<int, SettingField> style = SettingPrompt.AddOptions(
            get, [.. SettingField.Of(ObjectKind.Guide).Where(f => f.Key == "style")], ask.Settings, ask.Model.Doc);
        GetResult result = get.Get();
        changed = rowCount.CurrentValue != rows || columnCount.CurrentValue != columns;
        (rows, columns) = (rowCount.CurrentValue, columnCount.CurrentValue);
        if (result == GetResult.Option && get.OptionIndex() == rowLabel)
        {
            firstRow = AskLabel("Label of the first row", firstRow, get);
            changed = true;
        }
        else if (result == GetResult.Option && get.OptionIndex() == columnLabel)
        {
            firstColumn = AskLabel("Label of the first column", firstColumn, get);
            changed = true;
        }
        else if (result == GetResult.Option && style.TryGetValue(get.OptionIndex(), out SettingField? field))
        {
            SettingPrompt.Change(field, ask.Settings, ask.Model.Doc, get);
            changed = true;
        }
        else if (result == GetResult.Option)
        {
            changed = true;
        }
        return result;
    }

    /// <summary>A label: the one typed with the option, as in FirstRow=G1, or else asked for.</summary>
    private static string AskLabel(string prompt, string now, GetBaseClass option)
    {
        if (SettingPrompt.Typed(option) is { } typed)
        {
            return typed;
        }
        using GetString get = new();
        get.SetCommandPrompt(prompt);
        get.SetDefaultString(now);
        get.AcceptNothing(true);
        return get.GetLiteralString() == GetResult.String && get.StringResult().Trim() is { Length: > 0 } label ? label : now;
    }
}
