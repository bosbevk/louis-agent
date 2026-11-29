namespace LouisAgent.Acp.TestHost;

/// <summary>
/// Something the host holds, which writes <see cref="Line"/> to stdout when the host disposes it. Stdout is where the
/// server's replies go too, so the test can see that every reply came before the host was disposed.
/// </summary>
public sealed class DisposalWitness : IDisposable
{
    /// <summary>The line it writes, which no JSON-RPC message can be.</summary>
    public const string Line = "#host-disposed";

    /// <summary>Says the host has let it go.</summary>
    public void Dispose()
    {
        Console.Out.WriteLine(Line);
        Console.Out.Flush();
    }
}
