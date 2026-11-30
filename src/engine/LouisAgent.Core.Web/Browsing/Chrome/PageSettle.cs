using PuppeteerSharp;

namespace LouisAgent.Core.Web.Browsing.Chrome;

/// <summary>
/// The wait after a page has loaded, for its scripts to fetch what they draw: up to <see cref="Longest"/>, after which
/// the page is read as it stands.
/// </summary>
internal static class PageSettle
{
    /// <summary>The longest a loaded page is given to settle.</summary>
    public static readonly TimeSpan Longest = TimeSpan.FromSeconds(10);

    /// <summary>How long the network must stay quiet for a page to count as settled.</summary>
    private const int QuietMilliseconds = 500;

    /// <summary>
    /// Waits for the page's network to go quiet; one that never does, adverts or polling, is read as it stands.
    /// </summary>
    public static async Task QuietAsync(IPage page)
    {
        try
        {
            var quiet = new WaitForNetworkIdleOptions
            {
                Timeout = (int)Longest.TotalMilliseconds,
                IdleTime = QuietMilliseconds
            };
            await page.WaitForNetworkIdleAsync(quiet);
        }
        catch (TimeoutException)
        {
            // A page that never goes quiet is read as it stands.
        }
    }

    /// <summary>
    /// A visit that captures is done when it has its answer and, when given, the element that shows it is drawn: a
    /// shop's page never goes quiet, so waiting for quiet would cost every search the full wait. Neither comes: the
    /// visit ends at <see cref="Longest"/>, read as it stands.
    /// </summary>
    public static async Task AnsweredAsync(IPage page, Task answered, string? readySelector)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        if (await Task.WhenAny(answered, Task.Delay(Longest)) != answered || readySelector is null) return;
        int left = (int)Math.Max(0, (Longest - watch.Elapsed).TotalMilliseconds);
        try
        {
            await page.WaitForSelectorAsync(readySelector, new WaitForSelectorOptions { Timeout = left });
        }
        catch (Exception ex) when (ex is WaitTaskTimeoutException or TimeoutException)
        {
            // The answer came but nothing showed it in time, an empty search: read as it stands.
        }
    }
}
