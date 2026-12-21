using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>The button "More" of the Properties page: the commands that are used often on the selected objects, in one menu.</summary>
internal static class MoreMenu
{
    /// <summary>The commands for a kind of object, as a name and what Rhino runs.</summary>
    public static (string Name, string Macro)[] Commands(ObjectKind kind)
    {
        List<(string, string)> all =
        [
            ("Delete", "_Delete"),
            ("Duplicate", "_Copy"),
            ("Isolate", "_Isolate"),
            ("Hide", "_Hide"),
            ("Lock", "_Lock"),
            ("Control points", "_PointsOn"),
        ];
        if (kind is ObjectKind.Wall or ObjectKind.CurtainWall or ObjectKind.Beam or ObjectKind.Railing or ObjectKind.Door or ObjectKind.Window)
        {
            all.Add(("Flip direction", "_FlipDirection"));
        }
        all.Add(("Select similar", "_SelSimilar"));
        if (kind == ObjectKind.Space)
        {
            all.Add(("Update", "_UpdateSpaces"));
        }
        all.Add(("Style properties", "_StyleProperties"));
        all.Add(("Properties", "_Properties"));
        return [.. all];
    }

    /// <summary>The button. A press opens the menu.</summary>
    public static Button Button(ObjectKind kind, Func<RhinoDoc?> doc)
    {
        Button button = new() { Text = "More…", ToolTip = "Delete, duplicate, isolate, hide, lock, control points, flip, select, update and properties" };
        ContextMenu menu = new();
        foreach ((string name, string macro) in Commands(kind))
        {
            ButtonMenuItem item = new() { Text = name };
            item.Click += (_, _) => Run(doc(), macro);
            menu.Items.Add(item);
        }
        button.Click += (_, _) => menu.Show(button);
        return button;
    }

    internal static void Run(RhinoDoc? doc, string macro)
    {
        if (doc is not null)
        {
            // Rhino has to finish with the menu first.
            RhinoApp.InvokeOnUiThread(() => RhinoApp.RunScript(doc.RuntimeSerialNumber, macro, true));
        }
    }
}
