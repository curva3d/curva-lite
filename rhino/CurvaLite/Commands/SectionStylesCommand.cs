namespace CurvaLite.Commands;

/// <summary>Opens the window with the styles of section lines.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2fd001")]
public sealed class SectionStylesCommand : DrawingStylesCommand
{
    private protected override StylesOf Of => StylesOf.Section;
}
