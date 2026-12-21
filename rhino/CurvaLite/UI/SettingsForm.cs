using System.Text.Json.Nodes;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using Rhino.UI;

namespace CurvaLite.UI;

/// <summary>The window with settings that stays open while a command draws.</summary>
internal sealed class SettingsForm : Form
{
    private readonly InsertView view;
    private readonly TableLayout all;
    private bool isPlaced;

    private SettingsForm(RhinoDoc doc, InsertView view)
    {
        this.view = view;
        Title = view.Title;
        Owner = RhinoEtoApp.MainWindowForDocument(doc);
        ShowActivated = false;
        ShowInTaskbar = false;
        Minimizable = Maximizable = false;
        view.Resized += Fit;
        // Windows does not make a window as low as one with all its groups folded. The settings get what is left.
        all = new TableLayout(
            new TableRow(view) { ScaleHeight = true },
            new Panel
            {
                Padding = new Padding(8, 0, 8, 8),
                Content = ButtonRow.Of(null, ButtonRow.Button("Dock", Dock, "Show these settings in a panel that can be docked, now and for the next objects")),
            });
        Content = all;
        MinimumSize = new Size(300, 0);
    }

    /// <summary>Show the window with the settings of one kind of object, or nothing for a command that runs from a script.</summary>
    public static SettingsForm? Open(RhinoDoc doc, ObjectKind kind, JsonObject settings, bool isInteractive) =>
        isInteractive ? Open(doc, new InsertView(doc, kind, settings)) : null;

    /// <summary>Show the window with these settings.</summary>
    public static SettingsForm Open(RhinoDoc doc, InsertView view)
    {
        SettingsForm form = new(doc, view);
        form.UseRhinoStyle();
        form.Show();
        form.Fit();
        // Only now its size is known.
        Places.Put(form);
        form.isPlaced = true;
        return form;
    }

    /// <summary>Show the settings again after the command line changed them.</summary>
    public void Refresh() => view.Refresh();

    /// <summary>Let go of what it shows, so that the panel can show it.</summary>
    public void Release()
    {
        if (isPlaced)
        {
            Places.Keep(this);
        }
        view.Resized -= Fit;
        all.Remove(view);
    }

    private static void Dock() => Places.OpenPanel(typeof(InsertPanel));

    /// <summary>A note or a part that folds changes the height. Windows does not count the lines that a note wraps to.</summary>
    private void Fit()
    {
        if (!Loaded)
        {
            return;
        }
        int height = (int)Math.Ceiling(all.GetPreferredSize(new SizeF(ClientSize.Width, float.PositiveInfinity)).Height);
        if (height != ClientSize.Height)
        {
            ClientSize = new Size(ClientSize.Width, height);
        }
    }

    /// <summary>The control, for tests.</summary>
    internal SettingsControl Settings => view.Settings;

    /// <summary>What it shows, for tests.</summary>
    internal InsertView View => view;
}
