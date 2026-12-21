using System.Globalization;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Settings.Limits;

namespace LouisAgent.Core.Mcp.Config;

/// <summary>
/// Checks the servers' limits: each above zero and no longer than can be waited for, a list allowed at least as long as
/// its connection, and a call allowed longer than its connection.
/// </summary>
internal static class ServerLimitChecks
{
    /// <summary>
    /// The longest time a connection is waited for in .NET, close to 25 days. A longer one is no limit: it fails each
    /// time it is used, long after the host has started.
    /// </summary>
    private static readonly TimeSpan LongestWait = TimeSpan.FromMilliseconds(int.MaxValue);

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
        NotAboveZero(failures, nameof(McpServerLimits.LinksKept), limits.LinksKept);
        NotAboveZero(failures, nameof(McpServerLimits.LinksLastFor), limits.LinksLastFor);

        TooLong(failures, nameof(McpServerLimits.ConnectTimeout), limits.ConnectTimeout);
        TooLong(failures, nameof(McpServerLimits.ListTimeout), limits.ListTimeout);
        TooLong(failures, nameof(McpServerLimits.CallTimeout), limits.CallTimeout);
        TooLong(failures, nameof(McpServerLimits.AskAgainEvery), limits.AskAgainEvery);
        TooLong(failures, nameof(McpServerLimits.ListAgainEvery), limits.ListAgainEvery);

        // A list limit at zero or below is already refused above.
        if (limits.ListTimeout > TimeSpan.Zero && limits.ListTimeout < limits.ConnectTimeout)
        {
            var shorter = new ListLimitShorterThanConnectHoles(KeyOf(nameof(McpServerLimits.ListTimeout)),
                limits.ListTimeout, limits.ConnectTimeout);
            failures.Add(MessageText.Format(McpServersErrorMessage.ListLimitShorterThanConnect, shorter));
        }

        // A call limit at zero or below is already refused above. One no longer would end a call whose connection or
        // token never came as one that may have run, before the connect limit could say that nothing left.
        if (limits.CallTimeout > TimeSpan.Zero && limits.CallTimeout <= limits.ConnectTimeout)
        {
            var noLonger = new CallLimitNoLongerThanConnectHoles(KeyOf(nameof(McpServerLimits.CallTimeout)),
                limits.CallTimeout, KeyOf(nameof(McpServerLimits.ConnectTimeout)), limits.ConnectTimeout);
            failures.Add(MessageText.Format(McpServersErrorMessage.CallLimitNoLongerThanConnect, noLonger));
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

    /// <summary>Refuses a time that can't be waited for, naming its key and the value set.</summary>
    private static void TooLong(List<string> failures, string limit, TimeSpan value)
    {
        if (value <= LongestWait) return;

        var tooLong = new LimitTooLongHoles(KeyOf(limit), value, LongestWait);
        failures.Add(MessageText.Format(McpServersErrorMessage.LimitTooLong, tooLong));
    }

    /// <summary>The key of one limit, as <c>McpServers:Limits:CallTimeout</c>.</summary>
    private static string KeyOf(string limit) => $"{McpServerLimits.Section}:{limit}";
}
