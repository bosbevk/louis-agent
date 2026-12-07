using LouisAgent.Abstractions.Tools;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Turns;

/// <summary>
/// When a tool ends the turn: it is marked <see cref="EndsTurnAttribute"/> (a tool that asks the person, such as a
/// choice or a form) and it worked. A refused call ended nothing, since the model will ask again.
/// </summary>
/// <remarks>
/// Extract Function (Fowler), shared: the tool-call guard stops the turn by this rule, and the turn runner counts an
/// answer closed by it, so a form owes no choices beside it. One rule in one place means the turn that stopped and
/// the answer that counts as closed can't drift apart.
/// </remarks>
public static class TurnEnding
{
    /// <summary>Whether this tool's result ends the turn.</summary>
    public static bool Ends(AIFunction function, string result) => EndsTurn(function) && !Refused(result);

    /// <summary>
    /// Whether the answer called this tool and the call worked: a call its tool refused did nothing, so whatever it
    /// was owed for is still owed.
    /// </summary>
    public static bool Worked(IReadOnlyList<AIContent> answer, string tool)
    {
        var results = answer.OfType<FunctionResultContent>().ToList();
        return answer.OfType<FunctionCallContent>().Where(call => call.Name == tool).Any(call =>
            results.Any(result => result.CallId == call.CallId && !Refused(result.Result?.ToString() ?? "")));
    }

    /// <summary>A tool's result that says it refused the call, as every tool's error does.</summary>
    private static bool Refused(string result) => result.StartsWith("Error:", StringComparison.Ordinal);

    /// <summary>Whether this is a tool that ends the turn when it works.</summary>
    public static bool EndsTurn(AIFunction function) =>
        function.UnderlyingMethod?.IsDefined(typeof(EndsTurnAttribute), inherit: true) == true;

    /// <summary>
    /// Whether an answer ended the turn with one of the turn's tools: a call made, and its result one that ends.
    /// </summary>
    public static bool Ended(IReadOnlyList<AIContent> answer, IEnumerable<AITool>? tools)
    {
        var functions = tools?.OfType<AIFunction>().ToList() ?? [];
        var results = answer.OfType<FunctionResultContent>().ToList();
        return answer.OfType<FunctionCallContent>().Any(call => EndedBy(call, functions, results));
    }

    /// <summary>
    /// Whether the person's message is one of the identity's stops, alone or with the page's context after a blank
    /// line, as the hosts send it: a stop owes no closing tool.
    /// </summary>
    public static bool Stopped(string message, IReadOnlyList<string>? stops)
    {
        if (stops is not { Count: > 0 }) return false;
        // The person's own words come first; a host adds the page's context after a blank line.
        int context = message.IndexOf("\n\n", StringComparison.Ordinal);
        string words = (context < 0 ? message : message[..context]).Trim();
        return stops.Any(stop => string.Equals(stop.Trim(), words, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Whether this one call ended the turn: its tool is one that ends, and its result says it worked.
    /// </summary>
    private static bool EndedBy(FunctionCallContent call, List<AIFunction> functions,
        List<FunctionResultContent> results)
    {
        var function = functions.FirstOrDefault(f => f.Name == call.Name);
        if (function is null) return false;
        return results.Any(result => result.CallId == call.CallId && Ends(function, result.Result?.ToString() ?? ""));
    }
}
