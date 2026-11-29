namespace LouisAgent.Core.Hosting.Builder;

/// <summary>
/// Where a host's program names what it is made of (F140): the catalogue it runs and the host's parts, in one call to
/// <see cref="LouisAgentStartup.AddLouisAgent"/>. It is a recipe, gone once the host is built.
/// </summary>
/// <remarks>
/// Builder (Gang of Four) with a Fluent Interface (Fowler), as the web side's <c>SiteAreasBuilder</c> is, Louis's
/// pick of three (2026-11-13: areas in one lambda), over Microsoft's chained <c>Add…</c> calls and a preset per kind
/// of host. A library adds its own part from outside as an extension method, since core can't name it.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0120-nothing-is-hand-wired-from-the-framework.md">ADR 0120: nothing is hand-wired from the framework</seealso>
/// <seealso href="https://refactoring.guru/design-patterns/builder">Builder (Refactoring.Guru)</seealso>
public sealed class LouisAgentBuilder;
