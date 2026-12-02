namespace LouisAgent.Choices;

/// <summary>
/// Another name a setting may give an enum member, as <c>[SettingAlias("ddg")] DuckDuckGo</c>: read as the member
/// by <see cref="SettingChoice"/> and the binder alike, never listed as one of its names, never written back.
/// </summary>
/// <param name="alias">The other name, matched with the case ignored.</param>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = true)]
public sealed class SettingAliasAttribute(string alias) : Attribute
{
    /// <summary>The other name.</summary>
    public string Alias { get; } = alias;
}
