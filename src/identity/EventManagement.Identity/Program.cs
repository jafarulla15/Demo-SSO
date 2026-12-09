using System.Globalization;
using System.Security.Cryptography.X509Certificates;
using EventManagement.Identity.Configuration;
using EventManagement.Identity.Data;
using EventManagement.Identity.Email;
using EventManagement.Identity.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.EntityFrameworkCore;
using Serilog;
using static OpenIddict.Abstractions.OpenIddictConstants;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Services.AddSerilog((services, logger) => logger
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext());

    builder.WebHost.ConfigureKestrel(k => k.AddServerHeader = false);

    builder.Services.AddOptions<IdpOptions>().Bind(builder.Configuration.GetSection(IdpOptions.SectionName));
    var idp = builder.Configuration.GetSection(IdpOptions.SectionName).Get<IdpOptions>() ?? new IdpOptions();

    // ---- Persistence ----------------------------------------------------------------------------
    var connectionString = builder.Configuration.GetConnectionString("IdentityDb")
        ?? throw new InvalidOperationException("Connection string 'IdentityDb' is not configured.");

    builder.Services.AddDbContext<ApplicationDbContext>(options =>
    {
        options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure());
        options.UseOpenIddict();
    });

    // Keys that protect auth cookies are shared across instances and survive restarts.
    builder.Services.AddDataProtection()
        .SetApplicationName("EventManagement.Identity")
        .PersistKeysToDbContext<ApplicationDbContext>();

    // ---- ASP.NET Core Identity (accounts, passwords, lockout) -----------------------------------
    builder.Services
        .AddDefaultIdentity<ApplicationUser>(options =>
        {
            options.SignIn.RequireConfirmedAccount = true;
            options.User.RequireUniqueEmail = true;

            options.Password.RequiredLength = 12;
            options.Password.RequireDigit = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireNonAlphanumeric = false; // length beats complexity (NIST SP 800-63B)
            options.Password.RequiredUniqueChars = 4;

            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

            // Map Identity's claim types onto the OIDC names used in tokens.
            options.ClaimsIdentity.UserNameClaimType = Claims.Name;
            options.ClaimsIdentity.UserIdClaimType = Claims.Subject;
            options.ClaimsIdentity.RoleClaimType = Claims.Role;
            options.ClaimsIdentity.EmailClaimType = Claims.Email;
        })
        .AddRoles<IdentityRole>()
        .AddUserManager<ApplicationUserManager>()
        .AddEntityFrameworkStores<ApplicationDbContext>();

    // ---- External identity providers (Google / Microsoft) ----------------------------------------
    // Enabled only when ClientId + ClientSecret are configured; the login page then shows their buttons.
    // Account creation/linking rules live in Areas/Identity/Pages/Account/ExternalLogin.cshtml.cs.
    builder.Services.Configure<ExternalProvidersOptions>(builder.Configuration.GetSection(ExternalProvidersOptions.SectionName));
    var external = builder.Configuration.GetSection(ExternalProvidersOptions.SectionName).Get<ExternalProvidersOptions>()
                   ?? new ExternalProvidersOptions();
    var authentication = builder.Services.AddAuthentication();

    if (external.Google.IsConfigured)
    {
        authentication.AddGoogle(options =>
        {
            options.ClientId = external.Google.ClientId!;
            options.ClientSecret = external.Google.ClientSecret!;
            options.SignInScheme = IdentityConstants.ExternalScheme;
            options.ClaimActions.MapJsonKey("email_verified", "email_verified");
        });
    }

    if (external.Microsoft.IsConfigured)
    {
        authentication.AddMicrosoftAccount(options =>
        {
            options.ClientId = external.Microsoft.ClientId!;
            options.ClientSecret = external.Microsoft.ClientSecret!;
            options.SignInScheme = IdentityConstants.ExternalScheme;
            var tenant = Uri.EscapeDataString(external.Microsoft.TenantId);
            options.AuthorizationEndpoint = $"https://login.microsoftonline.com/{tenant}/oauth2/v2.0/authorize";
            options.TokenEndpoint = $"https://login.microsoftonline.com/{tenant}/oauth2/v2.0/token";
        });
    }

    builder.Services.ConfigureApplicationCookie(options =>
    {
        options.Cookie.Name = "__Host-EventMgmt.Idp";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax; // Lax is required for the top-level redirect back from login
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });

    // Invalidate cookies quickly after password change / sign-out-everywhere.
    builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(5));

    // ---- OpenIddict (OpenID Connect / OAuth 2.0 server) -----------------------------------------
    builder.Services.AddOpenIddict()
        .AddCore(options => options.UseEntityFrameworkCore().UseDbContext<ApplicationDbContext>())
        .AddServer(options =>
        {
            options
                .SetAuthorizationEndpointUris("connect/authorize")
                .SetTokenEndpointUris("connect/token")
                .SetEndSessionEndpointUris("connect/logout")
                .SetUserInfoEndpointUris("connect/userinfo");

            // Authorization Code + PKCE only. Implicit, password (ROPC) and client-credentials-for-users are disabled.
            options.AllowAuthorizationCodeFlow().AllowRefreshTokenFlow();
            options.RequireProofKeyForCodeExchange();
            // S256 only: 'plain' PKCE sends the verifier in clear text and gives little protection.
            options.Configure(o => o.CodeChallengeMethods.Remove(CodeChallengeMethods.Plain));

            options.RegisterScopes(
                [Scopes.OpenId, Scopes.Email, Scopes.Profile, Scopes.Roles, Scopes.OfflineAccess,
                 .. idp.ApiScopes.Select(s => s.Name)]);

            options.SetAccessTokenLifetime(TimeSpan.FromMinutes(idp.AccessTokenLifetimeMinutes));
            options.SetRefreshTokenLifetime(TimeSpan.FromHours(idp.RefreshTokenLifetimeHours));

            if (builder.Environment.IsDevelopment())
            {
                options.AddDevelopmentEncryptionCertificate().AddDevelopmentSigningCertificate();
            }
            else
            {
                options.AddSigningCertificate(LoadCertificate(idp.SigningCertificate, "Idp:SigningCertificate"));
                options.AddEncryptionCertificate(LoadCertificate(idp.EncryptionCertificate, "Idp:EncryptionCertificate"));
            }

            // Access tokens are signed JWTs (not encrypted) so resource servers can validate them with
            // standard JwtBearer middleware using the published JWKS.
            options.DisableAccessTokenEncryption();

            options.UseAspNetCore()
                .EnableAuthorizationEndpointPassthrough()
                .EnableTokenEndpointPassthrough()
                .EnableEndSessionEndpointPassthrough()
                .EnableUserInfoEndpointPassthrough()
                .EnableStatusCodePagesIntegration();
        })
        .AddValidation(options =>
        {
            options.UseLocalServer();
            options.UseAspNetCore();
        });

    builder.Services.AddHostedService<IdentitySeeder>();

    // ---- Email (account confirmation / password reset) ---------------------------------------
    if (builder.Configuration.GetSection(SmtpOptions.SectionName).Exists())
    {
        builder.Services.AddOptions<SmtpOptions>()
            .Bind(builder.Configuration.GetSection(SmtpOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        builder.Services.AddTransient<IEmailSender, SmtpEmailSender>();
    }
    else if (!builder.Environment.IsDevelopment())
    {
        // Without a sender the default UI shows the confirmation link on screen, letting anyone
        // "confirm" an address they do not own. Refuse to start rather than ship that.
        throw new InvalidOperationException($"'{SmtpOptions.SectionName}' must be configured outside Development.");
    }

    // ---- Web --------------------------------------------------------------------------------
    builder.Services.AddControllersWithViews();
    builder.Services.AddRazorPages();

    builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
        .WithOrigins([.. idp.CorsOrigins])
        .WithMethods("GET", "POST")
        .WithHeaders("Authorization", "Content-Type")));

    builder.Services.AddHealthChecks().AddDbContextCheck<ApplicationDbContext>("database", tags: ["ready"]);

    var app = builder.Build();

    // Behind a TLS-terminating proxy: required so the issuer and redirect URIs use the public https URL.
    if (app.Configuration.GetValue<bool>("ForwardedHeaders:Enabled"))
    {
        app.UseForwardedHeaders(ForwardedHeadersSetup.Build(app.Configuration));
    }

    if (app.Environment.IsDevelopment())
    {
        app.UseDeveloperExceptionPage();
    }
    else
    {
        app.UseExceptionHandler("/Error");
        app.UseHsts();
    }

    app.UseHttpsRedirection();
    var formActionOrigins = string.Join(' ', idp.CorsOrigins.Concat(external.EnabledOrigins()));
    app.Use(async (context, next) =>
    {
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        // form-action must allow every origin a login form POST redirects to: the client apps (after login) and
        // the external providers (the "Sign in with Google" button POSTs, then redirects to Google).
        headers.ContentSecurityPolicy =
            $"frame-ancestors 'none'; base-uri 'self'; object-src 'none'; form-action 'self' {formActionOrigins}";
        await next();
    });
    app.UseStaticFiles();
    app.UseSerilogRequestLogging();

    app.UseRouting();
    app.UseCors();
    app.UseAuthentication();
    app.UseAuthorization();

    app.MapControllers();
    app.MapRazorPages();
    app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
    app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") });

    if (idp.MigrateOnStartup)
    {
        // Development convenience. Must run before RunAsync: hosted services (Data Protection key ring,
        // IdentitySeeder) query the database as soon as the host starts. Production migrates from the pipeline.
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
    }

    await app.RunAsync();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Identity provider terminated unexpectedly");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

static X509Certificate2 LoadCertificate(CertificateOptions? options, string key)
{
    if (options is null || string.IsNullOrWhiteSpace(options.Path))
    {
        throw new InvalidOperationException($"'{key}:Path' must be configured outside Development.");
    }

    return X509CertificateLoader.LoadPkcs12FromFile(options.Path, options.Password, X509KeyStorageFlags.EphemeralKeySet);
}
