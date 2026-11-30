using System.Text.Json;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Approvals.Answers;

/// <summary>
/// A call's own copy: the same id, name and arguments, with nothing shared with the call it copies, so whatever marks
/// the copy leaves the original as it was.
/// </summary>
internal static class FunctionCallCopy
{
    /// <summary>A copy of the call, not yet marked by anything.</summary>
    public static FunctionCallContent Of(FunctionCallContent call) =>
        new(call.CallId, call.Name, ArgumentsCopy(call.Arguments));

    /// <summary>
    /// The call's arguments, written and read back as a stored chat's are, so nothing nested is shared.
    /// </summary>
    private static Dictionary<string, object?>? ArgumentsCopy(IDictionary<string, object?>? arguments)
    {
        if (arguments is null) return null;
        var written = JsonSerializer.SerializeToElement(arguments, AIJsonUtilities.DefaultOptions);
        return written.EnumerateObject().ToDictionary(argument => argument.Name,
            object? (argument) => argument.Value.Clone(), StringComparer.Ordinal);
    }
}
