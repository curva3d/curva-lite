using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.UI;

namespace CurvaLite.Commands;

/// <summary>
/// Opens the window with the styles of walls or of slabs. The views show the objects as they would
/// become. OK makes all changes as one undo step.
/// </summary>
public abstract class StylesCommand : Command
{
    private protected abstract ObjectKind Kind { get; }

    /// <inheritdoc/>
    public override string EnglishName => $"{Kind}Styles";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        try
        {
            DocumentModel model = Models.For(doc);
            if (mode != RunMode.Interactive)
            {
                // A script cannot use a window.
                foreach (LayerStyle style in model.StylesOf(Kind).Styles)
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

    private Result Change(DocumentModel model)
    {
        StyleDraft draft;
        using (PreviewConduit preview = new(model.Doc))
        {
            draft = new StyleDraft(model, preview, Kind);
            using StylesDialog dialog = new(model.Doc, draft);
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