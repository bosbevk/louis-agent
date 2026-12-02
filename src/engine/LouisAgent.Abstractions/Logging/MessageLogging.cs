using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Messages.Holes.Errors;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Abstractions.Logging;

/// <summary>
/// Logging a message enum member (an area's <c>{Area}LogMessage</c>, or a host's own): its template is the message
/// template, so the logger keeps each hole as a field.
/// </summary>
public static class MessageLogging
{
    /// <summary>The scope property that carries a line's tag.</summary>
    public const string TagProperty = "Tag";

    /// <summary>
    /// Logs <paramref name="message"/> with the values of its holes record's properties, in the template's order, so a
    /// name can't drift from its argument; a hole without a value throws, as in <see cref="MessageText.Format"/>.
    /// <paramref name="tag"/> replaces the level in the console's brackets (<c>[MCP]</c>, <c>[TOOL]</c>).
    /// </summary>
    public static void Log(this ILogger logger, LogLevel level, Enum message, object? values = null,
        Exception? exception = null,
        string? tag = null)
    {
        string template = MessageText.Template(message);
        object?[] arguments = MessageText.Holes(template).Select(hole => ValueOf(message, values, hole)).ToArray();
        if (tag is null)
        {
            logger.Log(level, exception, template, arguments);
            return;
        }

        using (logger.BeginScope(new Dictionary<string, object> { [TagProperty] = tag }))
            logger.Log(level, exception, template, arguments);
    }

    /// <summary>One hole's value from the holes record; a hole the record doesn't fill throws.</summary>
    private static object? ValueOf(Enum message, object? values, string hole)
    {
        var missing = new MessageNeedsValueHoles(MessageText.Name(message), $"{{{hole}}}");
        return values?.GetType().GetProperty(hole) is { } property
            ? property.GetValue(values)
            : throw new ArgumentException(MessageText.Format(TextErrorMessage.MessageNeedsValue, missing),
                nameof(values));
    }
}
