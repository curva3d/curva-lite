using CurvaLite.Core;
using CurvaLite.Drawings;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Writes what a table shows now to an Excel or CSV file: the one that the Tables panel chose, the one that is selected, or
/// one that the user picks. The file does not change afterwards.
/// </summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a55")]
public sealed class TableExportCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "TableExport";

    /// <summary>The table that the panel wants to export.</summary>
    internal static Guid? Next { get; set; }

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        DocumentModel model = Models.For(doc);
        Guid? chosen = Next;
        Next = null;
        chosen ??= doc.Objects.GetSelectedObjects(false, false).Select(PlacedTable.Of).OfType<PlacedTable>().FirstOrDefault()?.Table;
        chosen ??= Pick(model);
        if (chosen is not { } table || model.Tables.Find(table) is not { } found)
        {
            RhinoApp.WriteLine(chosen is null ? "No table was chosen." : "The table was removed from the panel.");
            return Result.Cancel;
        }
        OptionToggle units = new(false, "No", "Yes");
        OptionToggle areas = new(false, "No", "Yes"), volumes = new(false, "No", "Yes"), angles = new(false, "No", "Yes");
        OptionToggle comma = new(false, "Point", "Comma");
        using (GetOption ask = new())
        {
            ask.SetCommandPrompt("How numbers are written. Press Enter to choose the file");
            ask.AddOptionToggle("Lengths", ref units);
            ask.AddOptionToggle("Areas", ref areas);
            ask.AddOptionToggle("Volumes", ref volumes);
            ask.AddOptionToggle("Angles", ref angles);
            ask.AddOptionToggle("Decimal", ref comma);
            ask.AcceptNothing(true);
            for (GetResult result = ask.Get(); result != GetResult.Nothing; result = ask.Get())
            {
                if (result != GetResult.Option)
                {
                    return Result.Cancel;
                }
            }
        }
        if (Place(found.Settings.Name, mode, out bool semicolon) is not { } path)
        {
            return Result.Cancel;
        }
        model.Core.ExportTable(table, TableEdits.View(doc, found.Settings, null), path, units.CurrentValue, comma.CurrentValue, areas.CurrentValue, volumes.CurrentValue, angles.CurrentValue, semicolon);
        RhinoApp.WriteLine($"{found.Settings.Name} was written to {path}.");
        return Result.Success;
    });

    /// <summary>A table in the model or on a layout, or one by its name.</summary>
    private static Guid? Pick(DocumentModel model)
    {
        using GetObject get = new() { GeometryFilter = ObjectType.InstanceReference, SubObjectSelect = false };
        get.SetCommandPrompt("Select a table");
        get.SetCustomGeometryFilter((item, _, _) => PlacedTable.Of(item) is not null);
        int name = get.AddOption("Name");
        GetResult result = get.Get();
        if (result == GetResult.Object)
        {
            return PlacedTable.Of(get.Object(0).Object())?.Table;
        }
        if (result != GetResult.Option || get.OptionIndex() != name)
        {
            return null;
        }
        using GetString typed = new();
        typed.SetCommandPrompt("Name of the table");
        return typed.GetLiteralString() == GetResult.String
            ? model.Tables.All.FirstOrDefault(t => SettingField.Means(typed.StringResult(), t.Settings.Name))?.Id : null;
    }

    /// <summary>
    /// Where to write the file, and whether its CSV values are separated by a semicolon. The extension says which kind:
    /// <c>.xml</c> for Excel XML 2003, <c>.xlsx</c> for Excel, else CSV, whose separator is asked for after the file.
    /// Typed at the command line, a CSV file has a comma unless its path says otherwise.
    /// </summary>
    private static string? Place(string name, RunMode mode, out bool semicolon)
    {
        semicolon = false;
        if (mode != RunMode.Interactive)
        {
            using GetString typed = new();
            typed.SetCommandPrompt("File (.xml, .csv or .xlsx)");
            return typed.GetLiteralString() == GetResult.String ? typed.StringResult().Trim().Trim('"') : null;
        }
        // The order is VisualARQ's: XML Spreadsheet first, as it is chosen at the start.
        Rhino.UI.SaveFileDialog dialog = new()
        {
            Title = "Export table",
            Filter = "Excel XML Spreadsheet 2003 (*.xml)|*.xml|CSV comma delimited (*.csv)|*.csv|CSV semicolon delimited (*.csv)|*.csv|Excel (*.xlsx)|*.xlsx",
            FileName = $"{name}.xml",
        };
        if (!dialog.ShowSaveDialog())
        {
            return null;
        }
        // Rhino's dialog does not say which filter was chosen, so a CSV file asks for its separator.
        if (dialog.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
        {
            OptionToggle separator = new(false, "Comma", "Semicolon");
            using GetOption ask = new();
            ask.SetCommandPrompt("Separator between the values of the CSV file");
            ask.AddOptionToggle("Separator", ref separator);
            ask.AcceptNothing(true);
            GetResult result = ask.Get();
            for (; result == GetResult.Option; result = ask.Get())
            {
            }
            if (result == GetResult.Cancel)
            {
                return null;
            }
            semicolon = separator.CurrentValue;
        }
        return dialog.FileName;
    }
}
