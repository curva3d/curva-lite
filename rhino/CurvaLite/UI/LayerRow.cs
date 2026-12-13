using System.Globalization;
using CurvaLite.Core;
using Rhino;

namespace CurvaLite.UI;

/// <summary>A layer of a wall style as a row to edit. Changing a cell calls <c>changed</c>.</summary>
internal sealed class LayerRow(StyleLayer layer, RhinoDoc doc, Action changed)
{
    public static string[] Kinds { get; } = ["Core", "Finish"];

    public StyleLayer Layer { get; private set; } = layer;

    public string Name
    {
        get => Layer.Name;
        set => Change(Layer with { Name = value ?? "" });
    }

    /// <summary>
    /// The thickness with its unit. It has more digits than Rhino shows elsewhere, as a board of 12.5 mm is
    /// 0.0125 m.
    /// </summary>
    public string Thickness
    {
        get => ShowThickness(Layer.Thickness, doc);
        set
        {
            if (value == Thickness)
            {
                return;
            }
            // What cannot be read becomes nothing, which the core refuses with the reason.
            Change(Layer with { Thickness = SettingField.ReadLength(value ?? "", doc, out double metres) ? metres : 0 });
        }
    }

    public object Kind
    {
        get => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(Layer.Kind);
        set => Change(Layer with { Kind = value is string kind ? kind.ToLowerInvariant() : Layer.Kind });
    }

    public static string ShowThickness(double metres, RhinoDoc doc) =>
        (metres * Units.Of(doc).Scale).ToString("0.######", CultureInfo.CurrentCulture)
        + " " + doc.GetUnitSystemName(true, false, true, true);

    private void Change(StyleLayer next)
    {
        if (next != Layer)
        {
            Layer = next;
            changed();
        }
    }
}