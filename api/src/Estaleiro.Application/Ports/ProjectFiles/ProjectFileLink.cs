using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Application.Ports.ProjectFiles;

/// <summary>
/// A dependency between two tasks, referenced by task <c>Uid</c>. Lag is in working minutes
/// (1 day = 480 wm; negative = lead); <paramref name="LagIsElapsed"/> marks elapsed lags
/// (calendar time, "edays" — unused by the house style §5 but preserved on import).
/// </summary>
public sealed record ProjectFileLink(
    int PredecessorUid,
    int SuccessorUid,
    LinkType Type,
    int LagWorkingMinutes,
    bool LagIsElapsed);
