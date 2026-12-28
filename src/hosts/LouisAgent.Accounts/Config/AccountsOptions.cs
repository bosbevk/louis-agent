using LouisAgent.Abstractions.Settings;
using LouisAgent.Accounts.External;
using LouisAgent.Accounts.Operators;
using LouisAgent.Accounts.Passkeys;
using Microsoft.Extensions.Configuration;

namespace LouisAgent.Accounts.Config;

/// <summary>
/// The accounts' settings, the host's <c>Accounts</c> section, read once as the host is composed, since without a
/// database no account service is registered at all. Every value is trimmed, and a blank one counts as none.
/// </summary>
public sealed class AccountsOptions
{
    private string? _sqlUrl;
    private string? _copyTakenBefore;
    private string? _signInKeysDirectory;
    private IReadOnlyList<string> _operators = [];

    /// <summary>The section the settings are read from.</summary>
    public const string Section = "Accounts";

    /// <summary>The accounts database's connection string, a secret; without it there are no accounts.</summary>
    public string? SqlUrl
    {
        get => _sqlUrl;
        set => _sqlUrl = SettingText.Given(value);
    }

    /// <summary>
    /// The word of a person that a copy of the database was taken: the name of the upgrade it was taken before. A
    /// database that holds accounts is upgraded only when this names the newest upgrade it waits for.
    /// </summary>
    public string? CopyTakenBefore
    {
        get => _copyTakenBefore;
        set => _copyTakenBefore = SettingText.Given(value);
    }

    /// <summary>
    /// The folder the keys behind every sign-in are kept in, so a restart signs nobody out and every copy of the
    /// program reads the same sign-ins. Needed outside Development, and only the app's own user may reach it.
    /// </summary>
    public string? SignInKeysDirectory
    {
        get => _signInKeysDirectory;
        set => _signInKeysDirectory = SettingText.Given(value);
    }

    /// <summary>
    /// How long the start waits for each check that the keys' folder is the app's alone: 10 seconds, and from 1 second
    /// to 1 minute. Empty is the default, a later answer stops the start, and no value leaves the checks out.
    /// </summary>
    public TimeSpan? SignInKeysCheckTimeout
    {
        get => CheckTimeout;
        set => CheckTimeout = value ?? SignInKeysCheckTime.Default;
    }

    /// <summary>The same time as the start uses it, always there.</summary>
    internal TimeSpan CheckTimeout { get; private set; } = SignInKeysCheckTime.Default;

    /// <summary>
    /// The most passkeys an account may have: 10, and from 1 to 50. Empty is the default. An account that has more
    /// already keeps them all and signs in with each; it only can't add another.
    /// </summary>
    public int? MaxPasskeys
    {
        get => PasskeysAllowed;
        set => PasskeysAllowed = value ?? PasskeyLimit.Default;
    }

    /// <summary>The same number as the routes use it, always there.</summary>
    internal int PasskeysAllowed { get; private set; } = PasskeyLimit.Default;

    /// <summary>
    /// The account ids of the people who run this host, its operators, each trimmed. Only this list makes somebody
    /// one, and only at the address of a product whose audience is the operator; empty names nobody.
    /// </summary>
    public IReadOnlyList<string> Operators
    {
        get => _operators;
        set
        {
            _operators = [.. value.Select(id => SettingText.Given(id) ?? "")];
            OperatorIds = _operators.Where(id => id.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>The same ids without the blanks, each once however it is written.</summary>
    internal IReadOnlySet<string> OperatorIds { get; private set; } = new HashSet<string>();

    /// <summary>
    /// How long after a second step the operator's routes still answer: 12 hours, and from 5 minutes to 24 hours.
    /// Empty is the default. After it the operator signs in again; nobody else notices.
    /// </summary>
    public TimeSpan? SecondStepMaxAge
    {
        get => LongestSecondStep;
        set => LongestSecondStep = value ?? SecondStepAge.Default;
    }

    /// <summary>The same time as the operator's check uses it, always there.</summary>
    internal TimeSpan LongestSecondStep { get; private set; } = SecondStepAge.Default;

    /// <summary>
    /// How long after signing in with a recovery code an operator may set up a new second step: 1 hour, and from 5
    /// minutes to 24 hours. Empty is the default. After it that sign-in changes none any more.
    /// </summary>
    public TimeSpan? RecoveryMaxAge
    {
        get => LongestRecovery;
        set => LongestRecovery = value ?? SecondStepAge.RecoveryDefault;
    }

    /// <summary>The same time as the way back's check uses it, always there.</summary>
    internal TimeSpan LongestRecovery { get; private set; } = SecondStepAge.RecoveryDefault;

    /// <summary>Google's keys.</summary>
    public ProviderKeys Google { get; set; } = new();

    /// <summary>Microsoft's keys.</summary>
    public ProviderKeys Microsoft { get; set; } = new();

    /// <summary>LinkedIn's keys.</summary>
    public ProviderKeys LinkedIn { get; set; } = new();

    /// <summary>Whether this instance has accounts at all.</summary>
    public bool Enabled => SqlUrl is not null;

    /// <summary>
    /// The settings in the host's <c>Accounts</c> section, defaults kept for what it doesn't set. A time or a number
    /// that can't be read as one is refused with its range.
    /// </summary>
    public static AccountsOptions From(IConfiguration configuration)
    {
        var section = configuration.GetSection(Section);
        // Asked before the binder, whose own refusal names no range.
        string? refused = SignInKeysCheckTime.RefusalOf(section[nameof(SignInKeysCheckTimeout)]) ??
                          PasskeyLimit.RefusalOf(section[nameof(MaxPasskeys)]) ??
                          SecondStepAge.RefusalOf(section[nameof(SecondStepMaxAge)]) ??
                          SecondStepAge.RecoveryRefusalOf(section[nameof(RecoveryMaxAge)]);
        if (refused is not null) throw new InvalidOperationException(refused);

        var options = new AccountsOptions();
        section.Bind(options);
        return options;
    }
}
