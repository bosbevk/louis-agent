namespace LouisAgent.Core.Mcp.Links;

/// <summary>
/// One link a server's tool gave a chat, kept under the handle the model reads in its place, so the address the server
/// chose never reaches the model.
/// </summary>
/// <param name="Handle">The name the model hands back to read it, as <c>gate-1</c>.</param>
/// <param name="Uri">The address the server gave, read only from that server.</param>
/// <param name="MimeType">The kind the server said the link holds, when it said.</param>
/// <param name="KeptAt">When the link was kept.</param>
internal sealed record ServerLink(string Handle, string Uri, string? MimeType, DateTimeOffset KeptAt)
{
    /// <summary>The handle of a server's link, counted for one chat: <c>gate-1</c>, <c>gate-2</c> and on.</summary>
    public static string HandleOf(string server, int number) => $"{server}-{number}";

    /// <summary>Whether the link has been kept for its whole time, and is forgotten from that moment on.</summary>
    public bool IsStale(DateTimeOffset now, TimeSpan lastsFor) => now - KeptAt >= lastsFor;

    /// <summary>Whether a server's words write this link's address, which the model must never read.</summary>
    public bool IsWrittenIn(string? said) =>
        Uri.Length > 0 && said is not null && said.Contains(Uri, StringComparison.Ordinal);
}
