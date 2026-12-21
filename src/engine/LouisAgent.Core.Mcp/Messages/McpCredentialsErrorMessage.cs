using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Connecting.Checks;
using LouisAgent.Core.Mcp.Messages.Holes.Settings.Credentials;

namespace LouisAgent.Core.Mcp.Messages;

/// <summary>
/// What is wrong with a server's pins or its token, as the host starts or as a request is stopped: which setting's
/// key, and what it should be. None holds a server's address or a token.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0146-a-server-is-trusted-by-its-pin-and-given-a-products-token.md">ADR 0146: a server is trusted by its pin and given a product's token</seealso>
public enum McpCredentialsErrorMessage
{
    [Description("""
        {Key} isn't a pin: write the SHA-256 of the server's public key as 64 hexadecimal characters; it is left out here
        """)]
    [Holes(typeof(PinNotReadHoles))]
    PinNotRead,

    [Description("""
        {Key} is set for an address that is plain http, which shows no certificate to pin: use an https address, or take the pins out
        """)]
    [Holes(typeof(PinOnPlainHttpHoles))]
    PinOnPlainHttp,

    [Description("""
        {Key} is true for an address that is plain http, and a token goes only over https: use an https address, or set it to false
        """)]
    [Holes(typeof(TokenOnPlainHttpHoles))]
    TokenOnPlainHttp,

    [Description("""
        {Key} is true, but this host registers no IServerTokens to give the token: register one in the host's services, or set the key to false
        """)]
    [Holes(typeof(TokenSourceMissingHoles))]
    TokenSourceMissing,

    [Description("""
        {Server}'s certificate showed a key that isn't approved, so nothing was sent to it. If that key is the server's, write its pin in {Key}: {Pin}
        """)]
    [Holes(typeof(CertificateNotApprovedHoles))]
    CertificateNotApproved,

    [Description("""
        No token was given for a request to {Server}, so nothing was sent to it: {Reason}
        """)]
    [Holes(typeof(TokenNotGivenHoles))]
    TokenNotGiven,

    [Description("""
        the address is plain http
        """)]
    TokenNotGivenOverPlainHttp,

    [Description("""
        the product's IServerTokens failed
        """)]
    TokenSourceFailed,

    [Description("""
        the product's IServerTokens didn't answer in time
        """)]
    TokenSourceTookTooLong,

    [Description("""
        the product's IServerTokens gave none
        """)]
    TokenSourceGaveNone,

    [Description("""
        the token the product's IServerTokens gave is empty, or holds a space, a line break or a character outside ASCII, which no header can carry
        """)]
    TokenUnfitForAHeader,

    [Description("""
        {Server} refused the token it was given, answering {Status} with the error code {Error}, so nothing was done; the product's IServerTokens was told, so that the next request asks it for a fresh one
        """)]
    [Holes(typeof(TokenRefusedHoles))]
    TokenRefused,

    [Description("""
        {Server} refused the token it was given, answering {Status} with no error code RFC 6750 names, so nothing was done; the product's IServerTokens was told, so that the next request asks it for a fresh one
        """)]
    [Holes(typeof(TokenRefusedWithoutErrorCodeHoles))]
    TokenRefusedWithoutErrorCode,
}
