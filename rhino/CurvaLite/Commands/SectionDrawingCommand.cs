using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>Makes a flat drawing of what a section line sees.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a0a")]
public sealed class SectionDrawingCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "SectionDrawing";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        DrawingOptions options = new(doc, StylesOf.SectionView);
        if (!options.AskWindow(mode == RunMode.Interactive))
        {
            return Result.Cancel;
        }
        return Choose(doc, options) is { } line ? DrawingPrompts.Finish(doc, DrawingEdits.NewSection(line, options.Settings())) : Result.Cancel;
    });

    /// <summary>Let the user pick a section line, or type its reference when it is out of sight.</summary>
    private static Guid? Choose(RhinoDoc doc, DrawingOptions options)
    {
        Tracked[] all = [.. Models.For(doc).Objects.Values.Where(o => o.Kind == ObjectKind.Section)];
        if (all.Length == 0)
        {
            RhinoApp.WriteLine("There is no section line in this model. SectionLine draws one.");
            return null;
        }
        while (true)
        {
            using GetObject get = new() { GeometryFilter = ObjectType.InstanceReference, SubObjectSelect = false };
            get.SetCommandPrompt("Section line, or its reference");
            get.SetCustomGeometryFilter((item, _, _) => ObjectRecord.Read(item)?.Kind == ObjectKind.Section);
            get.AcceptString(true);
            get.AddOption("Options");
            switch (get.Get())
            {
                case GetResult.Object:
                    return get.Object(0).ObjectId;
                case GetResult.String:
                    string typed = get.StringResult().Trim();
                    Tracked? found = Array.Find(all, o => typed.Equals(
                        o.Record.Settings()["reference"]?.GetValue<string>().Trim(), StringComparison.OrdinalIgnoreCase));
                    if (found is not null)
                    {
                        return found.Record.Id;
                    }
                    RhinoApp.WriteLine($"There is no section line “{typed}”.");
                    break;
                case GetResult.Option:
                    options.Ask();
                    break;
                default:
                    return null;
            }
        }
    }
}
