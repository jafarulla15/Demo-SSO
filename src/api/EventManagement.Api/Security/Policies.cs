namespace EventManagement.Api.Security;

/// <summary>Authorization policy names. Controllers reference these constants, never raw strings.</summary>
public static class Policies
{
    public const string EventsRead = "events.read";
    public const string EventsWrite = "events.write";
}

/// <summary>Role names issued by the Identity Provider. Must match EventManagement.Identity.Roles.</summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string EventManager = "EventManager";
}
