namespace Estaleiro.Application.Abstractions;

/// <summary>
/// Wall-clock port (§9). Injected wherever "now" matters so domain and application logic stay
/// deterministic and testable; implemented by <c>SystemClock</c> in Infrastructure.
/// </summary>
public interface IClock
{
    /// <summary>Current instant in UTC.</summary>
    DateTimeOffset UtcNow { get; }
}
