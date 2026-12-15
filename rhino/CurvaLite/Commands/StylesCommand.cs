using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.UI;

namespace CurvaLite.Commands;

/// <summary>
/// Opens the window with the styles of one kind of object. The views show the objects as they would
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
                foreach (IStyle style in model.StylesOf(Kind).Styles)
                {
                    RhinoApp.WriteLine($"{style.Name}: {SizeOf(style, doc)}");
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

    private static string SizeOf(IStyle style, RhinoDoc doc) => style switch
    {
        LayerStyle layers => SettingField.ShowExactly(layers.Thickness, doc),
        ProfileStyle p => $"{SettingField.ShowExactly(p.Profile.Width, doc)} x {SettingField.ShowExactly(p.Profile.Depth, doc)}",
        WindowStyle w => $"{SettingField.ShowExactly(w.Width, doc)} x {SettingField.ShowExactly(w.Height, doc)}",
        StairStyle s => SettingField.ShowExactly(s.SlabThickness, doc),
        RailingStyle r => SettingField.ShowExactly(r.Height, doc),
        CurtainWallStyle w => SettingField.ShowExactly(w.Height, doc),
        SpaceStyle s => s.Text,
        TagStyle t => t.Text,
        TableStyle t => string.Join(", ", t.Columns.Select(c => c.Title)),
        GuideStyle g => SettingField.ShowExactly(g.TextHeight, doc),
        _ => "",
    };

    private Result Change(DocumentModel model)
    {
        StyleDraft draft;
        using (PreviewConduit preview = new(model.Doc))
        {
            draft = new StyleDraft(model, preview, Kind);
            using StylesWindow dialog = Kind switch
            {
                ObjectKind.Column or ObjectKind.Beam => new ProfilesDialog(model.Doc, draft),
                ObjectKind.Window => new WindowsDialog(model.Doc, draft),
                ObjectKind.Stair => new StairsDialog(model.Doc, draft),
                ObjectKind.Railing => new RailingsDialog(model.Doc, draft),
                ObjectKind.CurtainWall => new CurtainWallsDialog(model.Doc, draft),
                ObjectKind.Space => new SpacesDialog(model.Doc, draft),
                ObjectKind.Tag => new TagsDialog(model.Doc, draft),
                ObjectKind.Table => new TablesDialog(model.Doc, draft),
                ObjectKind.Guide => new GuidesDialog(model.Doc, draft),
                _ => new StylesDialog(model.Doc, draft),
            };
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