namespace LouisAgent.Web.Controls.Lists;

/// <summary>One entry of a <see cref="LinkList"/>: its name, where it goes, and a line on what is there.</summary>
/// <param name="Title">The link's words.</param>
/// <param name="Href">Where it goes.</param>
/// <param name="Text">What is there, beside the link.</param>
public sealed record LinkEntry(string Title, string Href, string Text);
