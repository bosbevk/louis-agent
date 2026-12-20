namespace LouisAgent.Core.Mcp.Messages.Holes.Links.Reader;

/// <summary>
/// The server a link reader reads from, a handle to show, and how long and how many of its links it keeps, with the
/// kinds it keeps as files.
/// </summary>
public sealed record LinkReaderDescriptionHoles(
    string Server,
    string Example,
    string LastFor,
    string Kept,
    string Kinds);
