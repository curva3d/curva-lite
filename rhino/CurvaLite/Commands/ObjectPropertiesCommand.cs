using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.UI;

namespace CurvaLite.Commands;

/// <summary>Shows the properties of the selected objects, in Rhino's own panel.</summary>
[CommandStyle(Style.ScriptRunner)]
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a5c")]
public sealed class ObjectPropertiesCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "ObjectProperties";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        DocumentModel model = Models.For(doc);
        Ours[] chosen = [.. doc.Objects.GetSelectedObjects(false, false).Select(o => Ours.Of(model, o)).OfType<Ours>()];
        if (chosen.Length == 0)
        {
            if (ObjectPicking.One(doc, "Select an object of Curva Lite", item => Ours.Of(model, item) is not null) is not { } picked
                || doc.Objects.FindId(picked) is not { } found || Ours.Of(model, found) is not { } one)
            {
                return Result.Cancel;
            }
            doc.Objects.Select(picked);
            chosen = [one];
        }
        if (mode == RunMode.Interactive)
        {
            Panels.OpenPanel(PanelIds.ObjectProperties, true);
            // The panel opens on Rhino's own page. This command of Rhino goes to ours, which it calls by its title without the spaces.
            RhinoApp.RunScript(doc.RuntimeSerialNumber, $"_PropertiesPage _{chosen[0].Page.Replace(" ", "")}", false);
            return Result.Success;
        }
        // A script cannot use a panel.
        foreach (Ours one in chosen)
        {
            RhinoApp.WriteLine(one.Style is null ? one.Name : $"{one.Name}: {one.Style}");
        }
        return Result.Success;
    });
}
