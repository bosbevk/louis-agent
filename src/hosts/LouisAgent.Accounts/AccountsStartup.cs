using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.Endpoints;
using LouisAgent.Accounts.Endpoints.Confirmation;
using LouisAgent.Accounts.External;
using LouisAgent.Accounts.Mail;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Store;
using LouisAgent.Accounts.Tenants;
using LouisAgent.Accounts.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LouisAgent.Accounts;

/// <summary>
/// The accounts as building blocks your program calls beside the API's: the services, the middleware that finds the
/// tenant and the person, and the <c>/account</c> routes. Without <c>Accounts:SqlUrl</c> every call is a quiet no:
/// the host runs with no accounts, as it did before.
/// </summary>
/// <remarks>
/// Extension Methods, as <c>ApiStartup</c>: a program reads as the app it is, and this library names no site. The
/// routes fail closed: they refuse to map until the middleware has been put in, so a route can't run without a tenant
/// or a person on the request.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0074-the-folders-say-what-ships.md">ADR 0074: framework and implementation are split</seealso>
public static class AccountsStartup
{
    /// <summary>Marks that the middleware is in, for the routes to see.</summary>
    private const string Used = "LouisAgent.Accounts.Used";

    /// <summary>Where every account route lives.</summary>
    public const string Prefix = "/account";

    /// <summary>
    /// Identity on the accounts database, inside the request's tenant, signing in with a cookie; nothing when the
    /// options say there's no database.
    /// </summary>
    public static WebApplicationBuilder AddLouisAgentAccounts(this WebApplicationBuilder builder,
        AccountsOptions options)
    {
        builder.Services.AddAccounts(options);
        return builder;
    }

    /// <summary>
    /// The same services, on a host's collection, as the builder's accounts part registers them (F140.2).
    /// </summary>
    public static IServiceCollection AddAccounts(this IServiceCollection services, AccountsOptions options)
    {
        services.AddSingleton(options);
        if (!options.Enabled) return services;

        // The database, with a retry for a server that's waking up (Azure SQL's serverless tier pauses). EF Core logs
        // every statement at Information; the host's log keeps its warnings and errors.
        services.AddDbContext<AccountsDbContext>(db =>
            db.UseSqlServer(options.SqlUrl, sql => sql.EnableRetryOnFailure()));
        services.AddLogging(logging => logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning));

        // The products and their addresses, from the host's settings unless the API registered them first.
        services.TryAddSingleton(provider => ProductHosts.Of(provider.GetRequiredService<IConfiguration>()
            .GetSection(ProductOptions.Section).Get<Dictionary<string, ProductOptions>>()));

        // The request's tenant, and the rule that finds it.
        services.AddScoped<CurrentTenant>();
        services.AddScoped<ITenantResolver>(sp =>
            new HostTenantResolver(sp.GetRequiredService<AccountsDbContext>(), options.DefaultTenant));

        // Identity: the cookie it signs in with, its managers over our tenant-aware store, and its JSON routes; then
        // every sign-in provider this instance has keys for (F61.3), each under its own name.
        services.AddAuthorization();
        var auth = services.AddAuthentication(IdentityConstants.ApplicationScheme);
        auth.AddIdentityCookies();
        foreach (var provider in ExternalProviders.Configured(options)) provider.AddTo(auth);
        services.AddSingleton(ExternalProviders.Of(options));
        services.ConfigureApplicationCookie(cookie => AccountCookies.Configure(cookie, options));
        services.AddIdentityCore<AccountUser>(identity =>
            {
                identity.User.RequireUniqueEmail = true;
                identity.SignIn.RequireConfirmedEmail = true;
                // Schema version 3 brings the passkey table (F61.5); the design-time factory names the same one.
                identity.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
            })
            .AddUserStore<AccountUserStore>()
            .AddSignInManager()
            .AddDefaultTokenProviders()
            .AddApiEndpoints();

        // The mail seam, after Identity's own no-op sender so this one is the one resolved; and the cookie's claims,
        // with the tenant on them.
        services.AddTransient<IEmailSender<AccountUser>, LogEmailSender>();
        services.AddScoped<IUserClaimsPrincipalFactory<AccountUser>, AccountClaimsFactory>();
        services.TryAddSingleton(TimeProvider.System);
        return services;
    }

    /// <summary>
    /// Brings the database up to date, then puts in the middleware, and stops a host that names no product. Put it
    /// before the API's key check, which reads the person it finds.
    /// </summary>
    public static WebApplication UseLouisAgentAccounts(this WebApplication app)
    {
        var options = app.Services.GetRequiredService<AccountsOptions>();
        if (!options.Enabled)
        {
            app.Logger.Log(LogLevel.Warning, AccountLogMessage.NoAccounts, tag: "ACCOUNTS");
            return app;
        }

        // Asked before the database is touched: accounts belong to products, so a host that names none doesn't start.
        var products = app.Services.GetRequiredService<ProductHosts>();
        if (products.IsEmpty)
            throw new InvalidOperationException(MessageText.Format(AccountErrorMessage.ProductNeeded));

        // The migrations run here, before the app listens, so a request never meets a half-built schema.
        using (var scope = app.Services.CreateScope())
            AccountsMigrator.MigrateAsync(scope.ServiceProvider.GetRequiredService<AccountsDbContext>(),
                options.DefaultTenant, app.Logger).GetAwaiter().GetResult();

        app.UseAccountMiddleware(products);
        ((IApplicationBuilder)app).Properties[Used] = true;
        return app;
    }

    /// <summary>
    /// The accounts' middleware in its order: the product's addresses first, so an unlisted one reaches no database,
    /// then the tenant, who the cookie says, and what they may do.
    /// </summary>
    internal static void UseAccountMiddleware(this WebApplication app, ProductHosts products)
    {
        app.UseProductAddresses(products);
        app.UseTenant();
        app.UseAuthentication();
        app.UseAuthorization();
    }

    /// <summary>A bare 404 under <c>/account</c> at an address no product lists.</summary>
    internal static IApplicationBuilder UseProductAddresses(this IApplicationBuilder app, ProductHosts products) =>
        app.Use((context, next) =>
        {
            var request = context.Request;
            if (!request.Path.StartsWithSegments(Prefix) || !products.Refuses(request.Host.Value))
                return next(context);
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        });

    /// <summary>
    /// Every account route under <c>/account</c>: Identity's own (register, login, confirm, forgot, reset, info) and
    /// ours. It refuses to map if your program never called <see cref="UseLouisAgentAccounts"/>.
    /// </summary>
    public static WebApplication MapLouisAgentAccounts(this WebApplication app)
    {
        var options = app.Services.GetRequiredService<AccountsOptions>();
        if (!options.Enabled) return app;

        // Fail closed: a route without the tenant middleware would land in no tenant at all.
        if (!((IApplicationBuilder)app).Properties.ContainsKey(Used))
            throw new InvalidOperationException(MessageText.Format(AccountErrorMessage.UseBeforeMap));

        var account = app.MapGroup(Prefix);
        account.MapIdentityApi<AccountUser>().WithConfirmationRedirect();
        account.MapAccountRoutes();
        return app;
    }
}
