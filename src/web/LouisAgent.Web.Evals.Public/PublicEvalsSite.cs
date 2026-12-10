namespace LouisAgent.Web.Evals.Public;

/// <summary>
/// The site the public eval pages are on: its name, which its pages' titles end with, and what it calls the Evals
/// page by its own rule for naming pages, so the page's tab reads like the rest of that site's.
/// </summary>
/// <param name="Name">The site's name, as every other page's title ends with it.</param>
/// <param name="PageName">The Evals page's name in its title, before the site's.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0084-every-site-is-built-on-the-frameworks-web.md">ADR 0084: every site is built on the framework's web</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
public sealed record PublicEvalsSite(string Name, string PageName);
