namespace LouisAgent.Web.Evals.Client.Addresses;

/// <summary>A run's links on the admin's pages, at the admin's own addresses for that eval and run.</summary>
public sealed record AdminRunAddresses(string Eval, string Run) : IRunAddresses
{
    /// <inheritdoc/>
    public string ConversationPageOf(string conversation, int? repeat = null) =>
        EvalAddress.ConversationPageOf(Eval, Run, conversation, repeat);
}
