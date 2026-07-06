namespace Estaleiro.Application.Ports.ProjectFiles;

/// <summary>
/// A work resource (§5: zero-cost crews; <paramref name="Group"/> = MO/EQ/MAT;
/// <paramref name="MaxUnits"/> in percent — 600 = six crews).
/// </summary>
public sealed record ProjectFileResource(int Uid, string Name, string? Group, double? MaxUnits);

/// <summary>A task↔resource assignment; <paramref name="Units"/> in percent (200 = two crews).</summary>
public sealed record ProjectFileAssignment(int TaskUid, int ResourceUid, double? Units);
