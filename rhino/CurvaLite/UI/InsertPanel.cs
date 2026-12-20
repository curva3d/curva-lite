using System.Runtime.InteropServices;
using Eto.Drawing;
using Eto.Forms;
using Rhino;
using Rhino.UI;

namespace CurvaLite.UI;

/// <summary>
/// The insert window as a panel of Rhino, to dock it. While it is in sight, commands show their settings in it and not in
/// a window of their own.
/// </summary>
[Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a5b")]
public sealed class InsertPanel : Panel, IPanel
{
    private readonly Label idle = new()
    {
        Text = "While a command of Curva Lite makes an object, its settings are here.",
        Wrap = WrapMode.Word,
    };

    private readonly FittingPage place = new(new Panel());

    /// <summary>Make the panel. Rhino does this when it is shown.</summary>
    public InsertPanel()
    {
        Clear();
        Content = place;
    }

    /// <inheritdoc/>
    public void PanelShown(uint documentSerialNumber, ShowPanelReason reason)
    {
        Open = this;
        InsertWindow.Current?.MoveTo(this);
    }

    /// <inheritdoc/>
    public void PanelHidden(uint documentSerialNumber, ShowPanelReason reason)
    {
        // Rhino hides its floating panels while another program is in front.
        if (reason != ShowPanelReason.HideOnDeactivate)
        {
            Leave();
        }
    }

    /// <inheritdoc/>
    public void PanelClosing(uint documentSerialNumber, bool onCloseDocument) => Leave();

    private void Leave()
    {
        if (Open == this)
        {
            Open = null;
            InsertWindow.Current?.MoveOut();
        }
    }

    /// <summary>The panel that is in sight, or null.</summary>
    internal static InsertPanel? Open { get; private set; }

    /// <summary>
    /// The panel of a document that is in sight, or null. Rhino does not say that a panel is shown when it stays open while
    /// the user opens another file, so it is looked for. It can have several copies: one that was closed, and the one that
    /// was opened after it.
    /// </summary>
    internal static InsertPanel? In(RhinoDoc doc)
    {
        if (Panels.IsPanelVisible(typeof(InsertPanel).GUID, true) && Panels.GetPanels<InsertPanel>(doc) is { Length: > 0 } copies
            && !copies.Contains(Open))
        {
            Open = copies[^1];
        }
        return Open;
    }

    /// <summary>What it shows, for tests.</summary>
    internal Control Inside => place.Content;

    internal void Show(InsertView view)
    {
        place.Show(view);
        view.Resized += place.Fit;
    }

    internal void Clear()
    {
        if (place.Content is InsertView view)
        {
            view.Resized -= place.Fit;
        }
        place.Show(new Panel { Content = idle, Padding = new Padding(8) });
    }
}
