using System.Text.Json.Nodes;
using CurvaLite.Core;

namespace CurvaLite.Commands;

/// <summary>Takes away the jog of a section line that is nearest to a click.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2fd008")]
public sealed class SectionRemoveJogCommand : SectionJogCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SectionRemoveJog";

    private protected override bool IsAdding => false;

    private protected override JsonObject Make(Guid id, double[] near) => SectionEdits.RemoveJog(id, near);
}
