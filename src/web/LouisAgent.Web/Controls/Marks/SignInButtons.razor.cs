using LouisAgent.Choices;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Marks;

/// <summary>
/// The other ways to sign in, a button each in a column. A provider with a brand wears the look its guidelines give,
/// its logo beside the words; any other keeps the plain button. None draws nothing.
/// </summary>
/// <remarks>
/// Each brand's look is fixed by its owner (Google: don't change the G; the same size for every provider), so the
/// rules beside this control read the brands' own colours, never the site's.
/// </remarks>
/// <seealso href="https://developers.google.com/identity/branding-guidelines">Sign in with Google branding guidelines</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0102-third-party-marks-follow-their-owners-guidelines.md">ADR 0102: third-party marks follow their owners' guidelines</seealso>
public partial class SignInButtons
{
    /// <summary>The ways in, in the order shown.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<SignInChoice> Choices { get; set; } = [];

    /// <summary>A button's classes: its brand's own look, or the plain one.</summary>
    private static string Look(SignInChoice choice) =>
        choice.Brand is { } brand ? $"provider-button is-{brand.Wire()}" : "provider-button is-plain";
}
