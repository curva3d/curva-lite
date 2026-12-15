using System.Text.Json.Nodes;
using Rhino;

namespace CurvaLite.UI;

/// <summary>
/// The settings that a command shows while it makes objects: in the insert panel when that is in sight, else in a window
/// of their own.
/// </summary>
internal sealed class InsertWindow : IDisposable
{
    private readonly RhinoDoc doc;
    private readonly InsertView view;
    private SettingsForm? form;
    private InsertPanel? panel;

    private InsertWindow(RhinoDoc doc, InsertView view)
    {
        (this.doc, this.view) = (doc, view);
        Current = this;
        if (InsertPanel.Open is { } open)
        {
            MoveTo(open);
        }
        else
        {
            MoveOut();
        }
    }

    /// <summary>The one of the command that runs, or null.</summary>
    public static InsertWindow? Current { get; private set; }

    public SettingsControl Settings => view.Settings;

    /// <summary>What it shows, for tests.</summary>
    internal InsertView View => view;

    /// <summary>Show the settings of a command, or nothing for one that runs from a script.</summary>
    public static InsertWindow? Open(
        RhinoDoc doc, ObjectKind kind, JsonObject settings, bool isInteractive, IReadOnlyList<SettingField>? fields = null) =>
        isInteractive ? new(doc, new InsertView(doc, kind, settings, fields)) : null;

    public void Refresh() => view.Refresh();

    /// <summary>Show the settings in the panel from now on.</summary>
    public void MoveTo(InsertPanel to)
    {
        if (panel == to)
        {
            return;
        }
        CloseForm();
        panel = to;
        to.Show(view);
    }

    /// <summary>Show the settings in a window of their own from now on.</summary>
    public void MoveOut()
    {
        panel?.Clear();
        panel = null;
        form ??= SettingsForm.Open(doc, view);
    }

    public void Dispose()
    {
        Current = null;
        panel?.Clear();
        panel = null;
        CloseForm();
    }

    private void CloseForm()
    {
        form?.Release();
        form?.Dispose();
        form = null;
    }
}
