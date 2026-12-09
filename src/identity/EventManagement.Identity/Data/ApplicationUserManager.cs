using EventManagement.Identity.Configuration;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace EventManagement.Identity.Data;

/// <summary>
/// Assigns configured default roles (and the Admin role for bootstrap admin emails) when a user is created,
/// so the stock Identity UI registration flow needs no customisation.
/// </summary>
public sealed class ApplicationUserManager(
    IUserStore<ApplicationUser> store,
    IOptions<IdentityOptions> optionsAccessor,
    IPasswordHasher<ApplicationUser> passwordHasher,
    IEnumerable<IUserValidator<ApplicationUser>> userValidators,
    IEnumerable<IPasswordValidator<ApplicationUser>> passwordValidators,
    ILookupNormalizer keyNormalizer,
    IdentityErrorDescriber errors,
    IServiceProvider services,
    ILogger<UserManager<ApplicationUser>> logger,
    IOptions<IdpOptions> idpOptions)
    : UserManager<ApplicationUser>(
        store, optionsAccessor, passwordHasher, userValidators, passwordValidators, keyNormalizer, errors, services, logger)
{
    public override async Task<IdentityResult> CreateAsync(ApplicationUser user)
    {
        var result = await base.CreateAsync(user);
        if (!result.Succeeded)
        {
            return result;
        }

        var roles = idpOptions.Value.DefaultRoles.ToHashSet(StringComparer.Ordinal);
        if (user.Email is not null &&
            idpOptions.Value.BootstrapAdminEmails.Contains(user.Email, StringComparer.OrdinalIgnoreCase))
        {
            roles.Add(Roles.Admin);
        }

        return roles.Count == 0 ? result : await AddToRolesAsync(user, roles);
    }
}
