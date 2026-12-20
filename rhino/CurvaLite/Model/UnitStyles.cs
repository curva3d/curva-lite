using CurvaLite.Core;
using Rhino;
using Rhino.UI;

namespace CurvaLite;

/// <summary>
/// What happens to the styles when the unit of the file changes. The core keeps every size in metres, so the styles keep their real
/// sizes by themselves. The user is asked once whether to scale the styles with the unit: "Yes" leaves them so; "No" keeps their
/// numbers, so that every length is the same number in the new unit. A script cannot be asked: <c>-StylesScale</c> does it.
/// </summary>
internal static class UnitStyles
{
    /// <summary>What the user answers, for tests. True is "scale the styles with the unit".</summary>
    internal static Func<RhinoDoc, double, bool>? Answer { get; set; }

    /// <summary>The factor that keeps the numbers of the styles when the unit changed from one that had <paramref name="was"/> in a metre.</summary>
    public static double KeepingNumbers(DocumentModel model, double was) => was / model.Units.Scale;

    /// <summary>Ask, and do what the user chose.</summary>
    /// <param name="model">The document, whose unit has changed.</param>
    /// <param name="was">How many of the old unit were in a metre.</param>
    public static void Follow(DocumentModel model, double was)
    {
        double factor = KeepingNumbers(model, was);
        if (Math.Abs(factor - 1) < 1e-9)
        {
            return;
        }
        if (!Scale(model.Doc, factor))
        {
            return;
        }
        try
        {
            model.EditAsAction("Styles keep their numbers", Edits.ScaleStyles(factor));
            model.Doc.Views.Redraw();
            RhinoApp.WriteLine("The styles keep their numbers: their sizes changed with the new unit.");
        }
        catch (CoreException e)
        {
            RhinoApp.WriteLine($"The styles keep their real sizes. {e.Message}");
        }
    }

    /// <summary>Whether the styles are to keep their numbers, not their real sizes.</summary>
    private static bool Scale(RhinoDoc doc, double factor)
    {
        if (Answer is not null)
        {
            return !Answer(doc, factor);
        }
        // The test runs of Curva Lite have nobody to answer.
        if (Rhino.Commands.Command.InScriptRunnerCommand() || Environment.GetEnvironmentVariable("CURVALITE_TEST_FOLDER") is not null)
        {
            RhinoApp.WriteLine("The unit changed. The styles keep their real sizes. To keep their numbers instead, run -StylesScale.");
            return false;
        }
        ShowMessageResult result = Dialogs.ShowMessage(
            "The unit of the file changed. Scale the styles and profiles with the new unit, so that they keep their real sizes?\n\nYes: they keep their real sizes.\nNo: they keep their numbers.",
            "Curva Lite", ShowMessageButton.YesNo, ShowMessageIcon.Question);
        return result == ShowMessageResult.No;
    }
}
