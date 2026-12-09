using System.Security.Claims;
using System.Text;
using EventManagement.Identity.Configuration;
using EventManagement.Identity.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace EventManagement.Identity.Areas.Identity.Pages.Account;

/// <summary>
/// Replaces the default Identity UI external-login page with explicit, secure rules:
/// <list type="number">
/// <item>Known external login → sign in.</item>
/// <item>New email → create the account automatically (confirmed only if the provider's email is trusted).</item>
/// <item>Email already used by a local account → link ONLY when the provider email is trusted AND the local
///       account's email is confirmed. Otherwise refuse, to prevent account takeover via unverified emails.</item>
/// </list>
/// </summary>
[AllowAnonymous]
public sealed partial class ExternalLoginModel(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    IEmailSender emailSender,
    IOptions<ExternalProvidersOptions> providers,
    ILogger<ExternalLoginModel> logger) : PageModel
{
    public string? ErrorMessage { get; private set; }

    public string ReturnUrl { get; private set; } = "/";

    public IActionResult OnGet() => RedirectToPage("./Login");

    /// <summary>The login page's "Google"/"Microsoft" buttons POST here; we redirect to the provider.</summary>
    public IActionResult OnPost(string provider, string? returnUrl = null)
    {
        var redirectUrl = Url.Page("./ExternalLogin", pageHandler: "Callback", values: new { returnUrl = SafeReturnUrl(returnUrl) });
        var properties = signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
        return new ChallengeResult(provider, properties);
    }

    public async Task<IActionResult> OnGetCallbackAsync(string? returnUrl = null, string? remoteError = null)
    {
        ReturnUrl = SafeReturnUrl(returnUrl);

        if (remoteError is not null)
        {
            return Error("The external provider reported an error. Please try again.");
        }

        var info = await signInManager.GetExternalLoginInfoAsync();
        if (info is null)
        {
            return Error("The external sign-in could not be completed. Please try again.");
        }

        // 1. Already linked → normal sign-in (lockout and confirmation rules still apply).
        var result = await signInManager.ExternalLoginSignInAsync(info.LoginProvider, info.ProviderKey, isPersistent: false, bypassTwoFactor: true);
        if (result.Succeeded)
        {
            LogSignIn(logger, info.LoginProvider);
            return LocalRedirect(ReturnUrl);
        }

        if (result.IsLockedOut)
        {
            return RedirectToPage("./Lockout");
        }

        if (result.IsNotAllowed)
        {
            return Error("Please confirm your email address first (check your inbox), then sign in again.");
        }

        var email = info.Principal.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrWhiteSpace(email))
        {
            return Error($"{info.ProviderDisplayName} did not share an email address, which is required to sign in.");
        }

        var trusted = IsEmailTrusted(info);
        var existing = await userManager.FindByEmailAsync(email);

        // 2. Email belongs to an existing account → link only when ownership is proven on both sides.
        if (existing is not null)
        {
            if (!trusted || !await userManager.IsEmailConfirmedAsync(existing))
            {
                return Error(
                    $"An account with this email already exists. Sign in with your password, then link " +
                    $"{info.ProviderDisplayName} under Manage account → External logins.");
            }

            var linked = await userManager.AddLoginAsync(existing, info);
            if (!linked.Succeeded)
            {
                return Error(string.Join(" ", linked.Errors.Select(e => e.Description)));
            }

            await signInManager.SignInAsync(existing, isPersistent: false, info.LoginProvider);
            LogLinked(logger, info.LoginProvider);
            return LocalRedirect(ReturnUrl);
        }

        // 3. New user → create (default roles are applied by ApplicationUserManager.CreateAsync).
        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = trusted };
        var created = await userManager.CreateAsync(user);
        if (!created.Succeeded)
        {
            return Error(string.Join(" ", created.Errors.Select(e => e.Description)));
        }

        await userManager.AddLoginAsync(user, info);
        LogCreated(logger, info.LoginProvider, trusted);

        if (!trusted)
        {
            await SendConfirmationEmailAsync(user, email);
            return RedirectToPage("./RegisterConfirmation", new { email, returnUrl = ReturnUrl });
        }

        await signInManager.SignInAsync(user, isPersistent: false, info.LoginProvider);
        return LocalRedirect(ReturnUrl);
    }

    private bool IsEmailTrusted(ExternalLoginInfo info)
    {
        var options = info.LoginProvider switch
        {
            "Google" => providers.Value.Google,
            "Microsoft" => providers.Value.Microsoft,
            _ => null,
        };

        if (options is not { TrustEmail: true })
        {
            return false;
        }

        // Google states explicitly whether the address is verified; never trust it when it is not.
        return info.LoginProvider != "Google"
               || string.Equals(info.Principal.FindFirstValue("email_verified"), "true", StringComparison.OrdinalIgnoreCase);
    }

    private async Task SendConfirmationEmailAsync(ApplicationUser user, string email)
    {
        var code = await userManager.GenerateEmailConfirmationTokenAsync(user);
        code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
        var callbackUrl = Url.Page(
            "/Account/ConfirmEmail",
            pageHandler: null,
            values: new { area = "Identity", userId = user.Id, code, returnUrl = ReturnUrl },
            protocol: Request.Scheme)!;

        await emailSender.SendEmailAsync(
            email,
            "Confirm your email",
            $"Please confirm your account by <a href='{System.Text.Encodings.Web.HtmlEncoder.Default.Encode(callbackUrl)}'>clicking here</a>.");
    }

    private string SafeReturnUrl(string? returnUrl)
        => !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : Url.Content("~/");

    private PageResult Error(string message)
    {
        ErrorMessage = message;
        return Page();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "User signed in with {Provider}")]
    private static partial void LogSignIn(ILogger logger, string provider);

    [LoggerMessage(Level = LogLevel.Information, Message = "Linked {Provider} login to an existing account")]
    private static partial void LogLinked(ILogger logger, string provider);

    [LoggerMessage(Level = LogLevel.Information, Message = "Created account from {Provider} login (email trusted: {Trusted})")]
    private static partial void LogCreated(ILogger logger, string provider, bool trusted);
}
