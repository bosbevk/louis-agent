using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Messages.Holes;

/// <summary>The part a site registered itself, and how long that keeps it.</summary>
public sealed record PartNotKeptPerViewHoles(string Service, ServiceLifetime Lifetime);
