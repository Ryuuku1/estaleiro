using Estaleiro.Application.Ports.ProjectFiles;
using MPXJ.Net;
using LinkType = Estaleiro.Domain.Scheduling.LinkType;
using MpxjTask = MPXJ.Net.Task;

namespace Estaleiro.Infrastructure.ProjectFiles;

/// <summary>
/// MPXJ.Net-backed <see cref="IProjectFileWriter"/>: writes the transport model as MSPDI XML
/// (FR-8.1, the always-available free export path — opens natively in MS Project). Writes the
/// §5 house custom-field aliases so the client's MS Project views keep working. Verified by the
/// §10.3 round-trip harness (read → write → re-read must produce zero divergences).
/// </summary>
/// <remarks>
/// Stateless and thread-safe. Same IKVM cold-start note as <see cref="MpxjProjectFileReader"/>.
/// The Aspose .mpp writer (FR-8.2, ⚠ DECIDE pending) will implement the same port.
/// </remarks>
public sealed class MspdiProjectFileWriter : IProjectFileWriter
{
    /// <summary>Availability bounds MPXJ treats as "not set" (org.mpxj LocalDateTimeHelper NA range).</summary>
    private static readonly DateTime AvailabilityStart = new(1984, 1, 1, 0, 0, 0);
    private static readonly DateTime AvailabilityEnd = new(2049, 12, 31, 23, 59, 0);

    /// <inheritdoc />
    public void Write(ProjectFileModel model, string path)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var project = new ProjectFile();
        var minutesPerDay = model.Calendar.MinutesPerDay;
        WriteProperties(project, model, minutesPerDay);
        project.DefaultCalendar = WriteCalendar(project, model.Calendar);
        WriteCustomFieldAliases(project);
        var tasksByUid = WriteTasks(project, model.Tasks, minutesPerDay);
        WriteLinks(project, model.Links, tasksByUid, minutesPerDay);
        WriteResourcesAndAssignments(project, model, tasksByUid);

        new MSPDIWriter().Write(project, path);
    }

    private static void WriteProperties(ProjectFile project, ProjectFileModel model, int minutesPerDay)
    {
        var properties = project.ProjectProperties;
        properties.ProjectTitle = model.Properties.Title;
        properties.StartDate = model.Properties.StartDate;
        properties.FinishDate = model.Properties.FinishDate;
        properties.MinutesPerDay = minutesPerDay;

        var workingDays = model.Calendar.WeekDays.Count(d => d.IsWorking);
        properties.MinutesPerWeek = minutesPerDay * Math.Max(workingDays, 1);

        var firstWorkingDay = model.Calendar.WeekDays.FirstOrDefault(
            d => d.IsWorking && d.WorkingTimes.Count > 0);
        if (firstWorkingDay is not null)
        {
            properties.DefaultStartTime = firstWorkingDay.WorkingTimes[0].Start;
            properties.DefaultEndTime = firstWorkingDay.WorkingTimes[^1].End;
        }
    }

    private static ProjectCalendar WriteCalendar(ProjectFile project, ProjectFileCalendar model)
    {
        var calendar = project.AddDefaultBaseCalendar();
        if (!string.IsNullOrEmpty(model.Name))
        {
            calendar.Name = model.Name;
        }

        foreach (var day in model.WeekDays)
        {
            calendar.SetWorkingDay(day.Day, day.IsWorking);
            var hours = calendar.GetCalendarHours(day.Day);
            hours.Clear();
            foreach (var range in day.WorkingTimes)
            {
                hours.Add(new TimeOnlyRange(range.Start, range.End));
            }
        }

        foreach (var exception in model.Exceptions)
        {
            var calendarException = calendar.AddCalendarException(exception.FromDate, exception.ToDate);
            foreach (var range in exception.WorkingTimes)
            {
                calendarException.Add(new TimeOnlyRange(range.Start, range.End));
            }
        }

        return calendar;
    }

    /// <summary>Registers the §5 house custom-field aliases (written to ExtendedAttributes in MSPDI).</summary>
    private static void WriteCustomFieldAliases(ProjectFile project)
    {
        var customFields = project.CustomFields;
        customFields.GetOrCreate(TaskField.Text1).Alias = "Quantidade";
        customFields.GetOrCreate(TaskField.Text2).Alias = "Unid.";
        customFields.GetOrCreate(TaskField.Text6).Alias = "Art.";
        customFields.GetOrCreate(TaskField.Text7).Alias = "Rendimento Equipa / Dia";
        customFields.GetOrCreate(TaskField.Text14).Alias = "Rendimento Calculado / Dia";
        customFields.GetOrCreate(TaskField.Number1).Alias = "Dur.Calc.";
        customFields.GetOrCreate(TaskField.Number2).Alias = "Rend.Calc.";
        customFields.GetOrCreate(TaskField.Duration1).Alias = "Trabalho em Dias Úteis";
    }

    private static Dictionary<int, MpxjTask> WriteTasks(
        ProjectFile project, IReadOnlyList<ProjectFileTask> tasks, int minutesPerDay)
    {
        var byUid = new Dictionary<int, MpxjTask>(tasks.Count);

        // Rebuild the WBS tree from document order + outline level (§10.2 convention:
        // parent = nearest preceding row with a smaller outline level).
        var stack = new List<(int Level, MpxjTask Task)>();
        foreach (var model in tasks)
        {
            while (stack.Count > 0 && stack[^1].Level >= model.OutlineLevel)
            {
                stack.RemoveAt(stack.Count - 1);
            }

            var task = stack.Count == 0 ? project.AddTask() : stack[^1].Task.AddTask();
            WriteTask(task, model, minutesPerDay);
            if (!byUid.TryAdd(model.Uid, task))
            {
                throw new ArgumentException($"Duplicate task uid {model.Uid} in the model.", nameof(tasks));
            }

            stack.Add((model.OutlineLevel, task));
        }

        return byUid;
    }

    private static void WriteTask(MpxjTask task, ProjectFileTask model, int minutesPerDay)
    {
        task.UniqueID = model.Uid;
        task.ID = model.Id;
        task.Name = model.Name;
        task.OutlineLevel = model.OutlineLevel;
        task.Duration = ToDays(model.DurationWorkingMinutes, minutesPerDay);
        task.Start = model.Start;
        task.Finish = model.Finish;
        task.Milestone = model.IsMilestone;
        if (model.ConstraintType == ProjectFileConstraintType.StartNoEarlierThan)
        {
            task.ConstraintType = MPXJ.Net.ConstraintType.StartNoEarlierThan;
            task.ConstraintDate = model.ConstraintDate;
        }

        if (model.PercentComplete is { } percentComplete)
        {
            task.PercentageComplete = percentComplete;
        }

        WriteCustomFields(task, model.CustomFields, minutesPerDay);
    }

    private static void WriteCustomFields(MpxjTask task, ProjectFileCustomFields fields, int minutesPerDay)
    {
        SetText(task, 1, fields.Quantidade);
        SetText(task, 2, fields.Unidade);
        SetText(task, 6, fields.Artigo);
        SetText(task, 7, fields.RendimentoEquipaDia);
        SetText(task, 14, fields.RendimentoCalculadoDia);
        if (fields.DurCalc is { } durCalc)
        {
            task.SetNumber(1, durCalc);
        }

        if (fields.RendCalc is { } rendCalc)
        {
            task.SetNumber(2, rendCalc);
        }

        if (fields.TrabalhoDiasUteisWm is { } trabalhoWm)
        {
            task.SetDuration(1, ToDays(trabalhoWm, minutesPerDay));
        }
    }

    private static void SetText(MpxjTask task, int index, string? value)
    {
        if (value is not null)
        {
            task.SetText(index, value);
        }
    }

    private static void WriteLinks(
        ProjectFile project,
        IReadOnlyList<ProjectFileLink> links,
        Dictionary<int, MpxjTask> tasksByUid,
        int minutesPerDay)
    {
        foreach (var link in links)
        {
            if (!tasksByUid.TryGetValue(link.PredecessorUid, out var predecessor)
                || !tasksByUid.TryGetValue(link.SuccessorUid, out var successor))
            {
                throw new ArgumentException(
                    $"Link {link.PredecessorUid} → {link.SuccessorUid} references a task uid missing from the model.",
                    nameof(links));
            }

            var builder = new Relation.Builder(project);
            builder.PredecessorTask(predecessor);
            builder.Type(MapLinkType(link.Type));
            builder.Lag(link.LagIsElapsed
                ? Duration.GetInstance(link.LagWorkingMinutes, TimeUnit.ElapsedMinutes)
                : ToDays(link.LagWorkingMinutes, minutesPerDay));
            successor.AddPredecessor(builder);
        }
    }

    private static void WriteResourcesAndAssignments(
        ProjectFile project, ProjectFileModel model, Dictionary<int, MpxjTask> tasksByUid)
    {
        var resourcesByUid = new Dictionary<int, Resource>(model.Resources.Count);
        foreach (var resourceModel in model.Resources)
        {
            var resource = project.AddResource();
            resource.UniqueID = resourceModel.Uid;
            resource.Name = resourceModel.Name;
            resource.Group = resourceModel.Group;
            if (resourceModel.MaxUnits is { } maxUnits)
            {
                // MaxUnits is derived from the availability table in MPXJ 16.
                resource.Availability.Add(new Availability(AvailabilityStart, AvailabilityEnd, maxUnits));
            }

            if (!resourcesByUid.TryAdd(resourceModel.Uid, resource))
            {
                throw new ArgumentException(
                    $"Duplicate resource uid {resourceModel.Uid} in the model.", nameof(model));
            }
        }

        foreach (var assignmentModel in model.Assignments)
        {
            if (!tasksByUid.TryGetValue(assignmentModel.TaskUid, out var task)
                || !resourcesByUid.TryGetValue(assignmentModel.ResourceUid, out var resource))
            {
                throw new ArgumentException(
                    $"Assignment task {assignmentModel.TaskUid} → resource {assignmentModel.ResourceUid} " +
                    "references an entity missing from the model.",
                    nameof(model));
            }

            var assignment = task.AddResourceAssignment(resource);
            assignment.Units = assignmentModel.Units;
        }
    }

    /// <summary>Working minutes → MPXJ days (house display convention: durations and lags shown in 'd').</summary>
    private static Duration ToDays(int workingMinutes, int minutesPerDay)
        => Duration.GetInstance(workingMinutes / (double)minutesPerDay, TimeUnit.Days);

    private static RelationType MapLinkType(LinkType type) => type switch
    {
        LinkType.FinishToStart => RelationType.FinishStart,
        LinkType.StartToStart => RelationType.StartStart,
        LinkType.FinishToFinish => RelationType.FinishFinish,
        LinkType.StartToFinish => RelationType.StartFinish,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown link type."),
    };
}
