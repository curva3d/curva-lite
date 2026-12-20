using Eto.Forms;
using Rhino;
using Rhino.UI;

namespace CurvaLite.UI;

/// <summary>The page of the Document Properties with the fields of the file. It is the list of the window <c>Fields</c>.</summary>
internal sealed class DocumentFieldsPage(RhinoDoc doc) : OptionsDialogPage("Curva Lite fields")
{
    private FieldEditor? editor;

    /// <inheritdoc/>
    public override Control PageControl => editor ??= new FieldEditor(new DocumentFieldSource(Models.For(doc)));

    /// <inheritdoc/>
    public override bool OnActivate(bool active)
    {
        if (active)
        {
            editor?.Refresh();
        }
        return true;
    }
}
