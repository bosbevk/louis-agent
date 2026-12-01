namespace LouisAgent.Accounts.Messages.Holes.Mail;

/// <summary>Who the reset mail is for, and its link, both as the log content setting shows them.</summary>
public sealed record PasswordResetLinkHoles(string Email, string Link);
