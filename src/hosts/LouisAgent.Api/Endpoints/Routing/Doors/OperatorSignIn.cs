using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Abstractions.Tenancy.Operators;
using LouisAgent.Accounts.Contracts;
using Microsoft.AspNetCore.Authentication;

namespace LouisAgent.Api.Endpoints.Routing.Doors;

/// <summary>
/// Whether the person signed in on a request runs this host, as its accounts say; the one question behind the
/// operator's routes and the admin's.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
internal static class OperatorSignIn
{
    /// <summary>
    /// Whether it is the operator, at the address of an operator's product; nobody is on a host whose accounts know no
    /// operator.
    /// </summary>
    public static async Task<bool> IsOperatorAsync(HttpContext context)
    {
        var services = context.RequestServices;
        string? product = services.GetService<ProductHosts>()?.ProductOf(context.Request.Host.Value);
        if (product is null || services.GetService<IOperatorAccess>() is not { } operators) return false;

        // The second step comes from the sign-in's own sealed notes, and the accounts say what it is worth.
        string? secondStep = NoteOf(context, SignInNotes.SecondStep);
        return await operators.IsOperatorAsync(product, context.User, secondStep);
    }

    /// <summary>What the sign-in's own notes say under a name, which nothing else in the call can change.</summary>
    public static string? NoteOf(HttpContext context, string name) =>
        context.Features.Get<IAuthenticateResultFeature>()?.AuthenticateResult?.Properties?.GetString(name);
}
