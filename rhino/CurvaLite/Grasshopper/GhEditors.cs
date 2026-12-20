using System.Text.Json.Nodes;
using Eto.Forms;

namespace CurvaLite.Gh;

/// <summary>The control that sets the value of one input: a tick, a list of items or a number. The wizard and the style window use it.</summary>
internal static class GhEditors
{
    /// <summary>A control that shows <paramref name="value"/> and calls <paramref name="set"/> when the user changes it.</summary>
    public static Control Make(GhInput input, JsonNode value, Action<JsonNode> set)
    {
        if (input.IsFlag)
        {
            CheckBox box = new() { Checked = value.GetValue<bool>() };
            box.CheckedChanged += (_, _) => set(JsonValue.Create(box.Checked == true)!);
            return box;
        }
        if (input.IsList)
        {
            DropDown list = new();
            list.Items.AddRange((input.Items ?? []).Select((name, i) => new ListItem { Text = name, Key = i.ToString() }));
            list.SelectedIndex = Math.Clamp((int)Math.Round(value.GetValue<double>()), 0, Math.Max(0, list.Items.Count - 1));
            list.SelectedIndexChanged += (_, _) => set(JsonValue.Create((double)list.SelectedIndex)!);
            return list;
        }
        NumericStepper number = new()
        {
            Value = value.GetValue<double>(),
            DecimalPlaces = input.Kind == "integer" ? 0 : 3,
            MinValue = input.Min ?? double.MinValue,
            MaxValue = input.Max ?? double.MaxValue,
        };
        number.ValueChanged += (_, _) => set(JsonValue.Create(number.Value)!);
        return number;
    }
}