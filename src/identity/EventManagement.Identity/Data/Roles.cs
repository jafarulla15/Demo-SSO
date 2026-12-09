namespace EventManagement.Identity.Data;

/// <summary>Application roles. Must match EventManagement.Api.Security.Roles.</summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string EventManager = "EventManager";

    public static readonly IReadOnlyList<string> All = [Admin, EventManager];
}
