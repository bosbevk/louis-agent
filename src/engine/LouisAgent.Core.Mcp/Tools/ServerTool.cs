using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Agent.Tools.Origins;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Calls;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tools;

/// <summary>
/// Another server's tool as one of the agent's own: under its server's name, in the server's words, and marked with
/// where it came from.
/// </summary>
/// <remarks>
/// Adapter (Gang of Four): the engine calls an <see cref="AIFunction"/>, and this turns that into a call to the server.
/// It asks the connection each time and never holds a client, so a server that restarts serves an open chat again.
/// </remarks>
/// <param name="server">The server's name in the settings.</param>
/// <param name="tool">The tool as the server listed it.</param>
/// <param name="trusted">Whether the settings trust what the server says of its tools.</param>
/// <param name="connection">The way to the server.</param>
/// <seealso href="https://refactoring.guru/design-patterns/adapter">Refactoring.Guru: Adapter</seealso>
internal sealed class ServerTool(string server, Tool tool, bool trusted, ServerConnection connection) : AIFunction
{
    /// <summary>The name the model calls it by, its server's first.</summary>
    public override string Name { get; } = ServerToolName.Of(server, tool.Name);

    /// <summary>The server's own words for it.</summary>
    public override string Description => tool.Description ?? "";

    /// <summary>The server's own schema of its arguments.</summary>
    public override JsonElement JsonSchema => tool.InputSchema;

    /// <summary>Where it came from, and what it does to the world when its server's word counts.</summary>
    public override IReadOnlyDictionary<string, object?> AdditionalProperties { get; } =
        PropertiesOf(new ToolOrigin(server), ServerToolEffect.Of(tool, trusted));

    /// <summary>Calls the server's tool, and gives its answer as the model reads it.</summary>
    /// <exception cref="InvalidOperationException">The tool answered that it failed.</exception>
    protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments,
        CancellationToken cancellationToken)
    {
        CallToolResult answer = await connection.CallAsync(tool.Name, arguments, cancellationToken);
        if (answer.IsError is true)
        {
            // Thrown, since a failure that is handed back reads as an answer, to the model and on the record.
            var failed = new ToolFailedHoles(Name);
            throw new InvalidOperationException(MessageText.Format(McpServersErrorMessage.ToolFailed, failed));
        }

        // A JSON text, as .NET's own functions hand theirs back, so a recorded answer is played back to the same bytes.
        string read = ServerToolAnswer.Of(answer, Name).Text;
        return JsonSerializer.SerializeToElement(read, AIJsonUtilities.DefaultOptions);
    }

    /// <summary>What the function carries for its readers; a tool with no effect leaves that out.</summary>
    private static Dictionary<string, object?> PropertiesOf(ToolOrigin origin, ToolEffect? effect)
    {
        var carried = new Dictionary<string, object?> { [ToolOrigin.Key] = origin };
        if (effect is not null) carried[ToolEffect.Key] = effect;
        return carried;
    }
}
