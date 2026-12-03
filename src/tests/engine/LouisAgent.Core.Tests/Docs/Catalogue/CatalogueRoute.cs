namespace LouisAgent.Core.Tests.Docs.Catalogue;

/// <summary>One route as the catalogue writes it: its verb, such as <c>GET</c>, and its address.</summary>
internal sealed record CatalogueRoute(string Verb, string Address);
