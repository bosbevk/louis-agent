namespace LouisAgent.Core.Web.Abstractions.Messages.Holes.Redirects;

/// <summary>The scheme a redirect went to that a fetch won't follow.</summary>
public sealed record FetchRedirectSchemeHoles(string Scheme);
