using LouisAgent.Abstractions.Logging;
using LouisAgent.Packs.Leads.Messages;
using LouisAgent.Packs.Leads.Messages.Holes.Log;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Packs.Leads.Sending;

/// <summary>
/// The sender until there's a key: the lead goes to the log, whole, so the PC and the tests send nothing and you can
/// still see what the guide would have sent.
/// </summary>
/// <remarks>
/// Null Object behind <see cref="ILeadSender"/>: the tool and the voice work end to end with no mail service, and the
/// real sender is one more class behind the same interface.
/// </remarks>
public sealed class LogLeadSender(ILogger<LogLeadSender> log) : ILeadSender
{
    /// <summary>The console's bracket for these lines.</summary>
    private const string Tag = "LEAD";

    /// <inheritdoc />
    public bool Mails => false;

    /// <inheritdoc />
    public Task SendAsync(Lead lead, CancellationToken cancellationToken)
    {
        string at = lead.At.ToString("u");

        if (lead.Demonstration)
        {
            var demoHoles = new DemoLeadLoggedHoles(lead.Name, lead.Contact, lead.Wants, at);
            log.Log(LogLevel.Information, LeadsLogMessage.LoggedDemo, demoHoles, tag: Tag);
            return Task.CompletedTask;
        }

        var holes = new LeadLoggedHoles(lead.Name, lead.Contact, lead.Wants, at);
        log.Log(LogLevel.Information, LeadsLogMessage.Logged, holes, tag: Tag);
        return Task.CompletedTask;
    }
}
