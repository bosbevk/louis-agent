using System.Net;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Logging.Content;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Messages.Holes.Mail;
using LouisAgent.Accounts.Users;
using Microsoft.AspNetCore.Identity;

namespace LouisAgent.Accounts.Mail;

/// <summary>
/// The mail sender until there's a real one: the confirmation link, the reset link or the reset code goes to the
/// log, as <c>Agent:LogContent</c> shows values, so a hosted instance never writes a link anyone could use.
/// </summary>
/// <remarks>
/// Null Object behind Identity's own seam, <see cref="IEmailSender{TUser}"/>: registration and reset work end to end
/// today, and a real sender is one more class behind the same interface, with nothing else to change.
/// </remarks>
public sealed class LogEmailSender(ILogger<LogEmailSender> log) : IEmailSender<AccountUser>
{
    /// <summary>The console's bracket for these lines.</summary>
    private const string Tag = "MAIL";

    /// <summary>The link that confirms a new account's email.</summary>
    public Task SendConfirmationLinkAsync(AccountUser user, string email, string confirmationLink)
    {
        var mail = new ConfirmationLinkHoles(LogContent.Of(email), LogContent.Of(Plain(confirmationLink)));
        log.Log(LogLevel.Information, AccountLogMessage.ConfirmationLink, mail, tag: Tag);
        return Task.CompletedTask;
    }

    /// <summary>The link that opens the password reset page.</summary>
    public Task SendPasswordResetLinkAsync(AccountUser user, string email, string resetLink)
    {
        var mail = new PasswordResetLinkHoles(LogContent.Of(email), LogContent.Of(Plain(resetLink)));
        log.Log(LogLevel.Information, AccountLogMessage.PasswordResetLink, mail, tag: Tag);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Identity writes a link for an HTML mail (<c>&amp;amp;</c>); a log line wants one you can click.
    /// </summary>
    private static string Plain(string link) => WebUtility.HtmlDecode(link);

    /// <summary>The code Identity's API hands out instead of a link, when a client asks for one.</summary>
    public Task SendPasswordResetCodeAsync(AccountUser user, string email, string resetCode)
    {
        var mail = new PasswordResetCodeHoles(LogContent.Of(email), LogContent.Of(resetCode));
        log.Log(LogLevel.Information, AccountLogMessage.PasswordResetCode, mail, tag: Tag);
        return Task.CompletedTask;
    }
}
