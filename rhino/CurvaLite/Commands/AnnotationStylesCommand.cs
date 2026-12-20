namespace CurvaLite.Commands;

/// <summary>Opens the window with the annotations from blocks styles.</summary>
[System.Runtime.InteropServices.Guid("d1a0c8e2-3f0b-4c57-9a7e-5b1e2f6d7a06")]
public sealed class AnnotationStylesCommand : StylesCommand
{
    private protected override ObjectKind Kind => ObjectKind.Annotation;
}
