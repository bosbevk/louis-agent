using System.Collections;
using System.ComponentModel;
using System.Reflection;
using LouisAgent.Choices;
using LouisAgent.Core.Config.Settings;

namespace LouisAgent.Testing.Settings;

/// <summary>
/// The choices a program binds that the binder would read with .NET's own enum converter, which takes a number: each
/// enum setting must name <see cref="SettingChoiceConverter{T}"/>.
/// </summary>
public static class BoundChoices
{
    /// <summary>Each enum setting in these sections, at any depth, that doesn't name the choice converter.</summary>
    public static IReadOnlyList<string> WithoutTheirConverter(IEnumerable<BoundSection> sections) =>
        [.. sections.DistinctBy(bound => bound.Options).SelectMany(bound => Missing(bound.Options, bound.Section, []))];

    /// <summary>The enum settings of one settings type, and of the settings types it holds.</summary>
    private static IEnumerable<string> Missing(Type type, string path, HashSet<Type> seen)
    {
        if (!seen.Add(type)) yield break;
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                     .Where(property => property.SetMethod is { IsPublic: true }))
        {
            Type bound = Nullable.GetUnderlyingType(property.PropertyType) ?? ElementOf(property.PropertyType);
            string key = $"{path}:{property.Name}";
            if (bound.IsEnum && !NamesTheConverter(bound)) yield return $"{key} ({bound.Name})";
            if (IsSettingsType(bound))
                foreach (var nested in Missing(bound, key, seen))
                    yield return nested;
        }
    }

    /// <summary>A map's or a list's item type, or the type itself.</summary>
    private static Type ElementOf(Type type)
    {
        if (type == typeof(string) || !typeof(IEnumerable).IsAssignableFrom(type) || !type.IsGenericType) return type;
        return type.GetGenericArguments()[^1];
    }

    /// <summary>A class of ours with settings of its own, not a text or a framework type.</summary>
    private static bool IsSettingsType(Type type) =>
        type.IsClass && type != typeof(string) &&
        type.Namespace?.StartsWith("LouisAgent", StringComparison.Ordinal) == true;

    /// <summary>Whether the enum names the converter that reads it as SettingChoice does.</summary>
    private static bool NamesTheConverter(Type choice) =>
        choice.GetCustomAttribute<TypeConverterAttribute>()?.ConverterTypeName
            .StartsWith(typeof(SettingChoiceConverter<>).FullName!, StringComparison.Ordinal) == true;
}
