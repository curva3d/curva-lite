using CurvaLite.Core;
using WindowStyle = CurvaLite.Core.WindowStyle;

namespace CurvaLite.UI;

/// <summary>What the steps of door and window styles ask.</summary>
internal static class StyleWizardQuestions
{
    public static WizardQuestions Door => new(
        // Sliding doors wait on OPO, so there is one kind.
        [new("One leaf on hinges", s => s, _ => true)],
        [
            Part<DoorStyle>("Frame", s => s.Frame != false, (s, v) => s with { Frame = v ? null : false }),
            Part<DoorStyle>("Stop", s => s.StopWidth > 0, (s, v) => s with { StopWidth = v ? 0.02 : 0 }),
            Part<DoorStyle>("Handle", s => s.Handle, (s, v) => s with { Handle = v }),
        ],
        [
            Size<DoorStyle>("Width", s => s.Sizes[0].Width, (s, v) => s with { Sizes = [s.Sizes[0] with { Width = v }, .. s.Sizes[1..]] }),
            Size<DoorStyle>("Height", s => s.Sizes[0].Height, (s, v) => s with { Sizes = [s.Sizes[0] with { Height = v }, .. s.Sizes[1..]] }),
            Size<DoorStyle>("Frame width", s => s.FrameWidth, (s, v) => s with { FrameWidth = v }, s => s.Frame != false),
            Size<DoorStyle>("Frame depth", s => s.FrameDepth ?? 0.1, (s, v) => s with { FrameDepth = v }, s => s.Frame != false && s.FrameDepth is not null),
            Size<DoorStyle>("Stop width", s => s.StopWidth, (s, v) => s with { StopWidth = v }, s => s.StopWidth > 0),
            Size<DoorStyle>("Leaf thickness", s => s.LeafThickness, (s, v) => s with { LeafThickness = v }),
        ]);

    public static WizardQuestions Window => new(
        [
            Leaves("One leaf, hinged at the side", "side_start"),
            Leaves("Two leaves, hinged at the sides", "side_start", "side_end"),
            Leaves("Fixed pane", "fixed"),
            Leaves("Hopper: hinged at the bottom", "tilt"),
            Leaves("Awning: hinged at the top", "awning"),
            Leaves("Sliding, beside a fixed pane", "sliding_start", "fixed"),
        ],
        [
            Part<WindowStyle>("Frame", s => s.Frame != false, (s, v) => s with { Frame = v ? null : false }),
            Part<WindowStyle>("Glass", s => s.Glass != false, (s, v) => s with { Glass = v ? null : false }),
            Part<WindowStyle>("Glass frame", s => s.GlassFrame != false, (s, v) => s with { GlassFrame = v ? null : false }),
            Part<WindowStyle>("Handle", s => s.Handle, (s, v) => s with { Handle = v }),
            Part<WindowStyle>("Interior sill", s => s.InteriorSill, (s, v) => s with { InteriorSill = v }),
            Part<WindowStyle>("Exterior sill", s => s.ExteriorSill, (s, v) => s with { ExteriorSill = v }),
        ],
        [
            Size<WindowStyle>("Width", s => s.Width, (s, v) => s with { Width = v }),
            Size<WindowStyle>("Height", s => s.Height, (s, v) => s with { Height = v }),
            Size<WindowStyle>("Frame width", s => s.FrameWidth, (s, v) => s with { FrameWidth = v }, s => s.Frame != false),
            Size<WindowStyle>("Frame depth", s => s.FrameDepth, (s, v) => s with { FrameDepth = v }, s => s.Frame != false && s.FrameFollows != true),
            Size<WindowStyle>("Sash width", s => s.LeafWidth, (s, v) => s with { LeafWidth = v }, s => s.Leaves.Any(l => l != "fixed")),
            Size<WindowStyle>("Glass thickness", s => s.GlassThickness, (s, v) => s with { GlassThickness = v }, s => s.Glass != false),
        ]);

    private static WizardKind Leaves(string name, params string[] leaves) =>
        new(name, s => ((WindowStyle)s) with { Leaves = leaves }, s => ((WindowStyle)s).Leaves.SequenceEqual(leaves));

    private static WizardPart Part<T>(string name, Func<T, bool> has, Func<T, bool, T> with)
        where T : IStyle => new(name, s => has((T)s), (s, v) => with((T)s, v));

    private static WizardSize Size<T>(string name, Func<T, double> read, Func<T, double, T> write, Func<T, bool>? applies = null)
        where T : IStyle => new(name, s => read((T)s), (s, v) => write((T)s, v), s => applies?.Invoke((T)s) != false);
}
