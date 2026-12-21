using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>
/// The button "Location" of the Properties page: pick a new path curve, or a new insertion, start or end point, in the model.
/// Each runs the command for the selected object.
/// </summary>
internal static class LocationMenu
{
    /// <summary>The ways to pick for a kind of object, as a name and what Rhino runs. None for the other kinds.</summary>
    public static (string Name, string Macro)[] Commands(ObjectKind kind) => kind switch
    {
        ObjectKind.Column => [("Pick insertion point", "_ColumnSetPoint")],
        ObjectKind.Door => [("Pick position", "_DoorSetPoint")],
        ObjectKind.Window => [("Pick position", "_WindowSetPoint")],
        ObjectKind.Opening => [("Pick position", "_OpeningSetPoint")],
        ObjectKind.Furniture => [("Pick position", "_FurnitureSetPoint")],
        ObjectKind.Element => [("Pick position", "_ElementSetPoint")],
        ObjectKind.Annotation => [("Pick position", "_AnnotationSetPoint")],
        ObjectKind.Beam => [("Pick path curve", "_BeamSetPath"), ("Pick start or end point", "_BeamSetPoint")],
        ObjectKind.Railing => [("Pick path curve", "_RailingSetPath"), ("Pick start or end point", "_RailingSetPoint")],
        ObjectKind.CurtainWall => [("Pick path curve", "_CurtainWallSetPath"), ("Pick start or end point", "_CurtainWallSetPoint")],
        _ => [],
    };

    /// <summary>The button, or null when there is nothing to pick. A press opens the menu.</summary>
    public static Button? Button(ObjectKind kind, Func<RhinoDoc?> doc)
    {
        (string Name, string Macro)[] commands = Commands(kind);
        if (commands.Length == 0)
        {
            return null;
        }
        Button button = new() { Text = "Location…", ToolTip = "Pick a new path curve, insertion point, position, start or end point" };
        ContextMenu menu = new();
        foreach ((string name, string macro) in commands)
        {
            ButtonMenuItem item = new() { Text = name };
            item.Click += (_, _) => MoreMenu.Run(doc(), macro);
            menu.Items.Add(item);
        }
        button.Click += (_, _) => menu.Show(button);
        return button;
    }
}
