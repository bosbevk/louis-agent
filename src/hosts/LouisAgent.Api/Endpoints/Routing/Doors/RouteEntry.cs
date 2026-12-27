namespace LouisAgent.Api.Endpoints.Routing.Doors;

/// <summary>What the gate found of a call: whether its route lets it in, and whose call it is.</summary>
/// <param name="MayPass">The route is for this caller.</param>
/// <param name="IsKeys">The call is the key's own.</param>
/// <param name="IsPersons">
/// Somebody is signed in on the web's own call, so a refusal is the 404 of a route that isn't there and not the 401
/// that asks to sign in.
/// </param>
internal readonly record struct RouteEntry(bool MayPass, bool IsKeys = false, bool IsPersons = false);
