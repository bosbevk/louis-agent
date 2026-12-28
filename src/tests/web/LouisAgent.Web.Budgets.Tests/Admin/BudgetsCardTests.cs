using System.Net;
using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Api.Contracts.Budgets.Replies;
using LouisAgent.Web.Api;
using LouisAgent.Web.Budgets.Admin;
using LouisAgent.Web.Budgets.Client;
using LouisAgent.Web.Budgets.Tests.Pages;
using LouisAgent.Web.Components.Admin;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Usage;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Budgets.Tests.Admin;

/// <summary>
/// The budgets' card on the admin's home: how many budgets there are, what was spent this month, and how many
/// chats' asks to go on wait for the owner (F7.3, Louis's "admin page + count").
/// </summary>
public class BudgetsCardTests
{
    /// <summary>Nothing spent yet.</summary>
    private static readonly BudgetUseReply Use = new(new BudgetPeriodUse(0m, 0m), new BudgetPeriodUse(0m, 0m), 0m, 0);

    /// <summary>A chat's budget that asks at ten cents.</summary>
    private static readonly Budget AskCap =
        new("chat-cap", BudgetFor.Everyone, BudgetScope.Session, 0.10m, [], BudgetAction.Ask);

    /// <summary>The card counts the budgets and the asks that wait.</summary>
    [Test]
    public void TheCard_CountsTheAsksWaiting()
    {
        using var ctx = new BunitContext();
        var api = new BudgetsApiStub(Use, AskCap);
        var at = new DateTimeOffset(2026, 11, 29, 9, 30, 0, TimeSpan.Zero);
        api.Waiting.Add(new WaitingBudgetAsk("sess_a", "chat-cap", 0, at, 0.11m));
        api.Waiting.Add(new WaitingBudgetAsk("sess_b", "chat-cap", 1, at, 0.21m));

        var card = Render(ctx, api);

        card.WaitForAssertion(() =>
        {
            var figures = card.FindAll(".figure").ToDictionary(figure => figure.QuerySelector(".figure-name")!
                .TextContent, figure => figure.QuerySelector(".figure-value")!.TextContent);
            Assert.That(figures["asks waiting"], Is.EqualTo("2"));
        });
    }

    /// <summary>A read the API refuses leaves the card saying why it may be.</summary>
    [Test]
    public void ARefusedRead_SaysItMayBeAccessOrTheApi()
    {
        using var ctx = new BunitContext();

        var card = Draw(ctx, _ => new HttpResponseMessage(HttpStatusCode.Forbidden));

        card.WaitForState(() => !card.Markup.Contains("Loading"), TimeSpan.FromSeconds(10));
        Assert.That(card.Find(".admin-card-body .muted").TextContent,
            Is.EqualTo("Not read. You may not have access, or the API didn't answer."));
    }

    /// <summary>The card over the stub, as the admin's home draws it.</summary>
    private static IRenderedComponent<BudgetsCard> Render(BunitContext ctx, BudgetsApiStub api) =>
        Draw(ctx, api.Answer);

    /// <summary>The card over an API that answers as told.</summary>
    private static IRenderedComponent<BudgetsCard> Draw(BunitContext ctx,
        Func<HttpRequestMessage, HttpResponseMessage> answer)
    {
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var settings = new ChatSettings();
        var agentApi = new AgentApi(
            new HttpClient(new StubHandler(answer)) { BaseAddress = new Uri("http://localhost/") }, settings);
        ctx.Services.AddSingleton(new ChatStore(ctx.JSInterop.JSRuntime, settings));
        ctx.Services.AddSingleton(agentApi);
        ctx.Services.AddSingleton(new BudgetsApi(agentApi));
        ctx.Services.AddSingleton(new CurrencyState(agentApi, ctx.JSInterop.JSRuntime));
        ctx.Services.AddSingleton(new AdminAccess());
        return ctx.Render<BudgetsCard>();
    }
}
