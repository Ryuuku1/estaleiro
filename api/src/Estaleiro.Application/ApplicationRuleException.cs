namespace Estaleiro.Application;

/// <summary>
/// A business-rule violation raised by a use case and rendered as an RFC 9457 ProblemDetails
/// response with <see cref="StatusCode"/> (default 400) and a stable machine-readable
/// <see cref="Code"/>.
/// </summary>
public sealed class ApplicationRuleException(string code, string message, int statusCode = 400)
    : Exception(message)
{
    /// <summary>Stable machine-readable code, e.g. <c>DUPLICATE_LINK</c>.</summary>
    public string Code { get; } = code;

    /// <summary>HTTP status the API should respond with (400, 404, 409…).</summary>
    public int StatusCode { get; } = statusCode;
}
