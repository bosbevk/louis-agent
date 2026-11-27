namespace LouisAgent.Web.Controls.Forms;

/// <summary>One way on from a form, such as to reset a forgotten password: its words and where it goes.</summary>
/// <param name="Text">What the link says.</param>
/// <param name="Href">Where it goes, from the site's root.</param>
public sealed record FormLink(string Text, string Href);
