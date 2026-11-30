using LouisAgent.Composition.Logging;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Web.Messages;
using LouisAgent.Core.Web.Messages.Holes.Rendering;
using Microsoft.Extensions.Logging;
using PuppeteerSharp;

namespace LouisAgent.Core.Web.Browsing.Chrome;

/// <summary>
/// The responses a caller asked a visit to keep, a shop's catalogue answer: each body read by a task of its own, all
/// of them awaited before the visit ends, so none is lost to the page closing and no handler is async void. Page
/// events come on their own threads, so the lists are guarded, each time in a small synchronous step.
/// </summary>
internal sealed class CapturedResponses
{
    private static readonly ILogger Log = AgentLogging.For<CapturedResponses>();

    /// <summary>The bodies read so far.</summary>
    private readonly List<string> _bodies = [];

    /// <summary>The reads started so far, one per response kept.</summary>
    private readonly List<Task> _reads = [];

    /// <summary>Done once the first body is in: the answer the visit waits for.</summary>
    private readonly TaskCompletionSource _answered = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Done once the first response asked for is read.</summary>
    public Task Answered => _answered.Task;

    /// <summary>Keeps every response of the page whose address the caller asked for.</summary>
    public void Watch(IPage page, Func<Uri, bool> capture) =>
        page.Response += (_, e) =>
        {
            if (!Uri.TryCreate(e.Response.Url, UriKind.Absolute, out var responseUrl) || !capture(responseUrl)) return;
            Started(KeepAsync(e.Response));
        };

    /// <summary>Every body kept, once every read started has finished.</summary>
    public async Task<IReadOnlyList<string>> AllAsync()
    {
        await Task.WhenAll(ReadsSoFar());
        return BodiesSoFar();
    }

    /// <summary>Reads one response's body; one that can't be read, the page moved on, is logged and left out.</summary>
    private async Task KeepAsync(IResponse response)
    {
        try
        {
            Kept(await response.TextAsync());
            _answered.TrySetResult();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            var unhandled = new RenderRequestUnhandledHoles(response.Url, response.Url, ex.Message);
            Log.Log(LogLevel.Warning, WebLogMessage.RenderRequestUnhandled, unhandled);
        }
    }

    /// <summary>Notes a read started.</summary>
    private void Started(Task read)
    {
        lock (_reads) _reads.Add(read);
    }

    /// <summary>Notes a body read.</summary>
    private void Kept(string body)
    {
        lock (_bodies) _bodies.Add(body);
    }

    /// <summary>The reads started so far.</summary>
    private Task[] ReadsSoFar()
    {
        lock (_reads) return [.. _reads];
    }

    /// <summary>The bodies read so far.</summary>
    private List<string> BodiesSoFar()
    {
        lock (_bodies) return [.. _bodies];
    }
}
