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
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) =>
        DrawingPrompts.Guarded(() => Show(Models.For(doc), Kind, mode));

    /// <summary>Open the window with the styles of a kind of object.</summary>
    /// <param name="model">The document.</param>
    /// <param name="kind">The kind of object.</param>
    /// <param name="mode">How the command runs.</param>
    /// <param name="first">The style to open it on, or null for the first. A script only hears about this one.</param>
    internal static Result Show(DocumentModel model, ObjectKind kind, RunMode mode, string? first = null)
    {
        if (mode == RunMode.Interactive)
        {
            return Change(model, kind, first);
        }
        // A script cannot use a window.
        foreach (IStyle style in model.StylesOf(kind).Styles.Where(s => first is null || s.Name == first))
        {
            RhinoApp.WriteLine($"{style.Name}: {SizeOf(style, model.Doc)}");
        }
        return Result.Success;
    }

    private static string SizeOf(IStyle style, RhinoDoc doc) => style switch
    {
        LayerStyle layers => SettingField.ShowExactly(layers.Thickness, doc),
        ProfileStyle p => $"{SettingField.ShowExactly(p.Profile.Width, doc)} x {SettingField.ShowExactly(p.Profile.Depth, doc)}",
        DoorStyle d => string.Join(", ", d.Sizes.Select(s => s.Name)),
        OpeningStyle o => string.Join(", ", o.Sizes.Select(s => s.Name)),
        WindowStyle w => $"{SettingField.ShowExactly(w.Width, doc)} x {SettingField.ShowExactly(w.Height, doc)}",
        StairStyle s => SettingField.ShowExactly(s.SlabThickness, doc),
        RailingStyle r => SettingField.ShowExactly(r.Height, doc),
        CurtainWallStyle w => SettingField.ShowExactly(w.Height, doc),
        SpaceStyle s => s.Text,
        TagStyle t => t.Text,
        TableStyle t => string.Join(", ", t.Columns.Select(c => c.Title)),
        GuideStyle g => SettingField.ShowExactly(g.TextHeight, doc),
        FurnitureStyle { Grasshopper: { } definition } => definition.FileName,
        FurnitureStyle f => string.Join(", ", new[] { f.Blocks.Model, f.Blocks.Plan }.OfType<string>()),
        ElevationStyle e => SettingField.ShowExactly(e.TextHeight, doc),
        OwnProfile o => o.Outer.Length + " corners",
        _ => "",
    };

    private static Result Change(DocumentModel model, ObjectKind kind, string? first)
    {
        StyleDraft draft;
        using (PreviewConduit preview = new(model.Doc))
        {
            draft = new StyleDraft(model, preview, kind);
            using StylesWindow dialog = kind switch
            {
                ObjectKind.Column or ObjectKind.Beam => new ProfilesDialog(model.Doc, draft),
                ObjectKind.Window => new WindowsDialog(model.Doc, draft),
                ObjectKind.Door => new DoorsDialog(model.Doc, draft),
                ObjectKind.Opening => new OpeningsDialog(model.Doc, draft),
                ObjectKind.Stair => new StairsDialog(model.Doc, draft),
                ObjectKind.Railing => new RailingsDialog(model.Doc, draft),
                ObjectKind.CurtainWall => new CurtainWallsDialog(model.Doc, draft),
                ObjectKind.Space => new SpacesDialog(model.Doc, draft),
                ObjectKind.Tag => new TagsDialog(model.Doc, draft),
                ObjectKind.Table => new TablesDialog(model.Doc, draft),
                ObjectKind.Guide => new GuidesDialog(model.Doc, draft),
                ObjectKind.Furniture or ObjectKind.Element or ObjectKind.Annotation => new FurnitureDialog(model.Doc, draft),
                ObjectKind.OpeningElevation => new ElevationsDialog(model.Doc, draft),
                ObjectKind.OwnProfile => new OwnProfilesDialog(model.Doc, draft),
                _ => new StylesDialog(model.Doc, draft),
            };
            dialog.UseRhinoStyle();
            if (first is not null)
            {
                dialog.Select(first);
            }
            if (!dialog.ShowSemiModal(model.Doc, RhinoEtoApp.MainWindowForDocument(model.Doc)))
            {
                return Result.Cancel;
            }
        }
        if (draft.Edits.Count > 0)
        {
            model.Edit([.. draft.Edits]);
            draft.MakeCarried();
            model.Doc.Views.Redraw();
        }
        return Result.Success;
    }
}