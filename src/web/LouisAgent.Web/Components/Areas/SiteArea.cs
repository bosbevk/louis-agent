using System.Reflection;
using LouisAgent.Web.Components.Areas.Themes;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Components.Areas;

/// <summary>
/// One area a site uses (F127.6): what it registers, the assemblies its pages live in, what it adds to the admin
/// frame's sidebar and the account pages, and a theme if it brings one. A library above the framework's web
/// describes its own area with one.
/// </summary>
/// <param name="Name">How the site's areas list it; a name given twice counts once.</param>
/// <param name="Services">What the area registers.</param>
/// <param name="Pages">The assemblies its pages live in, for the site's router.</param>
/// <param name="AdminLinks">A component the admin frame draws under the pack menu, if the area has links.</param>
/// <param name="AccountLayout">The layout the account pages draw inside, for the accounts area.</param>
/// <param name="AdminCard">
/// A component the admin's home draws for the area (F144): what it has to say, and the way to its pages.
/// </param>
/// <param name="Theme">
/// The theme the area brings, for a theme's package (F151.1); the first one named is the default.
/// </param>
/// <param name="OperatorSignIn">
/// The component that asks whoever runs the host for their second step, for the accounts area; the admin draws it in
/// the place of the page they asked for.
/// </param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0084-every-site-is-built-on-the-frameworks-web.md">ADR 0084: every site is built on the framework's web</seealso>
public sealed record SiteArea(
    string Name,
    Action<IServiceCollection> Services,
    IReadOnlyList<Assembly> Pages,
    Type? AdminLinks = null,
    Type? AccountLayout = null,
    Type? AdminCard = null,
    SiteTheme? Theme = null,
    Type? OperatorSignIn = null)
{
    /// <summary>Whether the area plugs into the admin's frame (F144): it brings links or a card to it.</summary>
    public bool InTheAdmin => AdminLinks is not null || AdminCard is not null;
}
