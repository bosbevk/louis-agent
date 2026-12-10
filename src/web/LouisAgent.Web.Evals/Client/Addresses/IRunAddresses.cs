namespace LouisAgent.Web.Evals.Client.Addresses;

/// <summary>Where a run's links go: a conversation's page, and a repeat's.</summary>
/// <remarks>
/// Strategy. A conversation's row and the repeat switch draw the same on every page, but where they link depends on
/// the page that draws them, so each page hands its addresses down once and the parts only ask. Without it, every
/// part would take a flag and branch on which page it sits in.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0107-every-section-has-an-address.md">ADR 0107: every section has an address</seealso>
public interface IRunAddresses
{
    /// <summary>A conversation's page, at a repeat; with none, the page picks the repeat to open.</summary>
    string ConversationPageOf(string conversation, int? repeat = null);
}
