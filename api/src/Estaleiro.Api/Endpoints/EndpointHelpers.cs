using System.Security.Claims;
using FluentValidation;

namespace Estaleiro.Api.Endpoints;

/// <summary>Cross-cutting helpers for the minimal-API endpoints.</summary>
public static class EndpointHelpers
{
    /// <summary>The authenticated user's Supabase id (JWT <c>sub</c>), or null when unauthenticated.</summary>
    public static Guid? UserId(this ClaimsPrincipal principal)
    {
        var sub = principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue("sub");
        return Guid.TryParse(sub, out var id) ? id : null;
    }
}

/// <summary>
/// Endpoint filter that runs the FluentValidation validator for a request DTO argument and returns a
/// 400 ValidationProblem on failure — before the handler runs.
/// </summary>
public sealed class ValidationFilter<T> : IEndpointFilter
    where T : class
{
    private readonly IValidator<T> _validator;

    public ValidationFilter(IValidator<T> validator) => _validator = validator;

    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var model = context.Arguments.OfType<T>().FirstOrDefault();
        if (model is not null)
        {
            var result = await _validator.ValidateAsync(model, context.HttpContext.RequestAborted);
            if (!result.IsValid)
            {
                var errors = result.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
                return Results.ValidationProblem(errors);
            }
        }

        return await next(context);
    }
}
