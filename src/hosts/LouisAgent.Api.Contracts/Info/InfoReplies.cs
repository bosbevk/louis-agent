namespace LouisAgent.Api.Contracts.Info;

/// <summary>The probe's answer: the instance is up.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
public sealed record HealthReply(string Status);

/// <summary>The model this instance answers with, and its provider (a web app's model picker shows it).</summary>
public sealed record ModelReply(string Provider, string Model);

/// <summary>
/// The roles a session can choose, per level; <c>default</c> is the voice a level-0 session gets when it names none,
/// and each subagent is named by its address (ADR 0133).
/// </summary>
public sealed record RolesReply(
    string Default,
    IReadOnlyList<string> Agent,
    IReadOnlyList<string> Subagents,
    IReadOnlyList<string> Lookups);

/// <summary>
/// The identities this instance runs: a session opens as one of them by name, the first when it names none.
/// </summary>
public sealed record IdentitiesReply(IReadOnlyList<IdentityRow> Identities);

/// <summary>
/// One identity: its name, the voice a session opens in, the packs it uses, and whether it is the host's default. A
/// host with accounts gives another program no voice and no packs, whatever the identity has.
/// </summary>
public sealed record IdentityRow(string Name, string? Voice, IReadOnlyList<string> Packs, bool Default);

/// <summary>The pairs a session can open on, one for each of this instance's profiles, the default marked.</summary>
public sealed record LlmProfilesReply(IReadOnlyList<ModelPairRow> Pairs);

/// <summary>One pair: its model word, its effort word, and whether it is what the instance runs itself.</summary>
public sealed record ModelPairRow(string Model, string Effort, bool Default);

/// <summary>The toolsets a session gets when it names none, and every toolset it could load.</summary>
public sealed record ToolsetsReply(IReadOnlyList<string> Default, IReadOnlyList<ToolsetRow> Toolsets);

/// <summary>
/// One toolset: its name, what it's for, and whether this instance can load it, with the settings it lacks if not and
/// the words it says about itself (null when it says none). Never the tool definitions, so a general agent can choose
/// without loading them.
/// </summary>
public sealed record ToolsetRow(
    string Name,
    string Description,
    bool Available,
    IReadOnlyList<string> MissingSettings,
    string? Reason = null);

/// <summary>
/// The sizes a client checks before it sends, in bytes, the same ones the API holds every request to: one file in a
/// chat, all of a chat's files together, and an admin's upload to a pack.
/// </summary>
public sealed record LimitsReply(long FileBytes, long ChatFileBytes, long UploadBytes);

/// <summary>The data the packs publish for anyone to read (ADR 0070), each read at its own path.</summary>
public sealed record FeedsReply(IReadOnlyList<FeedRow> Feeds);

/// <summary>One feed: its name, what it is, and the path to read it at (<c>/v1/feeds/shop-prices</c>).</summary>
public sealed record FeedRow(string Name, string Description, string Path);

/// <summary>
/// What the web app needs to show costs in another currency: the display currency and its symbol, the base it converts
/// from, the rate's date, and a symbol for every currency it knows a rate for.
/// </summary>
public sealed record DisplayReply(
    string DisplayCurrency,
    string DisplaySymbol,
    string Base,
    string? RateAsOf,
    IReadOnlyDictionary<string, string> Symbols);
