using Rhino;
using Rhino.Commands;

namespace CurvaLite;

/// <summary>
/// Rhino closes the undo record of a change that was made without a command, such as in a panel, before
/// Curva Lite can add to it. What Curva Lite changes then has a record of its own. This undoes and redoes
/// the two together, so that the user sees one step.
/// </summary>
internal static class UndoChain
{
    /// <summary>Records that are undone or redone together with the next one.</summary>
    private static readonly HashSet<(uint Doc, uint Record)> Linked = [];

    private static (RhinoDoc Doc, string Command)? next;
    private static bool isFollowing;

    /// <summary>Whether Rhino is between the two halves of an undo or a redo that was chained.</summary>
    public static bool IsBusy => next is not null || isFollowing;

    /// <summary>This record belongs to the one before it.</summary>
    public static void Link(RhinoDoc doc, uint record) => Linked.Add((doc.RuntimeSerialNumber, record));

    public static void Forget(RhinoDoc doc) => Linked.RemoveWhere(l => l.Doc == doc.RuntimeSerialNumber);

    /// <summary>Note that Rhino starts to undo or redo a record.</summary>
    public static void Note(RhinoDoc doc, UndoRedoEventArgs e)
    {
        if (isFollowing)
        {
            // Rhino redoes with the record of the undo command, and the other way round.
            Link(doc, doc.CurrentUndoRecordSerialNumber);
        }
        if (Linked.Contains((doc.RuntimeSerialNumber, e.UndoSerialNumber)))
        {
            next = (doc, e.IsBeginUndo ? "_Undo" : "_Redo");
        }
    }

    /// <summary>When Rhino is idle: do the other half.</summary>
    public static void Continue()
    {
        if (next is not { } step)
        {
            return;
        }
        (next, isFollowing) = (null, true);
        try
        {
            RhinoApp.RunScript(step.Doc.RuntimeSerialNumber, step.Command, false);
        }
        finally
        {
            isFollowing = false;
        }
    }
}