using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Special;
using Grasshopper.Kernel.Types;

namespace CurvaLite.Gh;

/// <summary>Reads a Grasshopper file: its inputs, its geometry and its numbers. Only used after <see cref="GhLoader.Ensure"/>.</summary>
internal static class GhReader
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void StartHeadless(object? plugIn)
    {
        if (plugIn is Grasshopper.Plugin.GH_RhinoScriptInterface gh && !gh.IsEditorLoaded())
        {
            gh.RunHeadless();
        }
    }

    /// <summary>
    /// Open a file's bytes as a document. It does not go through <c>GH_DocumentIO.Open</c>, which shows a window for a file that
    /// it cannot read.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static GH_Document Open(byte[] bytes)
    {
        try
        {
            GH_IO.Serialization.GH_Archive archive = new();
            GH_Document document = new();
            if (!Deserialize(archive, bytes) || !archive.ExtractObject(document, "Definition"))
            {
                throw new GhException("This file can't be read as a Grasshopper definition.");
            }
            return document;
        }
        catch (Exception e) when (e is not GhException)
        {
            // Grasshopper throws all kinds of exceptions at a file that is not one of its own.
            throw new GhException("This file can't be read as a Grasshopper definition.");
        }
    }
    private static bool Deserialize(GH_IO.Serialization.GH_Archive archive, byte[] bytes) =>
        bytes is [(byte)'<', ..] ? archive.Deserialize_Xml(System.Text.Encoding.UTF8.GetString(bytes)) : archive.Deserialize_Binary(bytes);

    /// <summary>The name of a parameter, which is the one that the user gave it, or else its own.</summary>
    internal static string NameOf(IGH_DocumentObject item) => string.IsNullOrWhiteSpace(item.NickName) ? item.Name : item.NickName;

    /// <summary>One parameter of the file that the style uses: an input, a piece of geometry or a number.</summary>
    internal sealed record Found(string Name, IGH_DocumentObject Item, GhInput? Input, bool IsGeometry, bool IsNumber)
    {
        public bool IsPoint => Item is Param_Point;

        public bool IsCurve => Input is null && !IsGeometry && !IsNumber && !IsPoint;
    }

    /// <summary>
    /// The inputs and outputs of a document, top to bottom and left to right. Names that repeat get a number. The reader and the
    /// runner both use this list, so that they mean the same parameter by a name.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static List<Found> Parameters(GH_Document document)
    {
        List<Found> found = [];
        string Free(IGH_DocumentObject item)
        {
            string name = NameOf(item), free = name;
            for (int n = 2; found.Any(f => f.Name == free); n++)
            {
                free = $"{name} {n}";
            }
            return free;
        }
        foreach (IGH_DocumentObject item in document.Objects.OrderBy(o => o.Attributes.Pivot.Y).ThenBy(o => o.Attributes.Pivot.X))
        {
            if (Input(item) is { } input)
            {
                string name = Free(item);
                found.Add(new Found(name, item, input with { Name = name }, false, false));
            }
            else if (item is Param_Curve { Sources.Count: 0 } or Param_Point { Sources.Count: 0 })
            {
                found.Add(new Found(Free(item), item, null, false, false));
            }
            else if (item is IGH_Param { Sources.Count: > 0, Recipients.Count: 0 } output && (IsGeometry(output) || output is Param_Number or Param_Integer))
            {
                found.Add(new Found(Free(item), item, null, IsGeometry(output), !IsGeometry(output)));
            }
        }
        return found;
    }

    /// <summary>What the file has as inputs, geometry and numbers.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static GhStyle Read(string fileName, byte[] bytes)
    {
        GH_Document document = Open(bytes);
        try
        {
            List<Found> all = Parameters(document);
            // A group of the file with a name sorts the parameters that are in it.
            Dictionary<Guid, string> groups = [];
            foreach (GH_Group group in document.Objects.OfType<GH_Group>().Where(g => !string.IsNullOrWhiteSpace(g.NickName) && g.NickName != "Group"))
            {
                foreach (Guid member in group.ObjectIDs)
                {
                    groups.TryAdd(member, group.NickName);
                }
            }
            string? GroupOf(Found f) => groups.GetValueOrDefault(f.Item.InstanceGuid);
            GhInput[] inputs = [.. all.Where(f => f.Input is not null).Select(f => f.Input! with { Group = GroupOf(f) })];
            GhPiece[] pieces = [.. all.Where(f => f.IsGeometry).Select(f => new GhPiece(f.Name, true, true, true))];
            GhOutput[] outputs = [.. all.Where(f => f.IsNumber).Select(f => new GhOutput(f.Name, false) { Group = GroupOf(f) })];
            string[] curves = [.. all.Where(f => f.IsCurve).Select(f => f.Name)];
            string[] points = [.. all.Where(f => f.IsPoint).Select(f => f.Name)];
            if (inputs.Length + curves.Length == 0 || pieces.Length + outputs.Length == 0)
            {
                throw new GhException("The definition needs at least one input and one output.");
            }
            return new GhStyle(fileName, Convert.ToBase64String(bytes), pieces, inputs, outputs) { Curves = curves, Points = points };
        }
        finally
        {
            (document as IDisposable)?.Dispose();
        }
    }
    private static bool IsGeometry(IGH_Param p) => p is Param_Brep or Param_Mesh or Param_Curve or Param_Surface or Param_Geometry or Param_Extrusion;

    /// <summary>An input is a starting component: a slider, a toggle, or a number or an integer with nothing in front of it.</summary>
    private static GhInput? Input(IGH_DocumentObject item)
    {
        const string Definition = "style";
        switch (item)
        {
            case GH_NumberSlider slider:
                return new GhInput("", "slider", Definition, JsonValue.Create((double)slider.Slider.Value)!)
                {
                    Min = (double)slider.Slider.Minimum,
                    Max = (double)slider.Slider.Maximum,
                };
            case GH_ValueList list when list.ListItems.Count > 0:
                return new GhInput("", "list", Definition, JsonValue.Create((double)Math.Max(0, list.ListItems.FindIndex(i => i.Selected)))!)
                {
                    Min = 0,
                    Max = list.ListItems.Count - 1,
                    Items = [.. list.ListItems.Select(i => i.Name)],
                };
            case GH_BooleanToggle toggle:
                return new GhInput("", "toggle", Definition, JsonValue.Create(toggle.Value)!);
            case Param_Number { Sources.Count: 0, Recipients.Count: > 0 } number:
                return new GhInput("", "number", Definition, JsonValue.Create(number.PersistentData.AllData(true).OfType<GH_Number>().Select(n => n.Value).FirstOrDefault())!);
            case Param_Integer { Sources.Count: 0, Recipients.Count: > 0 } whole:
                return new GhInput("", "integer", Definition, JsonValue.Create((double)whole.PersistentData.AllData(true).OfType<GH_Integer>().Select(n => n.Value).FirstOrDefault())!);
            default:
                return null;
        }
    }

}
