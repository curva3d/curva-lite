using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>Draws guides, each between two points, or makes one for each straight piece of flat curves.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a58")]
public sealed class GuideCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "Guide";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        Labels labels = new();
        return DrawingPrompts.FromStarts(doc, mode, ObjectKind.Guide, labels.Draw);
    }

    /// <summary>
    /// The settings of a new guide on a construction plane. How far up and down it reaches follows from the levels, so the
    /// core gets no starting values for that.
    /// </summary>
    internal static JsonObject Placed(JsonObject settings, double level, Units units)
    {
        JsonObject placed = ObjectPrompt.OnPlane(settings, level, units);
        placed.Remove("top");
        placed.Remove("bottom");
        return placed;
    }

    /// <summary>Each guide gets the label after the last one, unless the user typed one.</summary>
    private sealed class Labels
    {
        private string? last;

        /// <summary>Draw one from this point. The answer is whether the user may want another one.</summary>
        public bool Draw(ObjectPrompt ask, Point3d start, double level)
        {
            Guid id = Guid.NewGuid();
            DocumentModel model = ask.Model;
            JsonObject settings = Placed(ask.Settings, level, model.Units);
            if (settings["name"]?.GetValue<string>().Trim() is not { Length: > 0 })
            {
                settings["name"] = model.Core.GuideLabel(last);
            }
            LevelList levels = LevelStore.Of(model.Doc).List;
            JsonObject To(Point3d end) =>
                GuideEdits.Add(id, model.Units.Metres(start), model.Units.Metres(end), levels, settings);
            if (ask.Ask("End of guide", start, true, (preview, to, _) => preview.Show(To(to), id)).At is not { } end)
            {
                return false;
            }
            if (ask.Make(To(end)))
            {
                last = settings["name"]!.GetValue<string>();
                // A label that was typed is for this guide; the next one counts on from it.
                ask.Settings["name"] = "";
                ask.Form?.Refresh();
            }
            return true;
        }
    }
}
