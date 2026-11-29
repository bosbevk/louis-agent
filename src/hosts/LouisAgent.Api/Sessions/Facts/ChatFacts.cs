using LouisAgent.Core.Usage.Records;

namespace LouisAgent.Api.Sessions.Facts;

/// <summary>
/// What a library outside the API may know of a chat (F7.3): its id, whether it's a visitor's, one the open door let
/// in, and the tags it was opened with, such as its task, its run and its visitor's day.
/// </summary>
/// <param name="Session">The chat's id.</param>
/// <param name="FromAVisitor">Whether the open door let it in, rather than the site's key.</param>
/// <param name="Tags">What it was opened for, as its requests are tagged on the ledger.</param>
public sealed record ChatFacts(string Session, bool FromAVisitor, UsageTags Tags);
