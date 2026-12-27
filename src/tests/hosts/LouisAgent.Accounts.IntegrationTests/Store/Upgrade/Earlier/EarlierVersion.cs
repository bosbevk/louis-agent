using System.Net;
using System.Net.Http.Json;
using LouisAgent.Accounts.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Accounts.IntegrationTests.Store.Upgrade.Earlier;

/// <summary>
/// The version before memberships, running: its database made by the one migration it had, and Identity's own routes
/// over its own store. A test puts people in it, and asks whether it still runs.
/// </summary>
internal sealed class EarlierVersion : IAsyncDisposable
{
    /// <summary>The last migration that version had.</summary>
    private const string ItsMigration = "20261107111433_Accounts";

    private readonly WebApplication _app;

    private EarlierVersion(WebApplication app) => _app = app;

    /// <summary>Starts it on this database, which it builds when there is none.</summary>
    public static async Task<EarlierVersion> StartAsync(string database)
    {
        await using (var db = TestDatabase.Open(database))
            await db.GetService<IMigrator>().MigrateAsync(ItsMigration);

        var address = new SqlConnectionStringBuilder(TestDatabase.Url) { InitialCatalog = database };
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddDbContext<EarlierAccountsDbContext>(db => db.UseSqlServer(address.ConnectionString));
        builder.Services.AddAuthorization();
        builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        builder.Services.AddIdentityCore<EarlierAccountUser>(identity =>
            {
                identity.User.RequireUniqueEmail = true;
                identity.SignIn.RequireConfirmedEmail = true;
                identity.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
            })
            .AddUserStore<EarlierAccountUserStore>().AddSignInManager().AddDefaultTokenProviders().AddApiEndpoints();
        var app = builder.Build();
        app.MapGroup("/account").MapIdentityApi<EarlierAccountUser>();
        await app.StartAsync();

        var earlier = new EarlierVersion(app);
        await earlier.AddTenantsAsync(EarlierAccountUserStore.Home, "acme");
        return earlier;
    }

    /// <summary>Gives somebody an account, with all that opens it, and says its id.</summary>
    public async Task<string> AddAsync(EarlierPerson person)
    {
        var user = new EarlierAccountUser
        {
            TenantId = person.Tenant,
            UserName = person.UserName,
            NormalizedUserName = person.UserName.ToUpperInvariant(),
            Email = person.Email,
            NormalizedEmail = person.Email.ToUpperInvariant(),
            EmailConfirmed = true,
            LockoutEnabled = true,
            SecurityStamp = Guid.NewGuid().ToString(),
            CreatedAt = TestDatabase.Now
        };
        user.PasswordHash = new PasswordHasher<EarlierAccountUser>().HashPassword(user, person.Password);

        await using var scope = _app.Services.CreateAsyncScope();
        using var store = new EarlierAccountUserStore(
            scope.ServiceProvider.GetRequiredService<EarlierAccountsDbContext>());
        await store.CreateAsync(user);
        if (person.GoogleKey is not null)
            await store.AddLoginAsync(user, new UserLoginInfo("google", person.GoogleKey, "Google"));
        if (person.Passkey is not null)
            await store.AddOrUpdatePasskeyAsync(user, person.Passkey, CancellationToken.None);
        if (person.AuthenticatorKey is not null)
        {
            await store.SetAuthenticatorKeyAsync(user, person.AuthenticatorKey, CancellationToken.None);
            user.TwoFactorEnabled = true;
        }

        await store.UpdateAsync(user);
        return user.Id;
    }

    /// <summary>Gives this account another email and user name, as a person settling a double does.</summary>
    public async Task ChangeEmailAsync(string id, string email)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<EarlierAccountsDbContext>();
        var user = await db.Users.SingleAsync(u => u.Id == id);
        user.Email = user.UserName = email;
        user.NormalizedEmail = user.NormalizedUserName = email.ToUpperInvariant();
        await db.SaveChangesAsync();
    }

    /// <summary>What it answers somebody who signs in with a password.</summary>
    public async Task<HttpStatusCode> SignInAsync(string email, string password)
    {
        using var client = _app.GetTestClient();
        var login = new LoginBody(email, password);
        using var answer = await client.PostAsJsonAsync("/account/login?useCookies=true", login, AccountJson.Web);
        return answer.StatusCode;
    }

    /// <summary>What it answers somebody new who registers.</summary>
    public async Task<HttpStatusCode> RegisterAsync(string email, string password)
    {
        using var client = _app.GetTestClient();
        var account = new RegisterBody(email, password);
        using var answer = await client.PostAsJsonAsync("/account/register", account, AccountJson.Web);
        return answer.StatusCode;
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    /// <summary>Makes the row of each of these tenants that has none.</summary>
    private async Task AddTenantsAsync(params string[] ids)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<EarlierAccountsDbContext>();
        var there = await db.Tenants.Select(t => t.Id).ToListAsync();
        var missing = ids.Except(there).Select(id => new EarlierTenant
        {
            Id = id,
            Name = id,
            Host = $"{id}.example"
        });
        db.Tenants.AddRange(missing);
        await db.SaveChangesAsync();
    }
}
