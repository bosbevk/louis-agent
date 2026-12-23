using LouisAgent.Abstractions.Logging.Content;
using LouisAgent.Abstractions.Settings;
using LouisAgent.Abstractions.Tools.Scripts;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.ToolSearch;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Web.Abstractions.Choices;

namespace LouisAgent.Core.Config;

/// <summary>
/// Core's settings, the <c>Agent</c> section of a host's configuration: appsettings.json gives their defaults, the
/// environment is over it (<c>Agent__WorkspaceRoot</c>), and the host's builder binds and checks them once, at start.
/// </summary>
/// <remarks>
/// Microsoft's options pattern: a settable class the binder fills, each text reading blank as none as it is set,
/// what can't be bound as written worked out after the binding (<c>AgentOptionsDefaults</c>) and checked
/// (<c>AgentOptionsChecks</c>), so every reader gets the same, finished values.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options">Options pattern in .NET</seealso>
public sealed class AgentOptions
{
    /// <summary>The folder the agent's file tools work in; none given, the repository's root, else here.</summary>
    public string WorkspaceRoot { get; set; } = "";

    /// <summary>The skills folder (agent/, subagents/, toolsets/); none means the working folder, then /app.</summary>
    public string? SkillsDirectory
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>
    /// The skills a new skills folder is seeded with, once, and an upgrade names its version; none seeds nothing.
    /// </summary>
    public string? SkillsSeedDirectory
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>
    /// The search: tavily, google, searxng or duckduckgo; none picks Tavily when its key is set, else Google when its
    /// key and engine are, else SearXNG when its address is, else DuckDuckGo.
    /// </summary>
    public WebSearchProviderKind? WebSearchProvider { get; set; }

    /// <summary>The SearXNG we run ourselves, for development, tests and benchmarks.</summary>
    public string? SearxngUrl
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>The headless Chrome we run, its DevTools address (a compose stack's: http://browser:9222).</summary>
    public string? BrowserUrl
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>The page renderer: chrome or tavily; none picks Chrome when its address is set, else Tavily.</summary>
    public PageRendererKind? PageRenderer { get; set; }

    /// <summary>
    /// What the browser tells every site it reads for a user, an identity naming itself and why it reads; none sends
    /// Chrome's own, which names nothing but Chrome.
    /// </summary>
    public string? BrowserUserAgent
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>
    /// off (the default), record or replay: the default web of an eval session, one that sends replay.
    /// </summary>
    public WebReplayMode WebReplay { get; set; }

    /// <summary>hashed (the default) or full: what the log lines show of the values they were given.</summary>
    public LogContentMode LogContent { get; set; }

    /// <summary>
    /// all (the default) or warnings: which log lines are on the console. The run's log file has them all.
    /// </summary>
    public ConsoleLogMode ConsoleLog { get; set; }

    /// <summary>Where the saved web pages live, private and never served; none keeps no recordings.</summary>
    public string? ReplayDirectory
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>Whether this instance keeps recordings: a recording or a replay needs a replay folder.</summary>
    public bool KeepsRecordings => ReplayDirectory is not null;

    /// <summary>Tavily's search key, a secret.</summary>
    public string? TavilyApiKey
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>Google's Custom Search key, a secret.</summary>
    public string? GoogleSearchApiKey
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>Google's Programmable Search Engine, its "cx" value.</summary>
    public string? GoogleSearchEngineId
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>Where run logs and oversized-result records are written; none writes no log files.</summary>
    public string? LogDirectory
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>
    /// Where the audit record is kept, apart from the log folder; none keeps it in the log folder's audit/.
    /// </summary>
    public string? AuditDirectory
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>
    /// Where the audit record's lines are kept: file (the default), in a folder, or mongo, in a MongoDB collection a
    /// host composes. A host that names no opener for mongo doesn't start.
    /// </summary>
    public AuditStoreKind AuditStore { get; set; } = AuditStoreKind.File;

    /// <summary>
    /// The key the audit record hashes values under, a secret: base64 of 32 to 64 random bytes. With none, a key is
    /// made for the process and never written, so hashes match only while it runs.
    /// </summary>
    public string? AuditHashKey
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>
    /// Whether every model request is recorded in the usage ledger, in the log folder; on unless turned off.
    /// </summary>
    public bool UsageLedger { get; set; } = true;

    /// <summary>
    /// Whether each turn's usage line is added to the chat in Rider after the answer; off by default, since there it
    /// is part of the conversation rather than beside it. The line always goes to the ACP server's log.
    /// </summary>
    public bool UsageInChat { get; set; }

    /// <summary>
    /// Whether a turn's text is paced on its way out of the engine, in whole words, so a host's reader gets it evenly;
    /// off by default, as the model sends it. A page that paces its own words leaves it off, so they're paced once.
    /// </summary>
    public bool StreamPace { get; set; }

    /// <summary>
    /// The price table for the ledger's costs, read when the prices URL is unset or can't be reached. With neither,
    /// costs are recorded as unknown.
    /// </summary>
    public string? PricesFile
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>
    /// Where to fetch the price table over HTTP instead, as LouisAgent.Api's GET /v1/prices; when it can't be reached,
    /// the file is used.
    /// </summary>
    public string? PricesUrl
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>
    /// Where exchange rates come from by default: Frankfurter, the ECB's daily reference rates (free, no key).
    /// </summary>
    /// <remarks>
    /// <c>base</c> is v1's documented parameter (<c>from</c> works as an alias today, but means a date in v2).
    /// </remarks>
    public const string DefaultRatesUrl = "https://api.frankfurter.dev/v1/latest?base=USD";

    /// <summary>
    /// Where a host fetches exchange rates for showing costs in another currency, Frankfurter by default; given blank,
    /// it is none and skips the fetch. When it can't be reached, the rates file is used.
    /// </summary>
    public string? RatesUrl
    {
        get;
        set => field = SettingText.Given(value);
    } = DefaultRatesUrl;

    /// <summary>The rates' format, turned into ours by its mapper: frankfurter (the default) or rates-json.</summary>
    public RatesFormat RatesFormat { get; set; } = RatesFormat.Frankfurter;

    /// <summary>
    /// The fallback rates, in our rates.json format, read when the rates URL is blank or can't be used. With neither,
    /// there are no rates.
    /// </summary>
    public string? RatesFile
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>
    /// The PC's Windows culture (e.g. en-ZA), whose region decides the currency costs are shown in. A container can't
    /// see the PC's region, so it is given as a value, and its own culture stays invariant, so numbers format alike.
    /// </summary>
    public string? HostCulture
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>Show costs in this currency (an ISO code, e.g. EUR) instead of the region's.</summary>
    public string? DisplayCurrency
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>
    /// Other louis-agent APIs this agent may ask, each by its name: <c>"coder": "http://louis-agent-coder:8080"</c>.
    /// None leaves the <c>agents</c> toolset off.
    /// </summary>
    public IReadOnlyDictionary<string, Uri> AgentPeers { get; set; } = new Dictionary<string, Uri>();

    /// <summary>The mode a session that names none runs. Not a setting: the host takes it from its catalogue.</summary>
    public string? DefaultVoice { get; internal set; }

    /// <summary>
    /// The roles this instance may use, lower-case, as <c>acme/voice-en</c>; a session asking for another is refused as
    /// for an unknown one. None: every built-in role.
    /// </summary>
    public IReadOnlyList<string> RolesEnabled { get; set; } = [];

    /// <summary>
    /// The model a lookup agent runs on, by the agent's address, <c>*</c> for every one not named; each a cascade,
    /// cheapest first, <c>instance</c> being this host's own model. Every other name must be a profile in
    /// <c>Llm:Profiles</c>, checked at start. None: no lookup agent runs.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> LookupLlms { get; set; } =
        new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>
    /// The key this host sends a peer that has none of its own in <see cref="PeerKeys"/>, a secret, as x-api-key,
    /// never taken from the model. It guards nothing here: the servers' own keys are their own settings.
    /// </summary>
    public string? DefaultPeerApiKey
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>Each peer's own key, a secret, by the peer's name; a peer with none is sent the default one.</summary>
    public IReadOnlyDictionary<string, string> PeerKeys { get; set; } = new Dictionary<string, string>();

    /// <summary>
    /// The zone <c>GetToday</c> and the API's place line use when the user shared none, an IANA name; none is the
    /// machine's own.
    /// </summary>
    public string? HostTimeZone
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>
    /// The API that owns the skills, its address (a compose stack's: http://api:8080/): every draft, decision and use
    /// is asked of it. None owns them here, in the skills folder.
    /// </summary>
    public string? SkillAuthority
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>The skills' owner's address, when it is an http or https one; none for any other.</summary>
    public Uri? SkillAuthorityAddress =>
        Uri.TryCreate(SkillAuthority, UriKind.Absolute, out var address) && address.Scheme is "http" or "https"
            ? address
            : null;

    /// <summary>The key this host sends the skills' owner, a secret, as x-api-key.</summary>
    public string? SkillAuthorityApiKey
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>The interpreters every script runs with, a skill's or a tool's: <c>Agent:Scripts</c>.</summary>
    public ScriptInterpreters Scripts { get; set; } = new();

    /// <summary>Whether a chat finds its tools by a search: auto, on or off, auto unless the host says.</summary>
    public ToolSearchMode ToolSearch { get; set; } = ToolSearchMode.Auto;

    /// <summary>The nearest folder at or above the one given that holds .git or a solution file.</summary>
    internal static string? FindRepositoryRoot(string startDirectory)
    {
        for (var dir = new DirectoryInfo(startDirectory); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, ".git")) ||
                File.Exists(Path.Combine(dir.FullName, ".git")) ||
                dir.EnumerateFiles("*.sln").Any())
                return dir.FullName;
        }

        return null;
    }
}
