using System.Text.Json.Nodes;
using Rhino;
using Rhino.Input.Custom;

namespace CurvaLite.UI;

/// <summary>
/// The settings that a command shows while it makes objects: in the insert panel when that is in sight, else in a window
/// of their own.
/// </summary>
internal sealed class InsertWindow : IDisposable
{
    private readonly RhinoDoc doc;
    private readonly InsertView view;
    private string? wanted;
    private SettingsForm? form;
    private InsertPanel? panel;

    private InsertWindow(RhinoDoc doc, InsertView view)
    {
        (this.doc, this.view) = (doc, view);
        view.Edited += Edit;
        if (view.Ways is { } ways)
        {
            ways.Chosen += Choose;
        }
        if (InsertPanel.In(doc) is { } open)
        {
            MoveTo(open);
        }
        else
        {
            MoveOut();
        }
        // Only now, so that nobody finds one that could not open.
        Current = this;
    }

    /// <summary>The one of the command that runs, or null.</summary>
    public static InsertWindow? Current { get; private set; }

    public SettingsControl Settings => view.Settings;

    /// <summary>The user changed a setting.</summary>
    public event Action? Changed;

    /// <summary>Whether the user chose another way of making the object, which the command has not used yet.</summary>
    public bool HasWanted => wanted is not null;

    /// <summary>What it shows, for tests.</summary>
    internal InsertView View => view;

    /// <summary>Mark the way that the command uses now.</summary>
    public void ShowWay(string option) => view.Ways?.Show(option);

    /// <summary>The way that the user chose, once.</summary>
    public string? TakeWanted()
    {
        string? taken = wanted;
        wanted = null;
        return taken;
    }

    /// <summary>Show the settings of a command, or nothing for one that runs from a script.</summary>
    public static InsertWindow? Open(
        RhinoDoc doc, ObjectKind kind, JsonObject settings, bool isInteractive, IReadOnlyList<SettingField>? fields = null, MakingWay[]? ways = null) =>
        isInteractive ? new(doc, new InsertView(doc, kind, settings, fields, ways)) : null;

    public void Refresh() => view.Refresh();

    /// <summary>Show the settings in the panel from now on.</summary>
    public void MoveTo(InsertPanel to)
    {
        if (panel == to)
        {
            return;
        }
        CloseForm();
        panel?.Clear();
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
        if (Current == this)
        {
            Current = null;
        }
        panel?.Clear();
        panel = null;
        CloseForm();
    }

    private void Edit()
    {
        Changed?.Invoke();
        // The question on the command line shows the values too, so it has to be asked again.
        GetBaseClass.PostCustomMessage(this);
    }

    private void Choose(MakingWay way)
    {
        wanted = way.Option;
        GetBaseClass.PostCustomMessage(this);
        // What is typed next is for the command and not for the button.
        RhinoApp.SetFocusToMainWindow(doc);
    }

    private void CloseForm()
    {
        form?.Release();
        form?.Dispose();
        form = null;
    }
}
