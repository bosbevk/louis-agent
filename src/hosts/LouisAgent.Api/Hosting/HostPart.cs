namespace LouisAgent.Api.Hosting;

/// <summary>
/// One part of a web host, as <c>UseLouisAgent</c> runs it: the stage it belongs to, and what it adds to the built
/// host there, its middleware, its files, its pages or its routes.
/// </summary>
/// <remarks>
/// A part does its work in two phases (F140's plan). It registers its services through the builder's
/// <c>Services</c> while <c>AddLouisAgent</c> runs, before the host is built, and this record is what it hands in
/// for after: what it uses is given only the built host, never the services, so nothing changes them once ASP.NET
/// has built them. It sits in the API, not in core, since a stage runs on a <c>WebApplication</c> and core names none
/// (Louis's pick, 2026-11-30).
/// </remarks>
/// <param name="Stage">The stage it runs in.</param>
/// <param name="Use">What it adds to the built host, at its stage.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public sealed record HostPart(HostStage Stage, Action<HostStageContext> Use);
