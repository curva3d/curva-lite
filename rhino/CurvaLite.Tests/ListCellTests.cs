using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using Eto.Drawing;
using Eto.Forms;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>
/// A drop-down inside a list keeps what is chosen, by keyboard and by mouse, when the window is closed with OK. The keys and
/// clicks are sent to the controls of Windows itself, as a user's are, so these tests are for Windows only.
/// </summary>
public sealed class ListCellTests : LevelsTest
{
    private static Type Wpf(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t is not null)!;

    private static void Pump()
    {
        for (int i = 0; i < 20; i++)
        {
            Application.Instance.RunIteration();
            Thread.Sleep(10);
        }
    }

    private static List<object> Combos(object root)
    {
        List<object> found = [];
        Type helper = Wpf("System.Windows.Media.VisualTreeHelper"), combo = Wpf("System.Windows.Controls.ComboBox");
        void Walk(object at)
        {
            if (combo.IsInstanceOfType(at))
            {
                found.Add(at);
            }
            int n = (int)helper.GetMethod("GetChildrenCount")!.Invoke(null, [at])!;
            for (int i = 0; i < n; i++)
            {
                Walk(helper.GetMethod("GetChild")!.Invoke(null, [at, i])!);
            }
        }
        Walk(root);
        return found;
    }

    private static object Key(string name) => Enum.Parse(Wpf("System.Windows.Input.Key"), name);

    private static object Routed(string type, string field) => Wpf(type).GetField(field)!.GetValue(null)!;

    private static void Press(dynamic on, string key)
    {
        dynamic board = Wpf("System.Windows.Input.Keyboard").GetProperty("PrimaryDevice")!.GetValue(null)!;
        dynamic source = Wpf("System.Windows.PresentationSource").GetMethod("FromVisual")!.Invoke(null, [(object)on])!;
        foreach (string way in new[] { "PreviewKeyDownEvent", "KeyDownEvent" })
        {
            dynamic args = Activator.CreateInstance(Wpf("System.Windows.Input.KeyEventArgs"), (object)board, (object)source, 0, Key(key))!;
            args.RoutedEvent = (dynamic)Routed("System.Windows.Input.Keyboard", way);
            on.RaiseEvent(args);
            if (args.Handled)
            {
                break;
            }
        }
        Pump();
    }

    private static void Click(dynamic on)
    {
        object mouse = Wpf("System.Windows.Input.Mouse").GetProperty("PrimaryDevice")!.GetValue(null)!;
        object left = Enum.Parse(Wpf("System.Windows.Input.MouseButton"), "Left");
        foreach (string way in new[] { "PreviewMouseDownEvent", "MouseDownEvent", "PreviewMouseUpEvent", "MouseUpEvent" })
        {
            dynamic args = Activator.CreateInstance(Wpf("System.Windows.Input.MouseButtonEventArgs"), mouse, 0, left)!;
            args.RoutedEvent = (dynamic)Routed("System.Windows.Input.Mouse", way);
            on.RaiseEvent(args);
        }
        Pump();
    }

    [TestCase("keys")]
    [TestCase("keys on a cell that was only clicked")]
    [TestCase("mouse")]
    public void AChoiceInTheLayersOfAWallIsThereWhenTheWindowOpensAgain(string way)
    {
        string name = "";
        InLayers((dialog, combos, draft) =>
        {
            name = dialog.Chosen!.Name;
            Assert.That((dialog.Rows[0].Kind, dialog.Rows[0].Wrap, dialog.Rows[0].Function), Is.EqualTo(("Core", "None", "None")));
            Assert.That(combos.Take(3).Select(c => (string)((dynamic)c).SelectedItem.Text), Is.EqualTo(new[] { "Core", "None", "None" }));
            Assert.That(combos, Has.Count.EqualTo(3 * dialog.Rows.Count), "one drop-down in each cell");
            // The kind becomes Finish, then its wraps Openings and its function Structure.
            for (int i = 0; i < 3; i++)
            {
                dynamic box = combos[i];
                if (way == "mouse")
                {
                    Click(box);
                    box.IsDropDownOpen = true;
                    Pump();
                    dynamic item = box.ItemContainerGenerator.ContainerFromIndex(1);
                    Click(item);
                }
                else
                {
                    if (way != "keys")
                    {
                        Click(box);
                        box.IsDropDownOpen = false;
                    }
                    box.Focus();
                    Press(box, "Down");
                    Press(box, "Tab");
                }
            }
            Assert.That(draft.Error, Is.Null);
            Assert.That((dialog.Rows[0].Kind, dialog.Rows[0].Wrap, dialog.Rows[0].Function), Is.EqualTo(("Finish", "Openings", "Structure")));
        });
        InLayers((dialog, combos, _) =>
        {
            Assert.That(dialog.Chosen!.Name, Is.EqualTo(name));
            Assert.That(combos.Take(3).Select(c => (string)((dynamic)c).SelectedItem.Text), Is.EqualTo(new[] { "Finish", "Openings", "Structure" }));
        });
    }

    /// <summary>Show the wall styles as a user sees them, and give the document what was changed, as OK does.</summary>
    private static void InLayers(Action<StylesDialog, List<object>, StyleDraft> use) => OnRhino.Do(() =>
    {
        StyleDraft draft;
        using (PreviewConduit preview = new(Doc))
        {
            draft = new StyleDraft(Models.For(Doc), preview, ObjectKind.Wall);
            using StylesDialog dialog = new(Doc, draft);
            // A test cannot wait for a window that waits for the user, so its content stands in another one.
            Control content = dialog.Content;
            dialog.Content = null;
            using Form window = new() { Content = content, ClientSize = new Size(900, 700) };
            window.Show();
            Pump();
            use(dialog, InGrid(window.ControlObject), draft);
            window.Close();
        }
        if (draft.Edits.Count > 0)
        {
            Models.For(Doc).EditAsAction("Styles", [.. draft.Edits]);
        }
    });

    private static List<object> InGrid(object window) =>
        [.. Combos(window).Where(c => Up(c, "System.Windows.Controls.DataGridCell") is not null)];

    private static object? Up(object at, string type)
    {
        System.Reflection.MethodInfo parent = Wpf("System.Windows.Media.VisualTreeHelper").GetMethod("GetParent")!;
        object? now = at;
        while (now is not null && !Wpf(type).IsInstanceOfType(now))
        {
            now = parent.Invoke(null, [now]);
        }
        return now;
    }

    [Test]
    public void AnotherStyleForATableStaysInThePanel()
    {
        OnRhino.Do(() =>
        {
            Models.For(Doc).EditAsAction("New table", TableEdits.Add(Guid.NewGuid(), []));
            TablesPanel panel = new();
            using Form window = new() { Content = panel, ClientSize = new Size(500, 700) };
            window.Show();
            panel.Follow(null, EventArgs.Empty);
            Pump();
            dynamic box = InGrid(window.ControlObject)[0];
            Assert.That((string)box.SelectedItem.Text, Is.EqualTo("Openings"));
            Click(box);
            box.IsDropDownOpen = true;
            Pump();
            int spaces = Enumerable.Range(0, (int)box.Items.Count).Single(i => box.Items[i].Text == "Spaces");
            Click(box.ItemContainerGenerator.ContainerFromIndex(spaces));
            Assert.That(panel.Tables.Single().Style, Is.EqualTo("Spaces"), "the table");
            Assert.That((string)((dynamic)InGrid(window.ControlObject)[0]).SelectedItem.Text, Is.EqualTo("Spaces"), "the cell");
            window.Close();
        });
    }
}
