namespace CurvaLite.Commands;

/// <summary>Places annotations from blocks.</summary>
[System.Runtime.InteropServices.Guid("d1a0c8e2-3f0b-4c57-9a7e-5b1e2f6d7a05")]
public sealed class AnnotationCommand : PlaceBlocksCommand
{
    private protected override ObjectKind Kind => ObjectKind.Annotation;
}
