namespace CurvaLite.Core;

/// <summary>What the core wrote into an IFC file, and what it left out.</summary>
/// <param name="Storey">The level that the file holds.</param>
/// <param name="Walls">Walls written.</param>
/// <param name="Doors">Doors written.</param>
/// <param name="Windows">Windows written.</param>
/// <param name="LeftOut">What is not in the file, each with the reason.</param>
/// <param name="Message">What to tell the user.</param>
internal sealed record IfcWritten(string Storey, int Walls, int Doors, int Windows, string[] LeftOut, string Message);
