namespace LouisAgent.Web.Controls.Fields;

/// <summary>
/// What a text field holds, which says how the browser treats the box: plain text, an email address, a password, a
/// one-time code from an app or a mail, or a search.
/// </summary>
public enum TextKind
{
    /// <summary>Plain text.</summary>
    Text,

    /// <summary>An email address: the browser offers the addresses it knows, and a phone its email keyboard.</summary>
    Email,

    /// <summary>A password, hidden as it is typed.</summary>
    Password,

    /// <summary>A one-time code: digits, the phone's number pad, and the code a phone was just sent.</summary>
    OneTimeCode,

    /// <summary>A search: the browser may offer to clear it.</summary>
    Search
}
