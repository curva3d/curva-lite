using Rhino;
using Rhino.Commands;

namespace CurvaLite.Commands;

/// <summary>Opens the styles window on the style of the selected object.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a5d")]
public sealed class StylePropertiesCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "StyleProperties";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        DocumentModel model = Models.For(doc);
        Ours? chosen = doc.Objects.GetSelectedObjects(false, false).Select(o => Ours.Of(model, o)).OfType<Ours>().FirstOrDefault();
        if (chosen is null)
        {
            if (ObjectPicking.One(doc, "Select an object of Curva Lite", item => Ours.Of(model, item) is not null) is not { } picked
                || doc.Objects.FindId(picked) is not { } found)
            {
                return Result.Cancel;
            }
            chosen = Ours.Of(model, found);
        }
        if (chosen is not { Kind: { } kind, Style: { } style })
        {
            RhinoApp.WriteLine($"{chosen?.Name} styles cannot be changed yet.");
            return Result.Nothing;
        }
        return StylesCommand.Show(model, kind, mode, style);
    });
}
