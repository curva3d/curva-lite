using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;

namespace CurvaLite.Tests;

/// <summary>A test with columns and beams.</summary>
public abstract class MembersTest : SlabsTest
{
    protected const string ColumnStyle = "Concrete 300 x 300 mm", BeamStyle = "Concrete 250 x 500 mm";

    /// <summary>A column at a point, not turned.</summary>
    private protected Guid Column(double x, double y, string options = "") =>
        Make($"_-Column {options} {Text(x)},{Text(y)} _Enter _Enter", ObjectKind.Column);

    /// <summary>A beam between two points, each written as x,y,z.</summary>
    private protected Guid Beam(string from, string to, string options = "") =>
        Make($"_-Beam {options} {from} {to} _Enter", ObjectKind.Beam);

    private protected static void Change(Guid member, string key, JsonNode? value) =>
        Edit(Edits.Change(Record(member).Kind, [member], key, value));

    /// <summary>Use the window with the styles as the command does, without showing it.</summary>
    private protected static void InWindow(ObjectKind kind, Action<ProfilesDialog, StyleDraft> use) =>
        InWindow(kind, draft => new ProfilesDialog(Doc, draft), use);

    private protected static void InWindow<T>(ObjectKind kind, Func<StyleDraft, T> make, Action<T, StyleDraft> use)
        where T : StylesWindow => OnRhino.Do(() =>
    {
        StyleDraft draft;
        using (PreviewConduit preview = new(Doc))
        {
            draft = new StyleDraft(Models.For(Doc), preview, kind);
            using T dialog = make(draft);
            use(dialog, draft);
        }
        if (draft.Edits.Count > 0)
        {
            Models.For(Doc).EditAsAction("Styles", [.. draft.Edits]);
        }
    });

    private protected static string[] StyleNames(ObjectKind kind) =>
        OnRhino.Get(() => StyleStore.AllOf(Doc, kind).Select(s => s.Name).ToArray());
}
