using LouisAgent.Web.Evals.Client.Addresses;

namespace LouisAgent.Web.Evals.Public.Runs;

/// <summary>
/// A run's links on the public pages, under the site's own /evals: a conversation's page, and a repeat's one level
/// deeper. The site publishes one run, so no address names it.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0107-every-section-has-an-address.md">ADR 0107: every section has an address</seealso>
public sealed record PublicRunAddresses : IRunAddresses
{
    /// <summary>The public Evals page, which every conversation's page leads back to.</summary>
    public const string EvalsPage = "/evals";

    /// <summary>Where the published run's conversations are.</summary>
    public const string ConversationsPage = "/evals/run";

    /// <inheritdoc/>
    public string ConversationPageOf(string conversation, int? repeat = null) =>
        repeat is null
            ? $"{ConversationsPage}/{Uri.EscapeDataString(conversation)}"
            : $"{ConversationsPage}/{Uri.EscapeDataString(conversation)}/{repeat}";
}
