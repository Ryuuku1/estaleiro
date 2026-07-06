namespace Estaleiro.Infrastructure.Templates;

/// <summary>Serialized shape of a template chapter's predecessor link (stored in <c>links</c> jsonb).</summary>
public sealed record TemplateLinkJson(string PredecessorName, string Type, double LagDays);
