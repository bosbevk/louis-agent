namespace LouisAgent.Web.Controls.Marks;

/// <summary>One other way to sign in: whose it is, what its button says, and where it goes.</summary>
/// <param name="Brand">The provider's brand, whose own look the button wears; none for the plain button.</param>
/// <param name="Text">What the button says, such as "Sign in with Google".</param>
/// <param name="Href">Where it goes: the route that sends the person to the provider.</param>
public sealed record SignInChoice(ProviderBrand? Brand, string Text, string Href);
