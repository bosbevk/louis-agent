using LouisAgent.UsageProbe.Messages.Holes.Settings;
using LouisAgent.UsageProbe.Messages.Holes.Ollama;
using LouisAgent.UsageProbe.Messages.Holes.Lifetimes;
using LouisAgent.UsageProbe.Messages.Holes.Ledger;
using LouisAgent.UsageProbe.Messages.Holes.Gaps;
using LouisAgent.UsageProbe.Messages.Holes.Culture;
using LouisAgent.Composition.Messages;
using LouisAgent.Core.Hosting.EnvFiles;
using LouisAgent.Core.Llm.UsageMapping;
using LouisAgent.Core.Pricing.Prices;
using LouisAgent.Core.Pricing.Rates;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Reports;
using Anthropic.Models.Messages;
using LouisAgent.Core.Anthropic;
using LouisAgent.Core.Ollama;
using LouisAgent.Core.OpenAi;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Messages;
using LouisAgent.Core.Prompting;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Hosting;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Hosting;
using LouisAgent.UsageProbe.Messages;

// Prints what a provider's adapter reports in UsageDetails, streaming and not, and what its IUsageMapper makes of it.
// Run it before trusting the usage ledger for a new provider or after upgrading an adapter.
//
//   dotnet run --project src/tools/LouisAgent.UsageProbe [-- --lines N]
//   dotnet run --project src/tools/LouisAgent.UsageProbe -- --think
//       (2 requests that need reasoning: is thinking text returned?)
//   dotnet run --project src/tools/LouisAgent.UsageProbe -- --ledger <usage-YYYY-MM.jsonl>
//       (price and total a ledger; no model call)
//   dotnet run --project src/tools/LouisAgent.UsageProbe -- --cache-gaps <usage-YYYY-MM.jsonl>
//       (which prompt-cache lifetime; no model call)
//   dotnet run --project src/tools/LouisAgent.UsageProbe -- --host-culture [en-ZA]
//       (write the PC's culture to config/.env)
//
// Uses the model profile Llm:Profile names in the host's settings; variables set in the shell win. Every request goes
// to the real provider, so with Anthropic this costs money (about $0.05 on Haiku 4.5 with the default prompt).
// --ledger only reads the file and the price table (Agent:PricesUrl, Agent:PricesFile or config/prices.json).

HostEnvironment.Load();
// Read before the line below makes it invariant: --host-culture writes this machine's culture (the Windows region's).
System.Globalization.CultureInfo machineCulture = System.Globalization.CultureInfo.CurrentCulture;
// The same numbers on every machine ($0.0546, 531,265), whatever its locale.
System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;

if (Array.IndexOf(args, "--host-culture") is var cultureArg and >= 0)
{
    string? given = cultureArg + 1 < args.Length && !args[cultureArg + 1].StartsWith("--")
        ? args[cultureArg + 1]
        : null;
    Environment.Exit(WriteHostCulture(given ?? machineCulture.Name));
}

if (Array.IndexOf(args, "--ledger") is var ledgerArg and >= 0)
{
    if (ledgerArg + 1 >= args.Length)
    {
        Console.Error.WriteLine(MessageText.Format(ProbeUserText.LedgerNeedsFile));
        return 2;
    }

    var ledgerSettings = CoreSettingsGiven();
    PrintLedger(args[ledgerArg + 1], PriceTableLoader.Load(ledgerSettings.Agent, ledgerSettings.Limits.Host));
    return 0;
}

if (Array.IndexOf(args, "--cache-gaps") is var gapsArg and >= 0)
{
    if (gapsArg + 1 >= args.Length)
    {
        Console.Error.WriteLine(MessageText.Format(ProbeUserText.CacheGapsNeedsFile));
        return 2;
    }

    var gapsSettings = CoreSettingsGiven();
    PrintCacheGaps(args[gapsArg + 1], PriceTableLoader.Load(gapsSettings.Agent, gapsSettings.Limits.Host));
    return 0;
}

var llm = CoreSettingsGiven().Llm.HostProfile();
var factory =
    new LlmClientFactory([AnthropicProvider.Instance, OllamaProvider.Instance, OpenAiCompatibleProvider.Instance]);
IChatClient client = factory.Create(llm);
IUsageMapper mapper = factory.CreateUsageMapper(llm);
ReasoningEffort? thinking = llm.ResolveThinking();
bool anthropic = string.Equals(llm.Provider, LlmOptions.Anthropic, StringComparison.OrdinalIgnoreCase);

// Anthropic only caches a prefix above a minimum (4,096 tokens on Haiku 4.5); small local models have small context
// windows, so they get a short prompt.
int promptLines = anthropic ? 600 : 40;
int lines = args.Length == 2 && args[0] == "--lines" ? int.Parse(args[1]) : promptLines;
string filler = string.Join("\n",
    Enumerable.Range(1, lines).Select(i => $"Reference line {i}: the quick brown fox jumps over the lazy dog."));
string prompt = NewPrompt();

string thinkingShown = thinking?.ToString() ?? "off";
string mapperShown = mapper.GetType().Name;
Console.WriteLine(
    $"provider={llm.Provider} model={llm.Model} thinking={thinkingShown} mapper={mapperShown} lines={lines}");

if (args.Contains("--think"))
{
    // A question a model won't answer without working it out, so adaptive thinking actually thinks.
    List<ChatMessage> puzzle =
    [
        new(ChatRole.User,
            """
            Three boxes are labelled 'apples', 'oranges' and 'mixed', and every label is wrong. You may take one fruit from one box. Which box do you pick from, and how do you then relabel all three? Answer in two sentences.
            """),
    ];
    ChatResponse response = await client.GetResponseAsync(puzzle, Options());
    Console.WriteLine($"--- think, non-streaming: finish={response.FinishReason}");
    PrintThinking(response.Messages.SelectMany(m => m.Contents));
    Print("ChatResponse.Usage", response.Usage);

    var updates = new List<ChatResponseUpdate>();
    await foreach (var update in client.GetStreamingResponseAsync(puzzle, Options())) updates.Add(update);
    Console.WriteLine($"--- think, streaming: {updates.Count} updates");
    PrintThinking(updates.SelectMany(u => u.Contents));
    Print("ToChatResponse().Usage", updates.ToChatResponse().Usage);
    return 0;
}

try
{
    await NonStreaming("1 non-streaming", cache: false);
    await Streaming("2 streaming", cache: false);
    if (anthropic)
    {
        await NonStreaming("3 non-streaming, cache marker (expect write)", cache: true);
        await NonStreaming("4 non-streaming, cache marker (expect read)", cache: true);
        prompt = NewPrompt();
        await Streaming("5 streaming, cache marker (expect write)", cache: true);
        await Streaming("6 streaming, cache marker (expect read)", cache: true);
    }
    else
    {
        // No cache markers outside Anthropic; repeating the prompt shows whether the provider reports its own caching.
        await NonStreaming("3 non-streaming, same prompt again", cache: false);
        await Streaming("4 streaming, same prompt again", cache: false);
    }
}
catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound &&
                                      string.Equals(llm.Provider, LlmOptions.Ollama,
                                          StringComparison.OrdinalIgnoreCase))
{
    // Ollama answers 404 for a model it hasn't pulled; the stack trace doesn't say so.
    var notPulled = new ModelNotPulledHoles(llm.Model, llm.Endpoint ?? "http://localhost:11434");
    var inCompose = new PullInComposeHoles(llm.Model);
    var native = new PullNativeHoles(llm.Model);
    Console.Error.WriteLine(MessageText.Format(ProbeUserText.ModelNotPulled, notPulled));
    Console.Error.WriteLine(MessageText.Format(ProbeUserText.PullInCompose, inCompose));
    Console.Error.WriteLine(MessageText.Format(ProbeUserText.PullNative, native));
    return 1;
}

return 0;

// A per-run nonce keeps runs from reading each other's cache.
string NewPrompt() => $"Run {Guid.NewGuid():N}. You answer in one word.\n{filler}";

ChatOptions Options() => new()
{
    Reasoning = thinking is { } effort
        ? new ReasoningOptions
        {
            Effort = effort,
            Output = ReasoningOutput.Full
        }
        : null,
};

List<ChatMessage> Messages(bool cache)
{
    var system = new TextContent(prompt);
    if (cache) system = system.WithCacheControl(new CacheControlEphemeral());
    return [new ChatMessage(ChatRole.System, [system]), new ChatMessage(ChatRole.User, "Say hello.")];
}

async Task NonStreaming(string label, bool cache)
{
    ChatResponse response = await client.GetResponseAsync(Messages(cache), Options());
    int usageContents = response.Messages.SelectMany(m => m.Contents).OfType<UsageContent>().Count();
    Console.WriteLine(
        $"--- {label}: finish={response.FinishReason} model={response.ModelId} UsageContent items={usageContents}");
    PrintThinking(response.Messages.SelectMany(m => m.Contents));
    Print("ChatResponse.Usage", response.Usage);
}

// Some models think but return empty thinking text unless asked for a summary; hosts would then show nothing.
void PrintThinking(IEnumerable<AIContent> contents)
{
    var thinking = contents.OfType<TextReasoningContent>().ToList();
    int characters = thinking.Sum(t => t.Text.Length);
    int signed = thinking.Count(t => !string.IsNullOrEmpty(t.ProtectedData));
    Console.WriteLine($"  thinking: {thinking.Count} block(s), {characters} chars of text, {signed} with a signature");
    string text = string.Concat(thinking.Select(t => t.Text)).ReplaceLineEndings(" ");
    if (text.Length > 0) Console.WriteLine($"  thinking starts: {text[..Math.Min(160, text.Length)]}");
}

async Task Streaming(string label, bool cache)
{
    var updates = new List<ChatResponseUpdate>();
    await foreach (var update in client.GetStreamingResponseAsync(Messages(cache), Options())) updates.Add(update);

    var carriers = updates.Select((u, i) => (Update: u, Index: i))
        .Where(x => x.Update.Contents.OfType<UsageContent>().Any())
        .Select(x => $"{x.Index + 1}{(x.Update.FinishReason is { } f ? $"(finish={f})" : "")}")
        .ToList();
    string carried = carriers.Count == 0 ? "none" : string.Join(", ", carriers);
    Console.WriteLine($"--- {label}: {updates.Count} updates; UsageContent in update(s) {carried} of {updates.Count}");
    PrintThinking(updates.SelectMany(u => u.Contents));
    Print("ToChatResponse().Usage", updates.ToChatResponse().Usage);
}

void Print(string source, UsageDetails? usage)
{
    if (usage is null)
    {
        Console.WriteLine($"  {source}: null");
    }
    else
    {
        string counts = $"""
                         Input={Show(usage.InputTokenCount)} Output={Show(usage.OutputTokenCount)} Total={Show(usage.TotalTokenCount)} CachedInput={Show(usage.CachedInputTokenCount)} Reasoning={Show(usage.ReasoningTokenCount)}
                         """;
        Console.WriteLine($"  {source}: {counts}");
        foreach (var (key, value) in usage.AdditionalCounts ?? [])
            Console.WriteLine($"    AdditionalCounts[{key}]={value}");
    }

    UsageTokens tokens = mapper.Map(usage);
    string ledger = $"""
                     input={Show(tokens.Input)} cache_write={Show(tokens.CacheWrite)} cache_read={Show(tokens.CacheRead)} output={Show(tokens.Output)} reasoning={Show(tokens.Reasoning)}
                     """;
    Console.WriteLine($"  ledger: {ledger}");
}

static string Show(long? count) => count?.ToString() ?? "null";

// Prices a ledger (records written before prices were kept have no cost) and totals it per piece of work, per purpose,
// per run and in all.
// The containers can't see the PC's region, so its culture is written once into config/.env, which they all read.
static int WriteHostCulture(string name)
{
    if (name.Length == 0)
    {
        Console.Error.WriteLine(MessageText.Format(ProbeUserText.NoMachineCulture));
        return 1;
    }

    System.Globalization.RegionInfo region;
    try
    {
        var culture = System.Globalization.CultureInfo.GetCultureInfo(name);
        if (culture.IsNeutralCulture)
            throw new ArgumentException(MessageText.Format(ProbeUserText.LanguageWithoutRegion));
        region = new System.Globalization.RegionInfo(culture.Name);
    }
    catch (Exception ex) when (ex is ArgumentException or System.Globalization.CultureNotFoundException)
    {
        var noRegion = new CultureNamesNoRegionHoles(name, ex.Message);
        Console.Error.WriteLine(MessageText.Format(ProbeUserText.CultureNamesNoRegion, noRegion));
        return 1;
    }

    var cultureSettings = CoreSettingsGiven();
    var agent = cultureSettings.Agent;
    // The currency the host is told to show, kept before the region's own is worked out without it.
    string? configuredCurrency = agent.DisplayCurrency;
    agent.HostCulture = name;
    agent.DisplayCurrency = null;
    PriceTable prices = PriceTableLoader.Load(agent, cultureSettings.Limits.Host);
    ExchangeRates rates = ExchangeRatesLoader.Load(agent, prices.Currency, cultureSettings.Limits.Host);
    DisplayCurrency display = DisplayCurrency.Resolve(agent, prices.Currency, rates);

    var found = new CultureFoundHoles(name, region.TwoLetterISORegionName, region.ISOCurrencySymbol,
        region.CurrencySymbol);
    var rate = new RateFoundHoles(display.Base, display.Rate, display.Code, display.RateAsOf, rates.Source);
    var asCharged = new ShownAsChargedHoles(display.Base);
    Console.WriteLine(MessageText.Format(ProbeUserText.CultureFound, found));
    Console.WriteLine(display.Converts
        ? MessageText.Format(ProbeUserText.RateFound, rate)
        : MessageText.Format(ProbeUserText.ShownAsCharged, asCharged));

    if (EnvFile.Find(Environment.CurrentDirectory) is not { } envFile)
    {
        Console.Error.WriteLine(MessageText.Format(ProbeUserText.NoEnvFile));
        return 1;
    }

    bool replaced = EnvFile.Write(envFile, "Agent__HostCulture", name,
        MessageText.Format(ProbeUserText.HostCultureComment));
    var updated = new HostCultureUpdatedHoles(name, envFile);
    var added = new HostCultureAddedHoles(name, envFile);
    Console.WriteLine(replaced
        ? MessageText.Format(ProbeUserText.HostCultureUpdated, updated)
        : MessageText.Format(ProbeUserText.HostCultureAdded, added));
    if (configuredCurrency is { } other)
    {
        var overrides = new DisplayCurrencyOverridesHoles(other);
        Console.WriteLine(MessageText.Format(ProbeUserText.DisplayCurrencyOverrides, overrides));
    }

    Console.WriteLine(MessageText.Format(ProbeUserText.RestartHosts));
    return 0;
}

// The gaps between requests that share the prefix, and what each lifetime would have cost on them.
static void PrintCacheGaps(string path, PriceTable prices)
{
    IReadOnlyList<CacheGapGroup> groups = CacheGaps.Analyse(UsageReport.Read(path), prices);
    var header = new CacheGapsHeaderHoles(path, prices.AsOf ?? "(none)");
    var none = new CacheGapsNoneHoles(path);
    Console.WriteLine(MessageText.Format(ProbeUserText.CacheGapsHeader, header));
    if (groups.Count == 0) Console.WriteLine(MessageText.Format(ProbeUserText.CacheGapsNone, none));

    foreach (CacheGapGroup g in groups)
    {
        Console.WriteLine();
        var group = new CacheGapsGroupHoles(g.Host, g.Model, g.Requests, g.PrefixTokens.ToString("N0"));
        var gaps = new CacheGapsGapsHoles(g.Under5m, g.From5To60m, g.Over60m);
        Console.WriteLine(MessageText.Format(ProbeUserText.CacheGapsGroup, group));
        Console.WriteLine(MessageText.Format(ProbeUserText.CacheGapsGaps, gaps));
        foreach (var (lifetime, cost) in new[] { ("5 minutes", g.FiveMinutes), ("1 hour   ", g.OneHour) })
        {
            var spent = new CacheGapsLifetimeHoles(lifetime, cost.Writes, cost.Reads,
                cost.Cost is { } c ? Money(c) : "price unknown");
            Console.WriteLine(MessageText.Format(ProbeUserText.CacheGapsLifetime, spent));
        }

        if (g is not { FiveMinutes.Cost: { } five, OneHour.Cost: { } hour })
        {
            var noPrice = new CacheGapsNoPriceHoles(g.Model);
            Console.WriteLine(MessageText.Format(ProbeUserText.CacheGapsNoPrice, noPrice));
            continue;
        }

        if (g.Recommended == CacheLifetime.OneHour)
        {
            // The hour wins only when it costs less than five minutes did, so five is above zero for the share.
            var oneHour = new CacheGapsRecommendOneHourHoles(Money(five - hour), ((five - hour) / five).ToString("0%"));
            Console.WriteLine(MessageText.Format(ProbeUserText.CacheGapsRecommendOneHour, oneHour));
            continue;
        }

        var fiveMinutes = new CacheGapsRecommendFiveMinutesHoles(Money(hour - five));
        Console.WriteLine(MessageText.Format(ProbeUserText.CacheGapsRecommendFiveMinutes, fiveMinutes));
    }

    string Money(decimal amount) =>
        prices.Currency == "USD" ? $"${amount:0.0000}" : $"{amount:0.0000} {prices.Currency}";
}

static void PrintLedger(string path, PriceTable prices)
{
    var rows = UsageReport.Price(UsageReport.Read(path), prices).ToList();
    // A sub-session's roll-up stands for requests that are rows of their own in the ledger they ran on (this one,
    // when peers share a log folder as Puls and its subagent do), so it is listed, not totalled: a turn's own line
    // counts it; a ledger's totals count the requests.
    var rollUps = rows.Where(r => r.Purpose == UsagePurpose.SubSession).ToList();
    var records = rows.Except(rollUps).ToList();
    var models = records.Select(r => r.Model).Distinct().ToList();
    var summary = new LedgerSummaryHoles(path, records.Count, string.Join(", ", models), prices.AsOf ?? "(none)");
    Console.WriteLine(MessageText.Format(ProbeUserText.LedgerSummary, summary));
    if (rollUps.Count > 0)
    {
        UsageTotal delegated = UsageReport.Total("sub_session", rollUps);
        var listed = new LedgerRollUpsHoles(rollUps.Count, delegated.Requests,
            delegated.Cost is { } cost ? $"${cost:0.0000}" : "unknown");
        Console.WriteLine(MessageText.Format(ProbeUserText.LedgerRollUps, listed));
    }

    Section(MessageText.Format(ProbeUserText.SectionPerWork), UsageReport.Totals(records, UsageReport.WorkOf));
    Section(MessageText.Format(ProbeUserText.SectionPerPurpose), UsageReport.Totals(records, r => r.Purpose));
    Section(MessageText.Format(ProbeUserText.SectionPerRun), UsageReport.Totals(records, r => r.Run ?? "(no run)"));
    Section(MessageText.Format(ProbeUserText.SectionAll), [UsageReport.Total("all", records)]);

    void Section(string title, IReadOnlyList<UsageTotal> totals)
    {
        Console.WriteLine($"\n{title}");
        Console.WriteLine(
            $"  {"",-34} {"requests",8} {"input",11} {"cache w",9} {"cache r",9} {"output",8} {"cost",10}");
        foreach (UsageTotal t in totals)
        {
            string cost = t.Cost is { } charged ? $"${charged:0.0000}" : "unknown";
            string unpriced = t.Unpriced > 0 ? $"  ({t.Unpriced} unpriced)" : "";
            string row = $"""
                            {t.Key,-34} {t.Requests,8} {t.Input,11:N0} {t.CacheWrite,9:N0} {t.CacheRead,9:N0} {t.Output,8:N0} {cost,10}{unpriced}
                          """;
            Console.WriteLine(row);
        }
    }
}

// Core's settings from the probe's appsettings and the environment, as a host's builder reads them.
static CoreSettings CoreSettingsGiven() =>
    CoreSettingsBinding.From(Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
    {
        ContentRootPath = AppContext.BaseDirectory
    }).Configuration);
