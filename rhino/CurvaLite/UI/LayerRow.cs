using System.Globalization;
using CurvaLite.Core;
using Rhino;

namespace CurvaLite.UI;

/// <summary>A layer of a style as a row to edit. Changing a cell calls <c>changed</c>.</summary>
internal sealed class LayerRow(StyleLayer layer, RhinoDoc doc, Action changed)
{
    public static string[] Kinds { get; } = ["Core", "Finish"];

    public static string[] Wraps { get; } = ["None", "Openings", "Ends", "Both"];

    public static string[] Functions { get; } = ["None", "Structure", "Insulation", "Finish", "Decoration"];

    public StyleLayer Layer { get; private set; } = layer;

    public string Name
    {
        get => Layer.Name;
        set => Change(Layer with { Name = value ?? "" });
    }

    /// <summary>The thickness with its unit.</summary>
    public string Thickness
    {
        get => SettingField.ShowExactly(Layer.Thickness, doc);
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

    public string Kind
    {
        get => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(Layer.Kind);
        set => Change(Layer with { Kind = value.ToLowerInvariant() });
    }

    /// <summary>Where the layer wraps. A core does not wrap.</summary>
    public string Wrap
    {
        get => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(Layer.Wrap ?? "none");
        set => Change(Layer with { Wrap = value.ToLowerInvariant() is var wrap && wrap != "none" ? wrap : null });
    }

    /// <summary>What the layer does, for information only. It changes no shape.</summary>
    public string Function
    {
        get => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(Layer.Function ?? "none");
        set => Change(Layer with { Function = value.ToLowerInvariant() is var f && f != "none" ? f : null });
    }

    private void Change(StyleLayer next)
    {
        if (next != Layer)
        {
            Layer = next;
            changed();
        }
    }
}