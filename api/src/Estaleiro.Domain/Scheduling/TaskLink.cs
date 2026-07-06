namespace Estaleiro.Domain.Scheduling;

/// <summary>
/// A predecessor dependency on the working-minute axis. Lag is in working minutes
/// (1 day lag = 480 wm on the house calendar); negative lags (leads) are allowed.
/// </summary>
public readonly record struct TaskLink(int PredecessorId, LinkType Type, int LagWm);
