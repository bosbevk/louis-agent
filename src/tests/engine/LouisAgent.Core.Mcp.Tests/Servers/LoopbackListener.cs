using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace LouisAgent.Core.Mcp.Tests.Servers;

/// <summary>
/// A port on this machine that takes a connection and no more: it swallows what comes, or shows a certificate nobody
/// trusts. Nothing it gets is ever an MCP message, so no tool can have run.
/// </summary>
internal sealed class LoopbackListener : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _closing = new();
    private readonly TaskCompletionSource _came = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Task _serving;

    private LoopbackListener(Func<Stream, CancellationToken, Task> treat)
    {
        _listener.Start();
        _serving = ServeAsync(treat);
    }

    /// <summary>Where it listens, over TLS, so a connection isn't made until the two have shaken hands.</summary>
    public Uri Address => new($"https://{_listener.LocalEndpoint}/mcp");

    /// <summary>Ends when somebody has knocked.</summary>
    public Task Came => _came.Task.WaitAsync(HeldRequests.Patience);

    /// <summary>One that takes a connection and never says a word on it.</summary>
    public static LoopbackListener ThatSwallows() => new((_, stop) => Task.Delay(Timeout.Infinite, stop));

    /// <summary>One that shows a certificate it signed itself.</summary>
    public static LoopbackListener ThatNobodyTrusts() => new(async (wire, stop) =>
    {
        using X509Certificate2 own = SignItself();
        var shown = new SslServerAuthenticationOptions { ServerCertificate = own };
        await using var secured = new SslStream(wire);
        await secured.AuthenticateAsServerAsync(shown, stop);
        await Task.Delay(Timeout.Infinite, stop);
    });

    /// <summary>An address of this machine where nothing listens.</summary>
    public static async Task<Uri> FindNobodyAsync()
    {
        await using LoopbackListener gone = ThatSwallows();
        return new Uri($"http://{gone.Address.Authority}/mcp");
    }

    /// <summary>Shuts the port, and every connection on it.</summary>
    public async ValueTask DisposeAsync()
    {
        await _closing.CancelAsync();
        _listener.Stop();
        await _serving;
        _closing.Dispose();
    }

    /// <summary>Takes one connection after another until it is shut.</summary>
    private async Task ServeAsync(Func<Stream, CancellationToken, Task> treat)
    {
        List<Task> treated = [];
        try
        {
            while (true)
            {
                TcpClient caller = await _listener.AcceptTcpClientAsync(_closing.Token);
                _came.TrySetResult();
                treated.Add(TreatAsync(caller, treat));
            }
        }
        catch (Exception) when (_closing.IsCancellationRequested)
        {
            await Task.WhenAll(treated);
        }
    }

    /// <summary>Does to one connection what this listener does, and closes it.</summary>
    private async Task TreatAsync(TcpClient caller, Func<Stream, CancellationToken, Task> treat)
    {
        using (caller)
        {
            try
            {
                await treat(caller.GetStream(), _closing.Token);
            }
            catch (Exception)
            {
                // The caller hung up, or this is being shut: either way the connection is over.
            }
        }
    }

    /// <summary>A certificate for this machine, signed by nobody but itself.</summary>
    private static X509Certificate2 SignItself()
    {
        using var key = RSA.Create(2048);
        var asked = new CertificateRequest("CN=127.0.0.1", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using X509Certificate2 signed = asked.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddDays(1));

        // Windows serves only a key it has been given as a file would give it.
        return X509CertificateLoader.LoadPkcs12(signed.Export(X509ContentType.Pkcs12), password: null);
    }
}
