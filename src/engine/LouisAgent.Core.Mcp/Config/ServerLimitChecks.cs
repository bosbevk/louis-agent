using System.Globalization;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Settings.Limits;

namespace LouisAgent.Core.Mcp.Config;

/// <summary>
/// Checks the servers' limits: each above zero, and a list that may take at least as long as its connection.
/// </summary>
internal static class ServerLimitChecks
{
    /// <summary>Every check that fails for these limits, each naming its key.</summary>
    public static List<string> FindFailures(McpServerLimits limits)
    {
        List<string> failures = [];
        NotAboveZero(failures, nameof(McpServerLimits.ConnectTimeout), limits.ConnectTimeout);
        NotAboveZero(failures, nameof(McpServerLimits.ListTimeout), limits.ListTimeout);
        NotAboveZero(failures, nameof(McpServerLimits.CallTimeout), limits.CallTimeout);
        NotAboveZero(failures, nameof(McpServerLimits.AskAgainEvery), limits.AskAgainEvery);
        NotAboveZero(failures, nameof(McpServerLimits.ListAgainEvery), limits.ListAgainEvery);
        NotAboveZero(failures, nameof(McpServerLimits.ReplyBytes), limits.ReplyBytes);

        // A list limit at zero or below is already refused above.
        if (limits.ListTimeout > TimeSpan.Zero && limits.ListTimeout < limits.ConnectTimeout)
        {
            var shorter = new ListLimitShorterThanConnectHoles(KeyOf(nameof(McpServerLimits.ListTimeout)),
                limits.ListTimeout, limits.ConnectTimeout);
            failures.Add(MessageText.Format(McpServersErrorMessage.ListLimitShorterThanConnect, shorter));
        }

        return failures;
    }

    /// <summary>Refuses a limit that is zero or below, naming its key and the value set.</summary>
    private static void NotAboveZero<T>(List<string> failures, string limit, T value)
        where T : IComparable<T>, IFormattable
    {
        if (value.CompareTo(default!) > 0) return;

        var refused = new LimitNotPositiveHoles(KeyOf(limit), value.ToString(null, CultureInfo.InvariantCulture));
        failures.Add(MessageText.Format(McpServersErrorMessage.LimitNotPositive, refused));
    }

    /// <summary>The key of one limit, as <c>McpServers:Limits:CallTimeout</c>.</summary>
    private static string KeyOf(string limit) => $"{McpServerLimits.Section}:{limit}";
}
