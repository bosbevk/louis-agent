namespace LouisAgent.Core.Mcp.Messages.Holes.Connecting.Checks;

/// <summary>The holes of <see cref="McpCredentialsErrorMessage.CertificateNotApproved"/>.</summary>
/// <param name="Server">The server's name in the settings.</param>
/// <param name="Pin">The pin of the key it showed, as a person writes it.</param>
/// <param name="Key">The setting a person writes a pin in.</param>
public sealed record CertificateNotApprovedHoles(string Server, string Pin, string Key);
