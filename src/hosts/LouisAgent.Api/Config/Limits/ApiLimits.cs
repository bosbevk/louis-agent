using LouisAgent.Composition.Settings;
// The data annotations' Range, the one the options validator reads.
using SettingRange = System.ComponentModel.DataAnnotations.RangeAttribute;

namespace LouisAgent.Api.Config.Limits;

/// <summary>
/// The API's own limits, <c>Api:Limits</c>: how long an idle chat stays in memory, what a chat may send and keep, and
/// what the API's own routes read. Each value is today's by default, and one outside its range stops the host as it
/// starts, naming its key. The engine's limits are core's, in <c>Limits</c>.
/// </summary>
public sealed class ApiLimits
{
    /// <summary>How long a chat nobody uses stays in memory before the next new chat drops it: 4 hours.</summary>
    [SettingRange(typeof(TimeSpan), SettingBounds.OneSecond, SettingBounds.LongestTime)]
    public TimeSpan IdleChat { get; set; } = TimeSpan.FromHours(4);

    /// <summary>
    /// The most an attached text may hold, in characters; past it, the model reads and the chat keeps its start:
    /// 100,000.
    /// </summary>
    [SettingRange(1, int.MaxValue)]
    public int AttachmentCharacters { get; set; } = 100_000;

    /// <summary>The most of a page's text a message carries, in characters: 6,000.</summary>
    [SettingRange(1, int.MaxValue)]
    public int PageCharacters { get; set; } = 6_000;

    /// <summary>The longest a session's tag may be, such as its task or its run, in characters: 200.</summary>
    [SettingRange(1, int.MaxValue)]
    public int TagLength { get; set; } = 200;

    /// <summary>
    /// The most one photo or PDF a chat is sent may weigh, in bytes: 10 MB, Claude's own limit for an image.
    /// </summary>
    [SettingRange(typeof(long), SettingBounds.OneByte, SettingBounds.MostBytes)]
    public long FileBytes { get; set; } = 10 * Megabyte;

    /// <summary>The most a chat keeps in photos and PDFs, all of them together, in bytes: 20 MB.</summary>
    [SettingRange(typeof(long), SettingBounds.OneByte, SettingBounds.MostBytes)]
    public long ChatFileBytes { get; set; } = 20 * Megabyte;

    /// <summary>
    /// The most an admin's upload to a pack may come to, all its files together, in bytes: 20 MB, where a real
    /// statistics release's two files come to about 1.1 MB.
    /// </summary>
    [SettingRange(typeof(long), SettingBounds.OneByte, SettingBounds.MostBytes)]
    public long UploadBytes { get; set; } = 20 * Megabyte;

    /// <summary>
    /// The largest workspace file the web app shows, in bytes: 1 MB, since a bigger one isn't useful to read in a
    /// browser and is slow to draw.
    /// </summary>
    [SettingRange(typeof(long), SettingBounds.OneByte, SettingBounds.MostBytes)]
    public long WorkspaceFileBytes { get; set; } = Megabyte;

    /// <summary>The most places a site's search answers, the best first: 8, as many as a search box shows.</summary>
    [SettingRange(1, int.MaxValue)]
    public int PlaceResults { get; set; } = 8;

    /// <summary>
    /// The most of a diff the web app is sent, in characters; a longer one is cut, and says so: 500,000.
    /// </summary>
    [SettingRange(1, int.MaxValue)]
    public int DiffCharacters { get; set; } = 500_000;

    /// <summary>How long one git command may run before it is stopped: 30 seconds.</summary>
    [SettingRange(typeof(TimeSpan), SettingBounds.OneSecond, SettingBounds.OneDay)]
    public TimeSpan GitTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>A megabyte, in bytes.</summary>
    private const long Megabyte = 1024 * 1024;
}
