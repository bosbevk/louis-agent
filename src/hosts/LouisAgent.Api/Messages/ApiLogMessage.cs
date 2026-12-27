using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Messages.Holes.Budgets;
using LouisAgent.Api.Messages.Holes.Door;
using LouisAgent.Api.Messages.Holes.Opening;
using LouisAgent.Api.Messages.Holes.Pages;
using LouisAgent.Api.Messages.Holes.Pairs;
using LouisAgent.Api.Messages.Holes.Routes;
using LouisAgent.Api.Messages.Holes.Sessions;
using LouisAgent.Api.Messages.Holes.Turns;

namespace LouisAgent.Api.Messages;

/// <summary>The API's log lines; written to stderr.</summary>
public enum ApiLogMessage
{
    [Description("Screen {Screen}: {Action} on row {Row}, done: {Done}.")]
    ScreenAction,

    [Description("Screen {Screen}: row {Row} saved, done: {Done}.")]
    ScreenRowSaved,

    [Description("""
                 Api:Auth is Off and Api:ApiKey is unset, so the API accepts unauthenticated requests, on purpose, and answers only those made to this machine, as localhost or a loopback address. Keep its port on 127.0.0.1, and set Api:ApiKey to reach it any other way.
                 """)]
    NoApiKey,

    [Description("""
                 Call UseLouisAgentKey before MapLouisAgentApi: the agent behind these routes can run shell commands and write files, so they won't map without the key check.
                 """)]
    KeyCheckMissing,

    [Description(
        """
        UseLouisAgent found no part to run: name the host's parts in builder.AddLouisAgent(agent => agent.Api()…)
        before builder.Build().
        """)]
    NoHostParts,

    [Description("The API's group is handed only to a part in the routes stage.")]
    GroupOutsideRoutes,

    [Description("Turn failed in {Session}")]
    [Holes(typeof(TurnFailedHoles))]
    TurnFailed,

    [Description("Session {Session} opened by user {User} in tenant {Tenant}")]
    [Holes(typeof(SessionOpenedByHoles))]
    SessionOpenedBy,

    [Description("""
                 Session {Session} refused a message as still answering: its turn has run {Seconds} s, cancelled: {Cancelled}
                 """)]
    [Holes(typeof(TurnRefusedBusyHoles))]
    TurnRefusedBusy,

    [Description("""
                 The page {Page} couldn't be rendered for search engines, so {Route} answers the plain shell until the next deploy
                 """)]
    [Holes(typeof(PagePrerenderFailedHoles))]
    PagePrerenderFailed,

    [Description("Turn {Number} of {Session} couldn't be kept, so a restart won't bring it back; the chat goes on")]
    [Holes(typeof(KeptTurnHoles))]
    TurnNotKept,

    [Description("""
                 Budget {BudgetId} passed {Percent}% of its ${Limit} limit in session {Session}. ${Spent} is known to be spent, and an answer that was stopped or failed counts at the most it could cost
                 """)]
    [Holes(typeof(BudgetPassedHoles))]
    BudgetPassed,

    [Description("Peer session cleanup did not finish. It can be retried while the operation is retained.")]
    PeerOperationCleanupFailed,

    [Description("Chat {Session} was stored on {Pair}, which this host no longer has, so it answers as gone")]
    [Holes(typeof(StoredChatPairGoneHoles))]
    StoredChatPairGone,

    [Description("Chat {Session} was stored with {Field} '{Words}', which can't be read back, so it answers as gone")]
    [Holes(typeof(StoredChatUnreadableHoles))]
    StoredChatUnreadable,

    [Description("Chat {Session} can't be opened right now, so it answers as unavailable: {Reason}")]
    [Holes(typeof(StoredChatNotOpenedHoles))]
    StoredChatNotOpened,

    [Description("A visitor's new chat couldn't be opened: {Reason}")]
    [Holes(typeof(VisitorChatNotOpenedHoles))]
    VisitorChatNotOpened,

    [Description("""
                 Route {Route} doesn't say who may call it, so on this host with accounts it answers only the operator. Say it where the route is mapped: WithCallers(RouteCallers.Member) for the people of a customer, WithCallers(RouteCallers.Anyone) for everybody
                 """)]
    [Holes(typeof(UnmarkedRouteHoles))]
    RouteSaysNothing,
}
