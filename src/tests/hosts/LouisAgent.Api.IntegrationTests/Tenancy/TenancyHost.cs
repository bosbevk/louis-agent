using LouisAgent.Abstractions.Tenancy.Routes;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Accounts;
using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.IntegrationTests;
using LouisAgent.Accounts.Store;
using LouisAgent.Accounts.Tenants;
using LouisAgent.Accounts.Users;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Testing.Folders;
using LouisAgent.Testing.Logging;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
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

    /// <summary>The operator's product, on a host that is given its operators, and its address.</summary>
    public const string Workshop = "workshop";
    public const string WorkshopAddress = "workshop.example.test";

    /// <summary>The key every host here lets programs in with, and the one its admin portal is given.</summary>
    public const string ApiKey = "tenancy-key";
    public const string AdminKey = "tenancy-admin-key";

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

    /// <summary>The host's services, for a test that changes an option of Identity's own.</summary>
    public IServiceProvider Services => _app.Services;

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
    /// An empty folder every host here works in, so a call that comes through to a file or a git route finds nothing.
    /// </summary>
    private static string SharedWorkspace { get; } = RunFolder.Make("api-test-workspace-");

    /// <summary>
    /// Starts the API on this database, whose first product may have a tenant that new accounts join. A test about
    /// the sign-in keys names their folder, and the user what the agent starts runs as. One about the operator names
    /// who that is, which brings their product along, and may keep the host's log and stand before its database.
    /// </summary>
    public static async Task<TenancyHost> StartAsync(string database, string? openTenant = null,
        string? keysFolder = null, ChildAccount? runner = null, IReadOnlyList<string>? operators = null,
        KeptLog? log = null, IInterceptor? between = null)
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
        var accounts = new AccountsOptions
        {
            SqlUrl = AddressOf(database),
            SignInKeysDirectory = keysFolder ?? SharedKeysFolder,
            Operators = operators ?? []
        };
        var app = ApiTestHost.Build(apiKey: ApiKey, adminKey: AdminKey, workspaceRoot: SharedWorkspace,
            services: (builder, _) =>
            {
                AddAccounts(builder, accounts, openTenant, clock);
                if (operators is not null) builder.Configuration.AddInMemoryCollection(OperatorsProduct);
                if (log is not null) builder.Logging.AddProvider(log);
                if (between is not null)
                    builder.Services.ConfigureDbContext<AccountsDbContext>(db => db.AddInterceptors(between));
            },
            beforeTheGate: gate => ((WebApplication)gate).UseLouisAgentAccounts(runner ?? ChildAccount.Host),
            routes: api => api.MapGet("/scope", DescribeScope).WithCallers(RouteCallers.Member | RouteCallers.Key));
        app.MapLouisAgentAccounts();
        ScriptedProvider.Map(app);
        await app.StartAsync();
        return new TenancyHost(app, database, clock);
    }

    /// <summary>The operator's product, as a program's settings name it beside the customers' two.</summary>
    private static readonly Dictionary<string, string?> OperatorsProduct = new()
    {
        ["Products:workshop:Hosts:0"] = WorkshopAddress,
        ["Products:workshop:Audience"] = "operator",
        ["Products:workshop:Tenant"] = "operator"
    };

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

    /// <summary>
    /// Names these people as operators from now on, beside the ones there are, as the settings do from a start on.
    /// </summary>
    public void NameOperators(params string[] people)
    {
        var accounts = Services.GetRequiredService<AccountsOptions>();
        accounts.Operators = [.. accounts.Operators, .. people];
    }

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
