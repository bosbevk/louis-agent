using System.Collections.Concurrent;

namespace LouisAgent.Core.Web.Browsing.Chrome;

/// <summary>
/// The process's gate on Chrome's open pages: every browser with the same cap waits on the one gate of that size, so
/// a host's browsers together never open more pages at once than its limit, and lookup agents don't open a tab each.
/// </summary>
/// <remarks>
/// A host reads one configuration, so in a host every browser has the same cap and shares one gate. The gates are
/// kept by cap rather than made per browser, so a second browser never brings a second allowance.
/// </remarks>
internal static class PageGate
{
    /// <summary>The gate for each cap asked for, made once.</summary>
    private static readonly ConcurrentDictionary<int, SemaphoreSlim> Gates = new();

    /// <summary>The process's gate for this many pages at once.</summary>
    public static SemaphoreSlim For(int pages) => Gates.GetOrAdd(pages, cap => new SemaphoreSlim(cap, cap));
}
