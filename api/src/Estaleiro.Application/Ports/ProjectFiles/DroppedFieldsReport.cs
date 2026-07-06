namespace Estaleiro.Application.Ports.ProjectFiles;

/// <summary>
/// One field encountered in a project file but not carried by <see cref="ProjectFileModel"/>:
/// qualified name (e.g. "Task.WBS"), how many entities had a value, and a sample value.
/// </summary>
public sealed record DroppedField(string FieldName, int Count, string? Sample);

/// <summary>
/// NFR-2 (no silent data loss): everything a reader encountered but did not map, so imports can
/// surface an honest "what was dropped" report to the user.
/// </summary>
public sealed record DroppedFieldsReport(IReadOnlyList<DroppedField> Fields)
{
    /// <summary>Nothing dropped.</summary>
    public static DroppedFieldsReport Empty { get; } = new([]);
}
