using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Text;

/// <summary>
/// A key or a set of codes a person copies, such as an authenticator's key or recovery codes: each its own line, in
/// monospace, a line selected whole with one click.
/// </summary>
/// <remarks>
/// Not <c>CodeListing</c>, whose button asks the site's agent about what it shows: a secret is never handed to it.
/// </remarks>
public partial class CodeLines
{
    /// <summary>The lines, in the order shown.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<string> Lines { get; set; } = [];
}
