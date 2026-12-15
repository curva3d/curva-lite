using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.UI;

namespace CurvaLite.Commands;

/// <summary>Opens the panel with the tables.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a53")]
public sealed class TablesCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "Tables";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        if (mode == RunMode.Interactive)
        {
            Panels.OpenPanel(typeof(TablesPanel).GUID);
            return Result.Success;
        }
        // A script cannot use a panel.
        foreach (Core.Table table in Models.For(doc).Tables.All)
        {
            RhinoApp.WriteLine($"{table.Settings.Name}: {table.Settings.Style}{(table.Settings.Dynamic ? ", dynamic" : "")}");
        }
        return Result.Success;
    }
}
