using AngleSharp.Dom;
using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Api.Contracts.Budgets.Replies;
using LouisAgent.Web.Api;
using LouisAgent.Web.Budgets.Client;
using LouisAgent.Web.Budgets.Pages;
using LouisAgent.Web.Components.Admin;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Usage;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Budgets.Tests.Pages;

/// <summary>
/// The budgets page, drawn with the framework's controls only: what was spent on top, one row a budget with how much
/// of it is used, the form at its own address that says what is wrong before sending and the API's reason after, and
/// every change read again.
/// </summary>
public class BudgetsPageTests
{
    /// <summary>Today $1.90 (visitors $0.90), the month $2.00 (visitors $1.00), the busiest visitor $0.50.</summary>
    private static readonly BudgetUseReply Use =
        new(new BudgetPeriodUse(1.90m, 0.90m), new BudgetPeriodUse(2.00m, 1.00m), 0.50m, 1);

    /// <summary>A day's budget for each visitor, half a dollar, warned at 80%, then stop.</summary>
    private static readonly Budget VisitorDay =
        new("each-visitor-day", BudgetFor.EachVisitor, BudgetScope.Day, 0.50m, [0.8m], BudgetAction.Stop);

    /// <summary>The spending shows on top as figures, and each budget a row with what it uses of its limit.</summary>
    [Test]
    public void TheSpending_AndEachBudgetsUse_AreShown()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, new BudgetsApiStub(Use, VisitorDay));

        Assert.Multiple(() =>
        {
            Assert.That(FigureNamed(page, "Today"), Is.EqualTo("$1.90"));
            Assert.That(FigureNamed(page, "busiest visitor"), Is.EqualTo("$0.5"));
            Assert.That(FigureNamed(page, "without a price"), Is.EqualTo("1"));
            Assert.That(page.Find("tbody tr").TextContent, Does.Contain("each visitor").And.Contain("a day")
                .And.Contain("80%").And.Contain("stop").And.Contain("· 100%"));
        });
    }

    /// <summary>
    /// Each budget's row says what it did today (F7.2): the warnings it gave and the requests it stopped, a quiet one
    /// that it did nothing.
    /// </summary>
    [Test]
    public void EachBudgetsDay_IsSaidInItsRow()
    {
        var chatCap = new Budget("chat-cap", BudgetFor.Everyone, BudgetScope.Session, 0.10m, [0.5m],
            BudgetAction.Stop);
        using var ctx = new BunitContext();
        var api = new BudgetsApiStub(Use, VisitorDay, chatCap) { Today = [new BudgetToday("chat-cap", 1, 2)] };

        var page = Render(ctx, api);
        var rows = page.FindAll("tbody tr").Select(row => row.TextContent).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(rows[0], Does.Contain("warned 1 · stopped 2"), "chat-cap, first by id");
            Assert.That(rows[1], Does.Contain("quiet"), "each-visitor-day did nothing today");
        });
    }

    /// <summary>
    /// The day's column says since when its counts were kept (FX271): from the host's start on the day it started,
    /// else the whole day.
    /// </summary>
    [Test]
    public void TheDaysColumn_SaysSinceWhen()
    {
        using var startedTodayContext = new BunitContext();
        using var wholeDayContext = new BunitContext();
        var startedToday = new BudgetsApiStub(Use, VisitorDay)
        {
            TodaySince = new DateTimeOffset(2026, 11, 27, 9, 12, 0, TimeSpan.Zero)
        };

        var sinceStart = Render(startedTodayContext, startedToday);
        var wholeDay = Render(wholeDayContext, new BudgetsApiStub(Use, VisitorDay));

        Assert.Multiple(() =>
        {
            Assert.That(sinceStart.Find("thead").TextContent, Does.Contain("Today, since 09:12 UTC"));
            Assert.That(wholeDay.Find("thead").TextContent, Does.Contain("Today").And.Not.Contain("since"));
        });
    }

    /// <summary>
    /// Requests without a known cost are said to be left out of the amounts, with what each kind does to a budget: a
    /// stopped or failed answer can stop a chat early, and a model with no price counts for nothing. A month with none
    /// says nothing.
    /// </summary>
    [Test]
    public void UnpricedRequests_AreSaidToBeLeftOut_WithWhatTheyDoToABudget()
    {
        using var unpricedContext = new BunitContext();
        using var pricedContext = new BunitContext();
        var withUnpriced = Render(unpricedContext, new BudgetsApiStub(Use, VisitorDay));
        var allPriced = Render(pricedContext, new BudgetsApiStub(Use with { Unpriced = 0 }, VisitorDay));

        Assert.Multiple(() =>
        {
            string said = withUnpriced.Find(".well").TextContent;
            Assert.That(said, Does.Contain("The amounts above leave these out."));
            Assert.That(said, Does.Contain("a budget can stop a chat while its known spending is under the limit"));
            Assert.That(said, Does.Contain("A model with no price counts for nothing"));
            Assert.That(allPriced.FindAll(".well"), Is.Empty);
        });
    }

    /// <summary>With no budget, the list says nothing limits the agents but the account.</summary>
    [Test]
    public void NoBudgets_SaysSo()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, new BudgetsApiStub(Use));

        Assert.That(page.Find(".data-table-empty").TextContent, Does.Contain("No budgets yet"));
    }

    /// <summary>The new form saves a budget, goes back to the list, and the list is read again with it.</summary>
    [Test]
    public void ANewBudget_IsSaved_AndTheListIsReadAgain()
    {
        using var ctx = new BunitContext();
        var api = new BudgetsApiStub(Use);
        var page = Render(ctx, api, BudgetAddress.New);
        int readsBefore = api.Reads;

        Box(page, "Limit, in US dollars").Change("20");
        Box(page, "Warn at, in percent, such as 50, 80").Input("50, 80");
        page.FindAll("button").Single(button => button.TextContent == "Save").Click();

        page.WaitForAssertion(() => Assert.That(api.Kept.Select(budget => budget.Id),
            Is.EqualTo(new[] { "everyone-month" })));
        Assert.Multiple(() =>
        {
            Assert.That(api.Kept[0].WarnAt, Is.EqualTo(new[] { 0.5m, 0.8m }));
            Assert.That(api.Reads, Is.GreaterThan(readsBefore), "read again after the save");
            Assert.That(ctx.Services.GetRequiredService<NavigationManager>().Uri, Does.EndWith("/admin/budgets"));
        });
    }

    /// <summary>What is wrong is said before anything is sent; the API's own reason is shown when it refuses.</summary>
    [Test]
    public void WhatIsWrong_IsSaidBeforeSending_AndTheApisReasonAfter()
    {
        using var ctx = new BunitContext();
        var api = new BudgetsApiStub(Use) { Refuses = "A budget for each visitor needs VISITOR_SALT." };
        var page = Render(ctx, api, BudgetAddress.New);

        Box(page, "Limit, in US dollars").Change("0");
        Save(page);
        string before = page.Markup;
        Box(page, "Limit, in US dollars").Change("1");
        Save(page);

        page.WaitForAssertion(() => Assert.That(page.Markup, Does.Contain("VISITOR_SALT")));
        Assert.That(before, Does.Contain("more than $0"));
    }

    /// <summary>
    /// A kept budget's address opens its form with what it is. Its who and what are its id, so they are said in
    /// words over the fields, with how to change them, and are no fields at all (FX262: they were dropdowns that
    /// did nothing).
    /// </summary>
    [Test]
    public void AKeptBudgetsAddress_OpensItsForm_ItsWhoAndWhatInWords()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, new BudgetsApiStub(Use, VisitorDay), VisitorDay.Id);

        Assert.Multiple(() =>
        {
            Assert.That(Box(page, "Warn at, in percent, such as 50, 80").GetAttribute("value"), Is.EqualTo("80"));
            Assert.That(page.Find(".field-group-title").TextContent, Is.EqualTo("each visitor, a day"));
            Assert.That(page.Markup, Does.Contain("add a new budget and remove this one"));
            Assert.That(page.FindAll("label.field .field-label").Select(label => label.TextContent),
                Is.EqualTo(new[] { "Limit, in US dollars", "Warn at, in percent, such as 50, 80", "At the limit" }));
        });
    }

    /// <summary>A kept budget changed and saved keeps its who and what, so it is saved under its own id.</summary>
    [Test]
    public void AKeptBudget_ChangedAndSaved_KeepsItsWhoAndWhat()
    {
        using var ctx = new BunitContext();
        var api = new BudgetsApiStub(Use, VisitorDay);
        var page = Render(ctx, api, VisitorDay.Id);

        Box(page, "Limit, in US dollars").Change("2");
        Save(page);

        page.WaitForAssertion(() => Assert.That(api.Kept.Select(budget => budget.LimitUsd),
            Is.EqualTo(new[] { 2m })));
        Assert.That(api.Kept.Select(budget => (budget.Id, budget.For, budget.Scope)),
            Is.EqualTo(new[] { (VisitorDay.Id, BudgetFor.EachVisitor, BudgetScope.Day) }));
    }

    /// <summary>A new budget's form asks who it is for and what it covers, and says nothing of changing them.</summary>
    [Test]
    public void ANewBudgetsForm_AsksWhoAndWhat()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, new BudgetsApiStub(Use), BudgetAddress.New);

        Assert.Multiple(() =>
        {
            Assert.That(Box(page, "For").HasAttribute("disabled"), Is.False);
            Assert.That(Box(page, "Covers").HasAttribute("disabled"), Is.False);
            Assert.That(page.FindAll(".field-group-title"), Is.Empty);
            Assert.That(page.Markup, Does.Not.Contain("remove this one"));
        });
    }

    /// <summary>Remove takes the budget away, and the list is read again without it.</summary>
    [Test]
    public void Remove_TakesTheBudgetAway()
    {
        using var ctx = new BunitContext();
        var api = new BudgetsApiStub(Use, VisitorDay);
        var page = Render(ctx, api);

        page.FindAll("button").Single(button => button.TextContent == "Remove").Click();

        page.WaitForAssertion(() => Assert.That(page.FindAll(".data-table-empty"), Has.Count.EqualTo(1)));
        Assert.That(api.Kept, Is.Empty);
    }

    /// <summary>A visitor's chat waiting at the chat's ask budget, having spent 11 cents (F7.3).</summary>
    private static readonly WaitingBudgetAsk Asked =
        new("sess_visitor", "chat-cap", 0, new DateTimeOffset(2026, 11, 29, 9, 30, 0, TimeSpan.Zero), 0.11m);

    /// <summary>The asks waiting for the owner are listed, each with its chat, its budget and what it spent.</summary>
    [Test]
    public void TheAsksWaiting_AreListed_WithWhatEachChatSpent()
    {
        using var ctx = new BunitContext();
        var api = new BudgetsApiStub(Use, VisitorDay);
        api.Waiting.Add(Asked);

        var page = Render(ctx, api);
        var row = page.FindAll("tbody tr").Single(tr => tr.TextContent.Contains("sess_visitor"));

        Assert.That(row.TextContent, Does.Contain("chat-cap").And.Contain("$0.11").And.Contain("2026-11-29 09:30"));
    }

    /// <summary>Approve answers the ask, and the page reads the asks again without it.</summary>
    [Test]
    public void Approve_AnswersTheAsk_AndReadsAgain()
    {
        using var ctx = new BunitContext();
        var api = new BudgetsApiStub(Use, VisitorDay);
        api.Waiting.Add(Asked);
        var page = Render(ctx, api);

        page.FindAll("button").Single(button => button.TextContent == "Approve").Click();

        page.WaitForAssertion(() => Assert.That(page.Markup, Does.Not.Contain("sess_visitor")));
        Assert.That(api.Answered, Is.EqualTo(new[] { ("sess_visitor", "chat-cap", "approve") }));
    }

    /// <summary>Refuse answers the ask with the owner's no.</summary>
    [Test]
    public void Refuse_AnswersTheAskWithNo()
    {
        using var ctx = new BunitContext();
        var api = new BudgetsApiStub(Use, VisitorDay);
        api.Waiting.Add(Asked);
        var page = Render(ctx, api);

        page.FindAll("button").Single(button => button.TextContent == "Refuse").Click();

        page.WaitForAssertion(() =>
            Assert.That(api.Answered, Is.EqualTo(new[] { ("sess_visitor", "chat-cap", "refuse") })));
    }

    /// <summary>With no ask waiting, the page shows no list of asks.</summary>
    [Test]
    public void WithNoAskWaiting_NoListOfAsksIsShown()
    {
        using var ctx = new BunitContext();

        var page = Render(ctx, new BudgetsApiStub(Use, VisitorDay));

        Assert.That(page.FindAll("button").Where(button => button.TextContent == "Approve"), Is.Empty);
    }

    /// <summary>
    /// A host that keeps no ledger says over its budgets that they stop nothing (FX275); one that keeps one says
    /// nothing of it.
    /// </summary>
    [Test]
    public void AHostWithNoLedger_SaysItsBudgetsStopNothing()
    {
        using var blindContext = new BunitContext();
        using var countingContext = new BunitContext();

        var blind = Render(blindContext, new BudgetsApiStub(Use, VisitorDay) { Counted = false });
        var counting = Render(countingContext, new BudgetsApiStub(Use, VisitorDay));

        Assert.Multiple(() =>
        {
            Assert.That(blind.Markup, Does.Contain("keeps no usage ledger"));
            Assert.That(counting.Markup, Does.Not.Contain("keeps no usage ledger"));
        });
    }

    /// <summary>The box or the choice of the field with this label.</summary>
    private static IElement Box(IRenderedComponent<BudgetsPage> page, string label) =>
        page.FindAll("label.field").Single(field => field.QuerySelector(".field-label")?.TextContent == label)
            .QuerySelector("input, select")!;

    /// <summary>Presses the form's save.</summary>
    private static void Save(IRenderedComponent<BudgetsPage> page) =>
        page.FindAll("button").Single(button => button.TextContent == "Save").Click();

    /// <summary>The value of the figure with this name.</summary>
    private static string FigureNamed(IRenderedComponent<BudgetsPage> page, string name) =>
        page.FindAll(".figure").Single(figure => figure.QuerySelector(".figure-name")?.TextContent == name)
            .QuerySelector(".figure-value")!.TextContent;

    /// <summary>The page over the stub, at the form's address when one is given, once the list was read.</summary>
    private static IRenderedComponent<BudgetsPage> Render(BunitContext ctx, BudgetsApiStub api, string? id = null)
    {
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var settings = new ChatSettings();
        var agentApi = new AgentApi(
            new HttpClient(new StubHandler(api.Answer)) { BaseAddress = new Uri("http://localhost/") }, settings);
        ctx.Services.AddSingleton(new ChatStore(ctx.JSInterop.JSRuntime, settings));
        ctx.Services.AddSingleton(agentApi);
        ctx.Services.AddSingleton(new BudgetsApi(agentApi));
        ctx.Services.AddSingleton(new CurrencyState(agentApi, ctx.JSInterop.JSRuntime));
        ctx.Services.AddSingleton(new AdminAccess());

        var page = ctx.Render<BudgetsPage>(parameters => parameters.Add(p => p.Id, id));
        page.WaitForState(() => !page.Markup.Contains("Loading…"), TimeSpan.FromSeconds(10));
        return page;
    }
}
