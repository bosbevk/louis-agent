namespace LouisAgent.Web.Accounts.Components.Operators;

/// <summary>
/// The words the operator's sign-in shows, beside the account pages' own words. A site registers its own copy to say
/// them its way. <see cref="Code"/> labels the box for either kind of code.
/// </summary>
public sealed record OperatorSignInWords
{
    public string Title { get; init; } = "Operator sign-in";
    public string Lead { get; init; } = "The admin asks for a second step: a passkey, or your password and a code.";
    public string Code { get; init; } = "Code from your app, or a recovery code";
    public string Failed { get; init; } = "Wrong password or code.";
    public string LockedOut { get; init; } = "Five wrong tries. Wait five minutes, then try again.";
    public string NotAllowed { get; init; } = "This account may not sign in yet.";

    public string NoSecondStep { get; init; } =
        "This account has no second step. Set one up with the operator setting off.";

    public string NoSecondStepYet { get; init; } =
        "No second step yet? Set one up with the operator setting off.";

    public string Guide { get; init; } = "How to become the operator";

    public string SetUp { get; init; } =
        "Set up a new second step, then sign in with it. You have an hour from your recovery code.";

    public string SetUpWarning { get; init; } = "The old app's codes stop working as soon as you start.";
    public string UseApp { get; init; } = "Set up an authenticator app";
    public string UsePasskey { get; init; } = "Use a passkey";
    public string SignInWithIt { get; init; } = "Sign in with it";
    public string TooLate { get; init; } = "The hour is over. Sign in with a recovery code to start again.";
}
