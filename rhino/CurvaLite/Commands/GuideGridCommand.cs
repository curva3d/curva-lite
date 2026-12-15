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
/// of each in the direction from the first corner to the other. Afterwards each guide is on its own.
/// </summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a59")]
public sealed class GuideGridCommand : Command
{
    /// <summary>The most rows or columns, as in the core.</summary>
    private const int Most = 500;

    private int rows = 3, columns = 4;
    private string firstRow = "A", firstColumn = "1";

    /// <inheritdoc/>
    public override string EnglishName => "GuideGrid";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        using ObjectPrompt ask = new(doc, ObjectKind.Guide, mode, [.. SettingField.Of(ObjectKind.Guide).Where(f => f.Key != "name")]);
        (DocumentModel model, PreviewConduit preview) = (ask.Model, ask.Preview);
        if (AskCorner(doc, preview) is not { } first)
        {
            return Result.Cancel;
        }
        Guid[] ids = [.. Enumerable.Range(0, rows + columns).Select(_ => Guid.NewGuid())];
        LevelList levels = LevelStore.Of(doc).List;
        JsonObject To(Point3d corner)
        {
            JsonObject settings = GuideCommand.Placed(ask.Settings, first.Level, model.Units);
            settings.Remove("name");
            return GuideEdits.Grid(
                ids, model.Units.Metres(first.At), model.Units.Metres(corner), rows, columns, firstRow, firstColumn, levels, settings);
        }
        using PreviewGetPoint get = new("Other corner", preview, (p, to, _) => p.Show(To(to)));
        get.SetBasePoint(first.At, true);
        if (get.Get() != GetResult.Point)
        {
            return Result.Cancel;
        }
        preview.Clear();
        model.Edit(To(get.Point()));
        doc.Views.Redraw();
        return Result.Success;
    });

    /// <summary>The first corner and the height of its construction plane. The numbers and labels can be changed meanwhile.</summary>
    private (Point3d At, double Level)? AskCorner(RhinoDoc doc, PreviewConduit preview)
    {
        while (true)
        {
            using PreviewGetPoint get = new("First corner", preview, null);
            OptionInteger rowCount = new(rows, 0, Most), columnCount = new(columns, 0, Most);
            get.AddOptionInteger("Rows", ref rowCount);
            get.AddOptionInteger("Columns", ref columnCount);
            int rowLabel = get.AddOption("FirstRow", SettingField.AsOption(firstRow));
            int columnLabel = get.AddOption("FirstColumn", SettingField.AsOption(firstColumn));
            GetResult result = get.Get();
            (rows, columns) = (rowCount.CurrentValue, columnCount.CurrentValue);
            switch (result)
            {
                case GetResult.Point when rows + columns > 0:
                    return (get.Point(), get.PlaneHeight(doc));
                case GetResult.Point:
                    RhinoApp.WriteLine("A grid needs at least one row or column.");
                    continue;
                case GetResult.Option when get.OptionIndex() == rowLabel:
                    firstRow = AskLabel("Label of the first row", firstRow, get);
                    continue;
                case GetResult.Option when get.OptionIndex() == columnLabel:
                    firstColumn = AskLabel("Label of the first column", firstColumn, get);
                    continue;
                case GetResult.Option:
                    continue;
                default:
                    return null;
            }
        }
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
