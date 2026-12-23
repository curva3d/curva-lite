using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.Json.Nodes;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Special;
using Grasshopper.Kernel.Types;
using Rhino;
using Rhino.Geometry;

namespace CurvaLite.Gh;

/// <summary>What one run of a definition made. The geometry is in the document's unit, around the origin of the file.</summary>
internal sealed record GhResult(Dictionary<string, GeometryBase[]> Pieces, Dictionary<string, double> Numbers)
{
    /// <summary>How many of the unit of the document were in a metre for this run.</summary>
    public double Scale { get; init; } = 1;

    /// <summary>Copies of the geometry of these pieces, so that the cached one is never put in a document.</summary>
    public IEnumerable<(string Name, GeometryBase Geometry)> Copies(IEnumerable<string> names) =>
        names.Where(Pieces.ContainsKey).SelectMany(n => Pieces[n].Select(g => (n, g.Duplicate())));
}

/// <summary>
/// Runs definitions. A definition runs once for each key (the file with its values), and the result is kept, so that a hundred equal
/// columns run it once. A run that fails or takes too long stops; Esc stops it too.
/// </summary>
internal static class GhRunner
{
    /// <summary>The longest that a definition may run, in seconds.</summary>
    internal static int Seconds { get; set; } = 60;

    private const int Most = 300;

    private static readonly Dictionary<string, GhResult> Kept = [];

    [DllImport("user32.dll"), SupportedOSPlatform("windows")]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll"), SupportedOSPlatform("windows")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll"), SupportedOSPlatform("windows")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

    /// <summary>Whether the window in front belongs to Rhino: a key pressed in another program is not for us.</summary>
    [SupportedOSPlatform("windows")]
    internal static bool RhinoIsInFront()
    {
        IntPtr front = GetForegroundWindow();
        return front != IntPtr.Zero && GetWindowThreadProcessId(front, out uint process) != 0 && process == (uint)Environment.ProcessId;
    }

    /// <summary>Whether Esc is down. Rhino cannot tell while this thread is busy solving, so the key itself is asked.</summary>
    private static bool EscapePressed() =>
        OperatingSystem.IsWindows() ? (GetAsyncKeyState(0x1B) & 0x8000) != 0 && RhinoIsInFront() : GH_Document.IsEscapeKeyDown();

    /// <summary>How many times a definition really ran, for tests.</summary>
    internal static int Runs { get; private set; }

    /// <summary>What was made for this key, or null.</summary>
    public static GhResult? Known(string key) => Kept.GetValueOrDefault(key);

    /// <summary>Forget everything that was kept, for tests.</summary>
    internal static void Reset()
    {
        Kept.Clear();
        Runs = 0;
    }

    /// <exception cref="GhException">The definition could not be run. The message says why.</exception>
    public static GhResult Run(string key, GhStyle style, IReadOnlyDictionary<string, JsonNode> values, IReadOnlyDictionary<string, Point3d[]>? curves = null, double scale = 1)
    {
        // The same key in a document of another unit gives the definition other numbers.
        if (Kept.TryGetValue(key, out GhResult? known) && known.Scale == scale)
        {
            return known;
        }
        if (!GhTrust.IsTrusted(style))
        {
            throw new GhException("This definition has not been allowed to run.");
        }
        GhLoader.Ensure();
        GhResult made = Solve(style, values, curves) with { Scale = scale };
        Runs++;
        if (Kept.Count >= Most)
        {
            Kept.Clear();
        }
        return Kept[key] = made;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static GhResult Solve(GhStyle style, IReadOnlyDictionary<string, JsonNode> values, IReadOnlyDictionary<string, Point3d[]>? curves)
    {
        GH_Document document = GhReader.Open(style.Bytes());
        try
        {
            Dictionary<string, IGH_DocumentObject> byName = GhReader.Parameters(document).ToDictionary(f => f.Name, f => f.Item);
            foreach ((string name, JsonNode value) in values)
            {
                if (byName.TryGetValue(name, out IGH_DocumentObject? item))
                {
                    Set(item, value);
                }
            }
            foreach ((string name, Point3d[] points) in curves ?? new Dictionary<string, Point3d[]>())
            {
                if (byName.TryGetValue(name, out IGH_DocumentObject? item) && item is Param_Curve curve)
                {
                    curve.PersistentData.Clear();
                    curve.PersistentData.Append(new GH_Curve(new PolylineCurve(points)));
                }
            }
            document.Enabled = true;
            Solve(document);
            ThrowFirstError(document);
            Dictionary<string, GeometryBase[]> pieces = [];
            Dictionary<string, double> numbers = [];
            foreach (GhPiece piece in style.Pieces)
            {
                if (byName.TryGetValue(piece.Name, out IGH_DocumentObject? item) && item is IGH_Param output)
                {
                    pieces[piece.Name] = [.. output.VolatileData.AllData(true).Select(d => Geometry(d.ScriptVariable())).OfType<GeometryBase>()];
                }
            }
            foreach (GhOutput output in style.Outputs)
            {
                if (byName.TryGetValue(output.Name, out IGH_DocumentObject? item) && item is IGH_Param param)
                {
                    numbers[output.Name] = param.VolatileData.AllData(true).Select(d => d.ScriptVariable()).OfType<IConvertible>().Select(Convert.ToDouble).FirstOrDefault();
                }
            }
            if (pieces.Count > 0 && pieces.Values.All(p => p.Length == 0))
            {
                throw new GhException("The definition gave no solid, so the shape stays as it was.");
            }
            MoveToInsertPoint(style, byName, pieces);
            return new GhResult(pieces, numbers);
        }
        finally
        {
            (document as IDisposable)?.Dispose();
        }
    }

    /// <summary>The point of the insert point input is where an object is put, so it goes to the origin with all that was made.</summary>
    private static void MoveToInsertPoint(GhStyle style, Dictionary<string, IGH_DocumentObject> byName, Dictionary<string, GeometryBase[]> pieces)
    {
        if (style.InsertPoint is not { } name || !byName.TryGetValue(name, out IGH_DocumentObject? item) || item is not Param_Point input)
        {
            return;
        }
        if (input.VolatileData.AllData(true).Select(d => d.ScriptVariable()).OfType<Point3d>().ToArray() is not [Point3d at, ..])
        {
            throw new GhException($"The insert point “{name}” of the definition has no point.");
        }
        foreach (string piece in pieces.Keys.ToArray())
        {
            pieces[piece] = [.. pieces[piece].Select(g => Moved(g, Point3d.Origin - at))];
        }
    }

    private static GeometryBase Moved(GeometryBase geometry, Vector3d by)
    {
        GeometryBase copy = geometry.Duplicate();
        copy.Translate(by);
        return copy;
    }

    private static void Set(IGH_DocumentObject item, JsonNode value)
    {
        switch (item)
        {
            case GH_NumberSlider slider:
                slider.SetSliderValue((decimal)value.GetValue<double>());
                break;
            case GH_ValueList list:
                list.SelectItem((int)Math.Round(value.GetValue<double>()));
                break;
            case GH_BooleanToggle toggle:
                toggle.Value = value.GetValue<bool>();
                break;
            case Param_Number number:
                number.PersistentData.Clear();
                number.PersistentData.Append(new GH_Number(value.GetValue<double>()));
                break;
            case Param_Integer whole:
                whole.PersistentData.Clear();
                whole.PersistentData.Append(new GH_Integer((int)Math.Round(value.GetValue<double>())));
                break;
        }
    }

    /// <summary>Solve on this thread. A second thread watches the clock and Esc, and asks Grasshopper to stop.</summary>
    private static void Solve(GH_Document document)
    {
        using CancellationTokenSource done = new();
        Stopwatch clock = Stopwatch.StartNew();
        Task watch = Task.Run(() =>
        {
            while (!done.Token.WaitHandle.WaitOne(100))
            {
                if (clock.Elapsed.TotalSeconds > Seconds || EscapePressed())
                {
                    document.RequestAbortSolution();
                    return;
                }
            }
        });
        try
        {
            document.NewSolution(true, GH_SolutionMode.Silent);
        }
        finally
        {
            done.Cancel();
            watch.Wait();
        }
        if (clock.Elapsed.TotalSeconds > Seconds)
        {
            throw new GhException($"The definition took longer than {Seconds} seconds, so it was stopped. The shape stays as it was.");
        }
        if (EscapePressed())
        {
            throw new GhException("The definition was stopped. The shape stays as it was.");
        }
    }

    private static void ThrowFirstError(GH_Document document)
    {
        foreach (IGH_ActiveObject item in document.Objects.OfType<IGH_ActiveObject>())
        {
            if (item.RuntimeMessageLevel == GH_RuntimeMessageLevel.Error)
            {
                string why = item.RuntimeMessages(GH_RuntimeMessageLevel.Error).FirstOrDefault() ?? "an error";
                throw new GhException($"The definition failed at “{item.NickName}”: {why}. The shape stays as it was.");
            }
        }
    }

    /// <summary>Geometry that goes into a block: solids, meshes and curves.</summary>
    private static GeometryBase? Geometry(object? value) => value switch
    {
        Brep or Mesh or Curve => ((GeometryBase)value).Duplicate(),
        Extrusion e => e.ToBrep(),
        Surface s => s.ToBrep(),
        SubD d => d.ToBrep(),
        _ => null,
    };
}
