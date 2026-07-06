using System.Text;
using Estaleiro.Application.Ports.ProjectFiles;
using MPXJ.Net;
using LinkType = Estaleiro.Domain.Scheduling.LinkType;
using MpxjTask = MPXJ.Net.Task;

namespace Estaleiro.Infrastructure.ProjectFiles;

/// <summary>
/// MPXJ.Net-backed <see cref="IProjectFileReader"/>: reads .mpp (all versions) and MSPDI .xml
/// via <see cref="UniversalProjectReader"/> into the transport model (FR-2.2). Durations and
/// lags are converted to working minutes using the file's own minutes-per-day (480 on the §5
/// house calendar). Everything populated in the file but not carried by the model is collected
/// into the <see cref="DroppedFieldsReport"/> (NFR-2 — no silent data loss).
/// </summary>
/// <remarks>
/// Stateless and thread-safe. MPXJ.Net is IKVM-based: the first call pays a multi-second JVM
/// cold start — acceptable for Phase 0 (imports run as background jobs, FR-2.2/FR-8.6).
/// </remarks>
public sealed class MpxjProjectFileReader : IProjectFileReader
{
    private static readonly HashSet<string> MappedTaskFields = FieldNames(
        TaskField.UniqueID, TaskField.Id, TaskField.Name, TaskField.OutlineLevel,
        TaskField.Duration, TaskField.DurationUnits, TaskField.Start, TaskField.Finish,
        TaskField.Milestone, TaskField.Summary, TaskField.ConstraintType, TaskField.ConstraintDate,
        TaskField.PercentComplete, TaskField.Predecessors, TaskField.Successors,
        TaskField.UniqueIdPredecessors, TaskField.UniqueIdSuccessors,
        TaskField.Text1, TaskField.Text2, TaskField.Text6, TaskField.Text7, TaskField.Text14,
        TaskField.Number1, TaskField.Number2, TaskField.Duration1, TaskField.Duration1Units);

    private static readonly HashSet<string> MappedResourceFields = FieldNames(
        ResourceField.UniqueId, ResourceField.Id, ResourceField.Name,
        ResourceField.Group, ResourceField.MaxUnits);

    private static readonly HashSet<string> MappedAssignmentFields = FieldNames(
        AssignmentField.UniqueId, AssignmentField.TaskUniqueId,
        AssignmentField.ResourceUniqueId, AssignmentField.AssignmentUnits);

    /// <inheritdoc />
    public ProjectFileModel Read(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var project = new UniversalProjectReader().Read(path)
            ?? throw new InvalidDataException($"'{path}' is not a recognizable project file.");

        var dropped = new List<DroppedField>();
        var properties = new ProjectFileProperties(
            project.ProjectProperties.ProjectTitle,
            project.ProjectProperties.StartDate,
            project.ProjectProperties.FinishDate);

        var calendar = MapCalendar(project.DefaultCalendar
            ?? throw new InvalidDataException($"'{path}' has no default calendar."));

        // Document order = row (ID) order; hierarchy is reconstructed from OutlineLevel.
        var orderedTasks = project.Tasks.OrderBy(t => t.ID ?? int.MaxValue).ToList();
        var tasks = new List<ProjectFileTask>(orderedTasks.Count);
        var links = new List<ProjectFileLink>();
        foreach (var task in orderedTasks)
        {
            tasks.Add(MapTask(task, project.ProjectProperties, dropped));
            foreach (var relation in task.Predecessors)
            {
                links.Add(MapLink(relation, task, project.ProjectProperties));
            }
        }

        var resources = MapResources(project, dropped);
        var assignments = MapAssignments(project, dropped);
        CollectDroppedFields(project, dropped);

        return new ProjectFileModel(
            properties, calendar, tasks, links, resources, assignments,
            new DroppedFieldsReport(dropped));
    }

    private static ProjectFileTask MapTask(
        MpxjTask task, ProjectProperties properties, List<DroppedField> dropped)
    {
        var uid = task.UniqueID ?? throw new InvalidDataException($"Task '{task.Name}' has no UniqueID.");
        var constraintType = ProjectFileConstraintType.Asap;
        DateTime? constraintDate = null;
        switch (task.ConstraintType)
        {
            case null or MPXJ.Net.ConstraintType.AsSoonAsPossible:
                break;
            case MPXJ.Net.ConstraintType.StartNoEarlierThan:
                constraintType = ProjectFileConstraintType.StartNoEarlierThan;
                constraintDate = task.ConstraintDate;
                break;
            default:
                // FR-4.3: constraint kinds outside Asap/SNET are flagged, not silently kept.
                dropped.Add(new DroppedField(
                    $"Task.ConstraintType:{task.ConstraintType}", 1, $"task uid {uid}"));
                break;
        }

        var duration1 = task.GetDuration(1);
        var customFields = new ProjectFileCustomFields(
            Quantidade: RepairText(task.GetText(1)),
            Unidade: RepairText(task.GetText(2)),
            Artigo: RepairText(task.GetText(6)),
            RendimentoEquipaDia: RepairText(task.GetText(7)),
            RendimentoCalculadoDia: RepairText(task.GetText(14)),
            DurCalc: task.GetNumber(1),
            RendCalc: task.GetNumber(2),
            TrabalhoDiasUteisWm: duration1 is null ? null : ToWorkingMinutes(duration1, properties));

        return new ProjectFileTask(
            uid,
            task.ID ?? uid,
            task.OutlineLevel ?? 0,
            RepairText(task.Name) ?? "",
            ToWorkingMinutes(task.Duration, properties),
            task.Milestone,
            task.Summary,
            task.Start,
            task.Finish,
            constraintType,
            constraintDate,
            task.PercentageComplete,
            customFields);
    }

    private static ProjectFileLink MapLink(Relation relation, MpxjTask successor, ProjectProperties properties)
    {
        var predecessorUid = relation.PredecessorTask?.UniqueID
            ?? throw new InvalidDataException($"Task uid {successor.UniqueID} has a link with no predecessor.");
        return new ProjectFileLink(
            predecessorUid,
            successor.UniqueID!.Value,
            MapLinkType(relation.Type),
            ToWorkingMinutes(relation.Lag, properties),
            IsElapsed(relation.Lag?.Units));
    }

    private static List<ProjectFileResource> MapResources(ProjectFile project, List<DroppedField> dropped)
    {
        var resources = new List<ProjectFileResource>();
        var placeholders = 0;
        foreach (var resource in project.Resources)
        {
            // MS Project's implicit "resource 0" row (empty name) is a placeholder, not data.
            if (resource.Null || string.IsNullOrEmpty(resource.Name))
            {
                placeholders++;
                continue;
            }

            resources.Add(new ProjectFileResource(
                resource.UniqueID ?? 0, RepairText(resource.Name) ?? "", RepairText(resource.Group),
                resource.MaxUnits));
        }

        if (placeholders > 0)
        {
            dropped.Add(new DroppedField(
                "Resource.<placeholder>", placeholders, "unnamed placeholder resource rows"));
        }

        return resources;
    }

    private static List<ProjectFileAssignment> MapAssignments(ProjectFile project, List<DroppedField> dropped)
    {
        var assignments = new List<ProjectFileAssignment>();
        var placeholders = 0;
        foreach (var assignment in project.ResourceAssignments)
        {
            // MSPDI keeps "unassigned" placeholder rows with ResourceUID -65535 → null resource.
            if (assignment.Task is null || assignment.Resource is null
                || assignment.Resource.Null || string.IsNullOrEmpty(assignment.Resource.Name))
            {
                placeholders++;
                continue;
            }

            assignments.Add(new ProjectFileAssignment(
                assignment.Task.UniqueID!.Value, assignment.Resource.UniqueID!.Value, assignment.Units));
        }

        if (placeholders > 0)
        {
            dropped.Add(new DroppedField(
                "Assignment.<unassigned placeholder>", placeholders,
                "assignment rows without a real resource (ResourceUID -65535)"));
        }

        return assignments;
    }

    private static ProjectFileCalendar MapCalendar(ProjectCalendar calendar)
    {
        var weekDays = new List<ProjectFileWeekDay>(7);
        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            var hours = calendar.GetCalendarHours(day);
            weekDays.Add(new ProjectFileWeekDay(day, calendar.IsWorkingDay(day), MapRanges(hours)));
        }

        var exceptions = new List<ProjectFileCalendarExceptionRange>();
        foreach (var exception in calendar.CalendarExceptions)
        {
            var from = exception.FromDate ?? default;
            exceptions.Add(new ProjectFileCalendarExceptionRange(
                from, exception.ToDate ?? from, exception.Working, MapRanges(exception)));
        }

        return new ProjectFileCalendar(calendar.Name ?? "", weekDays, exceptions);
    }

    private static List<WorkingTimeRange> MapRanges(ProjectCalendarHours? hours)
    {
        if (hours is null)
        {
            return [];
        }

        var ranges = new List<WorkingTimeRange>(hours.Count);
        foreach (var range in hours)
        {
            if (range.Start is { } start && range.End is { } end)
            {
                ranges.Add(new WorkingTimeRange(start, end));
            }
        }

        return ranges;
    }

    /// <summary>
    /// NFR-2: every field populated somewhere in the file but not mapped into the model becomes a
    /// report entry with its non-empty count and a sample value.
    /// </summary>
    private static void CollectDroppedFields(ProjectFile project, List<DroppedField> dropped)
    {
        Collect("Task", project.Tasks.PopulatedFields, MappedTaskFields, project.Tasks, dropped);
        Collect("Resource", project.Resources.PopulatedFields, MappedResourceFields, project.Resources, dropped);
        Collect(
            "Assignment", project.ResourceAssignments.PopulatedFields, MappedAssignmentFields,
            project.ResourceAssignments, dropped);
    }

    private static void Collect<TEntity, TField>(
        string prefix,
        ISet<TField> populatedFields,
        HashSet<string> mappedFields,
        IEnumerable<TEntity> entities,
        List<DroppedField> dropped)
        where TEntity : AbstractFieldContainer
        where TField : IFieldType
    {
        var entityList = entities.ToList();
        foreach (var field in populatedFields.OrderBy(f => f.ToString(), StringComparer.Ordinal))
        {
            var name = field.ToString();
            if (name is null || mappedFields.Contains(name))
            {
                continue;
            }

            var count = 0;
            string? sample = null;
            foreach (var entity in entityList)
            {
                var value = entity.GetCachedValue(field);
                if (value is null)
                {
                    continue;
                }

                count++;
                sample ??= Truncate(value.ToString());
            }

            if (count > 0)
            {
                dropped.Add(new DroppedField($"{prefix}.{name}", count, sample));
            }
        }
    }

    private static string? Truncate(string? value)
        => value is { Length: > 60 } ? value[..60] : value;

    private static LinkType MapLinkType(RelationType? type) => type switch
    {
        null or RelationType.FinishStart => LinkType.FinishToStart,
        RelationType.StartStart => LinkType.StartToStart,
        RelationType.FinishFinish => LinkType.FinishToFinish,
        RelationType.StartFinish => LinkType.StartToFinish,
        _ => throw new InvalidDataException($"Unknown relation type '{type}'."),
    };

    /// <summary>
    /// Converts an MPXJ duration to working minutes using the file's own time-unit defaults
    /// (MinutesPerDay 480 on the house calendar). Elapsed units convert at calendar time
    /// (1 elapsed day = 1440 minutes) — flagged separately for lags.
    /// </summary>
    private static int ToWorkingMinutes(Duration? duration, ProjectProperties properties)
        => duration is null
            ? 0
            : (int)Math.Round(duration.ConvertUnits(TimeUnit.Minutes, properties).DurationValue);

    private static bool IsElapsed(TimeUnit? unit) => unit
        is TimeUnit.ElapsedMinutes or TimeUnit.ElapsedHours or TimeUnit.ElapsedDays
        or TimeUnit.ElapsedWeeks or TimeUnit.ElapsedMonths or TimeUnit.ElapsedYears
        or TimeUnit.ElapsedPercent;

    private static readonly UTF8Encoding StrictUtf8 = new(
        encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// CP1252 → byte reverse map for the 0x80–0x9F range, where Windows-1252 differs from Latin-1
    /// (e.g. 0x8A decodes to U+0160 'Š'). Needed to reverse MPXJ's CP1252 mojibake byte-for-byte.
    /// </summary>
    private static readonly Dictionary<char, byte> Cp1252HighBytes = new()
    {
        ['€'] = 0x80, ['‚'] = 0x82, ['ƒ'] = 0x83, ['„'] = 0x84,
        ['…'] = 0x85, ['†'] = 0x86, ['‡'] = 0x87, ['ˆ'] = 0x88,
        ['‰'] = 0x89, ['Š'] = 0x8A, ['‹'] = 0x8B, ['Œ'] = 0x8C,
        ['Ž'] = 0x8E, ['‘'] = 0x91, ['’'] = 0x92, ['“'] = 0x93,
        ['”'] = 0x94, ['•'] = 0x95, ['–'] = 0x96, ['—'] = 0x97,
        ['˜'] = 0x98, ['™'] = 0x99, ['š'] = 0x9A, ['›'] = 0x9B,
        ['œ'] = 0x9C, ['ž'] = 0x9E, ['Ÿ'] = 0x9F,
    };

    /// <summary>
    /// Repairs the "UTF-8 bytes read as CP1252/Latin-1" mojibake MPXJ produces for some .mpp text
    /// (e.g. "ÁGUA" arriving as U+00C3 U+DC81…): each source byte became a Latin-1 char (0x80–0xFF),
    /// a CP1252-specific char (0x80–0x9F, some > U+00FF), or a surrogate-escaped char (U+DC80–U+DCFF).
    /// We rebuild the byte sequence and strict-UTF-8 decode it; if that is not valid UTF-8 (i.e. the
    /// string was already correct, as from MSPDI XML) the reconstruction throws or bails and we return
    /// the original, only stripping lone surrogates so the value is always valid UTF-16 for JSON.
    /// </summary>
    internal static string? RepairText(string? value)
        => value is null ? null : SanitizeForJson(RepairCore(value));

    private static string RepairCore(string value)
    {
        if (value.Length == 0 || !value.Any(c => c > 0x7F))
        {
            return value;
        }

        try
        {
            var bytes = new byte[value.Length];
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                if (c <= 0xFF)
                {
                    bytes[i] = (byte)c;
                }
                else if (c is >= (char)0xDC80 and <= (char)0xDCFF)
                {
                    bytes[i] = (byte)(c & 0xFF);
                }
                else if (Cp1252HighBytes.TryGetValue(c, out var cp1252Byte))
                {
                    bytes[i] = cp1252Byte;
                }
                else
                {
                    // A genuine (already-correct) non-Latin char — not the mojibake pattern.
                    return StripLoneSurrogates(value);
                }
            }

            return StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return StripLoneSurrogates(value);
        }
    }

    /// <summary>Replaces any unpaired surrogate or replacement char with '?', guaranteeing valid UTF-16 for JSON.</summary>
    internal static string SanitizeForJson(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value ?? "";
        }

        var builder = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
            {
                builder.Append(c).Append(value[++i]);
            }
            else if (char.IsSurrogate(c) || c == '�')
            {
                builder.Append('?');
            }
            else
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    private static string StripLoneSurrogates(string value)
    {
        if (!value.Any(char.IsSurrogate))
        {
            return value;
        }

        var builder = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
            {
                builder.Append(c).Append(value[++i]);
            }
            else if (!char.IsSurrogate(c))
            {
                builder.Append(c);
            }
            else
            {
                builder.Append('�');
            }
        }

        return builder.ToString();
    }

    private static HashSet<string> FieldNames(params IFieldType[] fields)
        => fields.Select(f => f.ToString() ?? "").ToHashSet(StringComparer.Ordinal);
}
