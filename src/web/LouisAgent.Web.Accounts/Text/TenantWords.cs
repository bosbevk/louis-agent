namespace LouisAgent.Web.Accounts.Text;

/// <summary>
/// The words of the two pages about which tenant a person is in: the one to pick it, and the one for somebody with
/// none here. English by default; a site registers its own copy, as it does for <see cref="AccountText"/>.
/// </summary>
public sealed record TenantWords
{
    // Picking one.
    public string Title { get; init; } = "Which home or company?";
    public string Intro { get; init; } = "You belong to more than one. Pick the one to use now.";
    public string OtherTabs { get; init; } = "This also changes your other open tabs.";
    public string Loading { get; init; } = "Loading…";
    public string Opening { get; init; } = "Opening…";
    public string HereNow { get; init; } = "You're here now";
    public string TakenAway { get; init; } = "You can't use that one any more.";
    public string SignedInAs { get; init; } = "You signed in as {0}.";

    // None here.
    public string NoAccessTitle { get; init; } = "You're signed in, but you don't have access to this yet";
    public string NoAccessIntro { get; init; } = "Ask the person who invited you, or whoever runs it for you.";
    public string GiveThemThisEmail { get; init; } = "You signed in as {0}. Give them this email.";
    public string TryAgain { get; init; } = "Try again";
    public string Checking { get; init; } = "Checking…";
    public string StillNone { get; init; } = "Still no access.";

    // Both.
    public string SignOutForAnother { get; init; } = "Sign out and use another account";
}
