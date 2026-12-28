using System.Net;
using System.Text;
using System.Text.Json;
using LouisAgent.Web.Accounts.Tests.Components;

namespace LouisAgent.Web.Accounts.Tests.Failures;

/// <summary>
/// The ways a call to the accounts gets no answer, one for each kind of failure <c>AccountApi.IsNoAnswer</c> names,
/// and a page sent where data was asked for, which only a call that reads something back can notice.
/// </summary>
public enum Failure
{
    Refused,
    NotReached,
    TimedOut,
    Unreadable,
    APage
}

/// <summary>Each failure as the API's side of a call.</summary>
internal static class FailureReplies
{
    /// <summary>The four that any call can meet.</summary>
    public static readonly Failure[] OfAnyCall =
        [Failure.Refused, Failure.NotReached, Failure.TimedOut, Failure.Unreadable];

    /// <summary>What a call meets instead of its answer; some of them are thrown, as the browser throws them.</summary>
    public static HttpResponseMessage Meet(this Failure failure) => failure switch
    {
        Failure.Refused => AccountTestContext.Reply(HttpStatusCode.InternalServerError),
        Failure.NotReached => throw new HttpRequestException("No connection."),
        Failure.TimedOut => throw new TaskCanceledException("Too slow."),
        Failure.Unreadable => throw new JsonException("Not JSON."),
        _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<!doctype html><title>A page</title>", Encoding.UTF8, "text/html")
        }
    };
}
