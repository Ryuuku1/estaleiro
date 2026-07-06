namespace Estaleiro.Infrastructure.Persistence.Entities;

/// <summary>Background-job lifecycle (§9): queued → running → done | failed.</summary>
public enum JobStatus
{
    /// <summary>Persisted, waiting for the worker.</summary>
    Queued = 0,

    /// <summary>Being executed by the worker.</summary>
    Running = 1,

    /// <summary>Finished successfully.</summary>
    Done = 2,

    /// <summary>Finished with an error (see <see cref="Job.Error"/>).</summary>
    Failed = 3,
}

/// <summary>A durable background job row driven by the in-process worker (FR-8.6, §9).</summary>
public sealed class Job
{
    public Guid Id { get; set; }

    public Guid TenantId { get; set; } = TenantDefaults.DefaultTenantId;

    /// <summary>Handler discriminator, e.g. "export.mspdi".</summary>
    public required string Type { get; set; }

    public JobStatus Status { get; set; }

    /// <summary>Progress percentage 0–100.</summary>
    public int Progress { get; set; }

    /// <summary>JSON payload handed to the handler (jsonb).</summary>
    public string? Payload { get; set; }

    /// <summary>JSON result produced by the handler (jsonb).</summary>
    public string? Result { get; set; }

    public string? Error { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? StartedAt { get; set; }

    public DateTimeOffset? FinishedAt { get; set; }
}
