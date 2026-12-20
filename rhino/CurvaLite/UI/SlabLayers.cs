using CurvaLite.Core;
using Eto.Forms;
using Rhino;

namespace CurvaLite.UI;

/// <summary>
/// The layers of the selected slabs, from the top down, each with its thickness. An empty box shows the thickness of the
/// style in grey. A number gives these slabs their own, and emptying the box takes it away again.
/// </summary>
internal sealed class SlabLayers : Panel
{
    private readonly List<TextBox> boxes = [];

    /// <summary>What was put in each box, to know whether the user typed.</summary>
    private readonly List<string> given = [];
    private readonly SettingRows rows = new();
    private RhinoDoc? doc;
    private SlabLayer[][] slabs = [];

    public SlabLayers() => Content = rows;

    /// <summary>The user typed a thickness for a layer, in metres, or nothing for that of the style.</summary>
    public event Action<int, double?>? Changed;

    /// <summary>The boxes, for tests.</summary>
    internal IReadOnlyList<TextBox> Boxes => boxes;

    /// <summary>Show the layers of these slabs. Slabs of different styles have none in common.</summary>
    /// <returns>Whether there is something to show.</returns>
    public bool Show(RhinoDoc document, SlabLayer[][] layers)
    {
        (doc, slabs) = (document, layers);
        string[][] names = [.. layers.Select(l => l.Select(x => x.Name).ToArray())];
        if (names.Length == 0 || names.Any(n => !n.SequenceEqual(names[0])))
        {
            slabs = [];
            return false;
        }
        if (boxes.Count != names[0].Length || !names[0].SequenceEqual(boxes.Select(b => (string)b.Tag)))
        {
            Build(names[0]);
        }
        for (int i = 0; i < boxes.Count; i++)
        {
            (string? text, string placeholder) = Says(i);
            boxes[i].PlaceholderText = placeholder;
            boxes[i].Text = given[i] = text ?? "";
        }
        return true;
    }

    /// <summary>What a box says: the own thickness that the slabs share, and else in grey what there is instead.</summary>
    private (string? Text, string Placeholder) Says(int layer)
    {
        SlabLayer[] all = [.. slabs.Select(s => s[layer])];
        string[] values = [.. all.Select(l => SettingField.ShowExactly(l.Thickness, doc!)).Distinct()];
        bool isSame = values.Length == 1 && all.All(l => l.IsOwn == all[0].IsOwn);
        return isSame && all[0].IsOwn ? (values[0], "") : (null, isSame ? values[0] : SettingsControl.Varies);
    }

    /// <summary>
    /// Take over what is typed in a box, as Enter does. A box that says “Varies” is empty already, so there Enter or
    /// emptying it takes the own thicknesses away.
    /// </summary>
    /// <param name="layer">Which box.</param>
    /// <param name="isMeant">Whether the user did something in the box, and did not only leave it.</param>
    internal void Commit(int layer, bool isMeant = false)
    {
        if (doc is null || layer >= boxes.Count || slabs.Length == 0)
        {
            return;
        }
        string typed = boxes[layer].Text.Trim();
        bool clears = isMeant && typed.Length == 0 && slabs.Any(s => s[layer].IsOwn);
        if (typed == given[layer] && !clears)
        {
            return;
        }
        if (typed.Length == 0)
        {
            Changed?.Invoke(layer, null);
        }
        else if (SettingField.ReadLength(typed, doc, out double metres))
        {
            Changed?.Invoke(layer, metres);
        }
        else
        {
            RhinoApp.WriteLine($"“{typed}” is not a thickness.");
            Show(doc, slabs);
        }
    }

    private void Build(string[] names)
    {
        boxes.Clear();
        given.Clear();
        rows.Clear();
        for (int i = 0; i < names.Length; i++)
        {
            int layer = i;
            TextBox box = new() { Tag = names[i] };
            box.LostFocus += (_, _) => Commit(layer);
            box.KeyDown += (_, e) =>
            {
                // With “Varies” there is nothing to take out of the box, so the key itself is the wish.
                if (e.Key == Keys.Enter || (e.Key is Keys.Delete or Keys.Backspace && box.Text.Length == 0))
                {
                    Commit(layer, true);
                    e.Handled = true;
                }
            };
            boxes.Add(box);
            given.Add("");
            rows.Add(names[i], box);
        }
    }
}
