using Eto.Drawing;
using Eto.Forms;

namespace CurvaLite.UI;

/// <summary>The ways of making an object at the top of the insert window. The one that the command uses now is pressed.</summary>
internal sealed class WayRow : Panel
{
    private readonly (MakingWay Way, ToggleButton Button)[] buttons;
    private string present = MakingWay.First;
    private bool isShowing;

    public WayRow(MakingWay[] ways)
    {
        buttons = [.. ways.Select(w => (w, new ToggleButton { Text = w.Name, Image = WayIcons.Of(w.Icon), ImagePosition = ButtonImagePosition.Left }))];
        foreach ((MakingWay way, ToggleButton button) in buttons)
        {
            button.CheckedChanged += (_, _) => Click(way);
        }
        Content = new ButtonFlow([.. buttons.Select(b => b.Button)]);
        Padding = new Padding(8, 8, 8, 0);
        Show(present);
    }

    /// <summary>The user chose another way.</summary>
    public event Action<MakingWay>? Chosen;

    /// <summary>The buttons, for tests.</summary>
    internal IReadOnlyList<(MakingWay Way, ToggleButton Button)> Buttons => buttons;

    /// <summary>Mark the way that the command uses now.</summary>
    public void Show(string option)
    {
        (present, isShowing) = (option, true);
        foreach ((MakingWay way, ToggleButton button) in buttons)
        {
            button.Checked = way.Option == option;
        }
        isShowing = false;
    }

    private void Click(MakingWay way)
    {
        if (isShowing)
        {
            return;
        }
        // Only the command marks another way. A second click on the present one must not let go of it.
        Show(present);
        if (way.Option != present)
        {
            Chosen?.Invoke(way);
        }
    }
}
