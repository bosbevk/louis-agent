using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;

namespace LouisAgent.Core.Mcp.Tests.Servers.Credentials;

/// <summary>
/// The made-up server can serve https with the certificate a test hands it, and be started again on the same port with
/// the next one, so a test can show a client what changed and what didn't.
/// </summary>
public class MadeUpServerTests
{
    /// <summary>
    /// A server given a certificate answers at an https address, and one given none at an http address.
    /// </summary>
    [Test]
    public async Task AServer_GivenACertificate_AnswersAtAnHttpsAddress()
    {
        using X509Certificate2 certificate = MadeCertificate.OnANewKey();
        await using MadeUpServer secured = await MadeUpServer.StartAsync(certificate: certificate);
        await using MadeUpServer plain = await MadeUpServer.StartAsync();

        Assert.Multiple(() =>
        {
            Assert.That(secured.Address.Scheme, Is.EqualTo(Uri.UriSchemeHttps));
            Assert.That(plain.Address.Scheme, Is.EqualTo(Uri.UriSchemeHttp));
        });
    }

    /// <summary>
    /// A certificate no authority vouched for is refused by the usual validation: the chain has errors, and the
    /// handshake fails as an authentication that failed. The operating system's own wording is not asserted.
    /// </summary>
    [Test]
    public async Task ASelfSignedCertificate_IsRefused_ByTheUsualValidation()
    {
        using X509Certificate2 certificate = MadeCertificate.OnANewKey();
        await using MadeUpServer server = await MadeUpServer.StartAsync(certificate: certificate);
        SslPolicyErrors? seen = null;
        using var sockets = new SocketsHttpHandler
        {
            SslOptions = new SslClientAuthenticationOptions
            {
                // The usual validation: only a certificate with no error is accepted.
                RemoteCertificateValidationCallback = (_, _, _, errors) =>
                {
                    seen = errors;
                    return errors == SslPolicyErrors.None;
                },
            },
        };
        using var client = new HttpClient(sockets);

        var refused = Assert.ThrowsAsync<HttpRequestException>(async () => await client.GetAsync(server.Address));

        Assert.Multiple(() =>
        {
            Assert.That(seen,
                Is.Not.Null.And.Matches<SslPolicyErrors?>(errors =>
                    errors!.Value.HasFlag(SslPolicyErrors.RemoteCertificateChainErrors)));
            Assert.That(refused.InnerException, Is.TypeOf<AuthenticationException>());
        });
    }

    /// <summary>
    /// The certificate a client sees is the one the server was handed, and after it is started again with another it
    /// is the other, on the same port and the same address.
    /// </summary>
    [Test]
    public async Task AServerStartedAgain_WithAnotherCertificate_ServesItOnTheSamePort()
    {
        using X509Certificate2 first = MadeCertificate.OnANewKey();
        using X509Certificate2 next = MadeCertificate.OnANewKey();
        await using MadeUpServer server = await MadeUpServer.StartAsync(certificate: first);
        Uri address = server.Address;
        string seenFirst = await ThumbprintSeenAsync(address);

        await server.StopAsync();
        await server.StartAgainAsync(next);
        string seenNext = await ThumbprintSeenAsync(address);

        Assert.Multiple(() =>
        {
            Assert.That(seenFirst, Is.EqualTo(first.Thumbprint));
            Assert.That(seenNext, Is.EqualTo(next.Thumbprint));
            Assert.That(server.Address, Is.EqualTo(address));
        });
    }

    /// <summary>A server started again with none given keeps the certificate it had.</summary>
    [Test]
    public async Task AServerStartedAgain_WithNoCertificate_KeepsTheOneItHad()
    {
        using X509Certificate2 certificate = MadeCertificate.OnANewKey();
        await using MadeUpServer server = await MadeUpServer.StartAsync(certificate: certificate);

        await server.StopAsync();
        await server.StartAgainAsync();

        Assert.That(await ThumbprintSeenAsync(server.Address), Is.EqualTo(certificate.Thumbprint));
    }

    /// <summary>
    /// The thumbprint of the certificate a new connection to this address is shown, whoever vouches for it.
    /// </summary>
    private static async Task<string> ThumbprintSeenAsync(Uri address)
    {
        string? seen = null;
        using var sockets = new SocketsHttpHandler
        {
            SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, certificate, _, _) =>
                {
                    seen = certificate is X509Certificate2 shown ? shown.Thumbprint : certificate?.GetCertHashString();
                    return true;
                },
            },
        };
        using var client = new HttpClient(sockets);

        using HttpResponseMessage _ = await client.GetAsync(address);

        return seen ?? "";
    }
}
