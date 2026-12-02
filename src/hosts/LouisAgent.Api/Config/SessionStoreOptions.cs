using LouisAgent.Abstractions.Settings;
// The data annotations' Range, the one the options validator reads.
using SettingRange = System.ComponentModel.DataAnnotations.RangeAttribute;

namespace LouisAgent.Api.Config;

/// <summary>
/// Where the chats are kept, and for how long after their last message, <c>Api:Sessions</c>. By default they stay in
/// memory for 30 days; a value that can't be read stops the host as it starts, naming its key, so a typo never quietly
/// keeps chats in memory.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public sealed class SessionStoreOptions
{
    /// <summary>The key that picks where the chats are kept, as a host's configuration names it.</summary>
    public const string StoreKey = "Api:Sessions:Store";

    /// <summary>The key that names the MongoDB, as a host's configuration names it.</summary>
    public const string UrlKey = "Api:Sessions:Url";

    /// <summary>Where the chats are kept: memory, the default, or mongo.</summary>
    public SessionStoreKind Store { get; set; } = SessionStoreKind.Memory;

    /// <summary>The MongoDB's address, a secret, which mongo needs.</summary>
    public string? Url { get; set; }

    /// <summary>How long an idle chat is kept: 30 days, and at least a second.</summary>
    [SettingRange(typeof(TimeSpan), SettingBounds.OneSecond, SettingBounds.LongestTime)]
    public TimeSpan Retention { get; set; } = TimeSpan.FromDays(30);
}
