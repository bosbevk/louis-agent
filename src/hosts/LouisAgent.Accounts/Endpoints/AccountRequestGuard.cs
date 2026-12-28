using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Contracts.TwoFactor;
using LouisAgent.Accounts.Endpoints.Addresses;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Messages.Holes.Endpoints;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.Extensions.Options;

namespace LouisAgent.Accounts.Endpoints;

/// <summary>
/// The one place that looks at what a request under <c>/account</c> carries before its route runs: what the route
/// can't do without is there, a sign-in asks for a cookie, and an email address is one an account can have. Only the
/// request decides, so a refusal says nothing about who has an account.
/// </summary>
/// <remarks>
/// An endpoint filter, as <c>ConfirmationRedirect</c>: Identity's handlers are Microsoft's own, and a filter is the
/// seam its route group leaves open. It is on the whole group, so a route added later has it too.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/min-api-filters?view=aspnetcore-11.0">Microsoft: filters in minimal API apps</seealso>
internal static class AccountRequestGuard
{
    /// <summary>What Identity's confirmation link calls the address an account changes to.</summary>
    private const string ChangedEmail = "changedEmail";

    /// <summary>What the passkeys' options call the address of whoever signs in.</summary>
    private const string PasskeyEmail = "email";

    /// <summary>What Identity's sign-in calls asking for the cookie that outlasts the browser.</summary>
    private const string UseCookies = "useCookies";

    /// <summary>Puts the guard on the group's routes.</summary>
    public static TBuilder WithRequestGuard<TBuilder>(this TBuilder routes) where TBuilder : IEndpointConventionBuilder
    {
        routes.AddEndpointFilter(Filter);
        return routes;
    }

    /// <summary>Answers the refusal for a request its route can't take, and hands every other one on.</summary>
    internal static async ValueTask<object?> Filter(EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        string? missing = context.Arguments.Select(FindMissingField).FirstOrDefault(field => field is not null);
        if (missing is not null)
            return AccountProblems.Of(missing, AccountUserText.FieldMissing, new FieldMissingHoles(missing));
        if (IsSignInWithoutCookie(context.Arguments))
            return AccountProblems.Of(UseCookies, AccountUserText.CookieNotAskedFor);

        var services = context.HttpContext.RequestServices;
        var normalizer = services.GetRequiredService<ILookupNormalizer>();
        var identity = services.GetRequiredService<IOptions<IdentityOptions>>().Value;
        var refusal = FindAddresses(context).Select(address => AddressLimit.RefusalOf(address, normalizer))
            .Concat(FindNewAddresses(context).Select(address => AddressLimit.RefusalOfNew(address, identity)))
            .FirstOrDefault(refused => refused is not null);
        return refusal ?? await next(context);
    }

    /// <summary>
    /// The field a body lacks and its route can't run without; none when they are all there. An empty password is one
    /// that is there, and the route's own to refuse.
    /// </summary>
    private static string? FindMissingField(object? body)
    {
        if (NeedsAddress(body) && string.IsNullOrWhiteSpace(FindInBody(body))) return nameof(RegisterRequest.Email);
        return body switch
        {
            RegisterRequest { Password: null } => nameof(RegisterRequest.Password),
            LoginRequest { Password: null } => nameof(LoginRequest.Password),
            ResetPasswordRequest { ResetCode: null } => nameof(ResetPasswordRequest.ResetCode),
            PasskeyBody { CredentialJson: null or "" } => nameof(PasskeyBody.CredentialJson),
            PasskeyLoginBody { CredentialJson: null or "" } => nameof(PasskeyLoginBody.CredentialJson),
            ConfirmAuthenticatorBody { Proposal: null or "" } => nameof(ConfirmAuthenticatorBody.Proposal),
            ConfirmAuthenticatorBody { Code: null or "" } => nameof(ConfirmAuthenticatorBody.Code),
            _ => null
        };
    }

    /// <summary>Whether a body is for a route that finds or makes an account by its address.</summary>
    private static bool NeedsAddress(object? body) => body is RegisterRequest or LoginRequest or ForgotPasswordRequest
        or ResetPasswordRequest or ResendConfirmationEmailRequest;

    /// <summary>
    /// Whether this is Identity's sign-in, asked for neither of its cookies. Identity would then give a token, and a
    /// host has none to give.
    /// </summary>
    private static bool IsSignInWithoutCookie(IList<object?> arguments) =>
        // The two flags are the only yes-or-no arguments that route has, already read as the route itself reads them.
        arguments.Any(argument => argument is LoginRequest) && !arguments.OfType<bool>().Any(asked => asked);

    /// <summary>
    /// Every address a request carries: in the body, in a changed email's link, and in the passkeys' options.
    /// </summary>
    private static IEnumerable<string> FindAddresses(EndpointFilterInvocationContext context)
    {
        var query = context.HttpContext.Request.Query;
        string?[] inQuery = [query[ChangedEmail], query[PasskeyEmail]];
        return context.Arguments.Select(FindInBody).Concat(inQuery).OfType<string>();
    }

    /// <summary>
    /// The addresses an account is to get by this request: registering, asking to change it, and the link that does.
    /// </summary>
    private static IEnumerable<string> FindNewAddresses(EndpointFilterInvocationContext context)
    {
        string? inQuery = context.HttpContext.Request.Query[ChangedEmail];
        return context.Arguments.Where(body => body is RegisterRequest or InfoRequest).Select(FindInBody)
            .Append(inQuery).OfType<string>();
    }

    /// <summary>The address in one of Identity's own requests; none in anything else.</summary>
    private static string? FindInBody(object? body) => body switch
    {
        RegisterRequest register => register.Email,
        LoginRequest login => login.Email,
        ForgotPasswordRequest forgot => forgot.Email,
        ResetPasswordRequest reset => reset.Email,
        ResendConfirmationEmailRequest resend => resend.Email,
        InfoRequest info => info.NewEmail,
        _ => null
    };
}
