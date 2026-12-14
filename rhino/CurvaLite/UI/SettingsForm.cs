using System.Text.Json.Nodes;
using CurvaLite.Core;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using Rhino.UI;

namespace CurvaLite.UI;

/// <summary>The panel with settings that stays open while a command draws.</summary>
internal sealed class SettingsForm : Form
{
    private readonly SettingsControl control;
    private readonly JsonObject settings;
    private readonly RhinoDoc doc;
    private readonly ObjectKind kind;

    private SettingsForm(RhinoDoc doc, ObjectKind kind, JsonObject settings)
    {
        (this.doc, this.kind, this.settings) = (doc, kind, settings);
        Title = kind.ToString();
        Owner = RhinoEtoApp.MainWindowForDocument(doc);
        ShowActivated = false;
        ShowInTaskbar = false;
        Minimizable = Maximizable = false;
        control = new SettingsControl(SettingField.Of(kind));
        control.Changed += (field, value) =>
        {
            settings[field.Key] = value;
            Refresh();
        };
        Content = control;
        MinimumSize = new Size(300, 0);
        Refresh();
    }

    /// <summary>Show the panel, or nothing for a command that runs from a script.</summary>
    public static SettingsForm? Open(RhinoDoc doc, ObjectKind kind, JsonObject settings, bool isInteractive)
    {
        if (!isInteractive)
        {
            return null;
        }
        SettingsForm form = new(doc, kind, settings);
        form.UseRhinoStyle();
        if (doc.Views.ActiveView is { } view)
        {
            form.Location = new Point(view.ScreenRectangle.Left + 20, view.ScreenRectangle.Top + 40);
        }
        form.Show();
        form.Fit();
        return form;
    }

    /// <summary>Show the settings again after the command line changed them.</summary>
    public void Refresh()
    {
        control.Show(doc, [SettingField.WithSizes(kind, settings, null, doc)]);
        if (Loaded)
        {
            Fit();
        }
    }

    /// <summary>A note that comes or goes changes the height. Windows does not count the lines that it wraps to.</summary>
    private void Fit()
    {
        int height = (int)Math.Ceiling(control.GetPreferredSize(new SizeF(ClientSize.Width, float.PositiveInfinity)).Height);
        if (height != ClientSize.Height)
        {
            ClientSize = new Size(ClientSize.Width, height);
        }
    }

    /// <summary>The control, for tests.</summary>
    internal SettingsControl Settings => control;
}