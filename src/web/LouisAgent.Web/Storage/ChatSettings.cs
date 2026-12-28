namespace LouisAgent.Web.Storage;

/// <summary>
/// How a site's chat talks to the API and draws itself: the keys it carries (kept in this browser only) and whether a
/// card's answer is a bubble too.
/// </summary>
public sealed class ChatSettings
{
    /// <summary>The API key for LouisAgent.Api, if it requires one.</summary>
    public string? ApiKey { get; set; }

    /// <summary>The admin portal's key, kept apart so saving it never replaces the chat's.</summary>
    public string? AdminKey { get; set; }

    /// <summary>Whether there is any key to send.</summary>
    internal bool HasKey => !string.IsNullOrWhiteSpace(AdminKey) || !string.IsNullOrWhiteSpace(ApiKey);

    /// <summary>
    /// Whether the keys were taken out of this browser on this page, so no later read brings them back.
    /// </summary>
    internal bool AreKeysForgotten { get; set; }

    /// <summary>
    /// Whether a message that answers a card or a form the turn before drew is a bubble too. Off by default,
    /// since the folded card already shows the answer; a site that wants both turns it on.
    /// </summary>
    public bool ShowCardAnswers { get; set; }

    /// <summary>The secret each visitor's chat answers to, kept for this browser's calls to it.</summary>
    public ChatSecrets Secrets { get; } = new();

    /// <summary>The key a request to this address carries: the admin key on admin routes, else the chat's.</summary>
    public string? KeyFor(Uri? uri) => IsAdmins(uri) && !string.IsNullOrWhiteSpace(AdminKey) ? AdminKey : ApiKey;

    /// <summary>Whether this address is an admin route's.</summary>
    internal static bool IsAdmins(Uri? uri)
    {
        string path = PathOf(uri).TrimStart('/');
        return path == "v1/admin" || path.StartsWith("v1/admin/", StringComparison.Ordinal) ||
               path.StartsWith("v1/admin?", StringComparison.Ordinal);
    }

    /// <summary>The address's path, whether it came whole or relative to the API.</summary>
    internal static string PathOf(Uri? uri) => uri switch
    {
        null => "",
        { IsAbsoluteUri: true } => uri.AbsolutePath,
        _ => uri.OriginalString
    };
}
