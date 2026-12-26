using Anthropic.Models.Messages;
using LouisAgent.Core.Llm.UsageMapping;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.AI;
using SdkUsage = Anthropic.Models.Messages.Usage;

namespace LouisAgent.Core.Anthropic;

/// <summary>
/// Claude's usage, with the cache writes its adapter reports in <see cref="UsageDetails.AdditionalCounts"/>, and what
/// only the SDK's own usage says.
/// </summary>
public sealed class AnthropicUsageMapper : StandardUsageMapper
{
    internal const string CacheCreationKey = "CacheCreationInputTokens";

    protected override long? CacheWriteTokens(UsageDetails usage) =>
        usage.AdditionalCounts?.TryGetValue(CacheCreationKey, out long written) == true ? written : null;

    /// <summary>
    /// The writes split by lifetime are only on the SDK's own usage: the <see cref="Message"/> of a response, and on a
    /// stream the <c>message_start</c> event's message (the closing <c>message_delta</c> has the total only).
    /// </summary>
    public override bool Keeps(object raw) => SdkUsageOf(raw) is not null;

    public override UsageTokens Map(UsageDetails? usage, IReadOnlyList<object> raw)
    {
        UsageTokens tokens = Map(usage);
        // Not reported is null, never 0: with no writes reported there is nothing to split.
        if (tokens.CacheWrite is null) return tokens;
        return tokens with
        {
            CacheWrite1h = raw.Select(r => SdkUsageOf(r)?.CacheCreation).OfType<CacheCreation>().FirstOrDefault()
                ?.Ephemeral1hInputTokens
        };
    }

    /// <summary>A stream's opening event has counted the prompt already, each kind apart.</summary>
    public override UsageTokens? MapPrompt(IReadOnlyList<object> raw)
    {
        if (raw.Select(SdkUsageOf).OfType<SdkUsage>().FirstOrDefault() is not { } usage) return null;
        return new UsageTokens(usage.InputTokens, usage.CacheCreationInputTokens, usage.CacheReadInputTokens,
            Output: null, Reasoning: null, usage.CacheCreation?.Ephemeral1hInputTokens);
    }

    /// <summary>The SDK's own usage on a response or a stream's first event; nothing on anything else.</summary>
    private static SdkUsage? SdkUsageOf(object raw) => raw switch
    {
        Message message => message.Usage,
        RawMessageStreamEvent e when e.TryPickStart(out RawMessageStartEvent? start) => start.Message.Usage,
        _ => null,
    };
}
