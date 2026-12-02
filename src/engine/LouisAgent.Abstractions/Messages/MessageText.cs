using System.Collections.Concurrent;
using System.ComponentModel;
using System.Reflection;
using System.Text.RegularExpressions;
using LouisAgent.Abstractions.Messages.Holes.Errors;

namespace LouisAgent.Abstractions.Messages;

/// <summary>
/// The text of every message, kept in message enums: each member's <see cref="DescriptionAttribute"/> is a template
/// with named holes, filled from the holes record the member names (src/docs/CLAUDE.md, *Messages and logging*).
/// </summary>
public static partial class MessageText
{
    private static readonly ConcurrentDictionary<Enum, string> Templates = new();

    /// <summary>The member's template, holes unfilled: for a structured logger, which fills them itself.</summary>
    public static string Template(Enum message) => Templates.GetOrAdd(message, Read);

    /// <summary>
    /// The member's text with its holes filled from <paramref name="values"/>' properties of the same names, as
    /// <c>Format(ConfigErrorMessage.UnknownCacheTtl, unknown)</c> with its holes record. A hole without a value throws,
    /// so a message never goes out with a gap in it.
    /// </summary>
    public static string Format(Enum message, object? values = null)
    {
        string template = Template(message);
        return Hole().Replace(template, match =>
        {
            string name = match.Groups[1].Value;
            PropertyInfo? property = values?.GetType().GetProperty(name);
            var missing = new MessageNeedsValueHoles(Name(message), $"{{{name}}}");
            if (property is null)
                throw new ArgumentException(Format(TextErrorMessage.MessageNeedsValue, missing), nameof(values));
            return Convert.ToString(property.GetValue(values), System.Globalization.CultureInfo.InvariantCulture) ?? "";
        });
    }

    /// <summary>The names of a template's holes, in order.</summary>
    public static IReadOnlyList<string> Holes(string template) =>
        Hole().Matches(template).Select(m => m.Groups[1].Value).ToList();

    /// <summary>
    /// The member's template, read from its <see cref="DescriptionAttribute"/>; a member without one throws.
    /// </summary>
    private static string Read(Enum message)
    {
        var none = new MessageHasNoTemplateHoles(Name(message));
        return message.GetType().GetField(message.ToString())?.GetCustomAttribute<DescriptionAttribute>()?.Description
               ?? throw new InvalidOperationException(Format(TextErrorMessage.MessageHasNoTemplate, none));
    }

    /// <summary>A member as a person reads it: <c>ToolMessage.FileNotFound</c>.</summary>
    internal static string Name(Enum message) => $"{message.GetType().Name}.{message}";

    /// <summary>A named hole: <c>{Name}</c>, a letter first, then letters and digits.</summary>
    [GeneratedRegex(@"\{([A-Za-z][A-Za-z0-9]*)\}")]
    private static partial Regex Hole();
}
