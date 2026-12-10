namespace LouisAgent.Web.Evals.Public.Runs;

/// <summary>
/// What a person wrote beside a run they published with the site: the commit it ran on, and in a line why this run
/// was picked.
/// </summary>
/// <param name="Commit">The commit the run was made on.</param>
/// <param name="Why">Why this run was picked, in a line.</param>
public sealed record PublishedRunNote(string Commit, string Why);
