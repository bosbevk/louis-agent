namespace LouisAgent.Accounts.Messages.Holes.Mail;

/// <summary>Who the reset code is for, and the code, both as the log content setting shows them.</summary>
public sealed record PasswordResetCodeHoles(string Email, string Code);
