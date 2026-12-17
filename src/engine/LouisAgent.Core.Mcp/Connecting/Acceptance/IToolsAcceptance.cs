using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Connecting.Acceptance;

/// <summary>
/// Whether a server's tools are still the ones a person accepted, which the connection asks before a call goes out.
/// </summary>
/// <remarks>
/// Separated Interface (Fowler): the connection needs the answer, and what knows it is built on the connection. So the
/// question is declared here and answered there, and the dependencies run one way.
/// </remarks>
/// <seealso href="https://martinfowler.com/eaaCatalog/separatedInterface.html">Martin Fowler: Separated Interface</seealso>
internal interface IToolsAcceptance
{
    /// <summary>The server gave this list, and gives itself this version.</summary>
    void Take(IReadOnlyList<Tool> list, string? version);

    /// <summary>Goes on quietly unless the last list was refused.</summary>
    /// <exception cref="ToolsNotAcceptedException">The last list isn't the one a person accepted.</exception>
    void ThrowIfRefused();
}
