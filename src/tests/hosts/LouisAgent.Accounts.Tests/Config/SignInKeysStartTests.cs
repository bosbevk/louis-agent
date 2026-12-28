using System.Globalization;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Accounts.Config;
using LouisAgent.Testing.Logging;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Accounts.Tests.Config;

/// <summary>
/// What a start says of the sign-in keys' folder before the database is touched: outside Development it must be
/// named and must work, and in Development the log says what it means to have none.
/// </summary>
public class SignInKeysStartTests
{
    /// <summary>The setting that names the folder.</summary>
    private const string Setting = "Accounts:SignInKeysDirectory";

    /// <summary>A database that is never reached: a start that gets as far as it fails with another error.</summary>
    private const string NoDatabase = "Server=tcp:127.0.0.1,1;Connect Timeout=1;Encrypt=false;ConnectRetryCount=0";

    /// <summary>The user what the agent starts runs as, as the stacks' containers name it.</summary>
    private static readonly ChildAccount Runner = new("skill-runner");

    private DirectoryInfo _parent = null!;

    /// <summary>How often a start waited for its turn to make a key.</summary>
    private int _turns;

    /// <summary>The keys' folder, which isn't there yet.</summary>
    private string Keys => Path.Combine(_parent.FullName, "keys");

    [SetUp]
    public void MakeTheParent()
    {
        _parent = Directory.CreateTempSubdirectory("sign-in-keys-start-test-");
        _turns = 0;
    }

    [TearDown]
    public void RemoveTheParent() => _parent.Delete(recursive: true);

    /// <summary>
    /// With accounts on and no folder named, only Development starts, and the refusal names the setting.
    /// </summary>
    [TestCase("Production")]
    [TestCase("Staging")]
    public void OutsideDevelopment_WithNoFolder_TheStartIsRefused(string environment)
    {
        using var app = Build(folder: " ", environment);

        Assert.That(() => app.UseLouisAgentAccounts(ChildAccount.Host),
            Throws.InvalidOperationException.With.Message.Contains(Setting));
    }

    /// <summary>In Development with no folder, a warning names the setting and says what having none means.</summary>
    [Test]
    public void InDevelopment_WithNoFolder_TheLogSaysWhatThatMeans()
    {
        var log = new KeptLog();
        using var app = Build(folder: null, Environments.Development, log);

        SignInKeys.Prepare(app, ChildAccount.Host, NoCheck, NotingTheTurn);

        Assert.That(log.LinesFrom(LogLevel.Warning),
            Has.One.Contains(Setting).And.One.Contains("sign everyone out"));
    }

    /// <summary>A folder that isn't there is made, and holds a key before the first person signs in.</summary>
    [Test]
    public void AFolderThatIsntThere_IsMade_WithAKeyInIt()
    {
        using var app = Build(Keys);

        SignInKeys.Prepare(app, ChildAccount.Host, NoCheck, NotingTheTurn);

        Assert.That(Directory.Exists(Keys) ? Directory.GetFiles(Keys, "key-*.xml") : [], Has.Length.EqualTo(1));
    }

    /// <summary>On Linux the folder is made its owner's alone, mode 700.</summary>
    [Test]
    [Platform(Exclude = "Win", Reason = "a file has an owner and a mode on Linux only")]
    public void TheFolderMade_IsItsOwnersAlone()
    {
        using var app = Build(Keys);

        SignInKeys.Prepare(app, ChildAccount.Host, NoCheck, NotingTheTurn);

        Assert.That(new DirectoryInfo(Keys).UnixFileMode,
            Is.EqualTo(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute));
    }

    /// <summary>
    /// A folder that can't hold the keys, here one whose name a file has, stops the start, and the error names it.
    /// </summary>
    [Test]
    public void AFolderThatCantBeUsed_StopsTheStart_NamingIt()
    {
        File.WriteAllText(Keys, "a file, not a folder");
        using var app = Build(Keys);

        Assert.That(() => app.UseLouisAgentAccounts(ChildAccount.Host),
            Throws.InvalidOperationException.With.Message.Contains(Keys).And.Message.Contains(Setting));
    }

    /// <summary>A folder holding a key that can't be read stops the start, rather than the first sign-in.</summary>
    [Test]
    public void AKeyThatCantBeRead_StopsTheStart_NamingTheFolder()
    {
        Directory.CreateDirectory(Keys);
        File.WriteAllText(Path.Combine(Keys, $"key-{Guid.NewGuid()}.xml"), "not a key");
        using var app = Build(Keys);

        Assert.That(() => SignInKeys.Prepare(app, ChildAccount.Host, NoCheck, NotingTheTurn),
            Throws.InvalidOperationException.With.Message.Contains(Keys));
    }

    /// <summary>
    /// The keys are kept under the program's name: a copy of the program that stands in another folder reads what
    /// this one protected, and another program on the same folder doesn't.
    /// </summary>
    [Test]
    public void TheKeys_AreKeptUnderTheProgramsName()
    {
        using var program = Build(Keys, name: "the-program");
        using var copy = Build(Keys, name: "the-program", contentRoot: _parent.CreateSubdirectory("copy").FullName);
        using var another = Build(Keys, name: "another-program");
        foreach (var app in (WebApplication[])[program, copy, another])
            SignInKeys.Prepare(app, ChildAccount.Host, NoCheck, NotingTheTurn);

        string kept = ProtectorOf(program).Protect("a sign-in");

        Assert.Multiple(() =>
        {
            Assert.That(ProtectorOf(copy).Unprotect(kept), Is.EqualTo("a sign-in"));
            Assert.That(() => ProtectorOf(another).Unprotect(kept),
                Throws.InstanceOf<System.Security.Cryptography.CryptographicException>());
        });
    }

    /// <summary>
    /// No value of the checks' time leaves them out: one outside its range stops the start with the range in the
    /// error, before any check is asked and before the folder is made. The one below zero by a millisecond is .NET's
    /// own "never".
    /// </summary>
    [TestCase("00:00:00")]
    [TestCase("-00:00:01")]
    [TestCase("-00:00:00.0010000")]
    [TestCase("00:00:00.9990000")]
    [TestCase("00:01:00.0010000")]
    [TestCase("10675199.02:48:05.4775807")]
    public void ACheckTimeoutOutOfRange_StopsTheStart_WithItsRange(string given)
    {
        var asked = new List<TimeSpan>();
        using var app = Build(Keys, checkTimeout: TimeSpan.Parse(given, CultureInfo.InvariantCulture));

        Assert.Multiple(() =>
        {
            Assert.That(() => SignInKeys.Prepare(app, Runner, NotingTheTime(asked), NotingTheTurn),
                Throws.InvalidOperationException.With.Message.Contains($"Accounts:SignInKeysCheckTimeout is '{given}'")
                    .And.Message.Contains("from 00:00:01 to 00:01:00"));
            Assert.That(asked, Is.Empty);
            Assert.That(Directory.Exists(Keys), Is.False);
        });
    }

    /// <summary>
    /// Each check gets the time the settings give, both ends of the range among them: the four of the folder itself,
    /// and those of the folders above it.
    /// </summary>
    [TestCase(1)]
    [TestCase(25)]
    [TestCase(60)]
    public void EachCheck_GetsTheTimeTheSettingsGive(int seconds)
    {
        var asked = new List<TimeSpan>();
        using var app = Build(Keys, checkTimeout: TimeSpan.FromSeconds(seconds));

        SignInKeys.Prepare(app, Runner, NotingTheTime(asked), NotingTheTurn);

        Assert.That(asked, Has.Count.GreaterThan(4).And.All.EqualTo(TimeSpan.FromSeconds(seconds)));
    }

    /// <summary>
    /// An answer that comes after its time stops the start, whatever it would have said, before a key is written.
    /// </summary>
    [Test]
    public void ALateAnswer_StopsTheStart()
    {
        using var app = Build(Keys);

        Assert.Multiple(() =>
        {
            Assert.That(
                () => SignInKeys.Prepare(app, Runner, (_, _, _, _) => new(1, "", TimedOut: true), NotingTheTurn),
                Throws.InvalidOperationException.With.Message.Contains(Keys));
            Assert.That((_turns, Directory.GetFiles(Keys)), Is.EqualTo((0, Array.Empty<string>())));
        });
    }

    /// <summary>
    /// A folder above the keys' that the runner writes in, or owns and so can always write in, stops the start before
    /// a key is written, naming that folder and the setting.
    /// </summary>
    [TestCase("-w")]
    [TestCase("-O")]
    public void AFolderAboveTheRunnerReaches_StopsTheStart(string can)
    {
        string above = _parent.FullName;
        using var app = Build(Keys);

        Assert.Multiple(() =>
        {
            Assert.That(() => SignInKeys.Prepare(app, Runner,
                    (check, folder, _, _) => new(check == can && folder == above ? 0 : 1, "", TimedOut: false),
                    NotingTheTurn),
                Throws.InvalidOperationException.With.Message.Contains($"goes through {above},")
                    .And.Message.Contains(Setting));
            Assert.That(Directory.GetFiles(Keys), Is.Empty);
        });
    }

    /// <summary>
    /// A start with a key it can use waits for nobody: a restart, and a copy that starts later, take no turn. Without
    /// one it makes its key in its turn.
    /// </summary>
    [Test]
    public void AKeyToUse_TakesNoTurn()
    {
        using var first = Build(Keys);
        using var later = Build(Keys);

        SignInKeys.Prepare(first, ChildAccount.Host, NoCheck, NotingTheTurn);
        int afterTheFirst = _turns;
        SignInKeys.Prepare(later, ChildAccount.Host, NoCheck, NotingTheTurn);

        Assert.That((afterTheFirst, _turns), Is.EqualTo((1, 1)));
    }

    /// <summary>
    /// Development without a folder takes no turn: its keys are wherever ASP.NET Core keeps them, for one copy.
    /// </summary>
    [Test]
    public void InDevelopment_WithNoFolder_NoTurnIsTaken()
    {
        using var app = Build(folder: null, Environments.Development);

        SignInKeys.Prepare(app, ChildAccount.Host, NoCheck, NotingTheTurn);

        Assert.That(_turns, Is.Zero);
    }

    /// <summary>
    /// Outside Development, with no user of its own for what the agent starts, one warning says the keys aren't kept
    /// from it and names the setting that changes that.
    /// </summary>
    [Test]
    public void OutsideDevelopment_WithNoRunner_OneWarningNamesTheSetting()
    {
        var log = new KeptLog();
        using var app = Build(Keys, log: log);

        SignInKeys.Prepare(app, ChildAccount.Host, NoCheck, NotingTheTurn);

        Assert.That(log.LinesFrom(LogLevel.Warning).Where(line => line.Contains("Agent:Scripts:RunAs")).ToList(),
            Has.Count.EqualTo(1).And.One.Contains("nothing keeps the sign-in keys from it"));
    }

    /// <summary>In Development nothing is said of it, with a folder and without.</summary>
    [Test]
    public void InDevelopment_WithNoRunner_NothingIsSaidOfIt([Values] bool named)
    {
        var log = new KeptLog();
        using var app = Build(named ? Keys : null, Environments.Development, log);

        SignInKeys.Prepare(app, ChildAccount.Host, NoCheck, NotingTheTurn);

        Assert.That(log.LinesFrom(LogLevel.Warning), Has.None.Contains("Agent:Scripts:RunAs"));
    }

    /// <summary>With a runner that can't reach the keys there is nothing to warn of.</summary>
    [Test]
    public void WithARunner_NothingIsSaidOfIt()
    {
        var log = new KeptLog();
        using var app = Build(Keys, log: log);

        SignInKeys.Prepare(app, Runner, NotingTheTime([]), NotingTheTurn);

        Assert.That(log.LinesFrom(LogLevel.Warning), Has.None.Contains("Agent:Scripts:RunAs"));
    }

    /// <summary>With no accounts there are no sign-ins, so no folder is asked for or made.</summary>
    [Test]
    public void WithNoAccounts_NoFolderIsAskedForOrMade()
    {
        using var bare = Build(folder: null, sqlUrl: null);
        using var named = Build(Keys, sqlUrl: null);

        Assert.That(() => bare.UseLouisAgentAccounts(ChildAccount.Host), Throws.Nothing);
        Assert.That(() => named.UseLouisAgentAccounts(ChildAccount.Host), Throws.Nothing);
        Assert.That(Directory.Exists(Keys), Is.False);
    }

    /// <summary>A turn that comes at once, counted.</summary>
    private void NotingTheTurn(Action work)
    {
        _turns++;
        work();
    }

    /// <summary>A check never asked where the program has no runner; asked all the same, it says "can".</summary>
    private static ProcessRunner.Result NoCheck(string check, string folder, ChildAccount runner, TimeSpan timeout) =>
        new(0, "", TimedOut: false);

    /// <summary>A runner who can't reach the folder, noting the time each check was given.</summary>
    private static SignInKeysGuard.RunnersCheck NotingTheTime(List<TimeSpan> asked) => (_, _, _, timeout) =>
    {
        asked.Add(timeout);
        return new ProcessRunner.Result(1, "", TimedOut: false);
    };

    /// <summary>What this program's sign-ins are protected with.</summary>
    private static IDataProtector ProtectorOf(WebApplication app) =>
        app.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("a-test");

    /// <summary>A program with accounts on and one product, whose settings name this keys' folder.</summary>
    private static WebApplication Build(string? folder, string environment = "Production", KeptLog? log = null,
        string? name = null, string? contentRoot = null, string? sqlUrl = NoDatabase, TimeSpan? checkTimeout = null)
    {
        var program = new WebApplicationOptions
        {
            EnvironmentName = environment,
            ApplicationName = name,
            ContentRootPath = contentRoot
        };
        var builder = WebApplication.CreateBuilder(program);
        builder.WebHost.UseTestServer();
        if (log is not null) builder.Logging.AddProvider(log);
        builder.Configuration.AddInMemoryCollection([
            KeyValuePair.Create<string, string?>("Products:test:Hosts:0", "localhost")
        ]);
        var accounts = new AccountsOptions { SqlUrl = sqlUrl, SignInKeysDirectory = folder };
        if (checkTimeout is { } given) accounts.SignInKeysCheckTimeout = given;
        builder.AddLouisAgentAccounts(accounts);
        return builder.Build();
    }
}
