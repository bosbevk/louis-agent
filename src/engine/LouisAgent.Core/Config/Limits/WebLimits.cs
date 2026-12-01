using LouisAgent.Composition.Settings;
// The data annotations' Range, the one the options validator reads.
using SettingRange = System.ComponentModel.DataAnnotations.RangeAttribute;

namespace LouisAgent.Core.Config.Limits;

/// <summary>
/// How much of the web one read may take: a page's size, its redirects, and the browser's pages and waits.
/// </summary>
public sealed class WebLimits
{
    /// <summary>A megabyte, in bytes.</summary>
    private const long Megabyte = 1024 * 1024;

    /// <summary>The largest page or file a fetch reads, in bytes: 5 MB.</summary>
    [SettingRange(typeof(long), SettingBounds.OneByte, SettingBounds.MostBytes)]
    public long PageBytes { get; set; } = 5 * Megabyte;

    /// <summary>The redirects one fetch follows, each checked again before it is.</summary>
    [SettingRange(1, int.MaxValue)]
    public int Redirects { get; set; } = 5;

    /// <summary>The pages the headless browser draws at once.</summary>
    [SettingRange(1, int.MaxValue)]
    public int BrowserPages { get; set; } = 4;

    /// <summary>How long the browser waits for a page to load.</summary>
    [SettingRange(typeof(TimeSpan), SettingBounds.OneSecond, SettingBounds.OneDay)]
    public TimeSpan PageLoadTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>The longest the browser waits for a loaded page to stop changing.</summary>
    [SettingRange(typeof(TimeSpan), SettingBounds.OneSecond, SettingBounds.OneDay)]
    public TimeSpan PageSettleTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>How long one fetch's request may take before the site is given up on.</summary>
    [SettingRange(typeof(TimeSpan), SettingBounds.OneSecond, SettingBounds.OneDay)]
    public TimeSpan FetchTimeout { get; set; } = TimeSpan.FromSeconds(20);
}
