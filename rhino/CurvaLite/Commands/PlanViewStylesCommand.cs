namespace CurvaLite.Commands;

/// <summary>Opens the window with the styles of plan drawings.</summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2fd003")]
public sealed class PlanViewStylesCommand : DrawingStylesCommand
{
    private protected override StylesOf Of => StylesOf.Plan;
}
