using Estaleiro.Application.Abstractions;

namespace Estaleiro.Infrastructure.Time;

/// <summary>Production <see cref="IClock"/>: the machine clock in UTC.</summary>
public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
