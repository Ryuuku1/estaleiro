namespace Estaleiro.Application.Ports.ProjectFiles;

/// <summary>
/// Library-neutral transport model for a project file (FR-2.2 / FR-8.1). This is the single
/// contract crossed by <see cref="IProjectFileReader"/> and <see cref="IProjectFileWriter"/> —
/// no MPXJ (or Aspose) types ever leak past it. Durations and lags are working minutes on the
/// house wm axis (1 day = 480 wm, §10.2); timestamps stay as stored in the file and must be
/// compared via <c>WorkCalendar.DateTimeToWm</c> (17:00 of day N ≡ 08:00 of day N+1).
/// </summary>
public sealed record ProjectFileModel(
    ProjectFileProperties Properties,
    ProjectFileCalendar Calendar,
    IReadOnlyList<ProjectFileTask> Tasks,
    IReadOnlyList<ProjectFileLink> Links,
    IReadOnlyList<ProjectFileResource> Resources,
    IReadOnlyList<ProjectFileAssignment> Assignments,
    DroppedFieldsReport DroppedFields)
{
    /// <summary>Creates a model with an empty dropped-fields report (typical for export models).</summary>
    public ProjectFileModel(
        ProjectFileProperties properties,
        ProjectFileCalendar calendar,
        IReadOnlyList<ProjectFileTask> tasks,
        IReadOnlyList<ProjectFileLink> links,
        IReadOnlyList<ProjectFileResource> resources,
        IReadOnlyList<ProjectFileAssignment> assignments)
        : this(properties, calendar, tasks, links, resources, assignments, DroppedFieldsReport.Empty)
    {
    }
}

/// <summary>Project-header properties.</summary>
public sealed record ProjectFileProperties(string? Title, DateTime? StartDate, DateTime? FinishDate);
