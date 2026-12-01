namespace LouisAgent.Accounts.Messages.Holes.Mail;

/// <summary>Who the confirmation mail is for, and its link, both as the log content setting shows them.</summary>
public sealed record ConfirmationLinkHoles(string Email, string Link);
