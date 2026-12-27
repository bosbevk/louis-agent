using LouisAgent.Abstractions.Tools;
using LouisAgent.Accounts;
using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.Store;
using LouisAgent.Accounts.Tenants;
using LouisAgent.Accounts.Users;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Testing.Folders;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Api.IntegrationTests.Tenancy;

/// <summary>
/// One API with its accounts, serving two products, each at its own address, on SQL Server: the program's own order,
/// so the accounts find the person and the key gate reads them. The clock is the test's, and the database the
/// fixture's own.
/// </summary>
internal sealed class TenancyHost : IAsyncDisposable
{
    public const string One = "one";
    public const string Two = "two";
    public const string OneAddress = "one.example.test";
    public const string TwoAddress = "two.example.test";

    /// <summary>Another address of the first product, whose name is also a tenant's.</summary>
    public const string AcmesAddress = "acme.example.test";

    /// <summary>An address no product lists.</summary>
    public const string UnlistedAddress = "elsewhere.example.test";

    /// <summary>Everybody's password.</summary>
    public const string Password = "Long-enough-1";

    /// <summary>A route of the API that says whose work it takes a call for.</summary>
    public const string ScopePath = "/v1/scope";

    /// <summary>The setting that names the SQL Server.</summary>
    private const string Setting = "ACCOUNTS_SQL_TEST_URL";

    private readonly WebApplication _app;
    private readonly string _database;

    private TenancyHost(WebApplication app, string database, FakeTimeProvider clock)
    {
        _app = app;
        _database = database;
        Clock = clock;
    }

    /// <summary>The host's clock, which a test moves on.</summary>
    public FakeTimeProvider Clock { get; }

    /// <summary>Skips the fixture when there is no SQL Server to talk to.</summary>
    public static void Needed() => Outside.Tool(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(Setting)),
        $"{Setting} isn't set: a tenant isn't chosen here");

    /// <summary>The address a person signs in with.</summary>
    public static string EmailOf(string person) => $"{person}@example.com";

    /// <summary>
    /// The sign-in keys' folder of every host whose test names none, one of the tests' own, made once for the run.
    /// </summary>
    private static string SharedKeysFolder { get; } = RunFolder.Make("api-test-keys-");

    /// <summary>
    /// Starts the API on this database, whose first product may have a tenant that new accounts join. A test about
    /// the sign-in keys names their folder, and the user what the agent starts runs as.
    /// </summary>
    public static async Task<TenancyHost> StartAsync(string database, string? openTenant = null,
        string? keysFolder = null, ChildAccount? runner = null)
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
        var accounts = new AccountsOptions
        {
            SqlUrl = AddressOf(database),
            SignInKeysDirectory = keysFolder ?? SharedKeysFolder
        };
        var app = ApiTestHost.Build(apiKey: "tenancy-key",
            services: (builder, _) => AddAccounts(builder, accounts, openTenant, clock),
            beforeTheGate: gate => ((WebApplication)gate).UseLouisAgentAccounts(runner ?? ChildAccount.Host),
            routes: api => api.MapGet("/scope", DescribeScope));
        app.MapLouisAgentAccounts();
        await app.StartAsync();
        return new TenancyHost(app, database, clock);
    }

    /// <summary>The accounts and the two products, as a program's settings name them.</summary>
    private static void AddAccounts(WebApplicationBuilder builder, AccountsOptions accounts, string? openTenant,
        FakeTimeProvider clock)
    {
        builder.Configuration.AddInMemoryCollection([
            KeyValuePair.Create<string, string?>("Products:one:Hosts:0", OneAddress),
            KeyValuePair.Create<string, string?>("Products:one:Hosts:1", AcmesAddress),
            KeyValuePair.Create("Products:one:OpenTenant", openTenant),
            KeyValuePair.Create<string, string?>("Products:two:Hosts:0", TwoAddress)
        ]);
        builder.Services.AddSingleton<TimeProvider>(clock);
        builder.AddLouisAgentAccounts(accounts);
    }

    /// <summary>What the gate kept on the request, in words.</summary>
    private static string DescribeScope(HttpContext context) => AgentKeyGate.ScopeOf(context) is { } scope
        ? $"{scope.Product}/{scope.Tenant}"
        : "nobody's";

    /// <summary>A browser with no cookies yet, at this address.</summary>
    public TenancyBrowser OpenBrowser(string address = OneAddress) =>
        new(_app.GetTestServer().CreateHandler(), address);

    /// <summary>Adds a tenant that works, with these products.</summary>
    public Task AddTenantAsync(string id, params string[] products) => ChangeAsync(db =>
    {
        db.Tenants.Add(new Tenant { Id = id, Name = id });
        db.TenantProducts.AddRange(products.Select(product => new TenantProduct(id, product, Clock.GetUtcNow())));
        return Task.CompletedTask;
    });

    /// <summary>Adds a person with a confirmed address and the tests' password, in these tenants.</summary>
    public Task AddPersonAsync(string name, params string[] tenants) => ChangeAsync(db =>
    {
        var person = AccountUser.New(EmailOf(name), Clock.GetUtcNow());
        person.Id = name;
        person.NormalizedEmail = person.NormalizedUserName = EmailOf(name).ToUpperInvariant();
        person.EmailConfirmed = true;
        person.SecurityStamp = Guid.NewGuid().ToString();
        person.PasswordHash = new PasswordHasher<AccountUser>().HashPassword(person, Password);
        db.Users.Add(person);
        db.Memberships.AddRange(tenants.Select(tenant => new Membership(name, tenant)));
        return Task.CompletedTask;
    });

    /// <summary>Changes the accounts' rows behind the host's back, as an operator's change would, and saves.</summary>
    public async Task ChangeAsync(Func<AccountsDbContext, Task> change)
    {
        await using var db = Open(_database);
        await change(db);
        await db.SaveChangesAsync();
    }

    /// <summary>Drops the fixture's database, if there is a server it could be on.</summary>
    public static async Task DropAsync(string database)
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(Setting))) return;
        await using var db = Open(database);
        await db.Database.EnsureDeletedAsync();
    }

    /// <summary>The accounts' context on this database.</summary>
    private static AccountsDbContext Open(string database) =>
        new(AccountsDbContextFactory.Options(AddressOf(database)));

    /// <summary>The database's address on the tests' server.</summary>
    private static string AddressOf(string database) =>
        new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable(Setting)) { InitialCatalog = database }
            .ConnectionString;

    /// <summary>Stops the host.</summary>
    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}
