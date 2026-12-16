using System.Net;
using System.Text.Json;
using LouisAgent.SiteNow.Reading.Planning;
using LouisAgent.Testing;

namespace LouisAgent.SiteNow.Tests.Reading.Planning;

/// <summary>Serves a public feed without a connection to GitHub.</summary>
internal sealed class FakePlanning
{
    /// <summary>The thread the last held call was asked on.</summary>
    private int? _askersThread;

    /// <summary>A feed that answers at once with a few made-up rows, until a test says otherwise.</summary>
    public FakePlanning() => Handler = new StubHandler(Answer);

    /// <summary>Answers the calls, and keeps each one it answered.</summary>
    public StubHandler Handler { get; }

    /// <summary>What the feed answers or throws instead of its rows, when a test wants it to fail.</summary>
    public Func<HttpResponseMessage>? Failure { get; set; }

    /// <summary>While it is set and not completed, a call waits for its answer.</summary>
    public TaskCompletionSource? Hold { get; set; }

    /// <summary>How many times the feed was read: one call reads it whole.</summary>
    public int Rounds => Handler.Requests.Count;

    /// <summary>A client whose every call this feed answers.</summary>
    public HttpClient Client()
    {
        var heldCalls = new HeldCalls(this);
        return new HttpClient(heldCalls);
    }

    /// <summary>A hold that never runs the waiting call on the thread that lets it go.</summary>
    public static TaskCompletionSource NewHold() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The feed's server refusing the call.</summary>
    public static HttpResponseMessage ServerError() => new(HttpStatusCode.InternalServerError);

    /// <summary>
    /// Holds the feed's answer until the thread that asked for it has nothing left to do. A call that fails at once on
    /// that thread, as the fake GitHub's does, has then already failed.
    /// </summary>
    public void HoldUntilTheAskersThreadIsFree()
    {
        var hold = NewHold();
        Hold = hold;

        // The value travels with the work this test starts, and .NET says so on a thread that stops carrying it.
        var carried = new AsyncLocal<bool>(OnCarriedChanged);
        carried.Value = true;
        return;

        // Other threads of the test stop carrying it too, so only the one that asked for the feed lets the answer go.
        void OnCarriedChanged(AsyncLocalValueChangedArgs<bool> change)
        {
            bool isDropped = change is { ThreadContextChanged: true, CurrentValue: false };
            if (isDropped && Environment.CurrentManagedThreadId == _askersThread) hold.TrySetResult();
        }
    }

    /// <summary>The failure a test set, or else the made-up rows.</summary>
    private HttpResponseMessage Answer(HttpRequestMessage request)
    {
        if (Failure is not null) return Failure();

        PlanningRow[] rows =
        [
            new("F41", "F41 · Checked and guarded", "In progress", "Feature", Phase: "Now", Children: 2),
            new("F41.1", "First checked step", "Done", "Feature", new DateOnly(2026, 11, 29)),
            new("F41.2", "Second checked step", "Done", "Feature", new DateOnly(2026, 11, 29)),
            new("F42", "Safety and audit", "Not started", "Feature", Phase: "Now"),
            new("F171", "The bill checker", "Not started", "Feature", Children: 8),
            new("FX305", "Rate limits hold", "Done", "Fix", new DateOnly(2026, 11, 29)),
            new("M1", "Milestone 1 · The engine and the API", "In progress", "Milestone",
                Number: 1, Expected: "Around 2026-12-21", References: "F41.1, F41.2, F42"),
            new("M2", "The web and the phone", "Not started", "Milestone",
                Number: 2, Expected: "Early January 2027", References: "F171.6",
                Detail: "Apps for the web and the phone")
        ];

        // The feed's names are written as the record spells them, not in the web's camel case.
        var asSpelled = new JsonSerializerOptions();
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(rows, options: asSpelled) };
    }

    /// <summary>Keeps a call waiting while the feed is held, then lets it through to its answer.</summary>
    private sealed class HeldCalls(FakePlanning planning) : DelegatingHandler(planning.Handler)
    {
        /// <summary>Waits for the hold, if there is one, and answers.</summary>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (planning.Hold is { } hold)
            {
                planning._askersThread = Environment.CurrentManagedThreadId;
                await hold.Task.WaitAsync(cancellationToken);
            }

            return await base.SendAsync(request, cancellationToken);
        }
    }
}
