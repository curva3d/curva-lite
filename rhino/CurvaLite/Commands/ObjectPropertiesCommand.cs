using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.UI;
using CurvaLite.UI;

namespace CurvaLite.Commands;

/// <summary>Shows the properties of the selected objects, in Rhino's own panel.</summary>
[CommandStyle(Style.ScriptRunner)]
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a5c")]
public sealed class ObjectPropertiesCommand : ModelCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "ObjectProperties";

    /// <inheritdoc/>
    protected override Result Run(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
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
            GoTo(doc, chosen[0]);
            if (SettingsPage.OnTop is null)
            {
                GoSoon(doc, chosen[0]);
            }
            return Result.Success;
        }
        // A script cannot use a panel.
        foreach (Ours one in chosen)
        {
            RhinoApp.WriteLine(one.Style is null ? one.Name : $"{one.Name}: {one.Style}");
        }
        return Result.Success;
    });

    /// <summary>
    /// The panel opens on Rhino's own page. This command of Rhino goes to ours, which it calls by its title without the spaces.
    /// When the panel does not have that page yet, it asks for another one; EnterEnd stops that question, and does nothing without it.
    /// </summary>
    private static void GoTo(RhinoDoc doc, Ours one) =>
        RhinoApp.RunScript(doc.RuntimeSerialNumber, $"_PropertiesPage _{one.Page.Replace(" ", "")} _EnterEnd", false);

    /// <summary>A panel that was closed or behind another one gets the pages of the object only when Rhino is idle, so try again then, for two seconds.</summary>
    private static void GoSoon(RhinoDoc doc, Ours one)
    {
        DateTime start = DateTime.UtcNow, last = start;
        void Again(object? sender, EventArgs e)
        {
            DateTime now = DateTime.UtcNow;
            if (SettingsPage.OnTop is not null || now - start > TimeSpan.FromSeconds(2) || Models.IsLeftAlone(doc)
                || doc.Objects.FindId(one.Id) is not { } item || item.IsSelected(false) == 0)
            {
                RhinoApp.Idle -= Again;
            }
            else if (now - last > TimeSpan.FromMilliseconds(200) && !InCommand())
            {
                last = now;
                Guard.Run(() => GoTo(doc, one));
            }
        }
        RhinoApp.Idle += Again;
    }
}
