using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Messages.Holes.Endpoints;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;

namespace LouisAgent.Accounts.Endpoints.Addresses;

/// <summary>
/// The longest email address an account can have, asked in this one place before any route handles one. Only the
/// address decides, never whether an account has it, so the answer says nothing about who has an account.
/// </summary>
/// <remarks>
/// An endpoint filter, as <c>ConfirmationRedirect</c>: Identity's handlers are Microsoft's own, and a filter is the
/// seam its route group leaves open. The provider's callback asks <see cref="IsOver"/> itself, since its address
/// comes from the provider and not with the request.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/min-api-filters?view=aspnetcore-11.0">Microsoft: filters in minimal API apps</seealso>
internal static class AddressLimit
{
    /// <summary>
    /// A fact of the database, no setting: Identity makes its columns for an email and a user name, as given and
    /// normalized, 256 characters wide.
    /// </summary>
    public const int MaxLength = 256;

    /// <summary>What Identity's confirmation link calls the address an account changes to.</summary>
    private const string ChangedEmail = "changedEmail";

    /// <summary>What the passkeys' options call the address of whoever signs in.</summary>
    private const string PasskeyEmail = "email";

    /// <summary>Puts the limit on these routes: one that is sent a longer address answers the refusal instead.</summary>
    public static TBuilder WithAddressLimit<TBuilder>(this TBuilder routes) where TBuilder : IEndpointConventionBuilder
    {
        routes.AddEndpointFilter(Filter);
        return routes;
    }

    /// <summary>Whether an address, as given or normalized, is longer than an account's can be.</summary>
    public static bool IsOver(string address, ILookupNormalizer normalizer) =>
        // As given first, so only an address within the limit is ever normalized; that form may still be longer.
        address.Length > MaxLength || normalizer.NormalizeEmail(address).Length > MaxLength;

    /// <summary>Answers the refusal for an address over the limit, and hands every other request on.</summary>
    internal static async ValueTask<object?> Filter(EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        var normalizer = context.HttpContext.RequestServices.GetRequiredService<ILookupNormalizer>();
        if (!FindAddresses(context).Any(address => IsOver(address, normalizer))) return await next(context);

        var tooLong = new EmailTooLongHoles(MaxLength);
        return AccountProblems.Of(nameof(RegisterRequest.Email), AccountUserText.EmailTooLong, tooLong);
    }

    /// <summary>
    /// Every address a request carries: in the body, in a changed email's link, and in the passkeys' options.
    /// </summary>
    private static IEnumerable<string> FindAddresses(EndpointFilterInvocationContext context)
    {
        var query = context.HttpContext.Request.Query;
        string?[] inQuery = [query[ChangedEmail], query[PasskeyEmail]];
        return context.Arguments.Select(FindInBody).Concat(inQuery).OfType<string>();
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
