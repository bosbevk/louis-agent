using System.Net;
using LouisAgent.Web.Api;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Controls.Widget.Bar.Talk;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Tests.Controls.Widget.Bar.Talk;

/// <summary>
/// A visitor's day at the foot of the talk (F7.1 step 16, Louis's pick "Foot of the talk panel"): what they spent
/// today against their limit, read from the API by the talk's session; nothing where the site keeps no budgets.
/// </summary>
public class TalkDayTests
{
    /// <summary>The day over a runner whose chat has one answer, on this API.</summary>
    private static IRenderedComponent<TalkDay> Day(BunitContext ctx, AgentApi api)
    {
        var settings = new ChatSettings();
        ctx.Services.AddSingleton(new ChatText());
        var chat = new LouisAgent.Web.Chats.Chat
        {
            SessionId = FixtureApi.SessionId,
            Turns = [new Turn { UserText = "Hi", Blocks = [new Block { Kind = BlockKind.Text, Text = "Hello." }] }]
        };
        var runner = new ChatRunner(api, new ChatStore(ctx.JSInterop.JSRuntime, settings), new ChatText(),
            () => Task.FromResult(FixtureApi.SessionId))
        { Chat = chat };
        return ctx.Render<TalkDay>(parameters => parameters.Add(day => day.Runner, runner));
    }

    /// <summary>The visitor's day is read by the talk's session and said against their limit, with its bar.</summary>
    [Test]
    public void TheDay_IsReadByTheSession_AndSaidAgainstTheLimit()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        var day = Day(ctx, FixtureApi.Client(new ChatSettings()));

        day.WaitForAssertion(() =>
        {
            Assert.That(day.Find("[data-part=visitor-day] .use-meter-words").TextContent,
                Is.EqualTo("You've used $0.42 of your $5.00 today"));
            Assert.That(day.Find(".use-meter-bar").GetAttribute("aria-valuenow"), Is.EqualTo("8"));
        });
    }

    /// <summary>A site that keeps no budgets answers the route with nothing, and the talk's foot shows none.</summary>
    [Test]
    public void ASiteWithNoBudgets_ShowsNoDay()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var none = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var api = new AgentApi(new HttpClient(none) { BaseAddress = new Uri("http://localhost/") }, new ChatSettings());

        var day = Day(ctx, api);

        day.WaitForAssertion(() => Assert.That(none.Requests, Has.Count.EqualTo(1)));
        Assert.That(day.FindAll(".use-meter"), Is.Empty);
    }
}
