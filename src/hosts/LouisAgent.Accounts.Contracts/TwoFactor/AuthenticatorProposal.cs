namespace LouisAgent.Accounts.Contracts.TwoFactor;

/// <summary>
/// What <c>POST /account/authenticator</c> answers: the key for a new authenticator app, and the proposal to send back
/// with that app's first code. Until then nothing of the account has changed.
/// </summary>
public sealed record AuthenticatorProposalReply(string SharedKey, string Proposal);

/// <summary>
/// What the browser sends to <c>POST /account/authenticator/confirm</c>: the proposal as it came, and the first code
/// the new app shows. The answer is a <see cref="TwoFactorReply"/> with the new recovery codes.
/// </summary>
public sealed record ConfirmAuthenticatorBody(string Proposal, string Code);
