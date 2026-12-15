using System.Runtime.InteropServices;
using Eto.Drawing;
using Eto.Forms;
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

    private readonly Scrollable place = new() { Border = BorderType.None, ExpandContentHeight = false };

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

    /// <summary>What it shows, for tests.</summary>
    internal Control Inside => place.Content;

    internal void Show(InsertView view) => place.Content = view;

    internal void Clear() => place.Content = new Panel { Content = idle, Padding = new Padding(8) };
}
