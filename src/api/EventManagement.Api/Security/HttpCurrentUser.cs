using EventManagement.Application.Abstractions;

namespace EventManagement.Api.Security;

internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public string? UserId => accessor.HttpContext?.User.FindFirst("sub")?.Value;

    public string UserName
    {
        get
        {
            var user = accessor.HttpContext?.User;
            return user?.FindFirst("email")?.Value
                   ?? user?.FindFirst("preferred_username")?.Value
                   ?? user?.FindFirst("name")?.Value
                   ?? UserId
                   ?? "system";
        }
    }
}
