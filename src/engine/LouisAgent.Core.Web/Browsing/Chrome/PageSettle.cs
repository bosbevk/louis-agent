using PuppeteerSharp;

namespace LouisAgent.Core.Web.Browsing.Chrome;

/// <summary>
/// The wait after a page has loaded, for its scripts to fetch what they draw: up to the host's settle wait, after
/// which the page is read as it stands.
/// </summary>
internal static class PageSettle
{
    /// <summary>How long the network must stay quiet for a page to count as settled.</summary>
    private const int QuietMilliseconds = 500;

    /// <summary>
    /// Waits for the page's network to go quiet, at most <paramref name="longest"/>; one that never does, adverts or
    /// polling, is read as it stands.
    /// </summary>
    public static async Task QuietAsync(IPage page, TimeSpan longest)
    {
        try
        {
            var quiet = new WaitForNetworkIdleOptions
            {
                Timeout = (int)longest.TotalMilliseconds,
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
    /// visit ends at <paramref name="longest"/>, read as it stands.
    /// </summary>
    public static async Task AnsweredAsync(IPage page, Task answered, string? readySelector, TimeSpan longest)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        if (await Task.WhenAny(answered, Task.Delay(longest)) != answered || readySelector is null) return;
        int left = (int)Math.Max(0, (longest - watch.Elapsed).TotalMilliseconds);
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
