using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Contracts.Refusals;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Operators;
using LouisAgent.Accounts.Users;
using LouisAgent.Choices;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;

namespace LouisAgent.Accounts.Endpoints;

/// <summary>
/// Stands before the routes that change a second step. On an operator's account it lets through only a sign-in that did
/// one, or a recovery code's on its way back, and the log tells of each change; everybody else's is their own affair.
/// </summary>
/// <remarks>
/// Step-up authentication, as an endpoint filter: Identity's own route is among the ones it guards, and a filter is the
/// seam its group leaves open.
/// </remarks>
/// <seealso href="https://www.rfc-editor.org/rfc/rfc9470.html">RFC 9470: the same idea between OAuth's servers</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
internal static class SecondStepGuard
{
    /// <summary>Puts the guard on the group, where it looks at the routes that carry the mark.</summary>
    public static TBuilder WithSecondStepGuard<TBuilder>(this TBuilder routes)
        where TBuilder : IEndpointConventionBuilder
    {
        routes.AddEndpointFilter(Filter);
        return routes;
    }

    /// <summary>Marks a route as one that can change a second step, with the change it makes.</summary>
    public static RouteHandlerBuilder ChangesTheSecondStep(this RouteHandlerBuilder route, SecondStepChange change) =>
        route.WithMetadata(change);

    /// <summary>Answers the refusal, or runs the route and tells the log what it changed.</summary>
    private static async ValueTask<object?> Filter(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var signIn = http.RequestServices.GetRequiredService<SignInManager<AccountUser>>();
        if (FindMark(http.GetEndpoint()) is not { } mark || !IsOperators(http, signIn)) return await next(context);

        var notes = (await http.AuthenticateAsync(IdentityConstants.ApplicationScheme)).Properties;
        var access = http.RequestServices.GetRequiredService<OperatorAccess>();
        if (await access.FindWhoMayChangeAsync(http.User, notes) is not { } person)
            return AccountProblems.Of(AccountRefusal.SecondStepNeeded.Wire(), AccountUserText.SecondStepNeeded);

        string? stamp = person.SecurityStamp;
        object? answer = await next(context);
        var change = IsDone(answer) ? ReadChange(context.Arguments, mark) : SecondStepChange.None;
        if (change != SecondStepChange.None) signIn.Logger.LogSecondStep(person.Id, change);

        // The way back ends where a second step is there again.
        bool isBack = change is SecondStepChange.CodeTurnedOn or SecondStepChange.PasskeyAdded &&
                      notes!.Items.Remove(SignInNotes.Recovery);
        // A new key or code ends every sign-in of the account; this one carries on, to finish what it began. A route
        // that waited for the account's turn read the account anew, so it is asked for again.
        var now = await signIn.UserManager.FindByIdAsync(person.Id);
        if (now is not null && (isBack || now.SecurityStamp != stamp)) await signIn.RefreshSignInAsync(now);
        return answer;
    }

    /// <summary>The route's mark; none on a route that has nothing to do with a second step.</summary>
    private static SecondStepChange? FindMark(Endpoint? route) =>
        route?.Metadata.OfType<SecondStepChange>().Select(mark => (SecondStepChange?)mark).LastOrDefault();

    /// <summary>Whether the signed-in person is one the settings name, whatever product they are at.</summary>
    private static bool IsOperators(HttpContext http, SignInManager<AccountUser> signIn) =>
        signIn.UserManager.GetUserId(http.User) is { } id &&
        http.RequestServices.GetRequiredService<AccountsOptions>().OperatorIds.Contains(id);

    /// <summary>What this request changes: Identity's one route for the code says it in its body.</summary>
    private static SecondStepChange ReadChange(IList<object?> arguments, SecondStepChange mark) =>
        arguments.OfType<TwoFactorRequest>().FirstOrDefault() switch
        {
            null => mark,
            { Enable: true } => SecondStepChange.CodeTurnedOn,
            { Enable: false } or { ResetSharedKey: true } => SecondStepChange.CodeTurnedOff,
            { ResetRecoveryCodes: true } => SecondStepChange.RecoveryCodesRenewed,
            _ => SecondStepChange.None
        };

    /// <summary>Whether the route did what it was asked.</summary>
    private static bool IsDone(object? answer)
    {
        object? result = answer is INestedHttpResult nested ? nested.Result : answer;
        // An answer that names no status goes out as 200.
        return result is IStatusCodeHttpResult { StatusCode: null or (>= 200 and < 300) };
    }
}
