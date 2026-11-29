using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Api.Contracts.Budgets.Replies;

namespace LouisAgent.Web.Budgets.Tests.Pages;

/// <summary>
/// The budget routes as the page reads and calls them: the list with what was spent, a put that keeps a budget or
/// refuses it with a reason, and a delete. It counts the list's reads, so a test sees the page read again after a
/// change; every other route, such as the rates, is not found, so costs show as charged.
/// </summary>
internal sealed class BudgetsApiStub
{
    private readonly List<Budget> _budgets;
    private readonly BudgetUseReply _use;

    /// <summary>A host keeping these budgets, with this spent.</summary>
    public BudgetsApiStub(BudgetUseReply use, params Budget[] budgets)
    {
        _use = use;
        _budgets = [.. budgets];
    }

    /// <summary>How many times the list was read.</summary>
    public int Reads { get; private set; }

    /// <summary>When set, every put is refused with this reason, as the API refuses one.</summary>
    public string? Refuses { get; set; }

    /// <summary>The budgets kept now.</summary>
    public IReadOnlyList<Budget> Kept => _budgets;

    /// <summary>What each budget did today, as the check counted it; none by default.</summary>
    public IReadOnlyList<BudgetToday> Today { get; set; } = [];

    /// <summary>Since when the day's counts were kept, when the host started today; none for the whole day.</summary>
    public DateTimeOffset? TodaySince { get; set; }

    /// <summary>Whether the host counts what is spent, as one with a ledger does (FX275); it does by default.</summary>
    public bool Counted { get; set; } = true;

    /// <summary>The asks waiting for the owner (F7.3); none by default.</summary>
    public List<WaitingBudgetAsk> Waiting { get; } = [];

    /// <summary>Each answer the page gave an ask, as its route's last word, approve or refuse, with its chat.</summary>
    public List<(string Session, string Budget, string Answer)> Answered { get; } = [];

    /// <summary>Answers a request as the API would.</summary>
    public HttpResponseMessage Answer(HttpRequestMessage request)
    {
        string path = request.RequestUri!.AbsolutePath.TrimStart('/');
        if (path == "v1/admin/budgets" && request.Method == HttpMethod.Get) return List();
        if (path.StartsWith(AsksRoute, StringComparison.Ordinal)) return Asks(path, request);
        if (!path.StartsWith("v1/admin/budgets/", StringComparison.Ordinal))
            return new HttpResponseMessage(HttpStatusCode.NotFound);

        string id = Uri.UnescapeDataString(path["v1/admin/budgets/".Length..]);
        if (request.Method == HttpMethod.Delete)
        {
            _budgets.RemoveAll(budget => budget.Id == id);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        return Put(id, request);
    }

    /// <summary>The asks' routes, on the API.</summary>
    private const string AsksRoute = "v1/admin/budgets/asks";

    /// <summary>
    /// The asks waiting, or an answer to one at <c>{session}/{budget}/{approve|refuse}</c>, which takes it off the
    /// list, as the API does.
    /// </summary>
    private HttpResponseMessage Asks(string path, HttpRequestMessage request)
    {
        if (request.Method == HttpMethod.Get)
        {
            var reply = new WaitingBudgetAsksReply([.. Waiting]);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(reply, options: BudgetJson.Options)
            };
        }

        string[] parts = path[(AsksRoute.Length + 1)..].Split('/').Select(Uri.UnescapeDataString).ToArray();
        Answered.Add((parts[0], parts[1], parts[2]));
        Waiting.RemoveAll(ask => ask.Session == parts[0] && ask.BudgetId == parts[1]);
        return new HttpResponseMessage(HttpStatusCode.NoContent);
    }

    /// <summary>The budgets and what was spent.</summary>
    private HttpResponseMessage List()
    {
        Reads++;
        var reply = new BudgetsReply([.. _budgets.OrderBy(budget => budget.Id, StringComparer.Ordinal)], _use, Today,
            TodaySince, Counted);
        var content = JsonContent.Create(reply, options: BudgetJson.Options);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    /// <summary>A budget kept under its id, or the reason it was refused.</summary>
    private HttpResponseMessage Put(string id, HttpRequestMessage request)
    {
        if (Refuses is { } reason)
        {
            // The client reads only the message, so the kind here is a label of the stub's own.
            var error = new ApiError("error", new ApiErrorDetail("refused", reason));
            return new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = JsonContent.Create(error) };
        }

        string body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
        var budget = JsonSerializer.Deserialize<Budget>(body, BudgetJson.Options)!;
        _budgets.RemoveAll(kept => kept.Id == id);
        _budgets.Add(budget);
        return new HttpResponseMessage(HttpStatusCode.NoContent);
    }
}
