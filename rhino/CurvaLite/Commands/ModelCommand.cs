using Rhino;
using Rhino.Commands;

namespace CurvaLite.Commands;

/// <summary>What every command of Curva Lite is made from. It does nothing in a file that this version cannot read, and says why.</summary>
public abstract class ModelCommand : Command
{
    /// <summary>Whether it needs nothing from the file, such as a command that shows the help.</summary>
    protected virtual bool WorksInAnyFile => false;

    /// <summary>Do what the command is for.</summary>
    /// <param name="doc">The document.</param>
    /// <param name="mode">How the command runs.</param>
    /// <returns>What Rhino must know of how it ended.</returns>
    protected abstract Result Run(RhinoDoc doc, RunMode mode);

    /// <inheritdoc/>
    protected sealed override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        if (!WorksInAnyFile && Models.Refusal(doc) is { } why)
        {
            RhinoApp.WriteLine(why);
            return Result.Failure;
        }
        return Run(doc, mode);
    }
}
