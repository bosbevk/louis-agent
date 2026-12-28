using System.Security.Cryptography;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Messages.Holes.SignInKeys;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.KeyManagement.Internal;

namespace LouisAgent.Accounts.Config;

/// <summary>
/// The keys behind every sign-in, ASP.NET Core's data protection keys, kept in the folder
/// <c>Accounts:SignInKeysDirectory</c> names, so a restart signs nobody out and two copies of a program read each
/// other's sign-ins.
/// </summary>
/// <remarks>
/// They aren't encrypted where they lie: the folder's owner and its mode are what protects them, so a start checks
/// the folder before anybody signs in.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview?view=aspnetcore-11.0">Microsoft: configure data protection</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: a setting that decides whether data is kept fails loud</seealso>
internal static class SignInKeys
{
    /// <summary>What a start protects, to have a key made or read.</summary>
    private const string Purpose = "LouisAgent.Accounts.SignInKeys";

    /// <summary>The folder's owner reads it, writes in it and goes into it, and nobody else.</summary>
    private const UnixFileMode OwnerAlone =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    /// <summary>
    /// Keeps the keys in this folder, under the program's name rather than the folder it runs from, which every copy
    /// of it shares.
    /// </summary>
    public static void KeepIn(IServiceCollection services, string folder)
    {
        services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(folder));
        services.AddOptions<DataProtectionOptions>().Configure<IHostEnvironment>((protection, program) =>
            protection.ApplicationDiscriminator = program.ApplicationName);
    }

    /// <summary>
    /// Readies the folder as the host starts: made when it isn't there, the app's alone, and holding a key that can
    /// be read. Anything else stops the start; only Development starts with no folder named, and the log says so.
    /// </summary>
    /// <param name="app">The host.</param>
    /// <param name="runner">Whom what the agent starts runs as, who may not reach the folder.</param>
    /// <param name="ask">Asks one check of the folder as the runner.</param>
    /// <param name="oneAtATime">Has one copy of the program at a time do what it is given.</param>
    public static void Prepare(WebApplication app, ChildAccount runner, SignInKeysGuard.RunnersCheck ask,
        Action<Action> oneAtATime)
    {
        var options = app.Services.GetRequiredService<AccountsOptions>();
        // Asked here as well as with the other settings, whose own check comes only once the host has done this.
        if (SignInKeysCheckTime.RefusalOf(options.CheckTimeout) is { } outOfRange)
            throw new InvalidOperationException(outOfRange);
        if (options.SignInKeysDirectory is not { } named)
        {
            StartWithoutAFolder(app);
            return;
        }

        string folder = Path.GetFullPath(named);
        try
        {
            MakeFolder(folder);
            SignInKeysGuard.Check(folder, runner, check => ask(check, folder, runner, options.CheckTimeout));
            SignInKeysGuard.CheckTheWay(folder, runner,
                (check, above) => ask(check, above, runner, options.CheckTimeout));
            // Copies that each make a key don't know the other's until about a day later, so only one makes it, and the
            // next finds it there.
            if (HasKeyToUse(app.Services)) LoadKeys(app.Services);
            else oneAtATime(() => LoadKeys(app.Services));
        }
        catch (Exception unusable) when (unusable is IOException or UnauthorizedAccessException
                                             or CryptographicException)
        {
            var why = new SignInKeysFolderUnusableHoles(folder, unusable.GetBaseException().Message);
            string refused = MessageText.Format(AccountErrorMessage.SignInKeysFolderUnusable, why);
            throw new InvalidOperationException(refused, unusable);
        }

        if (runner.RunAs is null && !app.Environment.IsDevelopment())
            app.Logger.Log(LogLevel.Warning, AccountLogMessage.SignInKeysWithoutRunner, tag: "ACCOUNTS");
    }

    /// <summary>
    /// Whether the folder holds a key data protection would seal with now, by its own rule: one that is expired
    /// or revoked, or that it can't open, is none.
    /// </summary>
    private static bool HasKeyToUse(IServiceProvider services)
    {
        try
        {
            var keys = services.GetRequiredService<IKeyManager>().GetAllKeys();
            // From ASP.NET Core's KeyManagement.Internal namespace, which Microsoft may change without notice; after an
            // update SignInKeysStartTests.AKeyToUse_TakesNoTurn and FirstSignInKeyTests show whether it still holds.
            return services.GetRequiredService<IDefaultKeyResolver>()
                .ResolveDefaultKeyPolicy(DateTimeOffset.UtcNow, keys).DefaultKey is not null;
        }
        catch (Exception)
        {
            // Another copy may be writing its key at this moment. Once this one has its turn nobody is, and a folder
            // that still can't be read stops the start.
            return false;
        }
    }

    /// <summary>
    /// Reads the keys, and makes one when there is none to use. ASP.NET Core only logs a folder it can't use as it
    /// starts, so something is sealed here, which throws.
    /// </summary>
    private static void LoadKeys(IServiceProvider services) =>
        services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose).Protect([]);

    /// <summary>With no folder named, Development starts and is told what that means; nothing else starts.</summary>
    private static void StartWithoutAFolder(WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
            throw new InvalidOperationException(MessageText.Format(AccountErrorMessage.SignInKeysFolderNeeded));

        app.Logger.Log(LogLevel.Warning, AccountLogMessage.SignInKeysFolderNotNamed, tag: "ACCOUNTS");
    }

    /// <summary>Makes the folder its owner's alone; one that is there keeps the owner and the mode it has.</summary>
    private static void MakeFolder(string folder)
    {
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(folder);
        else Directory.CreateDirectory(folder, OwnerAlone);
    }
}
