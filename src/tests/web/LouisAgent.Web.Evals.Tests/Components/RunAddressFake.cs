using LouisAgent.Web.Evals.Client.Addresses;

namespace LouisAgent.Web.Evals.Tests.Components;

/// <summary>Addresses no real page gives, so a test can see a part link where it was told to and nowhere else.</summary>
internal sealed class RunAddressFake : IRunAddresses
{
    /// <summary>A conversation at <c>/somewhere/{conversation}</c>, and a repeat one part further.</summary>
    public string ConversationPageOf(string conversation, int? repeat = null) =>
        repeat is null ? $"/somewhere/{conversation}" : $"/somewhere/{conversation}/{repeat}";
}
