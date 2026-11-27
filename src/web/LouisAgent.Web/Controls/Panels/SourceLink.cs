namespace LouisAgent.Web.Controls.Panels;

/// <summary>
/// One page a <see cref="SourceList"/> shows: its title, its address, the address written short, and its site's first
/// letter.
/// </summary>
/// <param name="Title">The page's title.</param>
/// <param name="Url">The page's address, opened in a new tab.</param>
/// <param name="Short">The address written short, under the title.</param>
/// <param name="Initial">The site's first letter, in its dot.</param>
public sealed record SourceLink(string Title, string Url, string Short, string Initial);
