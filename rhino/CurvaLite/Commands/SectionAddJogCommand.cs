using System.Text.Json.Nodes;
using CurvaLite.Core;

namespace CurvaLite.Commands;

/// <summary>Adds a jog to a section line, at the place of the line nearest to a click.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2fd007")]
public sealed class SectionAddJogCommand : SectionJogCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "SectionAddJog";

    private protected override bool IsAdding => true;

    private protected override JsonObject Make(Guid id, double[] near) => SectionEdits.AddJog(id, near);
}
