using CurvaLite.Core;
using Rhino;
using Rhino.Commands;

namespace CurvaLite.Commands;

/// <summary>Fills the rooms of the selected spaces again after walls changed, or those of all spaces when none is selected.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a32")]
public sealed class UpdateSpacesCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "UpdateSpaces";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        Tracked[] all = Models.Find(doc)?.Objects.Values.Where(o => o.Kind == ObjectKind.Space).ToArray() ?? [];
        Guid[] selected = [.. all.Select(o => o.Record.Id).Where(id => doc.Objects.FindId(id)?.IsSelected(false) > 0)];
        Guid[] wanted = [.. all.Where(o => o.Record.FillsRoom()).Select(o => o.Record.Id).Where(id => selected.Length == 0 || selected.Contains(id))];
        if (wanted.Length == 0)
        {
            RhinoApp.WriteLine(selected.Length > 0
                ? "The selected spaces have an outline of their own, so there is no room to fill."
                : "There is no space in this model that fills a room.");
            return Result.Nothing;
        }
        DocumentModel model = Models.For(doc);
        model.Edit(SpaceEdits.Update(wanted, SpatialElements.Around(doc)));
        doc.Views.Redraw();
        int open = wanted.Count(id => model.Get(id) is { Space.Rings.Length: 0 });
        RhinoApp.WriteLine(wanted.Length == 1 ? "1 space updated." : $"{wanted.Length} spaces updated.");
        if (open > 0)
        {
            RhinoApp.WriteLine(open == 1 ? "1 space is in a room that is not closed." : $"{open} spaces are in rooms that are not closed.");
        }
        return Result.Success;
    });
}
