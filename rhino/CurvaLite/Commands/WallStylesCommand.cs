using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.UI;

namespace CurvaLite.Commands;

/// <summary>
/// Opens the window with the wall styles. The views show the walls as they would become. OK makes all changes as one
/// undo step.
/// </summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a05")]
public sealed class WallStylesCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "WallStyles";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        try
        {
            DocumentModel model = Models.For(doc);
            if (mode != RunMode.Interactive)
            {
                // A script cannot use a window.
                foreach (WallStyle style in model.Styles.Styles)
                {
                    RhinoApp.WriteLine($"{style.Name}: {SettingField.ShowExactly(style.Thickness, doc)}");
                }
                return Result.Success;
            }
            return Change(model);
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine(e.Message);
            return Result.Failure;
        }
    }

    private static Result Change(DocumentModel model)
    {
        StyleDraft draft;
        using (PreviewConduit preview = new(model.Doc))
        {
            draft = new StyleDraft(model, preview);
            using WallStylesDialog dialog = new(model.Doc, draft);
            dialog.UseRhinoStyle();
            if (!dialog.ShowSemiModal(model.Doc, RhinoEtoApp.MainWindowForDocument(model.Doc)))
            {
                return Result.Cancel;
            }
        }
        if (draft.Edits.Count > 0)
        {
            model.Edit([.. draft.Edits]);
            model.Doc.Views.Redraw();
        }
        return Result.Success;
    }
}