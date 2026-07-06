namespace Estaleiro.Api.Auth;

/// <summary>Canonical application roles (§6 Auth), carried in <c>app_metadata.user_role</c>.</summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string Planner = "Planner";
    public const string Viewer = "Viewer";
}
