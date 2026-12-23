using System.Drawing;
using System.Globalization;
using System.Text.Json;
using CurvaLite.Core;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Render;

namespace CurvaLite;

/// <summary>
/// Gives the parts of a block the looks that their style says: the layer, the material, the lines and the section style. They
/// are Rhino's own attributes, so the file looks the same where Curva Lite is not installed.
/// </summary>
internal sealed class PartLooks(RhinoDoc doc)
{
    /// <summary>The layer of the object, on a part that is on another layer.</summary>
    private const string HomeKey = "CurvaLiteHome";

    /// <summary>The layer for what is hidden when nothing else is left of an object. It is off.</summary>
    internal const string HiddenLayer = "Curva Lite hidden";

    /// <summary>The thinnest line that prints, in millimetres. Rhino prints nothing thinner than the printer can.</summary>
    private const double Hairline = 0.001;

    /// <summary>The parts of a block that show: those that are not hidden, on a layer that is on.</summary>
    public static IEnumerable<RhinoObject> Shown(InstanceObject block) =>
        block.InstanceDefinition.GetObjects().Where(IsOn);

    /// <summary>The layer that an object was on when its parts were made. Any of them can be on another one.</summary>
    public static int Home(RhinoDoc doc, InstanceDefinition? definition)
    {
        RhinoObject[] parts = definition?.GetObjects() ?? [];
        if (Array.Find(parts, p => p.Attributes.GetUserString(HomeKey) is null) is { } at)
        {
            return at.Attributes.LayerIndex;
        }
        return parts.Length > 0 && Guid.TryParse(parts[0].Attributes.GetUserString(HomeKey), out Guid home) ? doc.Layers.FindId(home)?.Index ?? -1 : -1;
    }

    /// <summary>
    /// Whether a block has parts on another layer than this one, where the object is. They can take their looks from it, and
    /// Rhino does not know that.
    /// </summary>
    public static bool HasPartsAwayFrom(InstanceDefinition definition, Guid layer) =>
        Array.Exists(definition.GetObjects(), p => Guid.TryParse(p.Attributes.GetUserString(HomeKey), out Guid home) && home == layer);

    /// <summary>Whether two states of a layer give the parts of an object other looks.</summary>
    public static bool IsOther(Layer? old, Layer now) => old is null || KeyOf(old) != KeyOf(now);

    /// <summary>The colour in which a view draws a part of an object.</summary>
    public static Color Colour(ObjectAttributes part, RhinoObject of, RhinoViewport view) => part.ColorSource switch
    {
        ObjectColorSource.ColorFromParent => of.Attributes.DrawColor(of.Document, view.Id),
        _ => part.DrawColor(of.Document, view.Id),
    };

    /// <summary>The colour in which a view draws the lines and the letters of an object. A hatch has its own.</summary>
    public static Color LineColour(InstanceObject item, RhinoViewport view) =>
        Array.Find(item.InstanceDefinition.GetObjects(), p => p.Attributes.Name != "Hatch") is { } line
            ? Colour(line.Attributes, item, view) : item.Attributes.DrawColor(item.Document, view.Id);

    /// <summary>Make the layers that looks name and the document does not have, as part of the undo step that is open.</summary>
    public void MakeLayers(Shape shape)
    {
        foreach (string path in shape.Looks?.Values.Select(l => l.GetValueOrDefault(LookName.Layer)?.Text).OfType<string>().Distinct() ?? [])
        {
            if (LayerOf(path) is null)
            {
                doc.Layers.AddPath(path);
            }
        }
    }

    /// <summary>What tells blocks apart that look different, with what the document has of it now.</summary>
    /// <param name="shape">The shape.</param>
    /// <param name="layer">The layer of the object.</param>
    public string Key(Shape shape, int layer)
    {
        // Before parts had attributes, they took the section style of their layer and not that of the object.
        string key = HasBody(shape.Kind) ? "attributes" : "";
        foreach (Dictionary<string, Choice> look in shape.Looks?.Values ?? Enumerable.Empty<Dictionary<string, Choice>>())
        {
            bool[] found =
            [
                look.GetValueOrDefault(LookName.Layer)?.Text is { } path && LayerOf(path) is not null,
                look.GetValueOrDefault(LookName.Material)?.Text is { } material && MaterialOf(material) is not null,
                look.GetValueOrDefault(LookName.LineType)?.Text is { } line && LineTypeOf(line) is not null,
            ];
            key += string.Concat(found.Select(f => f ? '1' : '0'));
            if (look.Values.Any(c => c.From == Choice.ByObjectLayer))
            {
                key += NameKeyOf(doc.Layers[layer]);
            }
        }
        return shape.Looks is { Count: > 0 } looks ? key + JsonSerializer.Serialize(looks) : key;
    }

    /// <summary>Give a part its looks.</summary>
    /// <param name="part">The attributes of the part, which say that it looks as its object.</param>
    /// <param name="shape">What it is a part of.</param>
    /// <param name="home">The layer of the object.</param>
    public void Apply(ObjectAttributes part, Shape shape, int home)
    {
        if (HasBody(shape.Kind))
        {
            part.SectionAttributesSource = ObjectSectionAttributesSource.FromParent;
        }
        if (shape.Looks is not { } looks || (looks.GetValueOrDefault(part.Name ?? "") ?? looks.GetValueOrDefault("")) is not { } look)
        {
            return;
        }
        Layer of = doc.Layers[home];
        RenderMaterial? material = null;
        if (look.GetValueOrDefault(LookName.Layer)?.Text is { } path && LayerOf(path) is { } own && own.Index != home)
        {
            part.LayerIndex = own.Index;
            part.SetUserString(HomeKey, of.Id.ToString());
        }
        foreach ((string attribute, Choice choice) in look)
        {
            switch (attribute)
            {
                case LookName.Visible:
                    part.Visible = choice.From != Choice.Hidden;
                    break;
                case LookName.Material:
                    material = Material(part, choice, of);
                    break;
                case LookName.Colour:
                    Colour(part, choice, of);
                    break;
                case LookName.LineType:
                    LineType(part, choice, of);
                    break;
                case LookName.LineTypeScale:
                    part.LinetypePatternScale = choice.Number ?? 1;
                    break;
                case LookName.PrintWidth:
                    PrintWidth(part, choice, of);
                    break;
                case LookName.SectionStyle:
                    Section(part, choice, of);
                    break;
                case LookName.Isocurves:
                    // Rhino's thin lines on a curved face: none when the style says nothing, else as many as it says.
                    part.WireDensity = choice.From == Choice.Own ? (int)(choice.Number ?? 0) : part.WireDensity;
                    break;
            }
        }
        // The colour on paper can be that of the material, which is known now.
        if (look.GetValueOrDefault(LookName.PrintColour) is { } print)
        {
            PrintColour(part, print, of, material);
        }
    }

    /// <summary>
    /// Take out the parts that are hidden, because Rhino shows every part of a block whose layer is on. A block cannot be
    /// empty, so when all are hidden they go on a layer that is off.
    /// </summary>
    public void Hide(List<GeometryBase> parts, ref ObjectAttributes[] attributes, int home)
    {
        ObjectAttributes[] hidden = [.. attributes.Where(a => !a.Visible)];
        if (hidden.Length == 0)
        {
            return;
        }
        if (hidden.Length < attributes.Length)
        {
            ObjectAttributes[] all = attributes;
            GeometryBase[] kept = [.. parts.Where((_, i) => all[i].Visible)];
            parts.Clear();
            parts.AddRange(kept);
            attributes = [.. all.Except(hidden)];
            Array.ForEach(hidden, a => a.Dispose());
            return;
        }
        int off = LayerOf(HiddenLayer)?.Index ?? doc.Layers.Add(new Layer { Name = HiddenLayer, IsVisible = false });
        foreach (ObjectAttributes part in hidden)
        {
            part.Visible = true;
            part.LayerIndex = off;
            part.SetUserString(HomeKey, doc.Layers[home].Id.ToString());
        }
    }

    /// <summary>The names of the materials in the document.</summary>
    public static IEnumerable<string> MaterialNames(RhinoDoc doc) => doc.RenderMaterials.Select(m => m.Name).Where(n => n.Length > 0).Distinct().Order();

    private static bool HasBody(ObjectKind kind) => kind is not (ObjectKind.Space or ObjectKind.Tag or ObjectKind.Guide or ObjectKind.Section or ObjectKind.Opening or ObjectKind.Table);

    private static bool IsOn(RhinoObject part)
    {
        RhinoDoc doc = part.Document;
        for (Layer? at = doc.Layers.FindIndex(part.Attributes.LayerIndex); at is not null; at = at.ParentLayerId == Guid.Empty ? null : doc.Layers.FindId(at.ParentLayerId))
        {
            if (!at.IsVisible)
            {
                return false;
            }
        }
        return true;
    }

    private Layer? LayerOf(string path) => doc.Layers.FindByFullPath(path, -1) is >= 0 and int found ? doc.Layers[found] : null;

    private RenderMaterial? MaterialOf(string name) => doc.RenderMaterials.FirstOrDefault(m => m.Name == name);

    private int? LineTypeOf(string name) => doc.Linetypes.FindName(name) is { IsDeleted: false } found ? found.Index
        : name == doc.Linetypes.ContinuousLinetypeName ? doc.Linetypes.Find(name) : null;

    private static string KeyOf(Layer layer) => string.Create(CultureInfo.InvariantCulture,
        $"{layer.Color.ToArgb()} {layer.PlotColor.ToArgb()} {layer.PlotWeight} {layer.LinetypeIndex} {layer.RenderMaterialIndex} {KeyOf(layer.GetCustomSectionStyle())}");

    private static string KeyOf(Rhino.DocObjects.SectionStyle? style) => style is null ? "" : KeyOf(style, style.HatchIndex.ToString(CultureInfo.InvariantCulture));

    private static string KeyOf(Rhino.DocObjects.SectionStyle style, string hatch) => string.Create(CultureInfo.InvariantCulture,
        $"{hatch} {style.HatchScale} {style.HatchRotationRadians} {style.HatchPatternColor.ToArgb()} {style.BackgroundFillMode} {style.BackgroundFillColor.ToArgb()} {style.BoundaryVisible} {style.BoundaryColor.ToArgb()} {style.BoundaryWidthScale}");

    /// <summary>
    /// The look of a layer, as the name of a block is made. Rhino's numbers for a line type, material or hatch can
    /// change when a file is opened, so the names of the things they stand for are used. Then one look gives one name.
    /// </summary>
    private string NameKeyOf(Layer layer)
    {
        SectionStyle? style = layer.GetCustomSectionStyle();
        string line = layer.LinetypeIndex >= 0 && layer.LinetypeIndex < doc.Linetypes.Count ? doc.Linetypes[layer.LinetypeIndex].Id.ToString() : "";
        string hatch = style is not null && style.HatchIndex >= 0 && style.HatchIndex < doc.HatchPatterns.Count ? doc.HatchPatterns[style.HatchIndex].Id.ToString() : "";
        return string.Create(CultureInfo.InvariantCulture,
            $"{layer.Color.ToArgb()} {layer.PlotColor.ToArgb()} {layer.PlotWeight} {line} {layer.RenderMaterial?.Id} {(style is null ? "" : KeyOf(style, hatch))}");
    }

    private RenderMaterial? Material(ObjectAttributes part, Choice choice, Layer of)
    {
        RenderMaterial? material = choice.From switch
        {
            Choice.Own => MaterialOf(choice.Text!),
            Choice.ByObjectLayer => of.RenderMaterial,
            _ => null,
        };
        if (material is not null)
        {
            part.RenderMaterial = material;
        }
        else if (choice.From == Choice.ByLayer)
        {
            part.MaterialSource = ObjectMaterialSource.MaterialFromLayer;
        }
        return material;
    }

    private static void Colour(ObjectAttributes part, Choice choice, Layer of)
    {
        switch (choice.From)
        {
            case Choice.ByLayer:
                part.ColorSource = ObjectColorSource.ColorFromLayer;
                break;
            case Choice.ByMaterial:
                part.ColorSource = ObjectColorSource.ColorFromMaterial;
                break;
            default:
                (part.ColorSource, part.ObjectColor) = (ObjectColorSource.ColorFromObject, choice.Text is { } text ? ColorTranslator.FromHtml(text) : of.Color);
                break;
        }
    }

    private void LineType(ObjectAttributes part, Choice choice, Layer of)
    {
        if (choice.From == Choice.ByLayer)
        {
            part.LinetypeSource = ObjectLinetypeSource.LinetypeFromLayer;
        }
        else if ((choice.Text is { } name ? LineTypeOf(name) : of.LinetypeIndex) is { } index)
        {
            (part.LinetypeSource, part.LinetypeIndex) = (ObjectLinetypeSource.LinetypeFromObject, index);
        }
    }

    private static void PrintColour(ObjectAttributes part, Choice choice, Layer of, RenderMaterial? material)
    {
        switch (choice.From)
        {
            case Choice.ByLayer:
                part.PlotColorSource = ObjectPlotColorSource.PlotColorFromLayer;
                break;
            case Choice.ByDisplay:
                part.PlotColorSource = ObjectPlotColorSource.PlotColorFromDisplay;
                break;
            case Choice.ByMaterial when part.ColorSource == ObjectColorSource.ColorFromMaterial || material is null:
                // Rhino has no such source for paper. On the screen the part has the colour of its material already.
                part.PlotColorSource = ObjectPlotColorSource.PlotColorFromDisplay;
                break;
            default:
                Color colour = choice.From == Choice.ByMaterial ? material!.ToMaterial(RenderTexture.TextureGeneration.Skip).DiffuseColor
                    : choice.Text is { } text ? ColorTranslator.FromHtml(text) : of.PlotColor;
                (part.PlotColorSource, part.PlotColor) = (ObjectPlotColorSource.PlotColorFromObject, colour);
                break;
        }
    }

    private static void PrintWidth(ObjectAttributes part, Choice choice, Layer of)
    {
        if (choice.From == Choice.ByLayer)
        {
            part.PlotWeightSource = ObjectPlotWeightSource.PlotWeightFromLayer;
            return;
        }
        (part.PlotWeightSource, part.PlotWeight) = (ObjectPlotWeightSource.PlotWeightFromObject, choice.From switch
        {
            Choice.Default => 0,
            Choice.Hairline => Hairline,
            Choice.NoPrint => -1,
            Choice.ByObjectLayer => of.PlotWeight,
            _ => choice.Number ?? 0,
        });
    }

    private void Section(ObjectAttributes part, Choice choice, Layer of)
    {
        switch (choice.From)
        {
            case Choice.ByLayer:
                part.SectionAttributesSource = ObjectSectionAttributesSource.FromLayer;
                break;
            case Choice.ByClippingPlane:
                part.SectionAttributesSource = ObjectSectionAttributesSource.FromSectioner;
                break;
            default:
                if ((choice.Section is { } own ? StyleOf(own) : of.GetCustomSectionStyle()) is { } style)
                {
                    part.SectionAttributesSource = ObjectSectionAttributesSource.FromObject;
                    part.SetCustomSectionStyle(style);
                }
                break;
        }
    }

    private Rhino.DocObjects.SectionStyle StyleOf(SectionLook look)
    {
        static Color Of(string? text) => text is null ? Color.Empty : ColorTranslator.FromHtml(text);
        Rhino.DocObjects.SectionStyle style = new()
        {
            HatchIndex = SpaceShape.Pattern(doc, look.Pattern)?.Index ?? -1,
            HatchScale = look.Scale,
            HatchRotationRadians = RhinoMath.ToRadians(look.Rotation),
            HatchPatternColor = Of(look.Colour),
            BackgroundFillMode = look.Background is null ? SectionBackgroundFillMode.None : SectionBackgroundFillMode.SolidColor,
            BackgroundFillColor = Of(look.Background),
            BoundaryVisible = look.Outline,
            BoundaryColor = Of(look.OutlineColour),
            BoundaryWidthScale = look.OutlineWidth,
        };
        if (look.OutlineLineType is { } name && doc.Linetypes.FindName(name) is { } line)
        {
            style.SetBoundaryLinetype(line);
        }
        return style;
    }
}
