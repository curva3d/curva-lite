using Eto.Drawing;
using Eto.Forms;

namespace CurvaLite.UI;

/// <summary>A part of a window with a header that folds it.</summary>
internal sealed class Fold : Expander
{
    private readonly string name;

    public Fold(string name, Control content)
    {
        this.name = name;
        Header = new Label { Text = name, Font = SystemFonts.Bold(), VerticalAlignment = VerticalAlignment.Center };
        Content = content;
        Expanded = !SettingGroups.IsFolded(name);
        // After the line above, which is not a choice of the user.
        ExpandedChanged += (_, _) =>
        {
            SettingGroups.Fold(name, !Expanded);
            Folded?.Invoke();
        };
    }

    /// <summary>The user folded or opened it.</summary>
    public event Action? Folded;

    /// <summary>Its name, for tests.</summary>
    internal string Name => name;
}
