namespace Estaleiro.Infrastructure.Jobs.Handlers;

/// <summary>Payload for the <c>import.project-file</c> job: a file already staged in storage.</summary>
public sealed record ImportProjectFilePayload(Guid TenderId, string Bucket, string Path, string FileName);

/// <summary>Payload for the <c>import.boq</c> job: an Excel BOQ staged in storage + its column mapping.</summary>
public sealed record ImportBoqPayload(
    Guid TenderId, string Bucket, string Path, string FileName, BoqMappingPayload Mapping);

/// <summary>Column mapping for a BOQ import (spreadsheet column letters + 1-based header row).</summary>
public sealed record BoqMappingPayload(
    string ArticleColumn,
    string DescriptionColumn,
    string? UnitColumn,
    string? QuantityColumn,
    string? UnitPriceColumn,
    int HeaderRow);

/// <summary>Payload for the <c>template.extract</c> job: a chapter-level PT tipo file in storage.</summary>
public sealed record ExtractTemplatePayload(string Name, string Bucket, string Path, string FileName);

/// <summary>Payload for the <c>export</c> job.</summary>
public sealed record ExportJobPayload(Guid RevisionId, string Format, string Profile, DateOnly ProjectStart);
