using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Abstractions.Tenancy.Operators;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.Contracts.Refusals;
using LouisAgent.Accounts.Endpoints;
using LouisAgent.Accounts.Endpoints.Confirmation;
using LouisAgent.Accounts.External;
using LouisAgent.Accounts.Mail;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Operators;
using LouisAgent.Accounts.Passkeys;
using LouisAgent.Accounts.Products;
using LouisAgent.Accounts.Store;
using LouisAgent.Accounts.Store.Locks;
using LouisAgent.Accounts.Tenants;
using LouisAgent.Accounts.Users;
using LouisAgent.Choices;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace LouisAgent.Accounts;

/// <summary>
/// The accounts as building blocks your program calls beside the API's: the services, the middleware that finds the
/// product and the person, and the <c>/account</c> routes. Without <c>Accounts:SqlUrl</c> every call is a quiet no:
/// the host runs with no accounts, as it did before.
/// </summary>
/// <remarks>
/// Extension Methods, as <c>ApiStartup</c>: a program reads as the app it is, and this library names no site. The
/// routes fail closed: they refuse to map until the middleware has been put in, so a route can't run without a
/// product or a person on the request.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0074-the-folders-say-what-ships.md">ADR 0074: framework and implementation are split</seealso>
public static class AccountsStartup
{
    /// <summary>Marks that the middleware is in, for the routes to see.</summary>
    private const string Used = "LouisAgent.Accounts.Used";

    /// <summary>Where every account route lives.</summary>
    public const string Prefix = "/account";

    /// <summary>
    /// Identity on the accounts database, signing in with a cookie; nothing when the options say there's no database.
    /// </summary>
    public static WebApplicationBuilder AddLouisAgentAccounts(this WebApplicationBuilder builder,
        AccountsOptions options)
    {
        builder.Services.AddAccounts(options);
        return builder;
    }

    /// <summary>
    /// The same services, on a host's collection, as the builder's accounts part registers them.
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

        // The product this request reached, which the store reads for the tenant a new account joins.
        services.AddScoped<CurrentProduct>();

        // Whose work a person's request is, asked of the database by our own routes and by the API's gate.
        services.AddScoped<TenantAccess>();
        services.AddScoped<ITenantAccess>(provider => provider.GetRequiredService<TenantAccess>());

        // Whether a person runs this host, asked by the API before every route that is the operator's.
        services.AddScoped<OperatorAccess>();
        services.AddScoped<IOperatorAccess>(provider => provider.GetRequiredService<OperatorAccess>());
        services.AddScoped<AccountInfoReader>();

        // Identity: the cookie it signs in with, its managers over our store, and its JSON routes; then every sign-in
        // provider this instance has keys for, each under its own name.
        services.AddAuthorization();
        var auth = services.AddAuthentication(IdentityConstants.ApplicationScheme);
        auth.AddIdentityCookies();
        foreach (var provider in ExternalProviders.Configured(options)) provider.AddTo(auth);
        services.AddSingleton(ExternalProviders.Of(options));
        services.ConfigureApplicationCookie(AccountCookies.Configure);
        services.AddIdentityCore<AccountUser>(identity =>
            {
                identity.User.RequireUniqueEmail = true;
                identity.SignIn.RequireConfirmedEmail = true;
                // Schema version 3 brings the passkey table; the design-time factory names the same one.
                identity.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
            })
            .AddUserStore<AccountUserStore>()
            .AddDefaultTokenProviders()
            .AddApiEndpoints()
            // After the endpoints, which bring Identity's own.
            .AddSignInManager<AccountSignInManager>();

        // The keys the cookie is protected with, in the folder the settings name; whether one is needed is the start's.
        if (options.SignInKeysDirectory is { } keysFolder) SignInKeys.KeepIn(services, keysFolder);

        // The mail seam, after Identity's own no-op sender so this one is the one resolved.
        services.AddTransient<IEmailSender<AccountUser>, LogEmailSender>();
        services.TryAddSingleton(TimeProvider.System);
        return services;
    }

    /// <summary>
    /// Checks the products and the sign-in keys' folder, brings the database up to date, then puts in the middleware.
    /// Put it before the API's key check, which reads the person it finds.
    /// </summary>
    /// <param name="app">The host.</param>
    /// <param name="runner">Whom what the agent starts runs as, who may not reach the sign-in keys.</param>
    public static WebApplication UseLouisAgentAccounts(this WebApplication app, ChildAccount runner)
    {
        var options = app.Services.GetRequiredService<AccountsOptions>();
        if (!options.Enabled)
        {
            app.Logger.Log(LogLevel.Warning, AccountLogMessage.NoAccounts, tag: "ACCOUNTS");
            return app;
        }

        // Asked here too, for a host put together by hand, which runs none of the settings' checks.
        string? outOfRange = PasskeyLimit.RefusalOf(options.PasskeysAllowed) ??
                             SecondStepAge.RefusalOf(options.LongestSecondStep) ??
                             SecondStepAge.RecoveryRefusalOf(options.LongestRecovery);
        if (outOfRange is not null) throw new InvalidOperationException(outOfRange);

        // Asked before the database is touched: accounts belong to products, so a host that names none doesn't start.
        var products = app.Services.GetRequiredService<ProductHosts>();
        if (products.IsEmpty)
            throw new InvalidOperationException(MessageText.Format(AccountErrorMessage.ProductNeeded));
        OperatorMemberships.LogNoDoor(options, products, app.Logger);

        // Before the upgrade, which has no way back: a sign-in must outlast this start, and its keys be the app's alone.
        SignInKeys.Prepare(app, runner, SignInKeysGuard.AskTheRunner, work => FirstKeyLock.Hold(app, work));

        // Done here, before the app listens, so a request never meets a half-built schema.
        using (var scope = app.Services.CreateScope())
            PrepareDatabaseAsync(scope.ServiceProvider, app.Logger).GetAwaiter().GetResult();

        app.UseAccountMiddleware(products);
        ((IApplicationBuilder)app).Properties[Used] = true;
        return app;
    }

    /// <summary>
    /// The accounts' database as the host needs it: upgraded, with the products' tenants in it and the operators in
    /// theirs. A tenant whose people have no product is told in the log, and so is an operator who has no account.
    /// </summary>
    private static async Task PrepareDatabaseAsync(IServiceProvider services, ILogger log)
    {
        var db = services.GetRequiredService<AccountsDbContext>();
        var options = services.GetRequiredService<AccountsOptions>();
        await AccountsMigrator.MigrateAsync(db, options.CopyTakenBefore, log);

        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        var products = services.GetRequiredService<ProductHosts>();
        await ProductTenants.AddMissingAsync(db, products, now);
        await OperatorMemberships.AddMissingAsync(db, options, products, log);
        var passkeys = services.GetRequiredService<IOptions<IdentityPasskeyOptions>>().Value;
        await OperatorMemberships.LogWithoutSecondStepAsync(db, options, SecondStepMark.CountsPasskeys(passkeys), log);
        ProductTenants.LogWithoutProduct(await ProductTenants.FindWithoutProductAsync(db, now), log);
    }

    /// <summary>
    /// The accounts' middleware in its order: the product's addresses first, so an unlisted one reaches no database,
    /// then the product itself, who the cookie says, and what they may do.
    /// </summary>
    internal static void UseAccountMiddleware(this WebApplication app, ProductHosts products)
    {
        app.UseProductAddresses(products);
        app.UseCurrentProduct(products);
        app.UseAuthentication();
        app.UseAuthorization();
    }

    /// <summary>
    /// A 404 under <c>/account</c> at an address no product lists. It says that there are accounts and no product
    /// here, so the web knows a key opens nothing, and nothing of which addresses there are.
    /// </summary>
    internal static IApplicationBuilder UseProductAddresses(this IApplicationBuilder app, ProductHosts products) =>
        app.Use((context, next) =>
        {
            var request = context.Request;
            if (!request.Path.StartsWithSegments(Prefix) || !products.Refuses(request.Host.Value))
                return next(context);
            return TypedResults.Problem(AccountRefusal.NoProductHere.Wire(),
                statusCode: StatusCodes.Status404NotFound).ExecuteAsync(context);
        });

    /// <summary>
    /// Every account route under <c>/account</c>: Identity's own (register, login, confirm, forgot, reset, info) and
    /// ours. It refuses to map if your program never called <see cref="UseLouisAgentAccounts"/>.
    /// </summary>
    public static WebApplication MapLouisAgentAccounts(this WebApplication app)
    {
        var options = app.Services.GetRequiredService<AccountsOptions>();
        if (!options.Enabled) return app;

        // Fail closed: a route without the middleware would know neither the product nor the person.
        if (!((IApplicationBuilder)app).Properties.ContainsKey(Used))
            throw new InvalidOperationException(MessageText.Format(AccountErrorMessage.UseBeforeMap));

        // The redirect is the outer of the two, so a browser's link the guard refuses lands on the page too.
        var account = app.MapGroup(Prefix).WithConfirmationRedirect().WithRequestGuard().WithSecondStepGuard();
        account.MapIdentityRoutes();
        account.MapAccountRoutes();
        return app;
    }
}
